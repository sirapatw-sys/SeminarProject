using System;
using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;

namespace MysteryGame.Knowledge
{
    /// <summary>Authored interpretation of evidence. First matching rule wins.</summary>
    [Serializable]
    public class EvidenceReaction
    {
        public string factId;
        public List<ConditionRule> when = new List<ConditionRule>();
        [TextArea(2, 5)] public string reply;
        [TextArea(2, 5)] public string repeatReply;
        [Range(-15, 10)] public int relationshipDelta;

        [Tooltip("Run once, the first time this evidence is shown (e.g. a flag that unlocks a secret).")]
        public List<ActionCommand> actions = new List<ActionCommand>();
    }

    /// <summary>A fact this NPC only learns once something happens.</summary>
    [Serializable]
    public class KnowledgeGrant
    {
        public string factId;
        public List<ConditionRule> when = new List<ConditionRule>();

        public bool IsGranted(GameState state)
        {
            return ConditionRule.AllHold(when, state);
        }
    }

    /// <summary>
    /// Something about the NPC herself rather than the room: a piece of
    /// backstory she will tell when asked, or a secret she only lets slip once
    /// <see cref="KnowledgeGrant.when"/> holds. factId doubles as the id the
    /// model cites in referencedFactIds.
    /// </summary>
    [Serializable]
    public class PersonalFact : KnowledgeGrant
    {
        [TextArea(2, 5)]
        public string statement;

        [Tooltip("Distinctive phrases/aliases that must not appear outside this authored fact. Avoid generic feelings.")]
        public List<string> protectedTerms = new List<string>();
    }

    /// <summary>Extra direction for the model that only applies in some states.</summary>
    [Serializable]
    public class SituationalNote
    {
        public List<ConditionRule> when = new List<ConditionRule>();

        [TextArea(2, 5)]
        public string note;

        public bool IsActive(GameState state)
        {
            return ConditionRule.AllHold(when, state);
        }
    }

    /// <summary>How this NPC feels about another NPC.</summary>
    [Serializable]
    public class NpcBond
    {
        public string otherNpcId;

        [Range(0, 100)]
        public int initialValue = 50;

        [TextArea(2, 4)]
        public string description;
    }

    /// <summary>A face shown in the dialogue's emotion box.</summary>
    [Serializable]
    public class EmotionPortrait
    {
        [Tooltip("Tag used in lines as [:emotionId] and by the AI's emotion field.")]
        public string emotionId;

        [Tooltip("What this face means, shown to the model so it picks well.")]
        public string meaning;

        public Sprite sprite;

        [Tooltip("Other ids that mean this face (Stelle's shock = surprised).")]
        public List<string> aliases = new List<string>();

        public bool Matches(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            id = id.Trim();
            if (string.Equals(emotionId, id, StringComparison.OrdinalIgnoreCase)) return true;
            if (aliases != null)
                foreach (string alias in aliases)
                    if (string.Equals(alias, id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    /// <summary>Body movements an NPC can make while talking. New kinds go at the end only.</summary>
    public enum GestureKind
    {
        None,
        Nod,
        ShakeHead,
        Shrug,
        CrossArms,
        Point,
        StepBack,
        Hop,
        LookAway,
    }

    [Serializable]
    public class GestureCue
    {
        [Tooltip("Id the AI may send in its gesture field.")]
        public string gestureId;
        public GestureKind kind;
        [Range(0.2f, 2f)] public float strength = 1f;
    }

    /// <summary>The face and movement an NPC shows when the player speaks in a tone.</summary>
    [Serializable]
    public class ToneReaction
    {
        public PlayerTone tone;
        public string emotionId;
        public string gestureId;
    }

    /// <summary>
    /// One offline reaction. Rules are tried top to bottom and the first one
    /// that matches wins, so specific rules go above general ones.
    /// </summary>
    [Serializable]
    public class FallbackReplyRule
    {
        public string ruleId;
        public InputPuzzleData answerPuzzle;

        [Tooltip("Must be present in the message. None matches any message.")]
        public PlayerIntent intent = PlayerIntent.None;

        [Tooltip("Any one of these must appear in the message. Empty means no keyword check.")]
        public List<string> keywords = new List<string>();

        public List<ConditionRule> when = new List<ConditionRule>();

        [TextArea(2, 4)]
        [Tooltip("Rotated by conversation count so repeats vary.")]
        public List<string> replies = new List<string>();

        [Range(-15, 5)]
        public int relationshipDelta;

        public string emotion;

        /// <summary>Set off by the situation alone, whatever the player says.</summary>
        public bool MatchesAnyMessage
        {
            get { return answerPuzzle == null && intent == PlayerIntent.None && (keywords == null || keywords.Count == 0); }
        }

        public bool Matches(string message, PlayerIntent detected, GameState state)
        {
            if (answerPuzzle != null && state != null && state.HasFlag(answerPuzzle.solvedFlag)) return false;
            if (answerPuzzle != null && !answerPuzzle.Accepts(message)) return false;
            if (replies == null || replies.Count == 0)
            {
                return false;
            }

            if (intent != PlayerIntent.None && (detected & intent) == 0)
            {
                return false;
            }

            if (answerPuzzle == null && keywords != null && keywords.Count > 0 &&
                !PlayerIntentClassifier.ContainsAny(message, keywords.ToArray()))
            {
                return false;
            }

            return ConditionRule.AllHold(when, state);
        }
    }

    /// <summary>How the NPC behaves inside one relationship band.</summary>
    [Serializable]
    public class RelationshipTone
    {
        [Tooltip("Applies while relationship <= this value.")]
        public int upTo = 100;

        [TextArea(2, 4)]
        public string tone;

        [Tooltip("Caps how explicit this NPC may be at this relationship.")]
        public HintLevel maxHintLevel = HintLevel.Normal;
    }

    /// <summary>
    /// While an emotion is above a value, the NPC will not go past a tier
    /// (a terrified Stelle only manages a nudge, however close you are).
    /// </summary>
    [Serializable]
    public class EmotionHintCap
    {
        public string emotionId;

        [Range(0f, 100f)]
        public float above = 70f;

        public HintTier maxTier = HintTier.Nudge;
    }

    /// <summary>
    /// Who an NPC is, what they know, and what they are never allowed to say.
    /// </summary>
    [CreateAssetMenu(
        fileName = "NewNpcProfile",
        menuName = "Game/NPC Profile Data"
    )]
    public class NpcProfileData : ScriptableObject
    {
        [Tooltip("Must match DialogueData.speakerId, e.g. Alice.")]
        public string npcId;

        public string displayName;

        [Tooltip("Other names and spellings players call this NPC, e.g. the Thai spelling. The names in displayName count already.")]
        public List<string> calledNames = new List<string>();

        /// <summary>Every name a message may address this NPC by.</summary>
        public IEnumerable<string> AddressNames
        {
            get
            {
                yield return npcId;
                foreach (string part in (displayName ?? string.Empty).Split('(', ')')) yield return part;
                if (calledNames != null)
                    foreach (string name in calledNames) yield return name;
            }
        }

        [Tooltip("What anyone in the same room sees at a glance. Other NPCs are told this when this NPC is in their room.")]
        [TextArea(2, 3)] public string appearance;

        [TextArea(3, 8)] public string persona;

        /// <summary>The authored appearance, or the first line of the persona.</summary>
        public string Appearance
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(appearance)) return appearance.Trim();
                if (string.IsNullOrWhiteSpace(persona)) return string.Empty;
                string first = persona.Split('\n')[0].Trim();
                return first.Length > 160 ? first.Substring(0, 160) + "..." : first;
            }
        }
        [TextArea(2, 5)] public string speechStyle;

        [Tooltip("Optional. Angles this NPC's attitude can take; the AI is shown one per reply, in turn. " +
                 "Listing them in the persona instead makes the AI repeat the first one.")]
        [TextArea(1, 2)] public List<string> talkAngles = new List<string>();

        /// <summary>The angle for this NPC's next reply, or empty when none are authored.</summary>
        public string TalkAngleFor(GameState state)
        {
            if (talkAngles == null || talkAngles.Count == 0) return string.Empty;
            int turn = state != null ? state.GetCounter(CounterIds.TalkAngle(npcId)) : 0;
            return talkAngles[Mathf.Max(0, turn - 1) % talkAngles.Count] ?? string.Empty;
        }

        /// <summary>
        /// Call once the NPC has spoken. Starts at a random angle, then takes
        /// the next one each time, so all of them pass before any comes back.
        /// </summary>
        public void AdvanceTalkAngle(GameState state)
        {
            if (state == null || talkAngles == null || talkAngles.Count == 0) return;
            string id = CounterIds.TalkAngle(npcId);
            int turn = state.GetCounter(id);
            state.SetCounter(id, turn == 0 ? new System.Random().Next(1, talkAngles.Count + 1) : turn % talkAngles.Count + 1);
        }
        [TextArea(2, 4)] public string personalGoal;

        [Header("Presentation")]
        [Tooltip("Dialogue portrait, used for lines that switch speaker with [NpcId].")]
        public Sprite portrait;

        [Range(0, 100)]
        [Tooltip("Relationship with the player before they have ever spoken.")]
        public int initialRelationship = 50;

        public List<EmotionPortrait> emotions = new List<EmotionPortrait>();

        [Tooltip("Gestures this NPC uses; empty = the standard set (nod, shake_head, shrug, cross_arms, point, step_back, hop, look_away).")]
        public List<GestureCue> gestures = new List<GestureCue>();

        [Tooltip("How the NPC reacts the moment the player sends a message; empty = the standard reactions.")]
        public List<ToneReaction> toneReactions = new List<ToneReaction>();

        public static readonly IReadOnlyList<GestureCue> StandardGestures = new[]
        {
            new GestureCue { gestureId = "nod", kind = GestureKind.Nod },
            new GestureCue { gestureId = "shake_head", kind = GestureKind.ShakeHead },
            new GestureCue { gestureId = "shrug", kind = GestureKind.Shrug },
            new GestureCue { gestureId = "cross_arms", kind = GestureKind.CrossArms },
            new GestureCue { gestureId = "point", kind = GestureKind.Point },
            new GestureCue { gestureId = "step_back", kind = GestureKind.StepBack },
            new GestureCue { gestureId = "hop", kind = GestureKind.Hop },
            new GestureCue { gestureId = "look_away", kind = GestureKind.LookAway },
        };

        public static readonly IReadOnlyList<ToneReaction> StandardToneReactions = new[]
        {
            new ToneReaction { tone = PlayerTone.Neutral, emotionId = "neutral", gestureId = "nod" },
            new ToneReaction { tone = PlayerTone.Hostile, emotionId = "angry", gestureId = "step_back" },
            new ToneReaction { tone = PlayerTone.Cold, emotionId = "sad", gestureId = "look_away" },
            new ToneReaction { tone = PlayerTone.Friendly, emotionId = "happy", gestureId = "nod" },
            new ToneReaction { tone = PlayerTone.Kind, emotionId = "embarrassed", gestureId = "look_away" },
        };

        public IReadOnlyList<GestureCue> Gestures
        {
            get { return gestures != null && gestures.Count > 0 ? (IReadOnlyList<GestureCue>)gestures : StandardGestures; }
        }

        /// <summary>The gesture with this id, or null when the NPC has none by that name.</summary>
        public GestureCue FindGesture(string gestureId)
        {
            if (string.IsNullOrWhiteSpace(gestureId)) return null;
            foreach (GestureCue cue in Gestures)
                if (cue != null && string.Equals(cue.gestureId, gestureId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return cue;
            return null;
        }

        public ToneReaction ReactionFor(PlayerTone tone)
        {
            if (toneReactions != null)
                foreach (ToneReaction reaction in toneReactions)
                    if (reaction != null && reaction.tone == tone) return reaction;
            foreach (ToneReaction reaction in StandardToneReactions)
                if (reaction.tone == tone) return reaction;
            return null;
        }

        [Header("Backstory & secrets")]
        [Tooltip("Things she tells freely when asked about herself.")]
        public List<PersonalFact> backstory = new List<PersonalFact>();

        [Tooltip("Things she hides until the conditions hold.")]
        public List<PersonalFact> secrets = new List<PersonalFact>();

        [Header("Situational direction")]
        public List<SituationalNote> situationalNotes = new List<SituationalNote>();

        [Header("Other NPCs")]
        public List<NpcBond> bonds = new List<NpcBond>();

        [Header("Knowledge")]
        [Tooltip("Facts this NPC knows from the very start.")]
        public List<string> knownFactIds = new List<string>();

        [Tooltip("Facts this NPC picks up once a condition is met.")]
        public List<KnowledgeGrant> learnedFacts = new List<KnowledgeGrant>();

        [Tooltip("Facts this NPC must never reveal, even when they know them.")]
        public List<string> forbiddenFactIds = new List<string>();

        [Header("Evidence brought by the player")]
        [Tooltip("Specific reactions first, general reactions last. Rewards apply once per NPC/room/fact.")]
        public List<EvidenceReaction> evidenceReactions = new List<EvidenceReaction>();

        [Header("Hinting")]
        [Tooltip("Off for gatekeepers like Sena, who berate instead of helping.")]
        public bool givesHints = true;

        [TextArea(2, 4)]
        [Tooltip("Used verbatim as the intent when givesHints is off.")]
        public string refuseHintLine;

        public List<RelationshipTone> tones = new List<RelationshipTone>();

        [Tooltip("Emotion states that cap how far this NPC goes with a requested hint.")]
        public List<EmotionHintCap> emotionHintCaps = new List<EmotionHintCap>();

        [Header("Offline replies (no API key / AI failed)")]
        public List<FallbackReplyRule> fallbackReplies = new List<FallbackReplyRule>();

        [TextArea(2, 4)]
        public List<string> neutralReplies = new List<string>();

        [TextArea(2, 4)]
        [Tooltip("Said when the player asked something and no answer is available, before rules that match any message. Empty: neutral replies.")]
        public List<string> questionReplies = new List<string>();

        [Header("Returning to talk")]
        [Tooltip("Opening line when the player comes back. Picked by relationship; first match wins.")]
        public List<FallbackReplyRule> returnGreetings = new List<FallbackReplyRule>();

        [Header("Startled by room noises")]
        [Tooltip("Short lines popped above the NPC when a random room noise makes them jump. Empty = never startled.")]
        public List<string> startleLines = new List<string>();

        [Tooltip("Chance a single room noise startles this NPC.")]
        [Range(0f, 1f)] public float startleChance;

        public bool KnowsFact(string factId, GameState state)
        {
            if (string.IsNullOrWhiteSpace(factId))
            {
                return false;
            }

            if (state != null && NpcObservation.Knows(state, npcId, state.GetCurrentScene(), factId)) return true;

            if (knownFactIds != null && knownFactIds.Contains(factId))
            {
                return true;
            }

            var room = state != null ? KnowledgeLibrary.GetRoom(state.GetCurrentScene()) : null;
            if (room != null && EvidenceSharing.HasBeenShared(
                    state, npcId, room.roomId, factId))
            {
                return true;
            }

            // Evidence carried from another room is keyed by its own room.
            CaseEntry carried;
            if (state != null && CaseFile.TryFind(factId, out carried) && carried.Room != room &&
                EvidenceSharing.HasBeenShared(state, npcId, carried.Room.roomId, factId))
            {
                return true;
            }

            if (learnedFacts == null)
            {
                return false;
            }

            foreach (KnowledgeGrant grant in learnedFacts)
            {
                if (grant != null && grant.factId == factId &&
                    grant.IsGranted(state))
                {
                    return true;
                }
            }

            return false;
        }

        public bool IsForbidden(string factId)
        {
            return forbiddenFactIds != null && forbiddenFactIds.Contains(factId);
        }

        public RelationshipTone ToneFor(int relationship)
        {
            RelationshipTone best = null;
            foreach (RelationshipTone candidate in tones)
            {
                if (candidate == null || relationship > candidate.upTo)
                {
                    continue;
                }

                if (best == null || candidate.upTo < best.upTo)
                {
                    best = candidate;
                }
            }

            return best;
        }

        public NpcBond BondWith(string otherNpcId)
        {
            if (bonds == null || string.IsNullOrWhiteSpace(otherNpcId))
            {
                return null;
            }

            foreach (NpcBond bond in bonds)
            {
                if (bond != null && string.Equals(
                        bond.otherNpcId, otherNpcId,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return bond;
                }
            }

            return null;
        }

        public EmotionPortrait FindEmotion(string emotionId)
        {
            if (emotions == null || string.IsNullOrWhiteSpace(emotionId))
            {
                return null;
            }

            foreach (EmotionPortrait emotion in emotions)
            {
                if (emotion != null && emotion.sprite != null && emotion.Matches(emotionId))
                {
                    return emotion;
                }
            }

            return null;
        }

        /// <summary>Unlocked backstory and secrets, plus the secrets still locked.</summary>
        public void SplitPersonalFacts(
            GameState state,
            List<PersonalFact> shareable,
            List<PersonalFact> locked)
        {
            AddPersonal(backstory, state, shareable, locked);
            AddPersonal(secrets, state, shareable, locked);
        }

        private static void AddPersonal(
            List<PersonalFact> source,
            GameState state,
            List<PersonalFact> shareable,
            List<PersonalFact> locked)
        {
            if (source == null)
            {
                return;
            }

            foreach (PersonalFact fact in source)
            {
                if (fact == null || string.IsNullOrWhiteSpace(fact.factId))
                {
                    continue;
                }

                if (fact.IsGranted(state))
                {
                    shareable.Add(fact);
                }
                else
                {
                    locked.Add(fact);
                }
            }
        }

        public bool IsSecret(string factId)
        {
            if (secrets == null)
            {
                return false;
            }

            foreach (PersonalFact fact in secrets)
            {
                if (fact != null && fact.factId == factId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
