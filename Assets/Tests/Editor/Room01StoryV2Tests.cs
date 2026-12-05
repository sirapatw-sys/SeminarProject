using System;
using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Story v2 phase 4: Room01's chain line, the context-hint demo table in
    /// docs/STORY_BIBLE_TH.md (one test per row), and Alice's brother secret.
    /// </summary>
    public class Room01StoryV2Tests : GameStateFixture
    {
        private GameObject host;
        private InteractionSystem system;

        [SetUp]
        public void CreateSystem()
        {
            State.SetCurrentScene("Room01");
            host = new GameObject("Room01StoryV2Interactions");
            system = host.AddComponent<InteractionSystem>();
        }

        [TearDown]
        public void DestroySystem()
        {
            if (host != null) UnityEngine.Object.DestroyImmediate(host);
        }

        private static InteractionData Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<InteractionData>("Assets/Data/Interactions/" + name + "_Data.asset");
        }

        private bool Run(string name, string answer = null)
        {
            string response;
            return system.TryExecute(Load(name), out response, answer);
        }

        private NpcKnowledgeContext Ask(HintTier tier, string message)
        {
            return NpcKnowledgeContextBuilder.Build("Alice", "Room01", State, true,
                new HintRequest { Tier = tier, Message = message });
        }

        private void ReadyForTheChain()
        {
            Assert.That(Run("DoorChain"), Is.True);
            Assert.That(Run("TallyMarks"), Is.True);
            Assert.That(Run("WallClock"), Is.True);
        }

        // ------------------------------------------------------------ the chain

        [Test]
        public void TheDoorNeedsBothTheKeyAndTheChain()
        {
            State.AddItem("key");
            Assert.That(InteractionSystem.CanExecute(Load("Door"), State, out _), Is.False);
            ReadyForTheChain();
            Assert.That(Run("DoorChainLock", "703"), Is.True);
            Assert.That(State.HasFlag("door_chain_open"), Is.True);
            int before = HintWallet.Balance(State);
            Assert.That(Run("Door"), Is.True);
            Assert.That(HintWallet.Balance(State), Is.EqualTo(before + 2), "finishing Room01 grants 2 tokens");
        }

        [Test]
        public void TallyMarksMeanNothingBeforeThePlaque()
        {
            Assert.That(Run("TallyMarks"), Is.False);
            Assert.That(Run("DoorChain"), Is.True);
            Assert.That(Run("TallyMarks"), Is.True);
            Assert.That(State.HasFlag("counted_tally"), Is.True);
        }

        [Test]
        public void TheDecoyYearIsWrongAndCounted()
        {
            ReadyForTheChain();
            Assert.That(Run("DoorChainLock", "1951"), Is.False);
            Assert.That(Run("DoorChainLock", "4592"), Is.False);
            Assert.That(State.HasFlag("door_chain_open"), Is.False);
            Assert.That(State.GetCounter(CounterIds.Attempts("open_door_chain")), Is.EqualTo(2));
        }

        [Test]
        public void SideEvidenceIsKeptForLaterRooms()
        {
            Assert.That(Run("SideboardPhoto"), Is.True);
            Assert.That(Run("FloorPapers"), Is.True);
            RoomKnowledgeData room = KnowledgeLibrary.GetRoom("Room01");
            foreach (string id in new[] { "painting_arrow", "door_tally", "wall_clock_three", "family_photo", "floor_papers_1951" })
                Assert.That(room.FindFact(id).carryAcrossRooms, Is.True, id);
            Assert.That(room.FindFact("family_photo").IsRevealed(State), Is.True);
            Assert.That(room.FindFact("floor_papers_1951").IsRevealed(State), Is.True);
            Assert.That(room.FindFact("door_chain_code").protectedTerms, Does.Contain("703"));
        }

        // ------------------------------------------------- demo table (5 rows)

        [Test]
        public void Demo1_NothingDoneStartsWithThePainting()
        {
            State.SetRelationship("Alice", 50);
            var context = Ask(HintTier.Nudge, "ทำไงต่อ");
            Assert.That(context.HintTarget.stepId, Is.EqualTo("inspect_painting"));
            Assert.That(context.DeterministicHint, Is.EqualTo(context.HintTarget.nudgeHint));
        }

        [Test]
        public void Demo2_WrongDrawerCodesPointAtTheDrawer()
        {
            State.SetRelationship("Alice", 50);
            Assert.That(Run("Painting"), Is.True);
            Assert.That(Run("Desk"), Is.True);
            for (int i = 0; i < 3; i++) Assert.That(Run("Drawer", "2954"), Is.False);
            var context = Ask(HintTier.Direction, "ทำไงต่อ");
            Assert.That(context.HintTarget.stepId, Is.EqualTo("open_drawer"));
            Assert.That(context.HintReasons, Does.Contain("failed_attempts"));
        }

        [Test]
        public void Demo3_EvidenceHeldButWrongCodeGetsALinkHint()
        {
            State.SetRelationship("Alice", 50);
            ReadyForTheChain();
            Assert.That(Run("DoorChainLock", "1951"), Is.False);
            var context = Ask(HintTier.Link, "ทำไงต่อ");
            Assert.That(context.HintTarget.stepId, Is.EqualTo("open_door_chain"));
            Assert.That(context.HintReasons, Does.Contain("evidence_ready"));
            Assert.That(context.RequestedTier, Is.EqualTo(HintTier.Link));
            Assert.That(context.DeterministicHint, Does.Contain("จำนวนคืน"));
            Assert.That(context.DeterministicHint, Does.Not.Contain("703"));
        }

        [Test]
        public void Demo4_AskingAboutTheClockHintsTheClock()
        {
            State.SetRelationship("Alice", 50);
            var context = Ask(HintTier.Direction, "นาฬิกามีอะไรไหม");
            Assert.That(context.HintTarget.stepId, Is.EqualTo("read_wall_clock"));
            Assert.That(context.HintReasons, Does.Contain("topic"));
        }

        [Test]
        public void Demo5_LowRelationshipRefusesTheMethodTier()
        {
            State.SetRelationship("Alice", 30);
            var context = Ask(HintTier.Method, "ทำไงต่อ");
            Assert.That(context.RequestedTier, Is.Null);
            Assert.That(context.HintBlockedReason, Is.EqualTo("above_cap"));
            var offer = HintTierPolicy.OfferFor("Alice", "Room01", State, "ทำไงต่อ", out _);
            Assert.That(offer.MaxTier, Is.EqualTo(HintTier.Direction));
        }

        // ------------------------------------------------------------ answers

        [TestCase("703")]
        [TestCase("4592")]
        public void AiFrameCannotSayAnAnswerBelowTheSolutionTier(string answer)
        {
            State.SetRelationship("Alice", 50);
            Assert.That(Run("Painting"), Is.True);
            Assert.That(Run("Desk"), Is.True);
            ReadyForTheChain();
            var context = Ask(HintTier.Link, "โซ่");
            Assert.That(context.RequestedTier, Is.EqualTo(HintTier.Link));
            GeneratedChatReply grounded; string reason;
            Assert.That(NpcReplyPolicy.TryGroundReply(context, new GeneratedChatReply
            { reply = "ลอง " + answer + " ดูสิ " + NpcReplyPolicy.HintToken, referencedFactIds = Array.Empty<string>() },
                out grounded, out reason), Is.False);
            Assert.That(NpcReplyPolicy.TryGroundReply(context, new GeneratedChatReply
            { reply = "...ฟังนะ " + NpcReplyPolicy.HintToken, referencedFactIds = Array.Empty<string>() },
                out grounded, out reason), Is.True, reason);
            Assert.That(grounded.reply, Does.Not.Contain(answer));
        }

        [Test]
        public void TheSolutionTierGivesTheChainCode()
        {
            State.SetRelationship("Alice", 80);
            ReadyForTheChain();
            var context = Ask(HintTier.Solution, "โซ่");
            Assert.That(context.HintTarget.stepId, Is.EqualTo("open_door_chain"));
            Assert.That(context.DeterministicHint, Does.Contain("703"));
        }

        // ------------------------------------------------------- Alice's brother

        [Test]
        public void ThePhotoUnlocksTheBrotherSecretForAFriend()
        {
            State.SetRelationship("Alice", 45);
            Assert.That(Build("Alice", "Room01", false).LockedSecrets.Any(f => f.factId == "alice_brother"), Is.True);
            Assert.That(Run("SideboardPhoto"), Is.True);
            EvidenceShareResult result;
            Assert.That(EvidenceSharing.TryShare(State, "Alice", "family_photo", out result), Is.True);
            Assert.That(State.HasFlag("alice_brother_unlocked"), Is.True);
            Assert.That(Build("Alice", "Room01", false).ShareablePersonalFacts.Any(f => f.factId == "alice_brother"), Is.True);
        }

        [Test]
        public void ThePhotoAloneIsNotEnoughWhenAliceIsCold()
        {
            State.SetRelationship("Alice", 30);
            Assert.That(Run("SideboardPhoto"), Is.True);
            EvidenceShareResult result;
            Assert.That(EvidenceSharing.TryShare(State, "Alice", "family_photo", out result), Is.True);
            Assert.That(State.HasFlag("alice_brother_unlocked"), Is.False);
        }

        [Test]
        public void TheBrotherEventIsTheOtherWayIn()
        {
            var data = AssetDatabase.LoadAssetAtPath<MiniEventData>("Assets/Data/Events/Alice_Brother_Event.asset");
            Assert.That(data, Is.Not.Null);
            State.SetRelationship("Alice", 59);
            Assert.That(ConditionRule.AllHold(data.conditions, State), Is.False);
            State.SetRelationship("Alice", 60);
            Assert.That(ConditionRule.AllHold(data.conditions, State), Is.True);
            foreach (var choice in data.dialogue.choices)
                Assert.That(choice.actions.Any(a => a.type == ActionType.SetFlag && a.targetId == "alice_brother_unlocked"),
                    Is.True, choice.optionText);
            State.SetFlag("alice_brother_unlocked");
            Assert.That(ConditionRule.AllHold(data.conditions, State), Is.False, "not again once unlocked");
        }
    }
}
