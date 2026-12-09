using System;
using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;

namespace MysteryGame.Knowledge
{
    /// <summary>How explicit an NPC is allowed to be when hinting.</summary>
    public enum HintLevel
    {
        None = 0,
        Vague = 1,
        Normal = 2,
        Explicit = 3,
    }

    /// <summary>
    /// The five rungs of a bought or requested hint, from a gentle nudge to
    /// the step's solution. Separate from <see cref="HintLevel"/>, whose
    /// serialized values existing assets and relationship tones rely on.
    /// </summary>
    public enum HintTier
    {
        Nudge = 0,
        Direction = 1,
        Link = 2,
        Method = 3,
        Solution = 4,
    }

    /// <summary>One looping sound layer of a room.</summary>
    [Serializable]
    public class RoomSound
    {
        public AudioClip clip;

        [Range(0f, 1f)]
        public float volume = 0.5f;
    }

    /// <summary>
    /// One canonical statement about the room. An NPC may only ever repeat a
    /// fact whose reveal conditions are already satisfied, which is what stops
    /// the model inventing (or leaking) puzzle state.
    /// </summary>
    [Serializable]
    public class RoomFact
    {
        public string factId;

        [TextArea(2, 4)]
        public string statement;

        [Tooltip("All conditions must hold before anyone may state this fact.")]
        public List<ConditionRule> revealedWhen = new List<ConditionRule>();

        [Tooltip("Marks the fact that literally answers the room's puzzle.")]
        public bool isPuzzleAnswer;
        [Tooltip("Solution directions are hint-only, even when known. Author their wording in PuzzleStep hints, not generated chat/events or evidence.")]
        public bool isPuzzleGuidance;
        [Tooltip("Answer tokens blocked from model output while this fact is withheld.")]
        public List<string> protectedTerms = new List<string>();

        [Tooltip("Offer this discovered fact in the dialogue evidence picker. Puzzle answers cannot be shared.")]
        public bool canShareAsEvidence;
        public string evidenceTitle;
        [Tooltip("Exact, unambiguous names accepted when the player shares this evidence in conversation.")]
        public List<string> evidenceAliases = new List<string>();

        [Tooltip("Keep this revealed fact in the case file so later rooms can use it as evidence.")]
        public bool carryAcrossRooms;

        public string EvidenceTitle
        {
            get { return string.IsNullOrWhiteSpace(evidenceTitle) ? factId : evidenceTitle; }
        }

        public bool IsRevealed(GameState state)
        {
            if (revealedWhen == null || revealedWhen.Count == 0)
            {
                return true;
            }

            foreach (ConditionRule rule in revealedWhen)
            {
                if (rule != null && !rule.Evaluate(state))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// One rung of the room's solution ladder. The hint wordings live here so
    /// that "what do I do next" is answered from data, not from the model.
    /// </summary>
    [Serializable]
    public class PuzzleStep
    {
        public string stepId;

        [TextArea(2, 4)]
        public string summary;

        [Tooltip(
            "InteractionData.interactionId that performs this step, if an " +
            "object does. Empty for steps driven by code (talking to Sena). " +
            "The edit-mode tests check the two stay in agreement."
        )]
        public string interactionId;

        public List<ConditionRule> availableWhen = new List<ConditionRule>();
        public List<ConditionRule> completedWhen = new List<ConditionRule>();

        [TextArea(2, 4)] public string vagueHint;
        [TextArea(2, 4)] public string normalHint;
        [TextArea(2, 4)] public string explicitHint;

        [Header("Five-tier hints (optional; falls back to the hints above)")]
        [Tooltip("Tier 0: the gentlest nudge, free to ask for.")]
        [TextArea(2, 4)] public string nudgeHint;
        [Tooltip("Tier 4: the answer to this step.")]
        [TextArea(2, 4)] public string solutionHint;

        [Header("Context for choosing which step to hint")]
        [Tooltip("Parallel branch this step belongs to, e.g. A or B. Empty for a single chain.")]
        public string branchId;
        [Tooltip("False for optional steps the room can be finished without.")]
        public bool critical = true;
        [Tooltip("Words a player uses when asking about this step.")]
        public List<string> topicTerms = new List<string>();
        [Tooltip("Fact ids the player needs to put together for this step.")]
        public List<string> requiredEvidence = new List<string>();

        public bool IsAvailable(GameState state)
        {
            return Evaluate(availableWhen, state, true);
        }

        public bool IsCompleted(GameState state)
        {
            return Evaluate(completedWhen, state, false);
        }

        public string HintFor(HintLevel level)
        {
            switch (level)
            {
                case HintLevel.Explicit:
                    return Pick(explicitHint, normalHint, vagueHint);
                case HintLevel.Normal:
                    return Pick(normalHint, vagueHint);
                case HintLevel.Vague:
                    return Pick(vagueHint);
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// The authored text for a tier. A missing tier falls back to the
        /// nearest less revealing text, never to a more revealing one, except
        /// that a nudge with no text of its own uses the vague hint.
        /// </summary>
        public string HintForTier(HintTier tier)
        {
            switch (tier)
            {
                case HintTier.Nudge:
                    return Pick(nudgeHint, vagueHint);
                case HintTier.Direction:
                    return Pick(vagueHint);
                case HintTier.Link:
                    return Pick(normalHint, vagueHint);
                case HintTier.Method:
                    return Pick(explicitHint, normalHint, vagueHint);
                case HintTier.Solution:
                    return Pick(solutionHint, explicitHint, normalHint, vagueHint);
                default:
                    return string.Empty;
            }
        }

        /// <summary>The legacy level with the same reach, for prompts and insights.</summary>
        public static HintLevel ToLegacyLevel(HintTier tier)
        {
            switch (tier)
            {
                case HintTier.Nudge:
                case HintTier.Direction:
                    return HintLevel.Vague;
                case HintTier.Link:
                    return HintLevel.Normal;
                case HintTier.Method:
                case HintTier.Solution:
                    return HintLevel.Explicit;
                default:
                    return HintLevel.None;
            }
        }

        /// <summary>The highest tier a legacy relationship-tone cap allows.</summary>
        public static HintTier? MaxTierFor(HintLevel cap)
        {
            switch (cap)
            {
                case HintLevel.Vague: return HintTier.Direction;
                case HintLevel.Normal: return HintTier.Link;
                case HintLevel.Explicit: return HintTier.Solution;
                default: return null;
            }
        }

        private static string Pick(params string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    return candidate;
                }
            }

            return string.Empty;
        }

        private static bool Evaluate(
            List<ConditionRule> rules,
            GameState state,
            bool valueWhenEmpty)
        {
            if (rules == null || rules.Count == 0)
            {
                return valueWhenEmpty;
            }

            foreach (ConditionRule rule in rules)
            {
                if (rule != null && !rule.Evaluate(state))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Everything that is true about one room, authored as data so new rooms
    /// no longer require editing the prompt builder.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewRoomKnowledge",
        menuName = "Game/Room Knowledge Data"
    )]
    public class RoomKnowledgeData : ScriptableObject
    {
        [Tooltip("Must match the scene name, e.g. Room01.")]
        public string roomId;
        public string enteredFlag;

        public string roomName;

        [Tooltip("Optional, data-driven cooperative activity. Null keeps existing rooms unchanged.")]
        public MysteryGame.Companions.CompanionScenarioData companionScenario;

        [TextArea(2, 5)]
        public string roomDescription;

        [Tooltip("Room-specific objects/mechanics used to detect generated gameplay claims. Social mentions alone are allowed.")]
        public List<string> gameplayTerms = new List<string>();

        [Tooltip("A subset of gameplayTerms for visibly present scenery. Allows social existence/reflection mentions only, not locations, mechanics, instructions or extra hint details. Never put hidden items or answers here.")]
        public List<string> visibleAmbientTerms = new List<string>();

        [Tooltip(
            "The illustrated background for this room. Lives here so one room " +
            "owns one background; the copies on each scene's " +
            "RoomVisualController are only a fallback for rooms with no " +
            "knowledge asset."
        )]
        public Sprite background;

        [Tooltip(
            "Shown instead of the background once changedBackgroundFlag is set, " +
            "for a room that visibly changes (Room03's candles turn orange once " +
            "the ghost is calmed). Same framing as the background."
        )]
        public Sprite changedBackground;

        public string changedBackgroundFlag;

        /// <summary>The background the room should show right now.</summary>
        public Sprite BackgroundFor(GameState state)
        {
            bool changed = changedBackground != null && state != null &&
                           !string.IsNullOrWhiteSpace(changedBackgroundFlag) &&
                           state.HasFlag(changedBackgroundFlag);
            return changed ? changedBackground : background;
        }

        [Header("Audio")]
        [Tooltip("Looping layers (music, rain, clock ticking) played while in this room.")]
        public List<RoomSound> sounds = new List<RoomSound>();

        [Tooltip("Adds the synthesised low heartbeat drone and quiet random room noises (creaks, footsteps, a knock, a scrape).")]
        public bool hauntedDrone;

        public List<RoomFact> facts = new List<RoomFact>();
        public List<PuzzleStep> steps = new List<PuzzleStep>();

        public RoomFact FindFact(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return null;
            }

            foreach (RoomFact fact in facts)
            {
                if (fact != null && fact.factId == id)
                {
                    return fact;
                }
            }

            return null;
        }

        /// <summary>The first step the player can act on but has not finished.</summary>
        public PuzzleStep CurrentStep(GameState state)
        {
            foreach (PuzzleStep step in steps)
            {
                if (step == null || step.IsCompleted(state))
                {
                    continue;
                }

                if (step.IsAvailable(state))
                {
                    return step;
                }
            }

            return null;
        }

        /// <summary>Every step the player can act on now, in authored order.</summary>
        public List<PuzzleStep> OpenSteps(GameState state)
        {
            var open = new List<PuzzleStep>();
            foreach (PuzzleStep step in steps)
            {
                if (step != null && !step.IsCompleted(state) && step.IsAvailable(state))
                {
                    open.Add(step);
                }
            }

            return open;
        }

        public int CompletedStepCount(GameState state)
        {
            int done = 0;
            foreach (PuzzleStep step in steps)
            {
                if (step != null && step.IsCompleted(state))
                {
                    done++;
                }
            }

            return done;
        }
    }
}
