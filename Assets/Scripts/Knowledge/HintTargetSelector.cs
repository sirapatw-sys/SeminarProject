using System;
using System.Collections.Generic;
using MysteryGame.Core;

namespace MysteryGame.Knowledge
{
    /// <summary>Score weights for choosing which open step to hint. Tune here, test here.</summary>
    public static class HintScoring
    {
        public const int Topic = 40;
        public const int EvidenceReady = 25;
        public const int EvidencePartial = 10;
        public const int PerFailedAttempt = 8;
        public const int MaxFailedAttempts = 3;
        public const int Critical = 10;
        public const int Continuing = 5;
        public const int OrderPenalty = 1;
    }

    /// <summary>One open step and why it scored what it did.</summary>
    public sealed class HintCandidate
    {
        public PuzzleStep Step;
        public int Order;
        public int Score;
        public readonly List<string> Reasons = new List<string>();
    }

    /// <summary>
    /// Chooses which of the room's open steps a hint should be about, from
    /// what the player said, the evidence they hold, where they keep failing
    /// and what was hinted before. Deterministic: same state, same choice.
    /// The text of the hint is always the step's authored wording.
    /// </summary>
    public static class HintTargetSelector
    {
        public static List<HintCandidate> Rank(RoomKnowledgeData room, GameState state, string message)
        {
            var ranked = new List<HintCandidate>();
            if (room == null || state == null)
            {
                return ranked;
            }

            List<PuzzleStep> open = room.OpenSteps(state);
            for (int i = 0; i < open.Count; i++)
            {
                ranked.Add(Score(room, state, open[i], i, message));
            }

            // Stable: equal scores keep authored order.
            ranked.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : a.Order.CompareTo(b.Order));
            return ranked;
        }

        public static PuzzleStep Choose(RoomKnowledgeData room, GameState state, string message)
        {
            List<HintCandidate> ranked = Rank(room, state, message);
            return ranked.Count > 0 ? ranked[0].Step : null;
        }

        private static HintCandidate Score(RoomKnowledgeData room, GameState state, PuzzleStep step,
            int order, string message)
        {
            var candidate = new HintCandidate { Step = step, Order = order };
            candidate.Score -= order * HintScoring.OrderPenalty;

            if (!string.IsNullOrWhiteSpace(message) && step.topicTerms != null &&
                PlayerIntentClassifier.ContainsAny(message, step.topicTerms.ToArray()))
            {
                candidate.Score += HintScoring.Topic;
                candidate.Reasons.Add("topic");
            }

            int needed = 0, held = 0;
            if (step.requiredEvidence != null)
            {
                foreach (string factId in step.requiredEvidence)
                {
                    if (string.IsNullOrWhiteSpace(factId)) continue;
                    needed++;
                    if (IsEvidenceRevealed(room, state, factId)) held++;
                }
            }

            if (needed > 0 && held == needed)
            {
                candidate.Score += HintScoring.EvidenceReady;
                candidate.Reasons.Add("evidence_ready");
            }
            else if (held > 0)
            {
                candidate.Score += HintScoring.EvidencePartial;
                candidate.Reasons.Add("evidence_partial");
            }

            if (!string.IsNullOrWhiteSpace(step.interactionId))
            {
                int failed = Math.Min(state.GetCounter(CounterIds.Attempts(step.interactionId)),
                    HintScoring.MaxFailedAttempts);
                if (failed > 0)
                {
                    candidate.Score += failed * HintScoring.PerFailedAttempt;
                    candidate.Reasons.Add("failed_attempts");
                }
            }

            if (step.critical)
            {
                candidate.Score += HintScoring.Critical;
                candidate.Reasons.Add("critical");
            }

            if (state.GetCounter(CounterIds.HintTierGiven(room.roomId, step.stepId)) > 0)
            {
                candidate.Score += HintScoring.Continuing;
                candidate.Reasons.Add("continuing");
            }

            return candidate;
        }

        /// <summary>
        /// A fact counts as held when it is revealed in this room, or in an
        /// earlier room that keeps it in the case file (carryAcrossRooms).
        /// </summary>
        public static bool IsEvidenceRevealed(RoomKnowledgeData room, GameState state, string factId)
        {
            RoomFact local = room != null ? room.FindFact(factId) : null;
            if (local != null)
            {
                return local.IsRevealed(state);
            }

            GameDefinition game = GameDefinition.Current;
            if (game == null || game.rooms == null)
            {
                return false;
            }

            foreach (RoomKnowledgeData other in game.rooms)
            {
                RoomFact fact = other != null ? other.FindFact(factId) : null;
                if (fact != null)
                {
                    return fact.carryAcrossRooms && fact.IsRevealed(state);
                }
            }

            return false;
        }
    }
}
