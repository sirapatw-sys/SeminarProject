using System;
using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;

namespace MysteryGame.Knowledge
{
    public class EvidenceShareResult
    {
        public RoomFact Fact;
        /// <summary>Clean text: the reaction's face tag is in <see cref="Emotion"/>.</summary>
        public string Reply;
        /// <summary>The face the reaction asks for (from a tag such as [Stelle:cry]), or null.</summary>
        public string Emotion;
        public bool AlreadyShared;
        public bool JournalEntryAdded;
        public int RelationshipDelta;
    }

    /// <summary>
    /// Sharing is a verified player action, never inferred from typed or AI text.
    /// Flags persist in existing saves; each NPC learns only their own evidence.
    /// </summary>
    public static class EvidenceSharing
    {
        public static string SharedFlag(string npcId, string roomId, string factId)
        {
            return "evidence." + Encode(npcId) + "." + Encode(roomId) + "." + Encode(factId) + ".shared";
        }

        private static string Encode(string id)
        {
            return Uri.EscapeDataString(id ?? string.Empty).Replace(".", "%2E");
        }

        /// <summary>Set once a reaction's actions have run (one flag per reaction, by list position).</summary>
        public static string ReactionFlag(string npcId, string roomId, string factId, int reactionIndex)
        {
            return "evidence." + Encode(npcId) + "." + Encode(roomId) + "." + Encode(factId) + ".reaction" + reactionIndex;
        }

        public static string AnySharedFlag(string npcId, string roomId)
        {
            return "evidence." + Encode(npcId) + "." + Encode(roomId) + ".shared_any";
        }

        public static bool HasBeenShared(GameState state, string npcId, string roomId, string factId)
        {
            return state != null && !string.IsNullOrWhiteSpace(npcId) &&
                !string.IsNullOrWhiteSpace(roomId) && !string.IsNullOrWhiteSpace(factId) &&
                state.HasFlag(SharedFlag(npcId, roomId, factId));
        }

        public static List<RoomFact> Available(GameState state, string npcId)
        {
            var available = new List<RoomFact>();
            if (state == null) return available;
            var room = KnowledgeLibrary.GetRoom(state.GetCurrentScene());
            var npc = KnowledgeLibrary.GetNpc(npcId);
            if (room == null || npc == null || room.facts == null) return available;
            foreach (var fact in room.facts)
                if (CanShare(fact, npc, state)) available.Add(fact);
            // Then evidence carried from other rooms, after this room's own.
            foreach (var entry in CaseFile.Revealed(state))
                if (entry.Room != room && CanShare(entry.Fact, npc, state)) available.Add(entry.Fact);
            return available;
        }

        private static bool CanShare(RoomFact fact, NpcProfileData npc, GameState state)
        {
            return fact != null && !string.IsNullOrWhiteSpace(fact.factId) &&
                !string.IsNullOrWhiteSpace(fact.statement) && fact.canShareAsEvidence &&
                !fact.isPuzzleAnswer && !fact.isPuzzleGuidance &&
                !npc.IsForbidden(fact.factId) && fact.IsRevealed(state);
        }

        public static bool TryShare(GameState state, string npcId, string factId,
            out EvidenceShareResult result, bool recordConversation = true)
        {
            result = null;
            if (state == null) return false;
            var current = KnowledgeLibrary.GetRoom(state.GetCurrentScene());
            var npc = KnowledgeLibrary.GetNpc(npcId);
            // The fact's own room keys the shared flag, so showing carried
            // evidence again in a later room is still a repeat, not a reward.
            RoomKnowledgeData room = current;
            var fact = current != null ? current.FindFact(factId) : null;
            CaseEntry carried;
            if (fact == null && CaseFile.TryFind(factId, out carried) && carried.Fact.carryAcrossRooms)
            {
                room = carried.Room;
                fact = carried.Fact;
            }
            if (npc == null || room == null || !CanShare(fact, npc, state)) return false;

            bool repeated = HasBeenShared(state, npc.npcId, room.roomId, fact.factId);
            EvidenceReaction reaction = null;
            int reactionIndex = -1;
            if (npc.evidenceReactions != null)
                for (int i = 0; i < npc.evidenceReactions.Count; i++)
                {
                    var candidate = npc.evidenceReactions[i];
                    if (candidate != null && candidate.factId == fact.factId &&
                        ConditionRule.AllHold(candidate.when, state))
                    { reaction = candidate; reactionIndex = i; break; }
                }

            // A reaction's actions run once, the first time that reaction
            // matches: showing the same clue again after the NPC's state has
            // changed (calmer, closer) can still unlock what it gates.
            string reactionFlag = reaction != null ? ReactionFlag(npc.npcId, room.roomId, fact.factId, reactionIndex) : null;
            bool freshActions = reaction != null && reaction.actions != null && reaction.actions.Count > 0 &&
                !state.HasFlag(reactionFlag);

            string interpretation = reaction != null
                ? (repeated && !freshActions ? reaction.repeatReply : reaction.reply) : null;
            if (string.IsNullOrWhiteSpace(interpretation))
                interpretation = repeated
                    ? "หลักฐานนี้ฉันดูแล้ว เรายังกลับมาทบทวนด้วยกันได้"
                    : "ขอบคุณที่เอามาให้ดู ตอนนี้ฉันรู้ข้อมูลนี้แล้ว";
            // The journal, the conversation log, the AI's context and every
            // chat that shows this reply get it without the face tag.
            string emotion;
            interpretation = FaceTags.Remove(interpretation, out emotion);
            result = new EvidenceShareResult
            {
                Fact = fact,
                AlreadyShared = repeated,
                Reply = fact.statement + "\n\n" + interpretation,
                Emotion = emotion,
            };

            if (!repeated)
            {
                state.SetFlag(SharedFlag(npc.npcId, room.roomId, fact.factId));
                state.SetFlag(AnySharedFlag(npc.npcId, room.roomId));
                int before = state.GetRelationship(npc.npcId);
                int delta = reaction != null ? Mathf.Clamp(reaction.relationshipDelta, -15, 10) : 0;
                if (delta != 0) state.ChangeRelationship(npc.npcId, delta);
                result.RelationshipDelta = state.GetRelationship(npc.npcId) - before;
                state.AddNpcMemory(npc.npcId, "ผู้เล่นนำหลักฐาน '" + fact.EvidenceTitle + "' มาให้ดู: " + fact.statement);
                state.AddHistory("Shared evidence " + room.roomId + "/" + fact.factId + " with " + npc.npcId);
                result.JournalEntryAdded = state.AddJournalEntry(
                    SharedFlag(npc.npcId, room.roomId, fact.factId),
                    "คุยเรื่อง " + fact.EvidenceTitle + " กับ " + npc.displayName, result.Reply);
            }
            if (freshActions)
            {
                state.SetFlag(reactionFlag);
                foreach (var action in reaction.actions) action?.Execute(state);
            }
            if (recordConversation)
            {
                state.AddConversationTurn(npc.npcId, ConversationTurn.Player, "(หลักฐาน) " + fact.EvidenceTitle);
                state.AddConversationTurn(npc.npcId, npc.npcId, result.Reply);
            }
            MysteryGame.Companions.CompanionPlaytestTrace.Record("share", room.roomId, npc.npcId,
                target: fact.factId, outcome: repeated ? "repeat" : "shared");
            return true;
        }
    }
}
