using System;

namespace MysteryGame.Knowledge
{
    /// <summary>
    /// The hint button's request while its reply is being prepared. The typed
    /// reply pipeline rebuilds the NPC's knowledge several times (prompt,
    /// grounding, completion); while a request is active for that NPC, every
    /// rebuild uses it, so all of them hint the same step at the same tier.
    /// The dialogue manager ends it when the reply completes or the talk closes.
    /// </summary>
    public static class HintRequestScope
    {
        private static string npcId;
        private static HintRequest request;

        public static void Begin(string forNpcId, HintRequest hint)
        {
            npcId = forNpcId;
            request = hint;
        }

        public static void End()
        {
            npcId = null;
            request = null;
        }

        public static bool TryGet(string forNpcId, out HintRequest hint)
        {
            hint = request != null && !string.IsNullOrEmpty(npcId) &&
                   string.Equals(npcId, forNpcId, StringComparison.Ordinal) ? request : null;
            return hint != null;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { End(); }
    }
}
