using MysteryGame.Knowledge;
using NUnit.Framework;

namespace MysteryGame.Tests
{
    /// <summary>
    /// PR #9 playtest: "[Stelle:cry]" showed up as text when the sheet was
    /// shown to Stelle. Text shown as one block must lose its face tags.
    /// </summary>
    public class FaceTagDisplayTests : GameStateFixture
    {
        [Test]
        public void RemovesTagsAnywhereAndKeepsTheFirstFace()
        {
            string emotion;
            string shown = DialogueManager.RemoveFaceTags("A clue.\n\n[Stelle:cry] hm... [:shock] oh!", out emotion);
            Assert.That(shown, Is.EqualTo("A clue.\n\nhm... oh!"));
            Assert.That(emotion, Is.EqualTo("cry"));
        }

        [Test]
        public void LeavesOrdinaryBracketsAlone()
        {
            string emotion;
            Assert.That(DialogueManager.RemoveFaceTags("press [ Esc ] or [E]", out emotion), Is.EqualTo("press [ Esc ] or [E]"));
            Assert.That(emotion, Is.Null);
            // A time in brackets is not a face (Room02's clock puzzle).
            Assert.That(DialogueManager.RemoveFaceTags("set it to [03:01]", out emotion), Is.EqualTo("set it to [03:01]"));
            Assert.That(emotion, Is.Null);
        }

        [Test]
        public void NullAndEmptyStayAsTheyAre()
        {
            string emotion;
            Assert.That(FaceTags.Remove(null, out emotion), Is.Null);
            Assert.That(FaceTags.Remove(string.Empty, out emotion), Is.Empty);
            Assert.That(emotion, Is.Null);
        }

        [Test]
        public void AnOldSavesTaggedLinesNeverReachTheModel()
        {
            // Saves from before the fix kept "[Stelle:cry] ..." in the log.
            var log = new[]
            {
                new MysteryGame.Core.ConversationTurn { SpeakerId = "player", Text = "(หลักฐาน) แผ่นเพลง" },
                new MysteryGame.Core.ConversationTurn { SpeakerId = "Stelle", Text = "แผ่นเพลง\n\n[Stelle:cry] ...เพลงนี้" },
                new MysteryGame.Core.ConversationTurn { SpeakerId = "Stelle", Text = "[:blank]" },
            };
            var picked = NpcKnowledgeContext.SelectRecentTurns(log, 10, 1400);
            Assert.That(picked.Count, Is.EqualTo(2), "a line that was only a tag is dropped");
            Assert.That(picked[1].Text, Is.EqualTo("แผ่นเพลง\n\n...เพลงนี้"));
        }

        [Test]
        public void NoEvidenceReactionShowsATag()
        {
            foreach (string id in new[] { "Alice", "Sena", "Rina", "Stelle" })
            {
                NpcProfileData npc = KnowledgeLibrary.GetNpc(id);
                Assert.That(npc, Is.Not.Null, id);
                if (npc.evidenceReactions == null) continue;
                foreach (EvidenceReaction reaction in npc.evidenceReactions)
                {
                    if (reaction == null) continue;
                    string emotion;
                    foreach (string text in new[] { reaction.reply, reaction.repeatReply })
                        Assert.That(DialogueManager.RemoveFaceTags(text, out emotion), Does.Not.Match(@"\[[A-Za-z0-9_]*:[A-Za-z0-9_]+\]"),
                            npc.npcId + "/" + reaction.factId);
                }
            }
        }
    }
}
