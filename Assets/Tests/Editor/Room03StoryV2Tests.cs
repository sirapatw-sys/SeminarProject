using System.Collections.Generic;
using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Story v2 phase 6: the lullaby stalls on the first wind, Stelle sings the
    /// missing verse only when calm or close, and the room has no dead end.
    /// </summary>
    public class Room03StoryV2Tests : GameStateFixture
    {
        private GameObject host;
        private InteractionSystem system;

        [SetUp]
        public void CreateSystem()
        {
            State.SetCurrentScene("Room03");
            host = new GameObject("Room03StoryV2Interactions");
            system = host.AddComponent<InteractionSystem>();
        }

        [TearDown]
        public void DestroySystem()
        {
            if (host != null) Object.DestroyImmediate(host);
        }

        private static InteractionData Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<InteractionData>("Assets/Data/Interactions/" + name + ".asset");
        }

        private bool Run(string name)
        {
            string response;
            return system.TryExecute(Load(name), out response);
        }

        private void WindOnce()
        {
            State.SetFlag("saw_mirror_message");
            Assert.That(Run("MusicBox_R3_Data"), Is.True);
            State.SetFlag("found_winding_key"); State.AddItem("winding_key");
            Assert.That(Run("MusicBoxWind_R3_Data"), Is.True);
            Assert.That(Run("ToyChest_R3_Data"), Is.True);
        }

        private bool ShowSheetToStelle()
        {
            EvidenceShareResult result;
            Assert.That(EvidenceSharing.TryShare(State, "Stelle", "torn_lullaby", out result), Is.True);
            return State.HasFlag("stelle_sang_verse");
        }

        [Test]
        public void TheFirstWindStallsAndKeepsTheKey()
        {
            WindOnce();
            Assert.That(State.HasFlag("ghost_lullaby_played"), Is.True);
            Assert.That(State.HasFlag("lullaby_stalled"), Is.True);
            Assert.That(State.HasFlag("room03_door_unlocked"), Is.False);
            Assert.That(State.HasItem("winding_key"), Is.True, "Room04 still needs it");
            Assert.That(Load("MusicBoxWind_R3_Data").successClip, Is.Not.Null);
            Assert.That(Load("MusicBoxWind_R3_Data").successClip, Is.Not.EqualTo(Load("MusicBoxFinish_R3_Data").successClip),
                "the first wind plays the stalled cut, the finish plays the whole song");
        }

        [Test]
        public void AScaredStrangerWillNotSing()
        {
            WindOnce();
            State.SetRelationship("Stelle", 35);
            State.SetNpcEmotion("Stelle", "fear", 80f);
            Assert.That(ShowSheetToStelle(), Is.False);
        }

        [Test]
        public void ShowingTheSheetAgainAfterCalmingHerWorks()
        {
            WindOnce();
            State.SetRelationship("Stelle", 35);
            State.SetNpcEmotion("Stelle", "fear", 80f);
            Assert.That(ShowSheetToStelle(), Is.False);
            var quarrel = AssetDatabase.LoadAssetAtPath<DialogueData>("Assets/Data/Dialogue/Room03_Quarrel.asset");
            foreach (ActionCommand action in quarrel.choices[1].actions) action.Execute(State);   // mediate
            Assert.That(State.GetNpcEmotion("Stelle", "fear"), Is.EqualTo(50f));
            Assert.That(ShowSheetToStelle(), Is.True, "the calm reaction runs even though the sheet was shown before");
        }

        [Test]
        public void TheLullabyReactionIsAFaceNotATagEverywhereItIsKept()
        {
            // PR #9 playtest: "[Stelle:cry]" showed as text. The tag becomes
            // the face; the screen, journal and conversation log get clean text.
            WindOnce();
            State.SetRelationship("Stelle", 55);
            EvidenceShareResult result;
            Assert.That(EvidenceSharing.TryShare(State, "Stelle", "torn_lullaby", out result), Is.True);
            Assert.That(result.Emotion, Is.EqualTo("cry"));
            Assert.That(result.Reply, Does.Not.Contain("[Stelle"));
            Assert.That(result.Reply, Does.Contain("แม่เคยร้องให้สเตลฟัง"));
            Assert.That(State.GetJournal().Any(e => e.Text != null && e.Text.Contains("[Stelle")), Is.False);
            Assert.That(State.GetConversationLog("Stelle").Any(t => t.Text != null && t.Text.Contains("[Stelle")), Is.False);
        }

        [Test]
        public void ACloseFriendSingsWithoutBeingCalmed()
        {
            WindOnce();
            State.SetRelationship("Stelle", 55);
            State.SetNpcEmotion("Stelle", "fear", 80f);
            Assert.That(ShowSheetToStelle(), Is.True);
        }

        [Test]
        public void SidingWithRinaFrightensStelle()
        {
            State.SetNpcEmotion("Stelle", "fear", 60f);
            var quarrel = AssetDatabase.LoadAssetAtPath<DialogueData>("Assets/Data/Dialogue/Room03_Quarrel.asset");
            foreach (ActionCommand action in quarrel.choices[2].actions) action.Execute(State);
            Assert.That(State.GetNpcEmotion("Stelle", "fear"), Is.EqualTo(75f));
        }

        [Test]
        public void FinishingTheSongOpensTheDoorAndHerSecret()
        {
            WindOnce();
            Assert.That(InteractionSystem.CanExecute(Load("MusicBoxFinish_R3_Data"), State, out _), Is.False);
            State.SetNpcEmotion("Stelle", "fear", 30f);
            Assert.That(ShowSheetToStelle(), Is.True);
            Assert.That(Run("MusicBoxFinish_R3_Data"), Is.True);
            Assert.That(State.HasFlag("lullaby_finished"), Is.True);
            Assert.That(State.HasFlag("room03_door_unlocked"), Is.True);
            Assert.That(Build("Stelle", "Room03", false).ShareablePersonalFacts.Any(f => f.factId == "stelle_lullaby"), Is.True);
        }

        [Test]
        public void AVeryFrightenedStelleOnlyNudges()
        {
            State.SetRelationship("Stelle", 100);
            State.SetNpcEmotion("Stelle", "fear", 80f);
            var offer = HintTierPolicy.OfferFor("Stelle", "Room03", State, "ทำไงต่อ", out _);
            Assert.That(offer.MaxTier, Is.EqualTo(HintTier.Nudge));
            Assert.That(offer.CappedByEmotion, Is.True, "fear, not closeness, locks the higher tiers");
            State.SetNpcEmotion("Stelle", "fear", 40f);
            offer = HintTierPolicy.OfferFor("Stelle", "Room03", State, "ทำไงต่อ", out _);
            Assert.That(offer.MaxTier, Is.GreaterThan(HintTier.Nudge));
            Assert.That(offer.CappedByEmotion, Is.False);
        }

        [Test]
        public void EveryReachableStateHasAnOpenStepUntilTheDoorUnlocks()
        {
            // Breadth-first over what the player can do in Room03 without paying:
            // every interaction, showing the sheet to Stelle, and calming her
            // (comfort choices, or fear easing with time).
            var names = new[] { "Mirror_R3_Data", "MusicBox_R3_Data", "Fireplace_R3_Data", "MusicBoxWind_R3_Data",
                                "ToyChest_R3_Data", "MusicBoxFinish_R3_Data", "GirlPortrait_R3_Data" };
            RoomKnowledgeData room = KnowledgeLibrary.GetRoom("Room03");
            State.SetRelationship("Stelle", 27);
            State.SetNpcEmotion("Stelle", "fear", 75f);   // the worst case: sided with Rina
            var queue = new Queue<StateSnapshot>();
            var seen = new HashSet<string>();
            queue.Enqueue(State.CreateSnapshot());
            int visited = 0;
            bool reachedDoor = false;
            while (queue.Count > 0 && visited < 400)
            {
                StateSnapshot node = queue.Dequeue();
                State.RestoreSnapshot(node);
                string key = string.Join("|", node.Flags.OrderBy(f => f)) + "#" + string.Join("|", node.Inventory.OrderBy(i => i)) +
                             "#" + State.GetNpcEmotion("Stelle", "fear");
                if (!seen.Add(key)) continue;
                visited++;
                if (State.HasFlag("room03_door_unlocked")) { reachedDoor = true; continue; }
                Assert.That(room.OpenSteps(State), Is.Not.Empty, "dead end at " + key);

                var moves = new List<System.Action>();
                foreach (string name in names) moves.Add(() => Run(name));
                moves.Add(() => { EvidenceShareResult r; EvidenceSharing.TryShare(State, "Stelle", "torn_lullaby", out r); });
                moves.Add(() => State.ChangeNpcEmotion("Stelle", "fear", -25f));
                foreach (var move in moves)
                {
                    State.RestoreSnapshot(node);
                    move();
                    queue.Enqueue(State.CreateSnapshot());
                }
            }
            Assert.That(reachedDoor, Is.True);
        }

        [Test]
        public void StellesFearIsShownWhereThePlayerTalksToHer()
        {
            // PR #9 playtest: "what is Stelle's fear and where do I see it?"
            float strongest;
            Assert.That(DialogueManager.MoodLine("Stelle", State, out strongest), Is.Empty, "nothing before Room03 sets it");
            State.SetNpcEmotion("Stelle", "fear", 60f);
            Assert.That(DialogueManager.MoodLine("Stelle", State, out strongest), Is.EqualTo("ความกลัว 60/100"));
            Assert.That(strongest, Is.EqualTo(60f));
            Assert.That(DialogueManager.MoodLine("Alice", State, out strongest), Is.Empty, "Alice has no emotion that gates her");
        }
    }
}
