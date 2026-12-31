using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using MysteryGame.Story;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Story v2 phase 7: the truth board's endings, the night looping with a
    /// note in the player's handwriting, saves keeping answers, the epilogue,
    /// and a walk through all four rooms to the true ending without tokens.
    /// </summary>
    public class Room04StoryTests : GameStateFixture
    {
        private GameObject host;
        private InteractionSystem system;
        private DeductionData board;

        [SetUp]
        public void CreateSystem()
        {
            host = new GameObject("Room04StoryInteractions");
            system = host.AddComponent<InteractionSystem>();
            board = AssetDatabase.LoadAssetAtPath<DeductionData>("Assets/Data/Story/Room04_Truth.asset");
            Assert.That(board, Is.Not.Null);
        }

        [TearDown]
        public void DestroySystem()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private bool Run(string name, string answer = null)
        {
            var data = AssetDatabase.LoadAssetAtPath<InteractionData>("Assets/Data/Interactions/" + name + ".asset");
            Assert.That(data, Is.Not.Null, name);
            string response;
            return system.TryExecute(data, out response, answer);
        }

        private void HoldEvidence(bool brother = true)
        {
            State.SetCurrentScene("Room04");
            foreach (string flag in new[] { "compared_handwriting", "counted_tally", "inspected_wall_clock", "inspected_clock_r3",
                                            "inspected_family_photo", "read_ledger", "lullaby_finished", "pocket_watch_running",
                                            "sena_passed", "inspected_chest_r2" })
                State.SetFlag(flag);
            if (brother) State.SetFlag("alice_brother_unlocked");
        }

        private void Answer(string question, string option, params string[] evidence)
        {
            Assert.That(DeductionEngine.Answer(State, board, question, option, evidence),
                Is.EqualTo(DeductionAnswerResult.Accepted), question + "/" + option);
        }

        private void AnswerAllCorrectly()
        {
            Answer("q1", "me", "same_handwriting", "door_tally");
            Answer("q2", "lily", "wall_clock_three", "stopped_clock");
            Answer("q3", "waiting", "family_photo", "ledger_wells");
            Answer("q4", "tell_her", "flag:lullaby_finished", "flag:pocket_watch_running");
        }

        [Test]
        public void OnePieceOfEvidenceIsEnoughForEveryQuestion()
        {
            // PR #9 playtest: two pieces per question kept players from the ending.
            HoldEvidence();
            Answer("q1", "me", "door_tally");
            Answer("q2", "lily", "stopped_clock");
            Answer("q3", "waiting", "ledger_wells");
            Answer("q4", "tell_her", "flag:lullaby_finished");
            Assert.That(DeductionEngine.Resolve(State, board).endingId, Is.EqualTo("true_morning"));

            Answer("q1", "me", "ledger_wells");
            Assert.That(DeductionEngine.IsCorrect(State, board, "q1"), Is.False, "the piece still has to fit");
        }

        [Test]
        public void AllCorrectWithAlicesBrotherIsTheTrueMorning()
        {
            HoldEvidence();
            AnswerAllCorrectly();
            var ending = DeductionEngine.Resolve(State, board);
            Assert.That(ending.endingId, Is.EqualTo("true_morning"));
            Assert.That(ending.endsGame, Is.True);
            Assert.That(State.HasFlag("night_ended"), Is.True);
        }

        [Test]
        public void WithoutAlicesBrotherTheDawnIsPartial()
        {
            HoldEvidence(brother: false);
            AnswerAllCorrectly();
            Assert.That(DeductionEngine.Resolve(State, board).endingId, Is.EqualTo("partial_dawn"));
        }

        [Test]
        public void AWrongWriterAlsoGivesAPartialDawn()
        {
            HoldEvidence();
            AnswerAllCorrectly();
            Answer("q1", "sena", "chest_tally", "door_tally");
            Assert.That(DeductionEngine.Resolve(State, board).endingId, Is.EqualTo("partial_dawn"));
        }

        [Test]
        public void TheWrongClockStopperLoopsTheNightWithAHandwrittenNote()
        {
            HoldEvidence();
            AnswerAllCorrectly();
            for (int loop = 1; loop <= 2; loop++)
            {
                Answer("q2", "sena", "chest_tally", "meaning_of_tomorrow");
                var ending = DeductionEngine.Resolve(State, board);
                Assert.That(ending.endingId, Is.EqualTo("loop_again"));
                Assert.That(ending.loopsBack, Is.True);
                Assert.That(State.GetCounter(CounterIds.LoopCount), Is.EqualTo(loop));
                Assert.That(DeductionEngine.IsComplete(State, board), Is.False, "the wrong question is open again");
            }
            var notes = State.GetJournal().Where(e => e.Id.StartsWith("loop.room04_truth.")).ToList();
            Assert.That(notes.Count, Is.EqualTo(2));
            Assert.That(notes[0].Text, Does.Contain("ไม่ใช่เซนะ"));
            // PR #9 playtest: J has to say which answer was wrong.
            Assert.That(notes[0].Text, Does.Contain("ข้อ 2"));
            Assert.That(notes[0].Text, Does.Not.Contain("ข้อ 1 "), "only the wrong questions are listed");
            Assert.That(State.HasFlag(DeductionEngine.WrongLastNightFlag(board, "q2")), Is.True, "the board marks it");
            Assert.That(State.HasFlag(DeductionEngine.WrongLastNightFlag(board, "q1")), Is.False);
            Assert.That(State.HasFlag("night_ended"), Is.False);
        }

        [Test]
        public void AfterALoopOnlyTheWrongQuestionIsAskedAgain()
        {
            HoldEvidence();
            AnswerAllCorrectly();
            Answer("q2", "sena", "chest_tally");
            Assert.That(DeductionEngine.IsConfirmedRight(State, board, "q1"), Is.False, "nothing is revealed before the night ends");
            DeductionEngine.Resolve(State, board);

            foreach (string q in new[] { "q1", "q3", "q4" })
            {
                Assert.That(DeductionEngine.IsConfirmedRight(State, board, q), Is.True, q);
                Assert.That(DeductionEngine.IsCorrect(State, board, q), Is.True, q);
            }
            Assert.That(DeductionEngine.IsConfirmedRight(State, board, "q2"), Is.False);
            Assert.That(State.HasFlag(DeductionEngine.AnsweredFlag(board, "q2")), Is.False);
            Assert.That(DeductionEngine.ChosenOption(State, board, board.FindQuestion("q2")), Is.Null);

            // A right answer cannot be spoiled by answering it again.
            Assert.That(DeductionEngine.Answer(State, board, "q1", "sena", new[] { "chest_tally" }),
                Is.EqualTo(DeductionAnswerResult.AlreadyRight));
            Assert.That(DeductionEngine.IsCorrect(State, board, "q1"), Is.True);

            Answer("q2", "lily", "stopped_clock");
            Assert.That(DeductionEngine.Resolve(State, board).endingId, Is.EqualTo("true_morning"));
        }

        [Test]
        public void TheRightAnswerIsNotAlwaysOnTop()
        {
            foreach (var question in board.questions)
            {
                var top = new int[question.options.Count];
                for (int seed = 1; seed <= 400; seed++)
                {
                    State.SetCounter(DeductionEngine.OptionOrderCounter(board), seed);
                    var ordered = DeductionEngine.OrderedOptions(State, board, question);
                    Assert.That(ordered, Is.EquivalentTo(question.options));
                    top[question.options.IndexOf(ordered[0])]++;
                }
                foreach (int count in top)
                    Assert.That(count, Is.InRange(60, 140), question.questionId + ": each option leads about a quarter of the time");
            }
        }

        [Test]
        public void TheOptionOrderIsRolledOnce()
        {
            DeductionEngine.EnsureOptionOrder(State, board);
            int order = State.GetCounter(DeductionEngine.OptionOrderCounter(board));
            Assert.That(order, Is.GreaterThan(0));
            for (int i = 0; i < 5; i++) DeductionEngine.EnsureOptionOrder(State, board);
            Assert.That(State.GetCounter(DeductionEngine.OptionOrderCounter(board)), Is.EqualTo(order));
        }

        [Test]
        public void TheOptionOrderAndTheLockedAnswersSurviveSaveAndLoad()
        {
            HoldEvidence();
            DeductionEngine.EnsureOptionOrder(State, board);
            int order = State.GetCounter(DeductionEngine.OptionOrderCounter(board));
            AnswerAllCorrectly();
            Answer("q2", "sena", "chest_tally");
            DeductionEngine.Resolve(State, board);
            string json = JsonUtility.ToJson(State.CreateSnapshot());
            State.ResetState();
            State.RestoreSnapshot(JsonUtility.FromJson<StateSnapshot>(json));
            DeductionEngine.EnsureOptionOrder(State, board);
            Assert.That(State.GetCounter(DeductionEngine.OptionOrderCounter(board)), Is.EqualTo(order));
            Assert.That(DeductionEngine.IsConfirmedRight(State, board, "q1"), Is.True);
            Assert.That(DeductionEngine.IsConfirmedRight(State, board, "q2"), Is.False);
        }

        [Test]
        public void TheRightAnswerDoesNotStandOutByItsLength()
        {
            foreach (var question in board.questions)
            {
                Assert.That(question.options.Count, Is.EqualTo(4), question.questionId);
                Assert.That(question.options.Count(o => o.correct), Is.EqualTo(1), question.questionId);
                int right = Width(question.options.First(o => o.correct).text);
                var wrong = question.options.Where(o => !o.correct).ToList();
                Assert.That(right, Is.LessThanOrEqualTo(wrong.Max(o => Width(o.text))), question.questionId + ": the longest");
                foreach (var option in wrong)
                {
                    Assert.That(Width(option.text), Is.InRange(right * 0.7f, right * 1.45f), question.questionId + "/" + option.optionId);
                    Assert.That(option.wrongFeedback, Is.Not.Empty, question.questionId + "/" + option.optionId);
                }
            }
        }

        // Thai vowels and tone marks above or below a letter take no width.
        private static int Width(string text)
        {
            return text.Count(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark);
        }

        [Test]
        public void AnswersSurviveSaveAndLoad()
        {
            HoldEvidence();
            Answer("q1", "me", "same_handwriting", "door_tally");
            string json = JsonUtility.ToJson(State.CreateSnapshot());
            State.ResetState();
            Assert.That(DeductionEngine.IsCorrect(State, board, "q1"), Is.False);
            State.RestoreSnapshot(JsonUtility.FromJson<StateSnapshot>(json));
            Assert.That(DeductionEngine.IsCorrect(State, board, "q1"), Is.True);
        }

        [Test]
        public void TheEpilogueFollowsHowCloseEachCompanionBecame()
        {
            var ending = board.endings.First(e => e.endingId == "true_morning");
            State.SetRelationship("Alice", 70);
            State.SetRelationship("Rina", 20);
            State.SetRelationship("Stelle", 60);
            var lines = EndingPlayer.Lines(ending, State);
            Assert.That(lines.Count, Is.EqualTo(ending.scene.lines.Count + 3));
            Assert.That(lines, Does.Contain(ending.epilogues.First(e => e.npcId == "Alice").closeLine));
            Assert.That(lines, Does.Contain(ending.epilogues.First(e => e.npcId == "Rina").distantLine));
            Assert.That(lines, Does.Contain(ending.epilogues.First(e => e.npcId == "Stelle").closeLine));
        }

        [Test]
        public void EveryFlagOrSecretOnTheBoardHasALabel()
        {
            foreach (var question in board.questions)
                foreach (var option in question.options)
                    foreach (string id in option.acceptedEvidence.Where(i => i.Contains(":")))
                        Assert.That(board.evidenceLabels.Any(l => l.evidenceId == id), Is.True, id);
        }

        [Test]
        public void AllFourRoomsCanBeFinishedWithoutBuyingTokens()
        {
            int startTokens = HintWallet.Balance(State);

            State.SetCurrentScene("Room01");
            State.SetRelationship("Alice", 50);
            foreach (string name in new[] { "Painting_Data", "Desk_Data" }) Assert.That(Run(name), Is.True, name);
            Assert.That(Run("Drawer_Data", "4592"), Is.True);
            foreach (string name in new[] { "DoorChain_Data", "TallyMarks_Data", "WallClock_Data", "SideboardPhoto_Data" })
                Assert.That(Run(name), Is.True, name);
            Assert.That(Run("DoorChainLock_Data", "703"), Is.True);
            EvidenceShareResult shared;
            Assert.That(EvidenceSharing.TryShare(State, "Alice", "family_photo", out shared), Is.True);
            Assert.That(State.HasFlag("alice_brother_unlocked"), Is.True);
            Assert.That(Run("Door_Data"), Is.True);

            State.SetCurrentScene("Room02");
            State.SetFlag("sena_wants_tome");
            Assert.That(Run("ReadingDesk_Data"), Is.True);
            Assert.That(Run("BookshelfC_Data"), Is.True);
            State.SetFlag("sena_offering_given");
            var riddle = AssetDatabase.LoadAssetAtPath<InputPuzzleData>("Assets/Data/Puzzles/Sena_Riddle.asset");
            Assert.That(riddle.TrySolve(State, "พรุ่งนี้"), Is.True);
            Assert.That(Run("StoneChest_Data"), Is.True);
            Assert.That(Run("ClockworkWall_Data"), Is.True);
            Assert.That(Run("ClockworkSet_Data", "0301"), Is.True);
            Assert.That(Run("DoorR2_Data"), Is.True);

            State.SetCurrentScene("Room03");
            State.SetNpcEmotion("Stelle", "fear", 60f);
            foreach (string name in new[] { "Mirror_R3_Data", "MusicBox_R3_Data", "Fireplace_R3_Data", "ClockR3_Data",
                                            "MusicBoxWind_R3_Data", "ToyChest_R3_Data" })
                Assert.That(Run(name), Is.True, name);
            var quarrel = AssetDatabase.LoadAssetAtPath<DialogueData>("Assets/Data/Dialogue/Room03_Quarrel.asset");
            foreach (ActionCommand action in quarrel.choices[1].actions) action.Execute(State);   // mediate: calmer
            Assert.That(EvidenceSharing.TryShare(State, "Stelle", "torn_lullaby", out shared), Is.True);
            Assert.That(Run("MusicBoxFinish_R3_Data"), Is.True);
            Assert.That(Run("DoorR3_Data"), Is.True);

            State.SetCurrentScene("Room04");
            State.SetFlag("room04_entered");
            foreach (string name in new[] { "TallyMarks_R4_Data", "Desk_R4_Data", "Drawer_R4_Data", "PocketWatch_R4_Data",
                                            "TruthBoard_R4_Data" })
                Assert.That(Run(name), Is.True, name);
            Assert.That(KnowledgeLibrary.GetRoom("Room04").OpenSteps(State), Is.Empty);

            Answer("q1", "me", "same_handwriting", "eighth_mark");
            Answer("q2", "lily", "wall_clock_three", "stopped_clock");
            Answer("q3", "waiting", "family_photo", "ledger_wells");
            Answer("q4", "tell_her", "flag:alice_brother_unlocked", "flag:pocket_watch_running");
            Assert.That(DeductionEngine.Resolve(State, board).endingId, Is.EqualTo("true_morning"));
            Assert.That(HintWallet.Balance(State), Is.GreaterThanOrEqualTo(startTokens), "no token was needed");
        }

        [Test]
        public void AnUnlockedSecretIsBoardEvidenceWithoutTheAi()
        {
            // Offline replies never cite secrets, so "told" alone would keep
            // Sena's tally off the board for players without an AI key.
            State.SetCurrentScene("Room04");
            Assert.That(DeductionEngine.IsHeld(State, "secret:Sena.sena_tally"), Is.False, "not earned yet");
            State.SetFlag("sena_passed");
            State.SetFlag("evidence.Sena.Room01.door_tally.shared");
            Assert.That(DeductionEngine.IsHeld(State, "secret:Sena.sena_tally"), Is.True, "earned by showing the tally");
            Assert.That(DeductionEngine.AvailableEvidence(State, board).Any(e => e.Id == "secret:Sena.sena_tally"), Is.True);
            Assert.That(DeductionEngine.IsHeld(State, "secret:Sena.no_such_secret"), Is.False);
            Assert.That(DeductionEngine.IsHeld(State, "secret:Nobody"), Is.False);
        }
    }
}
