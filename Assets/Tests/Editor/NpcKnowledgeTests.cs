using System.Collections.Generic;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// The P0 guarantees from the handoff doc: an NPC may never state a fact
    /// the player has not uncovered, may never skip a step of the ladder, and
    /// a gatekeeper may never hint at all.
    /// </summary>
    public class NpcKnowledgeTests : GameStateFixture
    {
        // ------------------------------------------------------------ assets

        [Test]
        public void AuthoredRoomsAndNpcsLoadFromResources()
        {
            foreach (string roomId in new[] { "Room01", "Room02", "Room03", "Room04" })
            {
                Assert.That(KnowledgeLibrary.GetRoom(roomId), Is.Not.Null, roomId);
            }

            foreach (string npcId in new[] { "Alice", "Sena", "Rina", "Stelle" })
            {
                Assert.That(KnowledgeLibrary.GetNpc(npcId), Is.Not.Null, npcId);
            }
        }

        [Test]
        public void EveryStepHintReferencesAnAuthoredWording()
        {
            foreach (string roomId in new[] { "Room01", "Room02", "Room03", "Room04" })
            {
                RoomKnowledgeData room = KnowledgeLibrary.GetRoom(roomId);
                foreach (PuzzleStep step in room.steps)
                {
                    Assert.That(step.HintFor(HintLevel.Vague), Is.Not.Empty,
                                roomId + "/" + step.stepId + " has no vague hint");
                    Assert.That(step.HintFor(HintLevel.Explicit), Is.Not.Empty,
                                roomId + "/" + step.stepId + " has no explicit hint");
                }
            }
        }

        // ------------------------------------------------------------ Room01

        [Test]
        public void BeforeInspectingThePaintingAliceCannotMentionTheNote()
        {
            NpcKnowledgeContext ctx = Build("Alice", "Room01");

            Assert.That(ctx.CanReference("painting_arrow"), Is.False);
            Assert.That(ctx.CanReference("desk_note"), Is.False);
            Assert.That(ctx.CanReference("drawer_code"), Is.False);
            Assert.That(ctx.CurrentStep.stepId, Is.EqualTo("inspect_painting"));
        }

        [Test]
        public void AfterInspectingAndSharingThePaintingAliceMayMentionTheArrowOnly()
        {
            GameState.Instance.SetFlag("inspected_painting");
            Assert.That(Build("Alice", "Room01").CanReference("painting_arrow"), Is.False,
                "Discovering evidence does not automatically tell Alice.");
            EvidenceShareResult shared;
            Assert.That(EvidenceSharing.TryShare(State, "Alice", "painting_arrow", out shared), Is.True);
            NpcKnowledgeContext ctx = Build("Alice", "Room01");

            Assert.That(ctx.CanReference("painting_arrow"), Is.True);
            Assert.That(ctx.CanReference("drawer_code"), Is.False,
                        "the code is still two steps away");
            Assert.That(ctx.CurrentStep.stepId, Is.EqualTo("search_desk"));
        }

        [Test]
        public void TheDrawerCodeStaysSecretUntilTheNoteIsFound()
        {
            GameState.Instance.SetFlag("inspected_painting");
            Assert.That(Build("Alice", "Room01").CanReference("drawer_code"),
                        Is.False);

            GameState.Instance.SetFlag("found_note");
            NpcKnowledgeContext ctx = Build("Alice", "Room01");

            Assert.That(ctx.CanReference("drawer_code"), Is.False,
                "Puzzle answers are rendered only through the authored hint policy, not model facts.");
            Assert.That(ctx.CurrentStep.stepId, Is.EqualTo("open_drawer"));
            Assert.That(ctx.DeterministicHint, Is.Not.Empty);
        }

        [Test]
        public void Room01LadderWalksInOrder()
        {
            GameState state = GameState.Instance;
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("inspect_painting"));

            state.SetFlag("inspected_painting");
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("search_desk"));

            state.SetFlag("found_note");
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("open_drawer"));

            state.AddItem("key");
            // Story v2: the door also has a code chain (line B).
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("inspect_door_chain"));

            state.SetFlag("saw_door_chain");
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("count_tally"));

            state.SetFlag("counted_tally");
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("read_wall_clock"));

            state.SetFlag("inspected_wall_clock");
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("open_door_chain"));

            state.SetFlag("door_chain_open");
            Assert.That(Build("Alice", "Room01").CurrentStep.stepId,
                        Is.EqualTo("unlock_door"));

            state.SetFlag("door_unlocked");
            Assert.That(Build("Alice", "Room01").CurrentStep, Is.Null);
        }

        // ------------------------------------------------------------ Room02

        [Test]
        public void Room02LadderWalksInOrder()
        {
            GameState state = GameState.Instance;
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("meet_sena"));

            state.SetFlag("sena_wants_tome");
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("read_ledger"));

            state.SetFlag("read_ledger");
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("take_tome"));

            state.SetFlag("found_tome");
            state.AddItem("tome");
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("give_offering"));

            state.SetFlag("sena_offering_given");
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("answer_riddle"));

            state.SetFlag("sena_passed");
            // Story v2 line B: the clockwork panel, set with the Room01 clock.
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("read_clockwork"));

            state.SetFlag("inspected_clockwork");
            state.SetFlag("inspected_wall_clock");   // wall_clock_three from Room01
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("set_clockwork"));

            state.SetFlag("clockwork_set");
            Assert.That(Build("Alice", "Room02").CurrentStep.stepId,
                        Is.EqualTo("open_gate"));
        }

        [Test]
        public void AliceNeverLeaksTheRiddleAnswerBeforeSenaAsksIt()
        {
            GameState.Instance.SetFlag("sena_wants_tome");
            GameState.Instance.SetFlag("read_ledger");
            NpcKnowledgeContext ctx = Build("Alice", "Room02");

            Assert.That(ctx.CanReference("riddle_answer"), Is.False);
            Assert.That(ctx.DeterministicHint, Does.Not.Contain("พรุ่งนี้"));
            Assert.That(ctx.DeterministicHint, Does.Not.Contain("Tomorrow"));
        }

        [Test]
        public void TheShelfNumberIsUnknownUntilTheLedgerIsRead()
        {
            GameState.Instance.SetFlag("sena_wants_tome");
            Assert.That(Build("Alice", "Room02").CanReference("tome_shelf_number"),
                        Is.False);

            GameState.Instance.SetFlag("read_ledger");
            Assert.That(Build("Alice", "Room02").CanReference("tome_shelf_number"),
                        Is.True);
        }

        // ------------------------------------------------------------ Sena

        [Test]
        public void SenaNeverHintsEvenAtMaximumRelationship()
        {
            GameState.Instance.ChangeRelationship("Sena", 100);
            GameState.Instance.SetFlag("sena_offering_given");

            NpcKnowledgeContext ctx = Build("Sena", "Room02");

            Assert.That(ctx.AllowedHintLevel, Is.EqualTo(HintLevel.None));
            Assert.That(ctx.DeterministicHint, Is.Empty);
            Assert.That(NpcKnowledgeContextBuilder.BuildOfflineReply(ctx),
                        Is.EqualTo(KnowledgeLibrary.GetNpc("Sena").refuseHintLine));
        }

        [Test]
        public void SenaMayNotRevealWhereTheTomeIsShelved()
        {
            GameState.Instance.SetFlag("sena_wants_tome");
            GameState.Instance.SetFlag("read_ledger");
            NpcKnowledgeContext ctx = Build("Sena", "Room02");

            Assert.That(ctx.CanReference("tome_shelf_number"), Is.False,
                        "the shelf number is on Sena's forbidden list");
            Assert.That(ctx.CanReference("sena_demand"), Is.True);
        }

        // ------------------------------------------------------------ guards

        [Test]
        public void NoHintIsOfferedWhenThePlayerDidNotAskForOne()
        {
            NpcKnowledgeContext ctx = Build("Alice", "Room01", askedForHint: false);

            Assert.That(ctx.AllowedHintLevel, Is.EqualTo(HintLevel.None));
            Assert.That(NpcKnowledgeContextBuilder.BuildOfflineReply(ctx),
                        Is.Empty);
        }

        [Test]
        public void RepliesCitingUnknownFactsAreRejected()
        {
            NpcKnowledgeContext ctx = Build("Alice", "Room01");
            string offending;

            Assert.That(ctx.ValidateReferences(
                new List<string> { "drawer_code" }, out offending), Is.False);
            Assert.That(offending, Is.EqualTo("drawer_code"));

            Assert.That(ctx.ValidateReferences(
                new List<string> { "door_locked" }, out offending), Is.True);
            Assert.That(ctx.ValidateReferences(null, out offending), Is.True);
        }

        [Test]
        public void InventedFactIdsAreRejected()
        {
            NpcKnowledgeContext ctx = Build("Alice", "Room01");
            string offending;

            Assert.That(ctx.ValidateReferences(
                new List<string> { "secret_trapdoor" }, out offending), Is.False);
            Assert.That(offending, Is.EqualTo("secret_trapdoor"));
        }

        [Test]
        public void UnauthoredRoomsFallBackToAnEmptyContext()
        {
            NpcKnowledgeContext ctx = Build("Alice", "Room99");

            Assert.That(ctx.HasData, Is.False);
            Assert.That(ctx.HasProfile, Is.True,
                        "the NPC's own profile still applies in an unauthored room");
            Assert.That(NpcKnowledgeContextBuilder.BuildOfflineReply(ctx),
                        Is.Empty);
        }

        // ------------------------------------------------------------ Room03

        [Test]
        public void Room03LadderWalksInOrder()
        {
            GameState state = State;
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("read_mirror"));

            state.SetFlag("saw_mirror_message");
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("inspect_music_box"));

            state.SetFlag("music_box_needs_key");
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("search_fireplace"));

            state.SetFlag("found_winding_key");
            state.AddItem("winding_key");
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("wind_music_box"));

            // Story v2: the first wind stalls mid-song and keeps the key.
            state.SetFlag("ghost_lullaby_played");
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("open_toy_chest"));

            state.SetFlag("opened_toy_chest");
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("ask_stelle_verse"));

            state.SetFlag("stelle_sang_verse");
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("finish_lullaby"));

            state.SetFlag("lullaby_finished");
            state.SetFlag("room03_door_unlocked"); // MusicBoxFinish_R3_Data sets both flags.
            Assert.That(Build("Rina", "Room03").CurrentStep.stepId,
                        Is.EqualTo("open_exit"));

            state.SetFlag("room03_exit_opened");
            Assert.That(Build("Rina", "Room03").CurrentStep, Is.Null);
        }

        [Test]
        public void EveryoneInRoom03KnowsTheLullabyIsStillPlaying()
        {
            // The music box keeps playing once wound. A note that only said
            // "the ghost calmed after the box played" let Alice's AI decide
            // the music had stopped and the room was quiet.
            State.SetFlag("room03_entered");
            State.SetFlag("ghost_lullaby_played");
            State.SetFlag("lullaby_finished");   // story v2: calm once the song plays to the end
            foreach (string npcId in new[] { "Alice", "Rina", "Stelle" })
            {
                string notes = string.Join(" ", Build(npcId, "Room03").ActiveNotes);
                Assert.That(notes, Does.Contain("ยังเล่นอยู่"), npcId);
                Assert.That(notes, Does.Contain("ห้ามพูดว่าเพลงหยุด"), npcId);
            }
        }

        [Test]
        public void TheKeyInTheAshesStaysHiddenUntilItIsFound()
        {
            State.SetFlag("saw_mirror_message");
            State.SetFlag("music_box_needs_key");
            NpcKnowledgeContext ctx = Build("Rina", "Room03");

            Assert.That(ctx.CanReference("music_box_missing_key"), Is.True);
            Assert.That(ctx.CanReference("key_in_ashes"), Is.False,
                        "the soot points at the fireplace; the key itself is found, not told");
            Assert.That(ctx.DeterministicHint, Is.Not.Empty);
        }

        [Test]
        public void StelleGivesNoHintWhileSheIsStillShy()
        {
            NpcKnowledgeContext shy = Build("Stelle", "Room03");
            Assert.That(shy.AllowedHintLevel, Is.EqualTo(HintLevel.None));

            State.ChangeRelationship("Stelle", 25);   // 35 -> 60
            NpcKnowledgeContext friend = Build("Stelle", "Room03");
            Assert.That(friend.AllowedHintLevel, Is.EqualTo(HintLevel.Vague));
        }

        [Test]
        public void EveryoneInRoom03KnowsTheRoomIsHaunted()
        {
            foreach (string npcId in new[] { "Alice", "Rina", "Stelle" })
            {
                State.SetFlag("room03_entered");
                NpcKnowledgeContext ctx = Build(npcId, "Room03", askedForHint: false);
                Assert.That(ctx.CanReference("parlor_cold"), Is.True, npcId);
            }
        }
    }
}
