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
            for (int loop = 1; loop <= 2; loop++)
            {
                AnswerAllCorrectly();
                Answer("q2", "sena", "chest_tally", "meaning_of_tomorrow");
                var ending = DeductionEngine.Resolve(State, board);
                Assert.That(ending.endingId, Is.EqualTo("loop_again"));
                Assert.That(ending.loopsBack, Is.True);
                Assert.That(State.GetCounter(CounterIds.LoopCount), Is.EqualTo(loop));
                Assert.That(DeductionEngine.IsComplete(State, board), Is.False, "the board starts over");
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
