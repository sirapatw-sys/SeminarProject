using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;

namespace MysteryGame.Knowledge
{
    /// <summary>
    /// Turns GameState plus the authored room/NPC assets into the slice of
    /// knowledge one NPC is allowed to use for one reply.
    /// </summary>
    public static class NpcKnowledgeContextBuilder
    {
        /// <summary>Hint level bands used when a profile authors no tones.</summary>
        public const int NormalHintRelationship = 45;
        public const int ExplicitHintRelationship = 70;

        public static NpcKnowledgeContext BuildForMessage(string npcId, string roomId, GameState state, string message)
        {
            // The hint button's request overrides reading the message: it is a
            // hint, of a chosen tier, whatever the wording says.
            HintRequest buttonRequest;
            if (HintRequestScope.TryGet(npcId, out buttonRequest))
                return Build(npcId, roomId, state, true, buttonRequest);

            RoomKnowledgeData room = KnowledgeLibrary.GetRoom(roomId);
            var scenario = room != null ? room.companionScenario : null;
            bool companion = scenario != null && scenario.npcId == npcId && state != null &&
                state.GetCurrentScene() == roomId && scenario.stations != null;
            var subjects = new List<string>();
            if (companion) subjects.AddRange(MysteryGame.Companions.CompanionDialogueCommands.RequestTopicsFor(message));
            if (companion)
            {
                MysteryGame.Companions.CompanionStationData requested;
                if (MysteryGame.Companions.CompanionDialogueCommands.Parse(message, scenario, out requested) == MysteryGame.Companions.CompanionCommand.Help &&
                    requested != null && requested.requestAliases != null) subjects.AddRange(requested.requestAliases);
            }
            if (companion) foreach (var station in scenario.stations)
            {
                if (station == null) continue;
                subjects.Add(station.title);
                if (station.gameplayTerms != null) subjects.AddRange(station.gameplayTerms);
                if (MysteryGame.Companions.CompanionDialogueCommands.IsActivityQuestion(message, station))
                    subjects.AddRange(MysteryGame.Companions.CompanionDialogueCommands.MatchingNames(message, station));
            }
            bool worldRequest = companion && MysteryGame.Companions.CompanionWorldCommands.IsRequest(message, roomId);
            // Typing never earns a hint, however it is worded; only the button does.
            // The reading still matters: such a message starts no companion action.
            var context = Build(npcId, roomId, state, false);
            context.AskedAboutPuzzle =
                !worldRequest && !(companion && (MysteryGame.Companions.CompanionNaturalRequests.IsEvidenceRequest(message, room) ||
                    MysteryGame.Companions.CompanionNaturalRequests.IsJoinRequest(message) ||
                    MysteryGame.Companions.CompanionNaturalRequests.CanProposeJoin(message, room))) &&
                PlayerIntentClassifier.IsAskingForHint(
                    PlayerIntentClassifier.WithoutAddress(message, context.Npc != null ? context.Npc.AddressNames : null), room != null ? room.gameplayTerms : null, subjects);
            if (companion)
            {
                MysteryGame.Companions.CompanionWorldCommands.ScopeActions(context, message);
                context.RecentMemories.Clear();
                context.RecentMemories.AddRange(NpcMemoryRecall.Select(state.GetNpcMemory(npcId), message, scenario, MemoryLimit));
            }
            if (!companion || context.AskedAboutPuzzle) return context;
            if (worldRequest) return context;
            foreach (var station in scenario.stations)
            {
                if (station == null) continue;
                if (!MysteryGame.Companions.CompanionDialogueCommands.IsActivityQuestion(message, station)) continue;
                string prefix = scenario.Flag(station.id + ".");
                foreach (var fact in context.CompanionFacts)
                    if (fact.factId == prefix + "pending" || fact.factId == prefix + "completed" ||
                        fact.factId == prefix + "instructions" || fact.factId == prefix + "unavailable")
                        context.RequestedCompanionFacts.Add(fact);
            }
            context.CompanionActionScope |= context.RequestedCompanionFacts.Count > 0;
            return context;
        }

        public static NpcKnowledgeContext Build(
            string npcId,
            string roomId,
            GameState state,
            bool playerAskedForHint)
        {
            return Build(npcId, roomId, state, playerAskedForHint, null);
        }

        /// <summary>
        /// As <see cref="Build(string,string,GameState,bool)"/>; a non-null
        /// request (the hint button) chooses the step from context and uses
        /// the requested tier, within what <see cref="HintTierPolicy"/> allows.
        /// </summary>
        public static NpcKnowledgeContext Build(
            string npcId,
            string roomId,
            GameState state,
            bool playerAskedForHint,
            HintRequest request)
        {
            NpcKnowledgeContext context = new NpcKnowledgeContext
            {
                NpcId = npcId ?? string.Empty,
                Room = KnowledgeLibrary.GetRoom(roomId),
                Npc = KnowledgeLibrary.GetNpc(npcId),
                PlayerAskedForHint = playerAskedForHint || request != null,
                AskedAboutPuzzle = playerAskedForHint || request != null,
                Request = request,
            };

            int relationship = state != null && !string.IsNullOrWhiteSpace(npcId)
                ? state.GetRelationship(npcId)
                : 50;
            context.Relationship = relationship;
            RelationshipTone tone = context.Npc != null
                ? context.Npc.ToneFor(relationship)
                : null;
            context.Tone = tone != null ? tone.tone : string.Empty;

            FillCharacter(context, state);

            if (context.Room == null)
            {
                return context;
            }

            FillCompanion(context, state);

            context.TotalSteps = context.Room.steps.Count;
            context.CompletedSteps = context.Room.CompletedStepCount(state);
            context.CurrentStep = context.Room.CurrentStep(state);

            SplitFacts(context, state);

            if (request != null)
            {
                ResolveTieredHint(context, state, request);
                return context;
            }

            context.AllowedHintLevel = ResolveHintLevel(context, tone, relationship);
            context.DeterministicHint = ResolveHint(context);

            return context;
        }

        private static void ResolveTieredHint(NpcKnowledgeContext context, GameState state, HintRequest request)
        {
            context.OpenSteps.AddRange(context.Room.OpenSteps(state));
            List<HintCandidate> ranked = HintTargetSelector.Rank(context.Room, state, request.Message);
            context.HintTarget = ranked.Count > 0 ? ranked[0].Step : null;
            if (ranked.Count > 0) context.HintReasons.AddRange(ranked[0].Reasons);

            HintOffer offer = HintTierPolicy.Offer(context.Npc, state, context.Room, context.HintTarget);
            context.HintBlockedReason = offer.BlockedReason;
            if (context.HintTarget == null || !offer.Allows(request.Tier))
            {
                if (context.HintBlockedReason == null) context.HintBlockedReason = "above_cap";
                context.AllowedHintLevel = HintLevel.None;
                context.DeterministicHint = string.Empty;
                return;
            }

            context.RequestedTier = request.Tier;
            context.HintCost = offer.CostOf(request.Tier);
            context.AllowedHintLevel = PuzzleStep.ToLegacyLevel(request.Tier);
            context.DeterministicHint = context.HintTarget.HintForTier(request.Tier);
        }

        private static void FillCompanion(NpcKnowledgeContext context, GameState state)
        {
            var scenario = context.Room.companionScenario;
            if (scenario == null || state == null || state.GetCurrentScene() != context.Room.roomId ||
                scenario.npcId != context.NpcId || scenario.stations == null) return;
            foreach (var station in scenario.stations)
            {
                if (station == null || string.IsNullOrWhiteSpace(station.id) || string.IsNullOrWhiteSpace(station.title)) continue;
                bool completed = state.HasFlag(scenario.CompletedFlag(station));
                bool available = ConditionRule.AllHold(station.conditions, state);
                if (!completed && !available) continue;
                context.CompanionFacts.Add(new RoomFact {
                    factId = scenario.Flag(station.id + (completed ? ".completed" : ".pending")),
                    statement = completed ? (!string.IsNullOrWhiteSpace(station.completedStatusLine) ? station.completedStatusLine :
                        "เราเคยทำ «" + station.title + "» สำเร็จด้วยกันแล้วนะ") :
                        (!string.IsNullOrWhiteSpace(station.pendingLine) ? station.pendingLine : "เรายังทำ «" + station.title + "» ไม่สำเร็จเลย ถ้าอยากลองด้วยกันก็บอกนะ")
                });
                if (!completed)
                {
                    if (!available || !string.IsNullOrWhiteSpace(station.instructions))
                        context.CompanionFacts.Add(new RoomFact {
                            factId = scenario.Flag(station.id + (available ? ".instructions" : ".unavailable")),
                            statement = available ? station.instructions : "กิจกรรม «" + station.title + "» ยังไม่พร้อมให้ช่วยในตอนนี้"
                        });
                }
                context.CompanionTerms.Add(station.title);
                if (station.gameplayTerms != null) context.CompanionTerms.AddRange(station.gameplayTerms);
            }
            var actor = MysteryGame.Companions.NpcCompanionController.Find(context.NpcId, context.Room.roomId);
            if (actor == null || state != GameState.Instance || actor.Scenario != scenario) return;
            context.CompanionActionScope = actor.Mode != MysteryGame.Companions.CompanionMode.Waiting;
            string status = actor.Mode == MysteryGame.Companions.CompanionMode.Following ? "กำลังเดินตามผู้เล่น" :
                actor.Mode == MysteryGame.Companions.CompanionMode.WorldTask ? "กำลังเดินไปหรือทำงานกับวัตถุตามคำขอ ยังไม่ยืนยันผลจนกว่าจะเสร็จ" :
                actor.Mode == MysteryGame.Companions.CompanionMode.Searching ? "กำลังสำรวจตามคำขอผู้เล่น ยังไม่ยืนยันว่าพบหลักฐานใหม่" :
                actor.Mode == MysteryGame.Companions.CompanionMode.GoingToHelp ? "กำลังเดินไปช่วยกิจกรรมที่ผู้เล่นขอ ยังไม่สำเร็จ" :
                actor.Mode == MysteryGame.Companions.CompanionMode.Helping ? "กำลังช่วยจับกลไก รอผู้เล่นทำอีกด้าน ยังไม่สำเร็จ" : "กำลังรออยู่";
            context.CompanionFacts.Add(new RoomFact {
                factId = scenario.Flag("mode." + actor.Mode), statement = scenario.displayName + " " + status
            });
            FillCompanionActions(context, scenario, state);
        }

        // Only what could start now: locked or finished stations stay out of
        // the menu, exactly as they stay out of the prompt's activity facts.
        private static void FillCompanionActions(NpcKnowledgeContext context,
            MysteryGame.Companions.CompanionScenarioData scenario, GameState state)
        {
            context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.Follow,
                Description = "เดินตามผู้เล่นไปด้วยกัน" });
            MysteryGame.Companions.CompanionWorldCommands.FillActions(context);
            context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.InspectTogether,
                Description = "ผู้เล่นชวนมาดูหรือสำรวจด้วยกัน: ตามผู้เล่นหลังจบบทคุย ไม่ใช่ค้นพบหลักฐานอัตโนมัติ" });
            foreach (var fact in EvidenceSharing.Available(state, context.NpcId))
            {
                context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.ReadPrefix + fact.factId,
                    Description = "อ่านตามข้อความในหลักฐานที่ผู้เล่นยื่นให้: " + fact.EvidenceTitle + " (ไม่ตีความหรือเฉลย)" });
                context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.ShowPrefix + fact.factId,
                    Description = "ผู้เล่นนำหลักฐานที่ค้นพบมาให้ดู: " + fact.EvidenceTitle });
            }
            context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.Wait,
                Description = "หยุดรออยู่ตรงนี้ หรือเลิกทำสิ่งที่กำลังทำอยู่" });
            if (scenario.searchSpots != null)
                foreach (var spot in scenario.searchSpots)
                    if (spot != null && ConditionRule.AllHold(spot.conditions, state))
                    {
                        context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.Search,
                            Description = "เดินสำรวจรอบห้องเพื่อช่วยหาหลักฐาน" });
                        break;
                    }
            foreach (var station in scenario.stations)
            {
                if (station == null || string.IsNullOrWhiteSpace(station.id) || state.HasFlag(scenario.CompletedFlag(station)) ||
                    !ConditionRule.AllHold(station.conditions, state)) continue;
                context.CompanionActions.Add(new CompanionActionOption { Id = CompanionActionOption.HelpPrefix + station.id,
                    Description = !string.IsNullOrWhiteSpace(station.actionDescription) ? station.actionDescription
                        : "ช่วยกันทำ «" + station.title + "»" });
            }
        }

        /// <summary>How many memory notes go into one prompt.</summary>
        public const int MemoryLimit = 4;

        /// <summary>
        /// The NPC's own side: backstory, secrets, situational direction,
        /// bonds with other NPCs and what was said before.
        /// </summary>
        private static void FillCharacter(NpcKnowledgeContext context, GameState state)
        {
            NpcProfileData npc = context.Npc;
            if (npc != null)
            {
                context.TalkAngle = npc.TalkAngleFor(state);
                npc.SplitPersonalFacts(
                    state, context.ShareablePersonalFacts, context.LockedSecrets);

                if (npc.situationalNotes != null)
                {
                    foreach (SituationalNote note in npc.situationalNotes)
                    {
                        if (note != null && !string.IsNullOrWhiteSpace(note.note) &&
                            note.IsActive(state))
                        {
                            context.ActiveNotes.Add(note.note);
                        }
                    }
                }

                FillPresence(context, state);
                var companion = MysteryGame.Companions.NpcCompanionController.Find(context.NpcId,
                    context.Room != null ? context.Room.roomId : null);
                if (companion != null && state == GameState.Instance) context.ActiveNotes.Add(companion.PromptState());

                if (npc.bonds != null)
                {
                    foreach (NpcBond bond in npc.bonds)
                    {
                        if (bond == null || string.IsNullOrWhiteSpace(bond.otherNpcId))
                        {
                            continue;
                        }

                        // Someone the player has not met yet (Rina while still
                        // in Room01) is not brought up before their room.
                        if (context.PresentLines != null && !RoomPresence.IsIn(context.Room != null ? context.Room.roomId : null, bond.otherNpcId) &&
                            (state == null || state.GetConversationCount(bond.otherNpcId) == 0))
                        {
                            continue;
                        }

                        int value = state != null
                            ? state.GetNpcRelationship(npc.npcId, bond.otherNpcId)
                            : bond.initialValue;
                        context.BondLines.Add(
                            bond.otherNpcId + " (" + value + "/100): " + bond.description);
                    }
                }
            }

            if (state == null || string.IsNullOrWhiteSpace(context.NpcId))
            {
                return;
            }

            context.History.AddRange(NpcKnowledgeContext.SelectRecentTurns(
                state.GetConversationLog(context.NpcId),
                NpcKnowledgeContext.HistoryTurnLimit,
                NpcKnowledgeContext.HistoryCharBudget));

            // Typed lines are already in the history above, so only the
            // notes written by choices and events are worth repeating here.
            IReadOnlyList<string> memories = state.GetNpcMemory(context.NpcId);
            for (int i = memories.Count - 1;
                 i >= 0 && context.RecentMemories.Count < MemoryLimit;
                 i--)
            {
                string memory = memories[i];
                if (!string.IsNullOrWhiteSpace(memory) &&
                    !memory.StartsWith(PlayerSaidPrefix))
                {
                    context.RecentMemories.Insert(0, memory);
                }
            }
        }

        /// <summary>The other characters standing in the NPC's room, from the live scene.</summary>
        private static void FillPresence(NpcKnowledgeContext context, GameState state)
        {
            string roomId = context.Room != null ? context.Room.roomId : null;
            if (!RoomPresence.HasRoom(roomId))
            {
                return;
            }

            context.PresentLines = new List<string>();
            foreach (string otherId in RoomPresence.In(roomId))
            {
                if (string.Equals(otherId, context.NpcId, System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                NpcProfileData other = KnowledgeLibrary.GetNpc(otherId);
                string name = other != null && !string.IsNullOrWhiteSpace(other.displayName) ? other.displayName : otherId;
                string looks = other != null ? other.Appearance : string.Empty;
                context.PresentLines.Add(string.IsNullOrWhiteSpace(looks) ? name : name + ": " + looks);
            }
        }

        /// <summary>Prefix DialogueManager uses when it files a typed line as a memory.</summary>
        public const string PlayerSaidPrefix = "ผู้เล่นพูดว่า:";

        private static void SplitFacts(NpcKnowledgeContext context, GameState state)
        {
            foreach (RoomFact fact in context.Room.facts)
            {
                if (fact == null || string.IsNullOrWhiteSpace(fact.factId))
                {
                    continue;
                }

                bool revealed = fact.IsRevealed(state);
                bool npcKnows = context.Npc == null
                    ? revealed
                    : context.Npc.KnowsFact(fact.factId, state);
                bool forbidden = context.Npc != null &&
                                 context.Npc.IsForbidden(fact.factId);

                if (revealed && npcKnows && !forbidden && !fact.isPuzzleAnswer && !fact.isPuzzleGuidance)
                {
                    context.KnownFacts.Add(fact);
                }
                else
                {
                    context.WithheldFacts.Add(fact);
                }
            }

            // Evidence carried from earlier rooms, only once this NPC was shown
            // it (or knows it from the start). Others in the case file stay out
            // of the prompt entirely, as facts of a room the NPC never saw.
            if (context.Npc == null) return;
            foreach (CaseEntry entry in CaseFile.Revealed(state))
            {
                RoomFact fact = entry.Fact;
                if (entry.Room == context.Room || fact.isPuzzleAnswer || fact.isPuzzleGuidance ||
                    context.Npc.IsForbidden(fact.factId) || !context.Npc.KnowsFact(fact.factId, state)) continue;
                context.KnownFacts.Add(fact);
                context.CaseFacts.Add(fact);
            }
        }

        private static HintLevel ResolveHintLevel(
            NpcKnowledgeContext context,
            RelationshipTone tone,
            int relationship)
        {
            if (!context.PlayerAskedForHint)
            {
                return HintLevel.None;
            }

            if (context.Npc != null && !context.Npc.givesHints)
            {
                return HintLevel.None;
            }

            HintLevel level = HintLevel.Vague;
            GameDefinition game = GameDefinition.Current;
            if (relationship >= (game != null ? game.explicitHintRelationship : ExplicitHintRelationship))
            {
                level = HintLevel.Explicit;
            }
            else if (relationship >= (game != null ? game.normalHintRelationship : NormalHintRelationship))
            {
                level = HintLevel.Normal;
            }

            if (tone != null && level > tone.maxHintLevel)
            {
                level = tone.maxHintLevel;
            }

            return level;
        }

        private static string ResolveHint(NpcKnowledgeContext context)
        {
            if (context.AllowedHintLevel == HintLevel.None ||
                context.CurrentStep == null)
            {
                return string.Empty;
            }

            return context.CurrentStep.HintFor(context.AllowedHintLevel);
        }

        /// <summary>
        /// The deterministic answer the offline fallback uses, so a missing API
        /// key still walks the player forward exactly like the AI would.
        /// </summary>
        public static string BuildOfflineReply(NpcKnowledgeContext context)
        {
            if (context == null || !context.HasData)
            {
                return string.Empty;
            }

            if (!context.PlayerAskedForHint)
            {
                return string.Empty;
            }

            if (context.AllowedHintLevel == HintLevel.None)
            {
                return context.Npc != null &&
                       !string.IsNullOrWhiteSpace(context.Npc.refuseHintLine)
                    ? context.Npc.refuseHintLine
                    : string.Empty;
            }

            return context.DeterministicHint;
        }
    }
}
