using System.Collections;
using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MysteryGame.Story
{
    /// <summary>
    /// Plays the ending the truth board resolved: its scripted scene plus a
    /// closing line per companion, then either the closing card (endsGame,
    /// the same fade as the old demo door) or the clock striking three and
    /// the room loading again (loopsBack).
    /// </summary>
    public class EndingPlayer : MonoBehaviour
    {
        private static EndingPlayer instance;

        /// <summary>The scene's lines followed by each companion's epilogue line.</summary>
        public static List<string> Lines(DeductionEnding ending, GameState state)
        {
            var lines = new List<string>();
            if (ending == null) return lines;
            if (ending.scene != null && ending.scene.lines != null)
                foreach (string line in ending.scene.lines)
                    if (!string.IsNullOrWhiteSpace(line)) lines.Add(line);
            if (ending.epilogues != null && state != null)
                foreach (var epilogue in ending.epilogues)
                {
                    if (epilogue == null || string.IsNullOrWhiteSpace(epilogue.npcId)) continue;
                    bool close = state.GetRelationship(epilogue.npcId) >= epilogue.closeAtLeast;
                    string line = close ? epilogue.closeLine : epilogue.distantLine;
                    if (!string.IsNullOrWhiteSpace(line)) lines.Add(line);
                }
            return lines;
        }

        public static void Play(DeductionData data, DeductionEnding ending)
        {
            if (ending == null) return;
            if (instance == null)
            {
                instance = new GameObject("EndingPlayer").AddComponent<EndingPlayer>();
                DontDestroyOnLoad(instance.gameObject);
            }
            instance.StartCoroutine(instance.Run(ending));
        }

        private IEnumerator Run(DeductionEnding ending)
        {
            List<string> lines = Lines(ending, GameState.Instance);
            var dialogue = DialogueManager.Instance;
            if (dialogue != null && lines.Count > 0)
            {
                string speaker = ending.scene != null && !string.IsNullOrWhiteSpace(ending.scene.speakerName)
                    ? ending.scene.speakerName : "ลิลี่";
                Sprite portrait = ending.scene != null ? ending.scene.speakerPortrait : null;
                dialogue.StartDialogue(speaker, lines.ToArray(), false, portrait);
                yield return null;
                while (DialogueManager.IsDialogueOpen) yield return null;
            }

            var transition = RoomTransitionManager.Instance;
            if (transition == null) yield break;
            if (ending.endsGame)
            {
                SfxPlayer.PlayDoor();
                transition.PlayEnding(ending.closingCard);
            }
            else if (ending.loopsBack)
            {
                transition.TransitionToRoom(SceneManager.GetActiveScene().name, ending.closingCard);
            }
        }
    }
}
