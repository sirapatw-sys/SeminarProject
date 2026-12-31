using System;
using System.Collections.Generic;
using UnityEngine;

namespace MysteryGame.Story
{
    /// <summary>
    /// The truth board of the last room: questions the player answers by
    /// choosing a conclusion and attaching evidence they really hold.
    /// Evidence ids are a fact id, "flag:&lt;flag&gt;" or "secret:&lt;npc&gt;.&lt;factId&gt;"
    /// (a secret the NPC already told, see DialogueManager.RememberToldSecrets).
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Deduction Data")]
    public class DeductionData : ScriptableObject
    {
        public string deductionId;
        [TextArea(2, 4)] public string title;
        public List<DeductionQuestion> questions = new List<DeductionQuestion>();

        [Tooltip("Names shown for flag:/secret: evidence (facts use their evidence title).")]
        public List<DeductionEvidenceLabel> evidenceLabels = new List<DeductionEvidenceLabel>();

        [Tooltip("First ending whose requirements hold wins, so list the best ending first.")]
        public List<DeductionEnding> endings = new List<DeductionEnding>();

        public DeductionQuestion FindQuestion(string questionId)
        {
            return questions.Find(q => q != null && q.questionId == questionId);
        }
    }

    [Serializable]
    public class DeductionQuestion
    {
        public string questionId;
        [TextArea(2, 4)] public string prompt;
        public List<DeductionOption> options = new List<DeductionOption>();
        [Min(1)] public int requiredEvidenceCount = 2;

        public DeductionOption FindOption(string optionId)
        {
            return options.Find(o => o != null && o.optionId == optionId);
        }
    }

    [Serializable]
    public class DeductionOption
    {
        public string optionId;
        [TextArea(1, 3)] public string text;
        public bool correct;

        [Tooltip("Evidence that supports this conclusion. A correct answer needs requiredEvidenceCount of these.")]
        public List<string> acceptedEvidence = new List<string>();

        [Tooltip("Shown in the player's own handwriting when the night loops after this wrong answer.")]
        [TextArea(2, 4)] public string wrongFeedback;
    }

    [Serializable]
    public class DeductionEvidenceLabel
    {
        public string evidenceId;
        public string title;
    }

    [Serializable]
    public class DeductionEnding
    {
        public string endingId;
        [Tooltip("questionIds that must be answered correctly.")]
        public List<string> requiredCorrect = new List<string>();
        public List<ConditionRule> conditions = new List<ConditionRule>();
        public List<ActionCommand> actions = new List<ActionCommand>();
        [Tooltip("Scripted scene played for this ending (speaker Lily needs no NPC profile).")]
        public DialogueData scene;
        [Tooltip("The night starts over: counts a loop, writes the handwritten note, clears the wrong answers.")]
        public bool loopsBack;
        public bool endsGame;

        [Tooltip("Text on the black card after the scene (the game's last words, or the clock striking three).")]
        [TextArea(2, 5)] public string closingCard;

        [Tooltip("One closing line per companion, chosen by how close the player became.")]
        public List<DeductionEpilogue> epilogues = new List<DeductionEpilogue>();
    }

    [Serializable]
    public class DeductionEpilogue
    {
        public string npcId;
        public int closeAtLeast = 60;
        [TextArea(1, 3)] public string closeLine;
        [TextArea(1, 3)] public string distantLine;
    }
}
