using System;
using System.Collections.Generic;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEngine;

namespace MysteryGame.Tests
{
    public class RelationshipHintSafetyTests : GameStateFixture
    {
        private bool originalPersistence;
        private GameDefinition originalGame;

        [SetUp]
        public void PrepareHints()
        {
            originalPersistence = SaveSystem.PersistenceEnabled;
            originalGame = GameDefinition.Override;
            SaveSystem.PersistenceEnabled = false;
            GameDefinition.Override = null;
            KnowledgeLibrary.ClearCache();
            State.SetCurrentScene("Room01");
            State.SetRelationship("Alice", 10);
        }

        [TearDown]
        public void RestoreSettings()
        {
            GameDefinition.Override = originalGame;
            SaveSystem.PersistenceEnabled = originalPersistence;
            KnowledgeLibrary.ClearCache();
        }

        [TestCase("ประตูนี้เปิดยังไง")]
        [TestCase("ประตูเปิดได้ด้วยอะไร")]
        [TestCase("เปิดลิ้นชักอย่างไร")]
        [TestCase("บอกวิธีผ่านห้องนี้")]
        [TestCase("ควรเริ่มสำรวจตรงไหน")]
        [TestCase("กุญแจอยู่ที่ไหน")]
        [TestCase("ควรใช้กุญแจนี้กับอะไร")]
        [TestCase("อลิซ ทำยังไงดี")]
        [TestCase("อลิซทำไงดี")]
        [TestCase("Alice, ทำยังไงดี")]
        [TestCase("ทำยังไงดีล่ะ อลิซ")]
        [TestCase("นี่อลิซ เราควรทำอะไรดี")]
        [TestCase("อลิซ ช่วยหน่อยสิ ทำอะไรก่อนดี")]
        [TestCase("ทำอะไรก่อนดี")]
        [TestCase("ตื่นมาก็อยู่ที่นี่แล้ว เริ่มจากตรงไหนก่อนดี")]
        [TestCase("เอาไงดี")]
        [TestCase("อลิซ เธอว่าเราควรทำอะไรดี")]
        [TestCase("ช่วยคิดหน่อย ทำยังไงดี")]
        [TestCase("เราต้องทำอะไรกันแน่")]
        [TestCase("มีทางออกไหม")]
        [TestCase("เริ่มจากตรงไหนดี")]
        [TestCase("เราทำอะไรได้บ้าง")]
        [TestCase("เราจะออกไปจากที่นี่ยังไง")]
        [TestCase("ทำยังไงถึงจะออกไปได้")]
        [TestCase("Alice, what should we do first?")]
        [TestCase("How do we get out of here?")]
        [TestCase("How do I open the door?")]
        [TestCase("What opens the door?")]
        [TestCase("Where is the key?")]
        [TestCase("Could you open this drawer?")]
        [TestCase("Where should we start exploring?")]
        public void IndirectGameplayQuestionsAreAnsweredAsTalkWithoutAHint(string message)
        {
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", message);
            Assert.That(context.AskedAboutPuzzle, Is.True, message);
            Assert.That(context.PlayerAskedForHint, Is.False, message);
            Assert.That(context.AllowedHintLevel, Is.EqualTo(HintLevel.None));
            Assert.That(context.DeterministicHint, Is.Empty);
            Assert.That(NpcReplyPolicy.HintReply(context), Is.Null);
            string prompt = AiDialogueGenerator.BuildReplyPrompt("Alice", "Alice", "", message, null, context);
            Assert.That(prompt, Does.Contain(NpcKnowledgeContext.PuzzleTalkRule));
            foreach (PuzzleStep step in context.Room.steps)
                foreach (string hint in new[] { step.nudgeHint, step.vagueHint, step.normalHint, step.explicitHint })
                    if (!string.IsNullOrWhiteSpace(hint)) Assert.That(prompt, Does.Not.Contain(hint), step.stepId);
        }

        [TestCase("ลองสังเกตผนังห้องดูดีๆ สิ มีอะไรแปลกตาไหม")]
        [TestCase("ลองสำรวจรอบๆ ดูก่อนสิ")]
        [TestCase("ไปมองหาอะไรแถวโต๊ะดูไหม")]
        [TestCase("ลองดูรอบๆ ห้องสิ")]
        public void ATypedQuestionCannotBeAnsweredByPointingThePlayerSomewhere(string text)
        {
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", "อลิซ ประตูนั้น จะเปิดได้ยังไง");
            GeneratedChatReply grounded; string reason;
            Assert.That(NpcReplyPolicy.TryGroundReply(context, new GeneratedChatReply
            { reply = text, referencedFactIds = Array.Empty<string>() }, out grounded, out reason), Is.False, text);

            // The rest of the answer is kept; only the pointing is dropped.
            var mixed = new GeneratedChatReply { reply = "...ฉันก็ไม่รู้เหมือนกัน\n" + text, referencedFactIds = Array.Empty<string>() };
            Assert.That(NpcReplyPolicy.TryRepair(context, mixed, out reason), Is.True, reason);
            Assert.That(mixed.reply, Is.EqualTo("...ฉันก็ไม่รู้เหมือนกัน"));
        }

        [TestCase("อลิซ ทำยังไงดี", true)]
        [TestCase("อลิซ วันนี้อากาศเป็นยังไง", false)]
        public void TheShortPromptSaysWhatThePlayerIsAsking(string message, bool aboutPuzzle)
        {
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", message);
            string prompt = AiDialogueGenerator.BuildReplyPrompt("Alice", "Alice", "", message, null, context);
            Assert.That(prompt.Contains(NpcKnowledgeContext.PuzzleTalkRule), Is.EqualTo(aboutPuzzle));
            Assert.That(prompt.Contains("ข้อความนี้เป็นบทคุยทั่วไป"), Is.EqualTo(!aboutPuzzle));
        }

        [Test]
        public void AHintPlaceholderNeverReachesTheScreenInOrdinaryTalk()
        {
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", "ช่วยใบ้หน่อย");
            GeneratedChatReply grounded; string reason;
            Assert.That(NpcReplyPolicy.TryGroundReply(context, new GeneratedChatReply
            { reply = "ฉันรู้แค่นี้ {hint}", referencedFactIds = Array.Empty<string>() }, out grounded, out reason), Is.False);
        }

        [TestCase("เธอคิดถึงบ้านไหม")]
        [TestCase("เธอเปิดใจยังไง")]
        [TestCase("เธอรู้สึกอย่างไร")]
        [TestCase("เธอชอบทำอะไร")]
        [TestCase("อลิซ ทำอะไรอยู่")]
        [TestCase("อลิซ เธอทำอะไรก่อนมาที่นี่")]
        [TestCase("เธอทำอะไรได้บ้าง")]
        [TestCase("ดูออกได้ยังไง")]
        [TestCase("เธอจะทำอะไรถ้าได้ออกไป")]
        [TestCase("เราทำอะไรผิด")]
        [TestCase("ผมเข้าใจแล้วว่าต้องทำยังไง")]
        [TestCase("เธอช่วยผมได้มากเลยจริงๆ")]
        [TestCase("อลิซ ขอบใจนะที่ช่วยผมคิดเรื่องรหัส")]
        [TestCase("อลิซ ฉันเครียด ทำยังไงดีให้หายกลัว")]
        [TestCase("อลิซเป็นคนยังไง")]
        [TestCase("อลิซ")]
        [TestCase("เราอยากช่วยเธอ")]
        [TestCase("เราอยากช่วยเธอหากุญแจ")]
        [TestCase("ประตูนี้ทำให้เธอกลัวไหม")]
        [TestCase("How are you feeling?")]
        [TestCase("Where is your home?")]
        [TestCase("What is your favourite monkey?")]
        public void SocialQuestionsAndUnaskedOffersDoNotBecomeHints(string message)
        {
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", message);
            Assert.That(context.AskedAboutPuzzle, Is.False, message);
            Assert.That(NpcReplyPolicy.HintReply(context), Is.Null);
        }

        [TestCase(0, HintLevel.Vague)]
        [TestCase(44, HintLevel.Vague)]
        [TestCase(45, HintLevel.Normal)]
        [TestCase(69, HintLevel.Normal)]
        [TestCase(70, HintLevel.Explicit)]
        [TestCase(100, HintLevel.Explicit)]
        public void HintRequestsPreserveConfiguredRelationshipBoundaries(int score, HintLevel level)
        {
            State.SetRelationship("Alice", score);
            var context = Build("Alice", "Room01");
            Assert.That(context.AllowedHintLevel, Is.EqualTo(level));
            Assert.That(NpcReplyPolicy.HintReply(context).reply, Is.EqualTo(context.CurrentStep.HintFor(level)));
        }

        [Test]
        public void LowRelationshipDrawerHintNeverRevealsTheCodeOrEscalatesOnRepeatedRequests()
        {
            State.SetFlag("inspected_painting"); State.SetFlag("found_note");
            foreach (string message in new[] { "ช่วยใบ้หน่อย", "เปิดลิ้นชักอย่างไร", "เปิดลิ้นชักอย่างไร" })
            {
                var context = Build("Alice", "Room01");
                var reply = NpcReplyPolicy.HintReply(context);
                Assert.That(context.CurrentStep.stepId, Is.EqualTo("open_drawer"));
                Assert.That(reply.reply, Is.EqualTo(context.CurrentStep.vagueHint));
                Assert.That(reply.reply, Does.Not.Contain("4592"));
                Assert.That(reply.hintId, Does.EndWith(".Vague"));
                State.AddConversationTurn("Alice", ConversationTurn.Player, message);
                State.AddConversationTurn("Alice", "Alice", reply.reply);
            }
        }

        [Test]
        public void NeutralDoorFactCannotSmuggleTheFutureKeyAndDrawerSolution()
        {
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", "เล่าเรื่องประตูให้ฟัง");
            GeneratedChatReply grounded; string reason;
            Assert.That(NpcReplyPolicy.TryGroundReply(context, FactReply("door_locked"), out grounded, out reason),
                Is.True, reason);
            Assert.That(grounded.reply, Is.EqualTo("ประตูทางออกถูกล็อคอยู่"));
            Assert.That(grounded.reply, Does.Not.Contain("กุญแจ"));
            Assert.That(grounded.reply, Does.Not.Contain("ลิ้นชัก"));
            Assert.That(context.ToPromptSection(), Does.Not.Contain("กุญแจทองเหลืองจากลิ้นชัก"));
        }

        [TestCase(10, false)]
        [TestCase(10, true)]
        [TestCase(100, false)]
        [TestCase(100, true)]
        public void SolutionGuidanceFactsCannotBypassAuthoredHintsInChatOrEvents(int score, bool asked)
        {
            State.SetRelationship("Alice", score);
            var context = Build("Alice", "Room02", asked);
            foreach (string id in new[] { "catalogue_rule", "gate_unlock" })
            {
                var fact = context.Room.FindFact(id);
                Assert.That(fact.isPuzzleGuidance, Is.True);
                Assert.That(context.CanReference(id), Is.False);
                Assert.That(context.ToPromptSection(), Does.Not.Contain(fact.statement));
                GeneratedChatReply chat; GeneratedDialogueContent ev; string reason;
                Assert.That(NpcReplyPolicy.TryGroundReply(context, FactReply(id), out chat, out reason), Is.False);
                Assert.That(NpcReplyPolicy.TryGroundReply(context, new GeneratedChatReply
                    { reply = fact.statement, referencedFactIds = new[] { id } }, out chat, out reason), Is.False);
                Assert.That(NpcReplyPolicy.TryGroundEvent(context, new GeneratedDialogueContent
                    { lines = new[] { "{fact:" + id + "}" }, choices = Array.Empty<GeneratedDialogueChoice>(),
                        referencedFactIds = new[] { id } }, out ev, out reason), Is.False);
            }
        }

        [Test]
        public void GuidanceStaysBlockedEvenIfAccidentallyAddedToKnownFacts()
        {
            var context = Build("Alice", "Room02", false);
            var fact = context.Room.FindFact("catalogue_rule");
            context.KnownFacts.Add(fact);
            GeneratedChatReply grounded; string reason;
            Assert.That(context.CanReference(fact.factId), Is.False);
            Assert.That(NpcReplyPolicy.TryGroundReply(context, FactReply(fact.factId), out grounded, out reason), Is.False);
        }

        [Test]
        public void HintOnlyGuidanceCannotBecomeShareableEvidenceByEnablingThePickerFlag()
        {
            var clone = UnityEngine.Object.Instantiate(KnowledgeLibrary.GetRoom("Room02"));
            try
            {
                clone.FindFact("catalogue_rule").canShareAsEvidence = true;
                KnowledgeLibrary.Register(clone); State.SetCurrentScene("Room02");
                EvidenceShareResult shared;
                Assert.That(EvidenceSharing.Available(State, "Alice").Exists(f => f.factId == "catalogue_rule"), Is.False);
                Assert.That(EvidenceSharing.TryShare(State, "Alice", "catalogue_rule", out shared), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(clone); KnowledgeLibrary.ClearCache(); }
        }

        [Test]
        public void DiscoveredEvidenceCanStillBeSharedAndDiscussedAtLowRelationship()
        {
            State.SetFlag("inspected_painting");
            EvidenceShareResult shared;
            Assert.That(EvidenceSharing.TryShare(State, "Alice", "painting_arrow", out shared), Is.True);
            var context = Build("Alice", "Room01", false);
            GeneratedChatReply grounded; string reason;
            Assert.That(context.CanReference("painting_arrow"), Is.True);
            Assert.That(NpcReplyPolicy.TryGroundReply(context, FactReply("painting_arrow"), out grounded, out reason), Is.True, reason);
            Assert.That(grounded.reply, Is.EqualTo(shared.Fact.statement));
        }

        [Test]
        public void ContentValidationFlagsGuidanceIncorrectlyMarkedAsEvidence()
        {
            var game = UnityEngine.Object.Instantiate(GameDefinition.Current);
            var room = UnityEngine.Object.Instantiate(KnowledgeLibrary.GetRoom("Room02"));
            var npc = UnityEngine.Object.Instantiate(KnowledgeLibrary.GetNpc("Alice"));
            try
            {
                var fact = room.FindFact("catalogue_rule");
                fact.canShareAsEvidence = true; fact.evidenceTitle = "Invalid hint-only evidence";
                game.rooms[game.rooms.FindIndex(r => r.roomId == room.roomId)] = room;
                game.npcs[game.npcs.FindIndex(n => n.npcId == npc.npcId)] = npc;
                npc.evidenceReactions.Add(new EvidenceReaction { factId = fact.factId });
                var errors = ContentValidator.Validate(game, Array.Empty<InteractionData>(),
                    Array.Empty<InputPuzzleData>(), Array.Empty<MiniEventData>());
                Assert.That(errors, Does.Contain("Room02/catalogue_rule: puzzle guidance cannot be shareable evidence."));
                Assert.That(errors, Does.Contain("Alice: invalid evidence reaction catalogue_rule"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(npc); UnityEngine.Object.DestroyImmediate(room);
                UnityEngine.Object.DestroyImmediate(game);
            }
        }

        [Test]
        public void RoomAuthoredGameplaySubjectsRouteHintsWithoutHardcodingAnotherRoom()
        {
            var room = ScriptableObject.CreateInstance<RoomKnowledgeData>();
            try
            {
                room.roomId = "HintSafetyRoom";
                room.gameplayTerms = new List<string> { "คันโยก" };
                room.steps.Add(new PuzzleStep { stepId = "inspect_lever", vagueHint = "ลองสังเกตสิ่งรอบตัวก่อน" });
                KnowledgeLibrary.Register(room); State.SetCurrentScene(room.roomId);
                var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", "คันโยกนี้ใช้อย่างไร");
                Assert.That(context.AskedAboutPuzzle, Is.True);
                Assert.That(NpcReplyPolicy.HintReply(Build("Alice", room.roomId)).reply, Is.EqualTo(room.steps[0].vagueHint));
                Assert.That(AiDialogueGenerator.BuildKnowledgeContext("Alice", "ฉันรู้สึกกลัวคันโยกนี้").AskedAboutPuzzle, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(room); KnowledgeLibrary.ClearCache(); }
        }

        [Test]
        public void HintRequestsStillRespectAnNpcWhoNeverGivesHints()
        {
            State.SetCurrentScene("Room02"); State.SetRelationship("Sena", 100);
            var context = Build("Sena", "Room02");
            Assert.That(context.AllowedHintLevel, Is.EqualTo(HintLevel.None));
            Assert.That(NpcReplyPolicy.HintReply(context).reply, Is.EqualTo(context.Npc.refuseHintLine));
        }

        private static GeneratedChatReply FactReply(string id)
        {
            return new GeneratedChatReply { reply = "{fact:" + id + "}", referencedFactIds = new[] { id } };
        }
    }
}
