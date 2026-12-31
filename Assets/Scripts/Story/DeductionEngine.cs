using System;
using System.Collections.Generic;
using MysteryGame.Core;
using MysteryGame.Knowledge;

namespace MysteryGame.Story
{
    public enum DeductionAnswerResult
    {
        Accepted,
        UnknownQuestion,
        UnknownOption,
        NotEnoughEvidence,
        EvidenceNotHeld,
        /// <summary>A looping night already showed this answer right; it is kept as it was.</summary>
        AlreadyRight,
    }

    /// <summary>One piece of evidence the board can offer, with its display title.</summary>
    public struct DeductionEvidence
    {
        public string Id;
        public string Title;
    }

    /// <summary>
    /// Rules of the truth board, separate from its UI so they can be tested.
    /// All answers live in flags, so the board survives save/load:
    /// deduction.&lt;id&gt;.&lt;q&gt;.answered / .correct / .chose.&lt;option&gt;,
    /// and after a looping night .wrong_last_night or .confirmed_right.
    /// </summary>
    public static class DeductionEngine
    {
        public const string FlagPrefix = "flag:";
        public const string SecretPrefix = "secret:";

        public static string AnsweredFlag(DeductionData data, string questionId)
        {
            return "deduction." + data.deductionId + "." + questionId + ".answered";
        }

        public static string CorrectFlag(DeductionData data, string questionId)
        {
            return "deduction." + data.deductionId + "." + questionId + ".correct";
        }

        /// <summary>Set when a looping night ended with this question still wrong; the board marks it.</summary>
        public static string WrongLastNightFlag(DeductionData data, string questionId)
        {
            return "deduction." + data.deductionId + "." + questionId + ".wrong_last_night";
        }

        /// <summary>Set when a looping night ended with this question right: it is never asked again.</summary>
        public static string ConfirmedRightFlag(DeductionData data, string questionId)
        {
            return "deduction." + data.deductionId + "." + questionId + ".confirmed_right";
        }

        public static bool IsConfirmedRight(GameState state, DeductionData data, string questionId)
        {
            return state != null && data != null && state.HasFlag(ConfirmedRightFlag(data, questionId));
        }

        public static string OptionOrderCounter(DeductionData data)
        {
            return "deduction." + data.deductionId + ".option_order";
        }

        /// <summary>
        /// Rolls the option order of this playthrough once. It is a counter, so
        /// saving, loading and a looping night all keep the same order.
        /// </summary>
        public static void EnsureOptionOrder(GameState state, DeductionData data)
        {
            if (state != null && data != null && state.GetCounter(OptionOrderCounter(data)) == 0)
                state.SetCounter(OptionOrderCounter(data), new Random().Next(1, 1000000));
        }

        /// <summary>
        /// The options in this playthrough's order. The data lists the right
        /// answer first, so drawing it as authored gave the answer away.
        /// </summary>
        public static List<DeductionOption> OrderedOptions(GameState state, DeductionData data, DeductionQuestion question)
        {
            var options = question.options.FindAll(o => o != null);
            int seed = state != null ? state.GetCounter(OptionOrderCounter(data)) : 0;
            if (seed == 0) return options;
            options.Sort((a, b) =>
            {
                int byHash = OrderHash(seed, question.questionId, a.optionId).CompareTo(OrderHash(seed, question.questionId, b.optionId));
                return byHash != 0 ? byHash : string.CompareOrdinal(a.optionId, b.optionId);
            });
            return options;
        }

        // string.GetHashCode may differ between runtimes, and the order has to
        // be the same after loading a save.
        private static uint OrderHash(int seed, string questionId, string optionId)
        {
            unchecked
            {
                uint hash = 2166136261u ^ ((uint)seed * 2654435761u);
                foreach (char c in questionId + "/" + optionId) hash = (hash ^ c) * 16777619u;
                hash = (hash ^ (hash >> 16)) * 0x85ebca6bu;
                hash = (hash ^ (hash >> 13)) * 0xc2b2ae35u;
                return hash ^ (hash >> 16);
            }
        }

        public static string ChoseFlag(DeductionData data, string questionId, string optionId)
        {
            return "deduction." + data.deductionId + "." + questionId + ".chose." + optionId;
        }

        /// <summary>
        /// Does the player really hold this evidence? A fact counts when it is
        /// revealed and either kept in the case file or belongs to the room the
        /// player stands in; a flag when it is set; a secret once it was told
        /// or its unlock conditions hold.
        /// </summary>
        public static bool IsHeld(GameState state, string evidenceId)
        {
            if (state == null || string.IsNullOrWhiteSpace(evidenceId)) return false;
            if (evidenceId.StartsWith(FlagPrefix, StringComparison.Ordinal))
                return state.HasFlag(evidenceId.Substring(FlagPrefix.Length));
            if (evidenceId.StartsWith(SecretPrefix, StringComparison.Ordinal))
                return state.HasFlag("secret." + evidenceId.Substring(SecretPrefix.Length) + ".told") ||
                       SecretUnlocked(state, evidenceId.Substring(SecretPrefix.Length));

            CaseEntry entry;
            if (!CaseFile.TryFind(evidenceId, out entry) || entry.Fact.isPuzzleAnswer) return false;
            bool here = string.Equals(entry.Room.roomId, state.GetCurrentScene(), StringComparison.Ordinal);
            return (entry.Fact.carryAcrossRooms || here) && entry.Fact.IsRevealed(state);
        }

        /// <summary>
        /// "Npc.secretId" whose unlock conditions hold. Offline replies never
        /// cite secrets, so without this a secret would count only after the
        /// AI happened to tell it; earning it is what the board asks for.
        /// </summary>
        private static bool SecretUnlocked(GameState state, string npcAndSecret)
        {
            int dot = npcAndSecret.IndexOf('.');
            if (dot <= 0 || dot == npcAndSecret.Length - 1) return false;
            NpcProfileData npc = KnowledgeLibrary.GetNpc(npcAndSecret.Substring(0, dot));
            string secretId = npcAndSecret.Substring(dot + 1);
            if (npc == null || npc.secrets == null) return false;
            foreach (PersonalFact secret in npc.secrets)
                if (secret != null && secret.factId == secretId) return secret.IsGranted(state);
            return false;
        }

        public static string TitleOf(DeductionData data, string evidenceId)
        {
            if (data != null && data.evidenceLabels != null)
            {
                var label = data.evidenceLabels.Find(l => l != null && l.evidenceId == evidenceId);
                if (label != null && !string.IsNullOrWhiteSpace(label.title)) return label.title;
            }

            CaseEntry entry;
            return CaseFile.TryFind(evidenceId, out entry) ? entry.Fact.EvidenceTitle : evidenceId;
        }

        /// <summary>
        /// Evidence the player holds that any option on the board accepts, so
        /// the board offers neither unknown nor already-irrelevant clues; a
        /// wrong conclusion can still be "supported" by real evidence.
        /// Sorted by title: in data order the first ones always fit question 1.
        /// </summary>
        public static List<DeductionEvidence> AvailableEvidence(GameState state, DeductionData data)
        {
            var result = new List<DeductionEvidence>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (data == null) return result;
            foreach (var question in data.questions)
            {
                if (question == null) continue;
                foreach (var option in question.options)
                {
                    if (option == null || option.acceptedEvidence == null) continue;
                    foreach (string id in option.acceptedEvidence)
                        if (!string.IsNullOrWhiteSpace(id) && IsHeld(state, id) && seen.Add(id))
                            result.Add(new DeductionEvidence { Id = id, Title = TitleOf(data, id) });
                }
            }

            result.Sort((a, b) =>
            {
                int byTitle = string.CompareOrdinal(a.Title, b.Title);
                return byTitle != 0 ? byTitle : string.CompareOrdinal(a.Id, b.Id);
            });
            return result;
        }

        public static DeductionAnswerResult Answer(GameState state, DeductionData data, string questionId,
            string optionId, IList<string> evidence)
        {
            var question = data != null ? data.FindQuestion(questionId) : null;
            if (state == null || question == null) return DeductionAnswerResult.UnknownQuestion;
            if (IsConfirmedRight(state, data, questionId)) return DeductionAnswerResult.AlreadyRight;
            var option = question.FindOption(optionId);
            if (option == null) return DeductionAnswerResult.UnknownOption;

            var distinct = new HashSet<string>(StringComparer.Ordinal);
            if (evidence != null)
                foreach (string id in evidence)
                    if (!string.IsNullOrWhiteSpace(id)) distinct.Add(id);
            if (distinct.Count < Math.Max(1, question.requiredEvidenceCount))
                return DeductionAnswerResult.NotEnoughEvidence;
            foreach (string id in distinct)
                if (!IsHeld(state, id)) return DeductionAnswerResult.EvidenceNotHeld;

            int supporting = 0;
            foreach (string id in distinct)
                if (option.acceptedEvidence != null && option.acceptedEvidence.Contains(id)) supporting++;
            bool correct = option.correct && supporting >= Math.Max(1, question.requiredEvidenceCount);

            foreach (var other in question.options)
                if (other != null) state.RemoveFlag(ChoseFlag(data, questionId, other.optionId));
            state.SetFlag(ChoseFlag(data, questionId, optionId));
            state.SetFlag(AnsweredFlag(data, questionId));
            if (correct) state.SetFlag(CorrectFlag(data, questionId));
            else state.RemoveFlag(CorrectFlag(data, questionId));
            return DeductionAnswerResult.Accepted;
        }

        public static bool IsComplete(GameState state, DeductionData data)
        {
            if (state == null || data == null || data.questions.Count == 0) return false;
            foreach (var question in data.questions)
                if (question != null && !state.HasFlag(AnsweredFlag(data, question.questionId))) return false;
            return true;
        }

        public static bool IsCorrect(GameState state, DeductionData data, string questionId)
        {
            return state != null && data != null && state.HasFlag(CorrectFlag(data, questionId));
        }

        public static DeductionOption ChosenOption(GameState state, DeductionData data, DeductionQuestion question)
        {
            if (state == null || data == null || question == null) return null;
            return question.options.Find(o => o != null &&
                state.HasFlag(ChoseFlag(data, question.questionId, o.optionId)));
        }

        /// <summary>The ending the current answers lead to, without applying it.</summary>
        public static DeductionEnding Preview(GameState state, DeductionData data)
        {
            if (!IsComplete(state, data)) return null;
            foreach (var ending in data.endings)
            {
                if (ending == null) continue;
                bool ok = ConditionRule.AllHold(ending.conditions, state);
                if (ending.requiredCorrect != null)
                    foreach (string q in ending.requiredCorrect)
                        ok &= IsCorrect(state, data, q);
                if (ok) return ending;
            }

            return null;
        }

        /// <summary>
        /// Applies the ending the answers lead to. A looping ending counts the
        /// loop, leaves the player a note in their own handwriting about the
        /// wrong answers, and clears those for another try. Right answers stay.
        /// </summary>
        public static DeductionEnding Resolve(GameState state, DeductionData data)
        {
            var ending = Preview(state, data);
            if (ending == null) return null;
            if (ending.actions != null)
                foreach (var action in ending.actions) action?.Execute(state);
            if (ending.loopsBack)
            {
                state.AddCounter(CounterIds.LoopCount, 1);
                int loop = state.GetCounter(CounterIds.LoopCount);
                // PR #9 playtest: the note gave one hint without saying which
                // question it was about. Name every question still wrong.
                string note = WrongAnswersNote(state, data, loop);
                foreach (var question in data.questions)
                {
                    if (question == null) continue;
                    if (IsCorrect(state, data, question.questionId))
                    {
                        state.RemoveFlag(WrongLastNightFlag(data, question.questionId));
                        state.SetFlag(ConfirmedRightFlag(data, question.questionId));
                    }
                    else
                    {
                        state.SetFlag(WrongLastNightFlag(data, question.questionId));
                        ClearAnswer(state, data, question);
                    }
                }
                state.AddJournalEntry("loop." + data.deductionId + "." + loop, "ข้อความในลายมือของผม", note);
            }

            return ending;
        }

        private static void ClearAnswer(GameState state, DeductionData data, DeductionQuestion question)
        {
            state.RemoveFlag(AnsweredFlag(data, question.questionId));
            state.RemoveFlag(CorrectFlag(data, question.questionId));
            foreach (var option in question.options)
                if (option != null) state.RemoveFlag(ChoseFlag(data, question.questionId, option.optionId));
        }

        /// <summary>
        /// The note a looping night leaves: each question still wrong, by
        /// number, with the chosen option's own feedback (or, for the right
        /// conclusion backed by the wrong evidence, a word about the evidence).
        /// </summary>
        public static string WrongAnswersNote(GameState state, DeductionData data, int loop)
        {
            var note = new System.Text.StringBuilder();
            note.Append("คืนที่ ").Append(loop).Append(" ...ผมยังเข้าใจผิดอยู่");
            int wrong = 0;
            for (int i = 0; i < data.questions.Count; i++)
            {
                var question = data.questions[i];
                if (question == null || IsCorrect(state, data, question.questionId)) continue;
                wrong++;
                note.Append("\n✗ ข้อ ").Append(i + 1).Append("  ").Append(question.prompt);
                var chosen = ChosenOption(state, data, question);
                string why = chosen == null ? null
                    : !string.IsNullOrWhiteSpace(chosen.wrongFeedback) ? chosen.wrongFeedback
                    : chosen.correct ? "ข้อสรุปนี้น่าจะถูก แต่หลักฐานที่ผมเลือกยังยืนยันมันไม่ได้" : null;
                if (!string.IsNullOrWhiteSpace(why)) note.Append("\n   ").Append(why);
            }
            if (wrong == 0) return "คืนนี้วนกลับมาอีกแล้ว... ลองคิดใหม่อีกครั้ง";
            if (wrong < data.questions.Count) note.Append("\nข้ออื่นผมตอบถูกแล้ว ไม่ต้องคิดใหม่");
            return note.ToString();
        }
    }
}
