using System.Collections.Generic;
using System.Linq;
using MysteryGame.Knowledge;

namespace MysteryGame.Core
{
    public static class ContentValidator
    {
        // CaseFactRevealed targets seen while validating, checked once every
        // room's facts are known. Validation is single-threaded editor work.
        [System.ThreadStatic] private static List<string> caseFactReferences;

        public static List<string> Validate(GameDefinition game, IEnumerable<InteractionData> interactions,
            IEnumerable<InputPuzzleData> puzzles, IEnumerable<MiniEventData> events)
        {
            caseFactReferences = new List<string>();
            try
            {
                var errors = ValidateAll(game, interactions, puzzles, events);
                if (game != null)
                    foreach (string id in caseFactReferences)
                    {
                        var fact = game.rooms.Where(r => r != null).Select(r => r.FindFact(id)).FirstOrDefault(f => f != null);
                        if (fact == null || !fact.carryAcrossRooms)
                            errors.Add("Case-fact condition names a missing or non-carried fact " + id);
                    }
                return errors;
            }
            finally { caseFactReferences = null; }
        }

        private static List<string> ValidateAll(GameDefinition game, IEnumerable<InteractionData> interactions,
            IEnumerable<InputPuzzleData> puzzles, IEnumerable<MiniEventData> events)
        {
            var errors = new List<string>();
            if (game == null) { errors.Add("GameDefinition is missing."); return errors; }
            if (string.IsNullOrWhiteSpace(game.gameId)) errors.Add("gameId is empty.");
            if (!game.rooms.Any(r => r != null && r.roomId == game.firstScene)) errors.Add("firstScene has no room data.");
            if (game.normalHintRelationship > game.explicitHintRelationship) errors.Add("Hint thresholds are reversed.");
            var roomIds = Unique(game.rooms.Where(r => r != null).Select(r => r.roomId), "room", errors);
            var npcIds = Unique(game.npcs.Where(n => n != null).Select(n => n.npcId), "npc", errors);
            var itemIds = Unique(game.items.Where(i => i != null).Select(i => i.itemId), "item", errors);
            var allInteractions = interactions.Where(i => i != null).ToList();
            var interactionIds = Unique(allInteractions.Select(i => i.interactionId), "interaction", errors);
            var facts = new HashSet<string>();
            foreach (var room in game.rooms.Where(r => r != null))
            {
                if (room.companionScenario != null)
                {
                    errors.AddRange(room.companionScenario.ValidateConfiguration());
                    if (!npcIds.Contains(room.companionScenario.npcId)) errors.Add(room.roomId + ": companion NPC is missing.");
                    var reasoning = room.companionScenario.reasoningProfile;
                    var companionNpc = game.npcs.FirstOrDefault(n => n != null && n.npcId == room.companionScenario.npcId);
                    if (reasoning != null) errors.AddRange(reasoning.ValidateConfiguration(id => {
                        var fact = room.FindFact(id);
                        return fact != null && !fact.isPuzzleAnswer && !fact.isPuzzleGuidance &&
                            (companionNpc == null || !companionNpc.IsForbidden(id));
                    }));
                    if (room.companionScenario.stations != null)
                        foreach (var station in room.companionScenario.stations)
                            if (station != null)
                            {
                                Rules(station.conditions, itemIds, npcIds, errors, roomIds);
                                Actions(station.completionActions, itemIds, npcIds, errors);
                                if (station.discoveredFactIds != null) foreach (string id in station.discoveredFactIds)
                                {
                                    var discovered = room.FindFact(id);
                                    if (discovered == null || discovered.isPuzzleAnswer || discovered.isPuzzleGuidance ||
                                        (companionNpc != null && companionNpc.IsForbidden(id)))
                                        errors.Add(room.roomId + ": completed station references a missing or unsafe fact " + id);
                                }
                                if (!string.IsNullOrWhiteSpace(station.holdForInteractionId) && !interactionIds.Contains(station.holdForInteractionId))
                                    errors.Add(room.roomId + ": unknown held interaction " + station.holdForInteractionId);
                            }
                    if (room.companionScenario.discussions != null)
                        foreach (var discussion in room.companionScenario.discussions)
                        {
                            if (discussion == null) continue;
                            Rules(discussion.conditions, itemIds, npcIds, errors, roomIds);
                            if (discussion.requiredFacts != null) foreach (string id in discussion.requiredFacts)
                            {
                                var fact = room.FindFact(id);
                                if (fact == null || fact.isPuzzleAnswer || fact.isPuzzleGuidance)
                                    errors.Add(room.roomId + ": discussion requires a missing or hint-only fact " + id);
                            }
                        }
                    if (room.companionScenario.searchSpots != null)
                        foreach (var spot in room.companionScenario.searchSpots)
                        {
                            if (spot == null) continue;
                            Rules(spot.conditions, itemIds, npcIds, errors, roomIds);
                            if (string.IsNullOrWhiteSpace(spot.factId)) continue;
                            var discovered = room.FindFact(spot.factId);
                            if (discovered == null || discovered.isPuzzleAnswer || discovered.isPuzzleGuidance)
                                errors.Add(room.roomId + ": search spot references a missing or hint-only fact " + spot.factId);
                        }
                    if (room.companionScenario.observations != null)
                        foreach (var observation in room.companionScenario.observations)
                        {
                            if (observation == null) continue;
                            Rules(observation.conditions, itemIds, npcIds, errors, roomIds);
                            if (!interactionIds.Contains(observation.interactionId))
                                errors.Add(room.roomId + ": unknown observed interaction " + observation.interactionId);
                        }
                }
                if (room.visibleAmbientTerms != null)
                {
                    Unique(room.visibleAmbientTerms, room.roomId + "/ambient", errors);
                    foreach (string term in room.visibleAmbientTerms)
                        if (!string.IsNullOrWhiteSpace(term) &&
                            (room.gameplayTerms == null || !room.gameplayTerms.Any(t =>
                                string.Equals(t, term, System.StringComparison.OrdinalIgnoreCase)) ||
                             NpcReplyPolicy.IsCoreWorldSubject(term)))
                            errors.Add(room.roomId + ": invalid visible ambient term " + term);
                }
                Unique(room.steps.Where(s => s != null).Select(s => s.stepId), room.roomId + "/step", errors);
                foreach (var fact in room.facts.Where(f => f != null))
                {
                    if (string.IsNullOrWhiteSpace(fact.factId) || !facts.Add(fact.factId))
                        errors.Add(room.roomId + ": empty/duplicate fact " + fact.factId);
                    if (fact.isPuzzleAnswer && (fact.protectedTerms == null || fact.protectedTerms.Count == 0))
                        errors.Add(room.roomId + "/" + fact.factId + ": puzzle answer has no protectedTerms.");
                    if (fact.canShareAsEvidence && fact.isPuzzleAnswer)
                        errors.Add(room.roomId + "/" + fact.factId + ": puzzle answers cannot be shareable evidence.");
                    if (fact.canShareAsEvidence && fact.isPuzzleGuidance)
                        errors.Add(room.roomId + "/" + fact.factId + ": puzzle guidance cannot be shareable evidence.");
                    if (fact.canShareAsEvidence && (string.IsNullOrWhiteSpace(fact.evidenceTitle) ||
                        string.IsNullOrWhiteSpace(fact.statement)))
                        errors.Add(room.roomId + "/" + fact.factId + ": evidence needs a title and statement.");
                    Rules(fact.revealedWhen, itemIds, npcIds, errors, roomIds);
                }
                foreach (var step in room.steps.Where(s => s != null))
                {
                    if (!string.IsNullOrWhiteSpace(step.interactionId) && !interactionIds.Contains(step.interactionId))
                        errors.Add(room.roomId + "/" + step.stepId + ": missing interaction " + step.interactionId);
                    if (step.completedWhen == null || step.completedWhen.Count == 0)
                        errors.Add(room.roomId + "/" + step.stepId + ": no completion conditions.");
                    if (string.IsNullOrWhiteSpace(step.vagueHint))
                        errors.Add(room.roomId + "/" + step.stepId + ": missing vague hint (cannot escalate to explicit).");
                    foreach (string hint in new[] { step.vagueHint, step.normalHint, step.explicitHint })
                        if (NpcReplyPolicy.MentionsGameControls(hint))
                            errors.Add(room.roomId + "/" + step.stepId + ": hint talks about game controls (keys, buttons, chat box); say it in character.");
                    Rules(step.availableWhen, itemIds, npcIds, errors, roomIds);
                    Rules(step.completedWhen, itemIds, npcIds, errors, roomIds);
                }
            }
            foreach (var npc in game.npcs.Where(n => n != null))
            {
                foreach (var fact in npc.backstory.Concat(npc.secrets))
                {
                    if (fact == null) { errors.Add(npc.npcId + ": null personal fact."); continue; }
                    if (string.IsNullOrWhiteSpace(fact.factId) || !facts.Add(fact.factId))
                        errors.Add("Empty/duplicate personal fact " + fact.factId);
                    if (string.IsNullOrWhiteSpace(fact.statement)) errors.Add(npc.npcId + ": empty personal statement " + fact.factId);
                    if (fact.when != null && fact.when.Count > 0 &&
                        (fact.protectedTerms == null || !fact.protectedTerms.Any(t => !string.IsNullOrWhiteSpace(t))))
                        errors.Add(npc.npcId + "/" + fact.factId + ": gated personal fact has no protectedTerms.");
                    if (fact.protectedTerms != null && fact.protectedTerms.Any(string.IsNullOrWhiteSpace))
                        errors.Add(npc.npcId + "/" + fact.factId + ": empty protected term.");
                    Rules(fact.when, itemIds, npcIds, errors, roomIds);
                }
                foreach (var rule in npc.fallbackReplies.Concat(npc.returnGreetings))
                    if (rule != null) Rules(rule.when, itemIds, npcIds, errors, roomIds);
            }
            foreach (var npc in game.npcs.Where(n => n != null))
            {
                foreach (var id in npc.knownFactIds.Concat(npc.forbiddenFactIds).Concat(npc.learnedFacts.Select(f => f.factId)))
                    if (!facts.Contains(id)) errors.Add(npc.npcId + ": unknown fact " + id);
                if (npc.evidenceReactions != null)
                    foreach (var reaction in npc.evidenceReactions)
                    {
                        var evidence = reaction != null ? game.rooms.Where(r => r != null)
                            .SelectMany(r => r.facts).FirstOrDefault(f => f != null && f.factId == reaction.factId) : null;
                        if (evidence == null || !evidence.canShareAsEvidence || evidence.isPuzzleAnswer ||
                            evidence.isPuzzleGuidance || npc.IsForbidden(evidence.factId))
                            errors.Add(npc.npcId + ": invalid evidence reaction " + (reaction != null ? reaction.factId : "(null)"));
                        if (reaction == null) continue;
                        if (string.IsNullOrWhiteSpace(reaction.reply)) errors.Add(npc.npcId + ": empty evidence reply " + reaction.factId);
                        Rules(reaction.when, itemIds, npcIds, errors, roomIds);
                        Actions(reaction.actions, itemIds, npcIds, errors);
                    }
            }
            foreach (var interaction in allInteractions)
            {
                if (float.IsNaN(interaction.soloPreparationSeconds) || float.IsInfinity(interaction.soloPreparationSeconds) || interaction.soloPreparationSeconds < 0f)
                    errors.Add(interaction.interactionId + ": invalid solo preparation time.");
                if (!string.IsNullOrWhiteSpace(interaction.helperNpcId) && !npcIds.Contains(interaction.helperNpcId))
                    errors.Add(interaction.interactionId + ": unknown helper NPC.");
                Rules(interaction.conditions, itemIds, npcIds, errors, roomIds);
                Actions(interaction.actions, itemIds, npcIds, errors);
                if (!string.IsNullOrWhiteSpace(interaction.popupItemId) && !itemIds.Contains(interaction.popupItemId))
                    errors.Add(interaction.interactionId + ": unknown popup item " + interaction.popupItemId);
                if (!string.IsNullOrWhiteSpace(interaction.transitionScene) && !roomIds.Contains(interaction.transitionScene))
                    errors.Add(interaction.interactionId + ": missing destination " + interaction.transitionScene);
            }
            var puzzleList = puzzles.Where(p => p != null).ToList();
            Unique(puzzleList.Select(p => p.puzzleId), "puzzle", errors);
            foreach (var puzzle in puzzleList)
            {
                if (puzzle.numeric && puzzle.acceptedAnswers?.Count != 1)
                    errors.Add(puzzle.puzzleId + ": keypad requires exactly one numeric answer.");
                if (string.IsNullOrWhiteSpace(puzzle.solvedFlag)) errors.Add(puzzle.puzzleId + ": missing solvedFlag.");
                if (puzzle.acceptedAnswers == null || puzzle.acceptedAnswers.Count == 0 ||
                    puzzle.acceptedAnswers.Any(string.IsNullOrWhiteSpace)) errors.Add(puzzle.puzzleId + ": empty answer.");
                if (puzzle.numeric && puzzle.acceptedAnswers != null &&
                    puzzle.acceptedAnswers.Any(a => a == null || !System.Text.RegularExpressions.Regex.IsMatch(a, @"^\d{1,8}$")))
                    errors.Add(puzzle.puzzleId + ": numeric answers must be 1-8 digits.");
                Rules(puzzle.conditions, itemIds, npcIds, errors, roomIds); Actions(puzzle.successActions, itemIds, npcIds, errors);
            }
            var eventList = events.Where(e => e != null).ToList();
            Unique(eventList.Select(e => e.eventId), "event", errors);
            foreach (var ev in eventList)
            {
                if (!npcIds.Contains(ev.npcId)) errors.Add(ev.eventId + ": unknown npc " + ev.npcId);
                if (ev.dialogue == null || ev.dialogue.lines.Count == 0) errors.Add(ev.eventId + ": missing offline dialogue.");
                if (ev.completeOnChoice && (ev.dialogue == null || ev.dialogue.choices.Count == 0))
                    errors.Add(ev.eventId + ": completeOnChoice requires choices.");
                if (ev.dialogue != null)
                    foreach (var choice in ev.dialogue.choices)
                        if (choice != null) Actions(choice.actions, itemIds, npcIds, errors);
                Rules(ev.conditions, itemIds, npcIds, errors, roomIds);
                if (ev.offlineVariants != null)
                    foreach (var variant in ev.offlineVariants)
                    {
                        if (variant == null || ev.dialogue == null || variant.speakerId != ev.dialogue.speakerId ||
                            variant.choices == null || variant.choices.Count != ev.dialogue.choices.Count)
                        { errors.Add(ev.eventId + ": offline variant has mismatched choices or speaker."); continue; }
                        foreach (var choice in variant.choices)
                            if (choice != null) Actions(choice.actions, itemIds, npcIds, errors);
                    }
            }
            return errors;
        }
        private static HashSet<string> Unique(IEnumerable<string> ids, string type, List<string> errors)
        {
            var seen = new HashSet<string>();
            foreach (var id in ids)
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id)) errors.Add(type + ": empty/duplicate id " + id);
            return seen;
        }
        private static void Rules(IEnumerable<ConditionRule> rules, HashSet<string> items, HashSet<string> npcs,
            List<string> errors, HashSet<string> rooms)
        {
            if (rules == null) return;
            foreach (var rule in rules)
            {
                if (rule == null) { errors.Add("Null condition."); continue; }
                if (string.IsNullOrWhiteSpace(rule.targetId)) errors.Add("Empty condition target.");
                if (rule.type == ConditionType.CurrentScene && !rooms.Contains(rule.targetId))
                    errors.Add("Unknown condition scene " + rule.targetId);
                if ((rule.type == ConditionType.HasItem || rule.type == ConditionType.MissingItem) && !items.Contains(rule.targetId))
                    errors.Add("Unknown condition item " + rule.targetId);
                if ((rule.type == ConditionType.RelationshipAtLeast || rule.type == ConditionType.RelationshipAtMost ||
                    rule.type == ConditionType.RoomProgressSinceLastTalk ||
                    rule.type == ConditionType.NpcEmotionAtMost || rule.type == ConditionType.NpcEmotionAtLeast) &&
                    !npcs.Contains(rule.targetId))
                    errors.Add("Unknown condition npc " + rule.targetId);
                if ((rule.type == ConditionType.NpcEmotionAtMost || rule.type == ConditionType.NpcEmotionAtLeast) &&
                    (string.IsNullOrWhiteSpace(rule.secondaryId) || rule.amount < 0 || rule.amount > 100))
                    errors.Add("Emotion condition on " + rule.targetId + " needs an emotion id and a 0-100 amount.");
                if (rule.type == ConditionType.CaseFactRevealed && caseFactReferences != null)
                    caseFactReferences.Add(rule.targetId);
                if (!System.Enum.IsDefined(typeof(ConditionType), rule.type))
                    errors.Add("Unknown condition type " + (int)rule.type);
            }
        }
        private static void Actions(IEnumerable<ActionCommand> actions, HashSet<string> items, HashSet<string> npcs, List<string> errors)
        {
            if (actions == null) return;
            foreach (var action in actions)
            {
                if (action == null) { errors.Add("Null action."); continue; }
                if ((action.type == ActionType.AddItem || action.type == ActionType.RemoveItem) && !items.Contains(action.targetId))
                    errors.Add("Unknown action item " + action.targetId);
                if (action.type == ActionType.ChangeRelationship && !npcs.Contains(action.targetId))
                    errors.Add("Unknown action npc " + action.targetId);
                if ((action.type == ActionType.AddCounter || action.type == ActionType.GrantHintTokens) &&
                    string.IsNullOrWhiteSpace(action.targetId))
                    errors.Add(action.type + " needs a target id.");
                if (action.type == ActionType.GrantHintTokens && action.amount <= 0)
                    errors.Add("GrantHintTokens " + action.targetId + " must grant at least one token.");
                if (!System.Enum.IsDefined(typeof(ActionType), action.type))
                    errors.Add("Unknown action type " + (int)action.type);
            }
        }
    }
}
