using System.Collections.Generic;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Story v2 phase 1: tiered hints chosen from context. Uses a synthetic
    /// two-branch room so these tests never depend on the main game's content.
    /// </summary>
    public class HintEngineTests : GameStateFixture
    {
        private const string RoomId = "HintTestRoom";
        private RoomKnowledgeData room;
        private NpcProfileData npc;
        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void CreateRoom()
        {
            room = Make<RoomKnowledgeData>();
            room.roomId = RoomId;
            room.facts.Add(Fact("tally", "seen_tally", true));
            room.facts.Add(Fact("clock", "seen_clock", true));
            room.facts.Add(new RoomFact { factId = "chain_code", statement = "code", isPuzzleAnswer = true,
                protectedTerms = new List<string> { "703" },
                revealedWhen = new List<ConditionRule> { Flag("seen_tally") } });

            // Branch A: painting -> drawer. Branch B: chain lock needs two facts.
            room.steps.Add(Step("inspect_painting", "A", null, "painting_done",
                new[] { "ภาพ" }, null));
            room.steps.Add(Step("open_drawer", "A", "painting_done", "drawer_done",
                new[] { "ลิ้นชัก" }, null, interactionId: "open_drawer"));
            room.steps.Add(Step("open_chain", "B", null, "chain_done",
                new[] { "โซ่" }, new[] { "tally", "clock" }, interactionId: "open_chain"));

            npc = Make<NpcProfileData>();
            npc.npcId = "HintTestNpc";
            npc.givesHints = true;
            KnowledgeLibrary.Register(room);
            KnowledgeLibrary.Register(npc);
            State.SetCurrentScene(RoomId);
            State.SetRelationship(npc.npcId, 50);
        }

        [TearDown]
        public void DestroyRoom()
        {
            foreach (Object item in created) if (item != null) Object.DestroyImmediate(item);
            created.Clear();
        }

        // ------------------------------------------------------- selection

        [Test]
        public void OpenStepsIncludeParallelBranches()
        {
            var open = room.OpenSteps(State);
            Assert.That(open.ConvertAll(s => s.stepId),
                Is.EqualTo(new[] { "inspect_painting", "open_chain" }));
            Assert.That(room.CurrentStep(State).stepId, Is.EqualTo("inspect_painting"),
                "the legacy single current step is unchanged");
        }

        [Test]
        public void TopicMentionWinsOverAuthoredOrder()
        {
            Assert.That(HintTargetSelector.Choose(room, State, "ทำไงดี").stepId, Is.EqualTo("inspect_painting"));
            Assert.That(HintTargetSelector.Choose(room, State, "โซ่นี่เปิดยังไง").stepId, Is.EqualTo("open_chain"));
        }

        [Test]
        public void ReadyEvidencePrefersTheStepThatLinksIt()
        {
            State.SetFlag("seen_tally");
            var partial = HintTargetSelector.Rank(room, State, string.Empty)
                .Find(c => c.Step.stepId == "open_chain");
            Assert.That(partial.Reasons, Does.Contain("evidence_partial"));

            State.SetFlag("seen_clock");
            var ranked = HintTargetSelector.Rank(room, State, string.Empty);
            Assert.That(ranked[0].Step.stepId, Is.EqualTo("open_chain"));
            Assert.That(ranked[0].Reasons, Does.Contain("evidence_ready"));
        }

        [Test]
        public void FailedAttemptsRaisePriority()
        {
            State.SetFlag("painting_done");   // drawer open, chain open
            Assert.That(HintTargetSelector.Choose(room, State, "").stepId, Is.EqualTo("open_drawer"));
            State.AddCounter(CounterIds.Attempts("open_chain"), 3);
            Assert.That(HintTargetSelector.Choose(room, State, "").stepId, Is.EqualTo("open_chain"));
        }

        [Test]
        public void EvidenceFromAnotherRoomCountsOnlyWhenCarried()
        {
            var other = Make<RoomKnowledgeData>();
            other.roomId = "HintTestOtherRoom";
            RoomFact clock = Fact("far_clock", "seen_far_clock", false);
            other.facts.Add(clock);
            KnowledgeLibrary.Register(other);
            var game = Make<GameDefinition>();
            game.rooms.Add(room);
            game.rooms.Add(other);
            GameDefinition.Override = game;
            try
            {
                State.SetFlag("seen_far_clock");
                Assert.That(HintTargetSelector.IsEvidenceRevealed(room, State, "far_clock"), Is.False);
                clock.carryAcrossRooms = true;
                Assert.That(HintTargetSelector.IsEvidenceRevealed(room, State, "far_clock"), Is.True);
            }
            finally { GameDefinition.Override = null; }
        }

        // ------------------------------------------------------- tiers

        [Test]
        public void TierTextFallsBackToLessRevealingWording()
        {
            PuzzleStep step = room.steps[0];
            step.nudgeHint = string.Empty;
            step.solutionHint = string.Empty;
            Assert.That(step.HintForTier(HintTier.Nudge), Is.EqualTo(step.vagueHint));
            Assert.That(step.HintForTier(HintTier.Solution), Is.EqualTo(step.explicitHint));
            step.explicitHint = string.Empty;
            Assert.That(step.HintForTier(HintTier.Method), Is.EqualTo(step.normalHint));
        }

        [Test]
        public void RelationshipSetsTheCap()
        {
            State.SetRelationship(npc.npcId, 30);
            Assert.That(Offer().MaxTier, Is.EqualTo(HintTier.Direction));
            State.SetRelationship(npc.npcId, 60);
            Assert.That(Offer().MaxTier, Is.EqualTo(HintTier.Method));
            State.SetRelationship(npc.npcId, 80);
            Assert.That(Offer().MaxTier, Is.EqualTo(HintTier.Solution));
        }

        [Test]
        public void ToneCapStillApplies()
        {
            npc.tones.Add(new RelationshipTone { upTo = 100, maxHintLevel = HintLevel.Normal });
            State.SetRelationship(npc.npcId, 90);
            Assert.That(Offer().MaxTier, Is.EqualTo(HintTier.Link));
            npc.tones[0].maxHintLevel = HintLevel.None;
            Assert.That(Offer().MaxTier, Is.Null);
            Assert.That(Offer().BlockedReason, Is.EqualTo("refuses"));
        }

        [Test]
        public void FearOverridesRelationship()
        {
            npc.emotionHintCaps.Add(new EmotionHintCap { emotionId = "fear", above = 70f, maxTier = HintTier.Nudge });
            State.SetRelationship(npc.npcId, 95);
            State.SetNpcEmotion(npc.npcId, "fear", 80f);
            Assert.That(Offer().MaxTier, Is.EqualTo(HintTier.Nudge));
            State.SetNpcEmotion(npc.npcId, "fear", 40f);
            Assert.That(Offer().MaxTier, Is.EqualTo(HintTier.Solution));
        }

        [Test]
        public void GatekeeperOffersNothing()
        {
            npc.givesHints = false;
            State.SetRelationship(npc.npcId, 100);
            Assert.That(Offer().MaxTier, Is.Null);
            Assert.That(Offer().Allows(HintTier.Nudge), Is.False);
        }

        [Test]
        public void PricesDiscountAndFreeRepeat()
        {
            State.SetRelationship(npc.npcId, 60);
            Assert.That(Offer().CostByTier, Is.EqualTo(new[] { 0, 1, 2, 3, 5 }));
            State.SetRelationship(npc.npcId, 80);
            Assert.That(Offer().CostByTier, Is.EqualTo(new[] { 0, 0, 1, 2, 4 }));

            HintTierPolicy.RecordGiven(State, room, room.steps[0], HintTier.Link);
            Assert.That(Offer().CostByTier, Is.EqualTo(new[] { 0, 0, 0, 2, 4 }),
                "tiers already given are free to read again");
            HintTierPolicy.RecordGiven(State, room, room.steps[0], HintTier.Nudge);
            Assert.That(State.GetCounter(CounterIds.HintTierGiven(RoomId, "inspect_painting")), Is.EqualTo(3),
                "recording a lower tier never lowers what was given");
        }

        // ------------------------------------------------------- context

        [Test]
        public void RequestUsesChosenStepAndTier()
        {
            State.SetRelationship(npc.npcId, 80);
            var context = NpcKnowledgeContextBuilder.Build(npc.npcId, RoomId, State, false,
                new HintRequest { Tier = HintTier.Method, Message = "โซ่" });
            Assert.That(context.PlayerAskedForHint, Is.True);
            Assert.That(context.HintTarget.stepId, Is.EqualTo("open_chain"));
            Assert.That(context.RequestedTier, Is.EqualTo(HintTier.Method));
            Assert.That(context.DeterministicHint, Is.EqualTo(room.steps[2].explicitHint));
            Assert.That(context.AllowedHintLevel, Is.EqualTo(HintLevel.Explicit));
            Assert.That(context.HintCost, Is.EqualTo(2));
            Assert.That(NpcReplyPolicy.HintReply(context).hintId,
                Is.EqualTo("hint." + RoomId + ".open_chain." + npc.npcId + ".T3"));
        }

        [Test]
        public void RequestAboveCapGivesNoHint()
        {
            State.SetRelationship(npc.npcId, 30);
            var context = NpcKnowledgeContextBuilder.Build(npc.npcId, RoomId, State, false,
                new HintRequest { Tier = HintTier.Solution });
            Assert.That(context.RequestedTier, Is.Null);
            Assert.That(context.DeterministicHint, Is.Empty);
            Assert.That(context.HintBlockedReason, Is.EqualTo("above_cap"));
            Assert.That(NpcReplyPolicy.HintReply(context).hintId, Is.Null, "nothing to charge for");
        }

        [Test]
        public void LegacyBuildIsUnchangedForTheRealRoom01()
        {
            State.SetCurrentScene("Room01");
            var legacy = NpcKnowledgeContextBuilder.Build("Alice", "Room01", State, true);
            var explicitNull = NpcKnowledgeContextBuilder.Build("Alice", "Room01", State, true, null);
            Assert.That(legacy.CurrentStep.stepId, Is.EqualTo("inspect_painting"));
            Assert.That(explicitNull.CurrentStep.stepId, Is.EqualTo(legacy.CurrentStep.stepId));
            Assert.That(explicitNull.DeterministicHint, Is.EqualTo(legacy.DeterministicHint));
            Assert.That(explicitNull.AllowedHintLevel, Is.EqualTo(legacy.AllowedHintLevel));
            Assert.That(legacy.HintTarget, Is.Null);
            Assert.That(NpcReplyPolicy.HintReply(legacy).hintId,
                Does.EndWith("." + legacy.AllowedHintLevel), "legacy hint ids keep their format");
        }

        // ------------------------------------------------------- counters

        [Test]
        public void CountersClampAndSurviveSnapshots()
        {
            State.AddCounter("x", 5);
            State.AddCounter("x", -9);
            Assert.That(State.GetCounter("x"), Is.EqualTo(0));
            State.AddCounter(CounterIds.HintTokens, int.MaxValue);
            Assert.That(State.GetCounter(CounterIds.HintTokens), Is.EqualTo(GameState.MaxCounterValue));
            State.SetCounter(CounterIds.LoopCount, 2);

            StateSnapshot snapshot = State.CreateSnapshot();
            State.ResetState();
            Assert.That(State.GetCounter(CounterIds.LoopCount), Is.EqualTo(0), "new game clears counters");
            string error;
            Assert.That(State.TryRestoreSnapshot(snapshot, out error), Is.True, error);
            Assert.That(State.GetCounter(CounterIds.LoopCount), Is.EqualTo(2));
        }

        [Test]
        public void InvalidCountersAreRejected()
        {
            var negative = new StateSnapshot { CurrentSceneId = "Room01" };
            negative.Counters.Add(new CounterSnapshot { Id = "a", Value = -1 });
            var duplicate = new StateSnapshot { CurrentSceneId = "Room01" };
            duplicate.Counters.Add(new CounterSnapshot { Id = "a", Value = 1 });
            duplicate.Counters.Add(new CounterSnapshot { Id = "a", Value = 2 });
            string error;
            Assert.That(State.TryRestoreSnapshot(negative, out error), Is.False);
            Assert.That(State.TryRestoreSnapshot(duplicate, out error), Is.False);
        }

        [Test]
        public void SaveFromBeforeCountersLoads()
        {
            State.SetCounter("stale", 4);
            var old = JsonUtility.FromJson<StateSnapshot>(
                "{\"CurrentSceneId\":\"Room01\",\"Flags\":[\"found_note\"]}");
            string error;
            Assert.That(State.TryRestoreSnapshot(old, out error), Is.True, error);
            Assert.That(State.HasFlag("found_note"), Is.True);
            Assert.That(State.GetCounter("stale"), Is.EqualTo(0));
        }

        [Test]
        public void WrongAnswerCountsAsAnAttempt()
        {
            var puzzle = Make<InputPuzzleData>();
            puzzle.puzzleId = "chain"; puzzle.numeric = true; puzzle.solvedFlag = "chain_done";
            puzzle.acceptedAnswers.Add("703");
            var data = Make<InteractionData>();
            data.interactionId = "open_chain";
            data.inputPuzzle = puzzle;
            var host = new GameObject("HintAttemptTest");
            created.Add(host);
            var system = host.AddComponent<InteractionSystem>();
            string response;

            Assert.That(system.TryExecute(data, out response, "1951"), Is.False);
            Assert.That(system.TryExecute(data, out response, "4592"), Is.False);
            Assert.That(State.GetCounter(CounterIds.Attempts("open_chain")), Is.EqualTo(2));
            Assert.That(system.TryExecute(data, out response, "703"), Is.True);
            Assert.That(system.TryExecute(data, out response, "000"), Is.False);
            Assert.That(State.GetCounter(CounterIds.Attempts("open_chain")), Is.EqualTo(2),
                "answers after solving are not new attempts");
        }

        // ------------------------------------------------------- helpers

        private HintOffer Offer()
        {
            return HintTierPolicy.Offer(npc, State, room, room.steps[0]);
        }

        private T Make<T>() where T : ScriptableObject
        {
            var item = ScriptableObject.CreateInstance<T>();
            created.Add(item);
            return item;
        }

        private static ConditionRule Flag(string id)
        {
            return new ConditionRule { type = ConditionType.HasFlag, targetId = id };
        }

        private static RoomFact Fact(string id, string flag, bool carry)
        {
            return new RoomFact { factId = id, statement = id + " statement", carryAcrossRooms = carry,
                revealedWhen = new List<ConditionRule> { Flag(flag) } };
        }

        private static PuzzleStep Step(string id, string branch, string availableFlag, string doneFlag,
            string[] topics, string[] evidence, string interactionId = null)
        {
            var step = new PuzzleStep
            {
                stepId = id, branchId = branch, interactionId = interactionId,
                nudgeHint = id + " nudge", vagueHint = id + " vague", normalHint = id + " normal",
                explicitHint = id + " explicit", solutionHint = id + " solution",
                completedWhen = new List<ConditionRule> { Flag(doneFlag) },
            };
            if (availableFlag != null) step.availableWhen.Add(Flag(availableFlag));
            step.topicTerms.AddRange(topics);
            if (evidence != null) step.requiredEvidence.AddRange(evidence);
            return step;
        }
    }
}
