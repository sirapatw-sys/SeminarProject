using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Story v2 phase 5: Room02's clockwork panel (needs the Room01 clock),
    /// the gate needing both lines, Sena refusing hints for free and her
    /// tally secret.
    /// </summary>
    public class Room02StoryV2Tests : GameStateFixture
    {
        private GameObject host;
        private InteractionSystem system;

        [SetUp]
        public void CreateSystem()
        {
            State.SetCurrentScene("Room02");
            host = new GameObject("Room02StoryV2Interactions");
            system = host.AddComponent<InteractionSystem>();
        }

        [TearDown]
        public void DestroySystem()
        {
            if (host != null) Object.DestroyImmediate(host);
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

        private void PassSena()
        {
            State.SetFlag("sena_wants_tome"); State.SetFlag("read_ledger"); State.SetFlag("found_tome");
            State.SetFlag("sena_offering_given"); State.SetFlag("sena_passed");
        }

        [Test]
        public void TheGateStaysShutUntilTheClockworkIsSet()
        {
            PassSena();
            Assert.That(InteractionSystem.CanExecute(Load("DoorR2"), State, out _), Is.False);
            State.SetFlag("inspected_wall_clock");
            Assert.That(Run("ClockworkWall"), Is.True);
            Assert.That(Run("ClockworkSet", "0301"), Is.True);
            Assert.That(State.HasFlag("clockwork_set"), Is.True);
            Assert.That(InteractionSystem.CanExecute(Load("DoorR2"), State, out _), Is.True);
        }

        [Test]
        public void ThePanelNeedsTheStoppedClockFromRoom01()
        {
            Assert.That(Run("ClockworkWall"), Is.True);
            Assert.That(InteractionSystem.CanExecute(Load("ClockworkSet"), State, out _), Is.False,
                "without wall_clock_three in the case file");
            State.SetFlag("inspected_wall_clock");
            Assert.That(CaseFile.Has(State, "wall_clock_three"), Is.True);
            Assert.That(InteractionSystem.CanExecute(Load("ClockworkSet"), State, out _), Is.True);
        }

        [Test]
        public void TheStoppedTimeItselfIsWrongAndCounted()
        {
            State.SetFlag("inspected_wall_clock");
            Assert.That(Run("ClockworkWall"), Is.True);
            Assert.That(Run("ClockworkSet", "0300"), Is.False);
            Assert.That(State.GetCounter(CounterIds.Attempts("set_clockwork")), Is.EqualTo(1));
            Assert.That(State.HasFlag("clockwork_set"), Is.False);
        }

        [Test]
        public void TheGateSaysWhatIsMissingOnceSenaHasSteppedAside()
        {
            // PR #9 playtest: after Sena's riddle the gate showed no prompt at
            // all while the gears were still stopped, so it looked broken.
            var door = new GameObject("GateUnderTest").AddComponent<ObjectInteraction>();
            try
            {
                typeof(ObjectInteraction).GetField("interactionData",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(door, Load("DoorR2"));
                Assert.That(door.CanFocus, Is.False, "Sena answers E at the gate while she guards it");
                PassSena();
                Assert.That(door.CanFocus, Is.True);
                string response;
                Assert.That(InteractionSystem.CheckAvailability(Load("DoorR2"), State, out response),
                    Is.EqualTo(InteractionAvailability.Blocked));
                Assert.That(response, Does.Contain("แผงเฟือง"));
                Assert.That(response, Does.Not.Contain("เซนะ"), "Sena has already accepted the answer");
            }
            finally { Object.DestroyImmediate(door.gameObject); }
        }

        [Test]
        public void ThePanelHintsMoreEachTimeTheTimeIsWrong()
        {
            // PR #9 playtest: a player who forgot the Room01 clock was stuck here.
            State.SetFlag("inspected_wall_clock");
            Assert.That(Run("ClockworkWall"), Is.True);
            Assert.That(Load("ClockworkSet").inputPuzzle.question, Does.Contain("ห้องแรก"),
                "the keypad points back to the stopped clock");
            // "What has not come yet" alone could be any later time: both the
            // plaque and the keypad say it is the very next minute.
            Assert.That(Load("ClockworkSet").inputPuzzle.question, Does.Contain("หนึ่งนาทีถัดจาก"));
            Assert.That(Load("ClockworkWall").interactionMessage, Does.Contain("นาทีถัดไป"));
            string response;
            Assert.That(system.TryExecute(Load("ClockworkSet"), out response, "0300"), Is.False);
            Assert.That(response, Does.Contain("03:00"), "the first miss reminds the player of the Room01 clock");
            Assert.That(response, Does.Not.Contain("0301").And.Not.Contain("หนึ่งนาทีหลังตีสาม"));
            Assert.That(system.TryExecute(Load("ClockworkSet"), out response, "0259"), Is.False);
            Assert.That(response, Does.Not.Contain("หนึ่งนาทีหลังตีสาม"));
            Assert.That(system.TryExecute(Load("ClockworkSet"), out response, "0302"), Is.False);
            Assert.That(response, Does.Contain("หนึ่งนาทีหลังตีสาม"));
            Assert.That(Run("ClockworkSet", "0301"), Is.True);
        }

        [Test]
        public void TheLinkHintConnectsTheRoom01ClockWithoutTheCode()
        {
            State.SetRelationship("Alice", 50);
            State.SetFlag("inspected_wall_clock");
            Assert.That(Run("ClockworkWall"), Is.True);
            var context = NpcKnowledgeContextBuilder.Build("Alice", "Room02", State, true,
                new HintRequest { Tier = HintTier.Link, Message = "แผงเฟือง" });
            Assert.That(context.HintTarget.stepId, Is.EqualTo("set_clockwork"));
            Assert.That(context.HintReasons, Does.Contain("evidence_ready"));
            Assert.That(context.DeterministicHint, Does.Contain("ตีสาม"));
            Assert.That(context.DeterministicHint, Does.Not.Contain("0301"));
        }

        [Test]
        public void TheHintBeforeTheSolutionSaysNextMinuteWithoutTheCode()
        {
            State.SetRelationship("Alice", 100);
            State.SetFlag("inspected_wall_clock");
            Assert.That(Run("ClockworkWall"), Is.True);
            var context = NpcKnowledgeContextBuilder.Build("Alice", "Room02", State, true,
                new HintRequest { Tier = HintTier.Solution - 1, Message = "แผงเฟือง" });
            Assert.That(context.HintTarget.stepId, Is.EqualTo("set_clockwork"));
            Assert.That(context.DeterministicHint, Does.Contain("นาทีถัดไป"));
            Assert.That(context.DeterministicHint, Does.Not.Contain("0301").And.Not.Contain("03:01"));
        }

        [Test]
        public void SenaRefusesHintsAndChargesNothing()
        {
            State.SetRelationship("Sena", 100);
            var context = NpcKnowledgeContextBuilder.Build("Sena", "Room02", State, true,
                new HintRequest { Tier = HintTier.Nudge, Message = "ช่วยหน่อย" });
            Assert.That(context.RequestedTier, Is.Null);
            Assert.That(context.HintBlockedReason, Is.EqualTo("refuses"));
            Assert.That(context.HintCost, Is.EqualTo(0));
            Assert.That(NpcReplyPolicy.HintReply(context).hintId, Is.Null, "no hint id, so nothing is charged");
        }

        [Test]
        public void SenaTellsHerTallyOnlyAfterTheRiddleAndTheRoom01Marks()
        {
            State.SetFlag("saw_door_chain"); State.SetFlag("counted_tally");
            EvidenceShareResult result;
            Assert.That(EvidenceSharing.TryShare(State, "Sena", "door_tally", out result), Is.True);
            Assert.That(Build("Sena", "Room02", false).LockedSecrets.Any(f => f.factId == "sena_tally"), Is.True,
                "the riddle is not answered yet");
            PassSena();
            Assert.That(Build("Sena", "Room02", false).ShareablePersonalFacts.Any(f => f.factId == "sena_tally"), Is.True);
        }

        [Test]
        public void NewEvidenceIsKeptForLaterRooms()
        {
            RoomKnowledgeData room = KnowledgeLibrary.GetRoom("Room02");
            foreach (string id in new[] { "ledger_wells", "chest_tally", "watch_manual", "meaning_of_tomorrow" })
            {
                Assert.That(room.FindFact(id).carryAcrossRooms, Is.True, id);
                Assert.That(room.FindFact(id).canShareAsEvidence, Is.True, id);
            }
            Assert.That(room.FindFact("clockwork_code").isPuzzleAnswer, Is.True);
            Assert.That(room.FindFact("meaning_of_tomorrow").statement, Does.Not.Contain("พรุ่งนี้"),
                "the riddle answer stays protected");
        }
    }
}
