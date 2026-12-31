using System;
using System.Linq;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEditor;

namespace MysteryGame.Tests
{
    /// <summary>Story v2 phase 8: faces, gestures and tone reactions as data.</summary>
    public class ExpressionTests : GameStateFixture
    {
        private static readonly string[] Npcs = { "Alice", "Rina", "Sena", "Stelle" };
        private static readonly string[] Standard =
            { "neutral", "happy", "sad", "angry", "surprised", "thinking", "nervous", "embarrassed" };

        [Test]
        public void TheParserReadsGestureAndIntensity()
        {
            var reply = AiResponseParser.ParseReplyText(
                "{\"reply\":\"...อืม\",\"relationshipDelta\":0,\"referencedFactIds\":[],\"emotion\":\"happy\"," +
                "\"gesture\":\"nod\",\"intensity\":3,\"playerTone\":\"neutral\"}");
            Assert.That(reply.gesture, Is.EqualTo("nod"));
            Assert.That(reply.intensity, Is.EqualTo(3));
        }

        [TestCase("nod", 3, "nod", 3)]
        [TestCase("NOD", 1, "nod", 1)]
        [TestCase("backflip", 2, "", 2)]
        [TestCase("", 0, "", 2)]
        [TestCase("shrug", 9, "shrug", 2)]
        public void GroundingKeepsOnlyListedGesturesAndClampsIntensity(string gesture, int intensity,
            string expectedGesture, int expectedIntensity)
        {
            State.SetCurrentScene("Room01");
            var context = Build("Alice", "Room01", false);
            GeneratedChatReply grounded; string reason;
            Assert.That(NpcReplyPolicy.TryGroundReply(context, new GeneratedChatReply
            {
                reply = "...อืม", referencedFactIds = Array.Empty<string>(), playerTone = "neutral",
                gesture = gesture, intensity = intensity,
            }, out grounded, out reason), Is.True, reason);
            Assert.That(grounded.gesture, Is.EqualTo(expectedGesture));
            Assert.That(grounded.intensity, Is.EqualTo(expectedIntensity));
        }

        [Test]
        public void TheSchemaOffersGestureAndIntensity()
        {
            string schema = AiDialogueGenerator.ReplySchemaJson(null);
            Assert.That(schema, Does.Contain("\"gesture\""));
            Assert.That(schema, Does.Contain("\"intensity\""));
            Assert.That(AiDialogueGenerator.CompatibleReplyFormat(null), Does.Contain("gesture"));
        }

        [TestCase("shock", "surprised")]
        [TestCase("flustered", "embarrassed")]
        [TestCase("cry", "sad")]
        [TestCase("blank", "neutral")]
        public void StellesDrawnFacesAnswerToTheStandardIds(string drawn, string standard)
        {
            var stelle = KnowledgeLibrary.GetNpc("Stelle");
            Assert.That(stelle.FindEmotion(standard), Is.Not.Null);
            Assert.That(stelle.FindEmotion(standard), Is.SameAs(stelle.FindEmotion(drawn)));
        }

        [Test]
        public void EveryNpcHasEveryStandardFaceNamedForTheArtSwap()
        {
            foreach (string npcId in Npcs)
            {
                var npc = KnowledgeLibrary.GetNpc(npcId);
                foreach (string id in Standard)
                {
                    var face = npc.FindEmotion(id);
                    Assert.That(face, Is.Not.Null, npcId + "/" + id);
                    string path = AssetDatabase.GetAssetPath(face.sprite);
                    Assert.That(path, Does.StartWith("Assets/Art/Portraits/Emotions/" + npcId + "_"), path);
                }
            }
        }

        [Test]
        public void EveryToneHasAReactionTheNpcCanShow()
        {
            foreach (string npcId in Npcs)
            {
                var npc = KnowledgeLibrary.GetNpc(npcId);
                foreach (PlayerTone tone in Enum.GetValues(typeof(PlayerTone)))
                {
                    var reaction = npc.ReactionFor(tone);
                    Assert.That(reaction, Is.Not.Null, npcId + "/" + tone);
                    Assert.That(npc.FindEmotion(reaction.emotionId), Is.Not.Null, npcId + "/" + tone);
                    Assert.That(npc.FindGesture(reaction.gestureId), Is.Not.Null, npcId + "/" + tone);
                }
            }
        }

        [Test]
        public void AReplyWithoutUsableFaceFallsBackToTheTone()
        {
            var alice = KnowledgeLibrary.GetNpc("Alice");
            string emotion; GestureCue gesture;
            NpcExpressionController.Resolve(alice, "ecstatic", "moonwalk", PlayerTone.Hostile, out emotion, out gesture);
            Assert.That(emotion, Is.EqualTo("angry"));
            Assert.That(gesture.kind, Is.EqualTo(GestureKind.StepBack));
            NpcExpressionController.Resolve(alice, "thinking", "shrug", PlayerTone.Hostile, out emotion, out gesture);
            Assert.That(emotion, Is.EqualTo("thinking"));
            Assert.That(gesture.kind, Is.EqualTo(GestureKind.Shrug));
            NpcExpressionController.Resolve(null, "happy", "nod", PlayerTone.Kind, out emotion, out gesture);
            Assert.That(emotion, Is.Null);
            Assert.That(gesture, Is.Null);
        }

        [Test]
        public void ThePromptListsTheGestures()
        {
            State.SetCurrentScene("Room01");
            string prompt = Build("Alice", "Room01", false).ToCharacterSection();
            foreach (var cue in NpcProfileData.StandardGestures) Assert.That(prompt, Does.Contain(cue.gestureId));
        }
    }
}
