using System.Collections.Generic;
using MysteryGame.Core;

namespace MysteryGame.Knowledge
{
    /// <summary>A revealed fact and the room that owns it.</summary>
    public struct CaseEntry
    {
        public RoomKnowledgeData Room;
        public RoomFact Fact;
    }

    /// <summary>
    /// Evidence the player carries between rooms: every fact marked
    /// carryAcrossRooms whose reveal conditions hold. Reveal conditions are
    /// flags, which are global, so a fact stays revealed after leaving its room.
    /// </summary>
    public static class CaseFile
    {
        public static List<CaseEntry> Revealed(GameState state)
        {
            var entries = new List<CaseEntry>();
            GameDefinition game = GameDefinition.Current;
            if (state == null || game == null || game.rooms == null) return entries;
            foreach (RoomKnowledgeData room in game.rooms)
            {
                if (room == null || room.facts == null) continue;
                foreach (RoomFact fact in room.facts)
                {
                    if (fact != null && fact.carryAcrossRooms && !string.IsNullOrWhiteSpace(fact.factId) &&
                        fact.IsRevealed(state))
                        entries.Add(new CaseEntry { Room = room, Fact = fact });
                }
            }

            return entries;
        }

        /// <summary>The room that owns a fact, whether or not it is revealed.</summary>
        public static bool TryFind(string factId, out CaseEntry entry)
        {
            entry = default(CaseEntry);
            GameDefinition game = GameDefinition.Current;
            if (string.IsNullOrWhiteSpace(factId) || game == null || game.rooms == null) return false;
            foreach (RoomKnowledgeData room in game.rooms)
            {
                RoomFact fact = room != null ? room.FindFact(factId) : null;
                if (fact == null) continue;
                entry = new CaseEntry { Room = room, Fact = fact };
                return true;
            }

            return false;
        }

        /// <summary>True when the fact is carried and revealed (any room).</summary>
        public static bool Has(GameState state, string factId)
        {
            CaseEntry entry;
            return state != null && TryFind(factId, out entry) && entry.Fact.carryAcrossRooms &&
                   entry.Fact.IsRevealed(state);
        }
    }
}
