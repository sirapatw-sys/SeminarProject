using System;
using MysteryGame.Core;

namespace MysteryGame.Knowledge
{
    /// <summary>What an NPC will offer for one step right now.</summary>
    public struct HintOffer
    {
        public const int TierCount = 5;

        /// <summary>Highest tier on offer; null when the NPC gives no hints at all.</summary>
        public HintTier? MaxTier;

        /// <summary>Token price per tier (index = tier). Tiers above MaxTier are not for sale.</summary>
        public int[] CostByTier;

        /// <summary>"refuses", "no_step", or null when hints are available.</summary>
        public string BlockedReason;

        /// <summary>The NPC's emotion (e.g. Stelle's fear), not closeness, set MaxTier.</summary>
        public bool CappedByEmotion;

        public bool Allows(HintTier tier)
        {
            return MaxTier.HasValue && tier <= MaxTier.Value && tier >= HintTier.Nudge;
        }

        public int CostOf(HintTier tier)
        {
            int index = (int)tier;
            return CostByTier != null && index >= 0 && index < CostByTier.Length ? CostByTier[index] : 0;
        }
    }

    /// <summary>
    /// How far an NPC will go for a hint and what it costs. The cap comes
    /// from relationship (GameDefinition thresholds), the relationship tone's
    /// legacy cap and the NPC's current emotions; the price from the
    /// definition, with a discount for close friends and nothing charged
    /// again for a tier already given.
    /// </summary>
    public static class HintTierPolicy
    {
        public static readonly int[] DefaultThresholds = { 0, 30, 45, 60, 75 };
        public static readonly int[] DefaultCosts = { 0, 1, 2, 3, 5 };
        public const int DefaultDiscountRelationship = 75;

        public static HintOffer Offer(NpcProfileData npc, GameState state, RoomKnowledgeData room, PuzzleStep step)
        {
            var offer = new HintOffer { CostByTier = new int[HintOffer.TierCount] };
            if (npc != null && !npc.givesHints)
            {
                offer.BlockedReason = "refuses";
                return offer;
            }

            if (step == null || room == null || state == null)
            {
                offer.BlockedReason = "no_step";
                return offer;
            }

            GameDefinition game = GameDefinition.Current;
            int relationship = npc != null ? state.GetRelationship(npc.npcId) : 50;
            HintTier? cap = RelationshipCap(game, relationship);

            RelationshipTone tone = npc != null ? npc.ToneFor(relationship) : null;
            if (tone != null) cap = Min(cap, PuzzleStep.MaxTierFor(tone.maxHintLevel));
            if (npc != null && npc.emotionHintCaps != null)
            {
                foreach (EmotionHintCap emotionCap in npc.emotionHintCaps)
                {
                    if (emotionCap == null || string.IsNullOrWhiteSpace(emotionCap.emotionId)) continue;
                    if (state.HasNpcEmotion(npc.npcId, emotionCap.emotionId) &&
                        state.GetNpcEmotion(npc.npcId, emotionCap.emotionId) > emotionCap.above)
                    {
                        HintTier? lowered = Min(cap, emotionCap.maxTier);
                        if (cap.HasValue && lowered.HasValue && lowered.Value < cap.Value) offer.CappedByEmotion = true;
                        cap = lowered;
                    }
                }
            }

            offer.MaxTier = cap;
            if (!cap.HasValue)
            {
                offer.BlockedReason = "refuses";
                return offer;
            }

            int[] costs = Valid(game != null ? game.hintTierCosts : null) ? game.hintTierCosts : DefaultCosts;
            int discountAt = game != null ? game.hintDiscountRelationship : DefaultDiscountRelationship;
            int given = state.GetCounter(CounterIds.HintTierGiven(room.roomId, step.stepId));
            for (int tier = 0; tier < HintOffer.TierCount; tier++)
            {
                int cost = Math.Max(0, costs[tier]);
                if (relationship >= discountAt) cost = Math.Max(0, cost - 1);
                if (given > tier) cost = 0;     // already given: reading it again is free
                offer.CostByTier[tier] = cost;
            }

            return offer;
        }

        /// <summary>
        /// What this NPC offers right now for the step the context points at
        /// (message = what the player last said, for the topic).
        /// </summary>
        public static HintOffer OfferFor(string npcId, string roomId, GameState state, string message,
            out PuzzleStep target)
        {
            NpcKnowledgeContext context = NpcKnowledgeContextBuilder.Build(npcId, roomId, state, true,
                new HintRequest { Tier = HintTier.Nudge, Message = message ?? string.Empty });
            target = context.HintTarget;
            return Offer(context.Npc, state, context.Room, target);
        }

        /// <summary>Records that a tier was given, so asking again is free.</summary>
        public static void RecordGiven(GameState state, RoomKnowledgeData room, PuzzleStep step, HintTier tier)
        {
            if (state == null || room == null || step == null) return;
            string id = CounterIds.HintTierGiven(room.roomId, step.stepId);
            int value = (int)tier + 1;
            if (state.GetCounter(id) < value) state.SetCounter(id, value);
        }

        private static HintTier? RelationshipCap(GameDefinition game, int relationship)
        {
            int[] thresholds = Valid(game != null ? game.hintTierThresholds : null)
                ? game.hintTierThresholds : DefaultThresholds;
            HintTier? cap = null;
            for (int tier = 0; tier < HintOffer.TierCount; tier++)
            {
                if (relationship >= thresholds[tier]) cap = (HintTier)tier;
            }

            return cap;
        }

        private static HintTier? Min(HintTier? a, HintTier? b)
        {
            if (!a.HasValue || !b.HasValue) return null;
            return a.Value <= b.Value ? a : b;
        }

        private static bool Valid(int[] values)
        {
            return values != null && values.Length == HintOffer.TierCount;
        }
    }
}
