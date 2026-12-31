namespace MysteryGame.Core
{
    /// <summary>
    /// The one place counter ids are spelled, so hints, the wallet and saves
    /// agree on them. Counters live in <see cref="GameState"/> and the save.
    /// </summary>
    public static class CounterIds
    {
        /// <summary>Hint tokens the player holds.</summary>
        public const string HintTokens = "hint_tokens";

        /// <summary>How many times the night has started over (story v2 ending).</summary>
        public const string LoopCount = "loop.count";

        /// <summary>Wrong answers given to an object's input puzzle.</summary>
        public static string Attempts(string interactionId)
        {
            return "attempts." + interactionId;
        }

        /// <summary>Which of an NPC's talk angles its next reply uses, counted from one.</summary>
        public static string TalkAngle(string npcId)
        {
            return "talk_angle." + npcId;
        }

        /// <summary>
        /// The highest tier already given for a step, plus one (0 = never).
        /// Stored plus one so tier 0 (a nudge) is distinguishable from never.
        /// </summary>
        public static string HintTierGiven(string roomId, string stepId)
        {
            return "hint." + roomId + "." + stepId + ".tier";
        }
    }
}
