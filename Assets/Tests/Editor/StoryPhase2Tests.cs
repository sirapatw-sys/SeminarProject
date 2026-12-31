using System.Collections.Generic;
using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using MysteryGame.Story;
using NUnit.Framework;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Story v2 phase 2: case file, evidence that acts, new conditions and
    /// actions, and the truth board. Synthetic two-room game, no main content.
    /// </summary>
    public class StoryPhase2Tests : GameStateFixture
    {
        private GameDefinition game;
        private RoomKnowledgeData first, second;
        private NpcProfileData npc;
        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void CreateGame()
        {
            first = Make<RoomKnowledgeData>();
            first.roomId = "P2First";
            first.facts.Add(Evidence("tally", "seen_tally", true));
            first.facts.Add(Evidence("local_only", "seen_local", false));
            second = Make<RoomKnowledgeData>();
            second.roomId = "P2Second";
            second.facts.Add(Evidence("handwriting", "entered_second", false));

            npc = Make<NpcProfileData>();
            npc.npcId = "P2Npc";
            npc.displayName = "P2Npc";
            game = Make<GameDefinition>();
            game.gameId = "p2";
            game.firstScene = first.roomId;
            game.rooms.Add(first);
            game.rooms.Add(second);
            game.npcs.Add(npc);
            GameDefinition.Override = game;
            KnowledgeLibrary.ClearCache();
            KnowledgeLibrary.Register(first);
            KnowledgeLibrary.Register(second);
            KnowledgeLibrary.Register(npc);
            State.SetRelationship(npc.npcId, 50);
        }

        [TearDown]
        public void DestroyGame()
        {
            GameDefinition.Override = null;
            foreach (Object item in created) if (item != null) Object.DestroyImmediate(item);
            created.Clear();
        }

        // ------------------------------------------------------- case file

        [Test]
        public void OnlyCarriedRevealedFactsEnterTheCaseFile()
        {
            State.SetFlag("seen_tally");
            State.SetFlag("seen_local");
            var ids = CaseFile.Revealed(State).Select(e => e.Fact.factId).ToList();
            Assert.That(ids, Is.EqualTo(new[] { "tally" }));
            Assert.That(CaseFile.Has(State, "local_only"), Is.False);
        }

        [Test]
        public void CarriedEvidenceCanBeSharedLaterAndRewardsOnce()
        {
            npc.evidenceReactions.Add(new EvidenceReaction { factId = "tally", reply = "seven nights", relationshipDelta = 5 });
            State.SetFlag("seen_tally");
            State.SetFlag("seen_local");
            State.SetCurrentScene(second.roomId);

            var offered = EvidenceSharing.Available(State, npc.npcId).Select(f => f.factId).ToList();
            Assert.That(offered, Does.Contain("tally"));
            Assert.That(offered, Does.Not.Contain("local_only"), "facts that are not carried stay in their room");

            EvidenceShareResult result;
            Assert.That(EvidenceSharing.TryShare(State, npc.npcId, "tally", out result), Is.True);
            Assert.That(result.RelationshipDelta, Is.EqualTo(5));
            Assert.That(EvidenceSharing.HasBeenShared(State, npc.npcId, first.roomId, "tally"), Is.True,
                "keyed by the fact's own room");
            Assert.That(EvidenceSharing.TryShare(State, npc.npcId, "tally", out result), Is.True);
            Assert.That(result.AlreadyShared, Is.True);
            Assert.That(State.GetRelationship(npc.npcId), Is.EqualTo(55));
            Assert.That(EvidenceSharing.TryShare(State, npc.npcId, "local_only", out result), Is.False);
        }

        [Test]
        public void NpcKnowsCarriedFactOnlyAfterBeingShown()
        {
            State.SetFlag("seen_tally");
            State.SetCurrentScene(second.roomId);
            var before = NpcKnowledgeContextBuilder.Build(npc.npcId, second.roomId, State, false);
            Assert.That(before.CanReference("tally"), Is.False);

            EvidenceShareResult result;
            EvidenceSharing.TryShare(State, npc.npcId, "tally", out result);
            var after = NpcKnowledgeContextBuilder.Build(npc.npcId, second.roomId, State, false);
            Assert.That(after.CanReference("tally"), Is.True);
            Assert.That(after.CaseFacts.Select(f => f.factId), Does.Contain("tally"));
        }

        [Test]
        public void ReactionActionsRunOnceAndOnlyWhenTheReactionApplies()
        {
            npc.evidenceReactions.Add(new EvidenceReaction
            {
                factId = "tally", reply = "unlocked",
                when = new List<ConditionRule> { new ConditionRule { type = ConditionType.RelationshipAtLeast, targetId = npc.npcId, amount = 60 } },
                actions = new List<ActionCommand> { new ActionCommand { type = ActionType.AddCounter, targetId = "shown", amount = 1 } },
            });
            State.SetFlag("seen_tally");
            State.SetCurrentScene(first.roomId);
            EvidenceShareResult result;
            EvidenceSharing.TryShare(State, npc.npcId, "tally", out result);
            Assert.That(State.GetCounter("shown"), Is.EqualTo(0), "relationship 50 does not meet the reaction");

            State.ResetState();
            State.SetCurrentScene(first.roomId);
            State.SetFlag("seen_tally");
            State.SetRelationship(npc.npcId, 70);
            EvidenceSharing.TryShare(State, npc.npcId, "tally", out result);
            EvidenceSharing.TryShare(State, npc.npcId, "tally", out result);
            Assert.That(State.GetCounter("shown"), Is.EqualTo(1));
        }

        // ------------------------------------------------------- conditions & actions

        [Test]
        public void NewConditionsEvaluate()
        {
            State.SetNpcEmotion(npc.npcId, "fear", 60f);
            Assert.That(Rule(ConditionType.NpcEmotionAtMost, npc.npcId, "fear", 50).Evaluate(State), Is.False);
            Assert.That(Rule(ConditionType.NpcEmotionAtLeast, npc.npcId, "fear", 50).Evaluate(State), Is.True);
            State.ChangeNpcEmotion(npc.npcId, "fear", -30f);
            Assert.That(Rule(ConditionType.NpcEmotionAtMost, npc.npcId, "fear", 50).Evaluate(State), Is.True);

            Assert.That(Rule(ConditionType.CounterAtLeast, "attempts.x", null, 2).Evaluate(State), Is.False);
            State.AddCounter("attempts.x", 2);
            Assert.That(Rule(ConditionType.CounterAtLeast, "attempts.x", null, 2).Evaluate(State), Is.True);

            Assert.That(Rule(ConditionType.CaseFactRevealed, "tally", null, 0).Evaluate(State), Is.False);
            State.SetFlag("seen_tally");
            Assert.That(Rule(ConditionType.CaseFactRevealed, "tally", null, 0).Evaluate(State), Is.True);
        }

        [Test]
        public void HintTokenRewardsPayOnce()
        {
            var grant = new ActionCommand { type = ActionType.GrantHintTokens, targetId = "room01_complete", amount = 2 };
            grant.Execute(State);
            grant.Execute(State);
            Assert.That(State.GetCounter(CounterIds.HintTokens), Is.EqualTo(2));
            new ActionCommand { type = ActionType.GrantHintTokens, targetId = "", amount = 5 }.Execute(State);
            Assert.That(State.GetCounter(CounterIds.HintTokens), Is.EqualTo(2));
        }

        [Test]
        public void ValidatorChecksNewTypes()
        {
            first.steps.Add(new PuzzleStep
            {
                stepId = "s", vagueHint = "v",
                completedWhen = new List<ConditionRule> { Rule(ConditionType.HasFlag, "done", null, 0) },
                availableWhen = new List<ConditionRule>
                {
                    Rule(ConditionType.CaseFactRevealed, "local_only", null, 0),
                    Rule(ConditionType.NpcEmotionAtMost, "Nobody", "fear", 50),
                    Rule(ConditionType.NpcEmotionAtLeast, npc.npcId, "", 50),
                },
            });
            npc.evidenceReactions.Add(new EvidenceReaction
            {
                factId = "tally", reply = "r",
                actions = new List<ActionCommand> { new ActionCommand { type = ActionType.GrantHintTokens, targetId = "x", amount = 0 } },
            });
            var errors = ContentValidator.Validate(game, new InteractionData[0], new InputPuzzleData[0], new MiniEventData[0]);
            Assert.That(errors, Has.Some.Contains("non-carried fact local_only"));
            Assert.That(errors, Has.Some.Contains("Unknown condition npc Nobody"));
            Assert.That(errors, Has.Some.Contains("needs an emotion id"));
            Assert.That(errors, Has.Some.Contains("must grant at least one token"));
        }

        // ------------------------------------------------------- deduction

        [Test]
        public void EvidenceMustBeHeldAndEnough()
        {
            var board = Board();
            State.SetCurrentScene(second.roomId);
            Assert.That(DeductionEngine.Answer(State, board, "q1", "me", new[] { "tally" }),
                Is.EqualTo(DeductionAnswerResult.NotEnoughEvidence));
            Assert.That(DeductionEngine.Answer(State, board, "q1", "me", new[] { "tally", "handwriting" }),
                Is.EqualTo(DeductionAnswerResult.EvidenceNotHeld));
            Assert.That(DeductionEngine.Answer(State, board, "q1", "me", new[] { "tally", "tally" }),
                Is.EqualTo(DeductionAnswerResult.NotEnoughEvidence), "the same evidence twice is one piece");
            Assert.That(DeductionEngine.Answer(State, board, "nope", "me", new[] { "a", "b" }),
                Is.EqualTo(DeductionAnswerResult.UnknownQuestion));
        }

        [Test]
        public void HeldEvidenceKinds()
        {
            State.SetCurrentScene(second.roomId);
            Assert.That(DeductionEngine.IsHeld(State, "handwriting"), Is.False);
            State.SetFlag("entered_second");
            Assert.That(DeductionEngine.IsHeld(State, "handwriting"), Is.True, "a revealed fact of the current room");
            State.SetFlag("seen_local");
            Assert.That(DeductionEngine.IsHeld(State, "local_only"), Is.False, "another room's fact that is not carried");
            Assert.That(DeductionEngine.IsHeld(State, "flag:lullaby_finished"), Is.False);
            State.SetFlag("lullaby_finished");
            Assert.That(DeductionEngine.IsHeld(State, "flag:lullaby_finished"), Is.True);
            State.SetFlag("secret.Alice.alice_brother.told");
            Assert.That(DeductionEngine.IsHeld(State, "secret:Alice.alice_brother"), Is.True);
        }

        [Test]
        public void CorrectAnswersReachTheBestEnding()
        {
            var board = Board();
            HoldEverything();
            Answer(board, "q1", "me", "tally", "handwriting");
            Assert.That(DeductionEngine.IsComplete(State, board), Is.False);
            Answer(board, "q2", "lily", "tally", "flag:lullaby_finished");
            Assert.That(DeductionEngine.Preview(State, board).endingId, Is.EqualTo("true"));
            Assert.That(DeductionEngine.Resolve(State, board).endingId, Is.EqualTo("true"));
            Assert.That(State.HasFlag("ending.true"), Is.True);
        }

        [Test]
        public void RightConclusionWithUnrelatedEvidenceIsNotCorrect()
        {
            var board = Board();
            HoldEverything();
            Answer(board, "q1", "me", "flag:lullaby_finished", "handwriting");
            Assert.That(DeductionEngine.IsCorrect(State, board, "q1"), Is.False);
        }

        [Test]
        public void WrongAnswerLoopsWithAHandwrittenNote()
        {
            var board = Board();
            HoldEverything();
            Answer(board, "q1", "me", "tally", "handwriting");
            Answer(board, "q2", "sena", "tally", "flag:lullaby_finished");
            var ending = DeductionEngine.Resolve(State, board);
            Assert.That(ending.endingId, Is.EqualTo("loop"));
            Assert.That(State.GetCounter(CounterIds.LoopCount), Is.EqualTo(1));
            Assert.That(State.GetJournal().Any(e => e.Text.Contains("ข้อ 2") && e.Text.Contains("ไม่ใช่นางฟ้า")), Is.True,
                "the note says which question was wrong");
            Assert.That(DeductionEngine.IsComplete(State, board), Is.False, "the wrong answer is cleared for another try");

            // q1 was right, so only q2 is asked again.
            Assert.That(DeductionEngine.IsConfirmedRight(State, board, "q1"), Is.True);
            Answer(board, "q2", "sena", "tally", "flag:lullaby_finished");
            DeductionEngine.Resolve(State, board);
            Assert.That(State.GetCounter(CounterIds.LoopCount), Is.EqualTo(2));
            Assert.That(State.GetJournal().Count(e => e.Id.StartsWith("loop.")), Is.EqualTo(2));
        }

        [Test]
        public void ChangingAnAnswerReplacesTheOldChoice()
        {
            var board = Board();
            HoldEverything();
            Answer(board, "q2", "sena", "tally", "flag:lullaby_finished");
            Answer(board, "q2", "lily", "tally", "flag:lullaby_finished");
            var chosen = DeductionEngine.ChosenOption(State, board, board.FindQuestion("q2"));
            Assert.That(chosen.optionId, Is.EqualTo("lily"));
            Assert.That(DeductionEngine.IsCorrect(State, board, "q2"), Is.True);
        }

        [Test]
        public void AnswersSurviveSaveAndLoad()
        {
            var board = Board();
            HoldEverything();
            Answer(board, "q1", "me", "tally", "handwriting");
            StateSnapshot snapshot = State.CreateSnapshot();
            State.ResetState();
            string error;
            Assert.That(State.TryRestoreSnapshot(snapshot, out error), Is.True, error);
            Assert.That(DeductionEngine.IsCorrect(State, board, "q1"), Is.True);
        }

        // ------------------------------------------------------- helpers

        private DeductionData Board()
        {
            var board = Make<DeductionData>();
            board.deductionId = "truth";
            board.questions.Add(new DeductionQuestion
            {
                questionId = "q1", prompt = "ใครเขียนข้อความ", requiredEvidenceCount = 2,
                options = new List<DeductionOption>
                {
                    new DeductionOption { optionId = "me", text = "ตัวผมเอง", correct = true,
                        acceptedEvidence = new List<string> { "tally", "handwriting" } },
                    new DeductionOption { optionId = "alice", text = "Alice", wrongFeedback = "ไม่ใช่อลิซ" },
                },
            });
            board.questions.Add(new DeductionQuestion
            {
                questionId = "q2", prompt = "ใครหยุดนาฬิกา", requiredEvidenceCount = 2,
                options = new List<DeductionOption>
                {
                    new DeductionOption { optionId = "lily", text = "ลิลี่", correct = true,
                        acceptedEvidence = new List<string> { "tally", "flag:lullaby_finished" } },
                    new DeductionOption { optionId = "sena", text = "เซนะ", wrongFeedback = "ไม่ใช่นางฟ้า" },
                },
            });
            board.endings.Add(new DeductionEnding { endingId = "true", requiredCorrect = new List<string> { "q1", "q2" },
                actions = new List<ActionCommand> { new ActionCommand { type = ActionType.SetFlag, targetId = "ending.true" } } });
            board.endings.Add(new DeductionEnding { endingId = "loop", loopsBack = true });
            return board;
        }

        private void HoldEverything()
        {
            State.SetCurrentScene(second.roomId);
            State.SetFlag("seen_tally");
            State.SetFlag("entered_second");
            State.SetFlag("lullaby_finished");
        }

        private void Answer(DeductionData board, string q, string option, string a, string b)
        {
            Assert.That(DeductionEngine.Answer(State, board, q, option, new[] { a, b }),
                Is.EqualTo(DeductionAnswerResult.Accepted));
        }

        private static ConditionRule Rule(ConditionType type, string target, string secondary, int amount)
        {
            return new ConditionRule { type = type, targetId = target, secondaryId = secondary, amount = amount };
        }

        private static RoomFact Evidence(string id, string flag, bool carry)
        {
            return new RoomFact
            {
                factId = id, statement = id + " statement", evidenceTitle = id + " title",
                canShareAsEvidence = true, carryAcrossRooms = carry,
                revealedWhen = new List<ConditionRule> { new ConditionRule { type = ConditionType.HasFlag, targetId = flag } },
            };
        }

        private T Make<T>() where T : ScriptableObject
        {
            var item = ScriptableObject.CreateInstance<T>();
            created.Add(item);
            return item;
        }
    }
}
