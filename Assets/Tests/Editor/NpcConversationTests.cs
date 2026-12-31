using System.Collections.Generic;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MysteryGame.Tests
{
    /// <summary>
    /// Conversation memory, the data-driven offline replies, secrets, NPC to
    /// NPC relationships and the events that react to them.
    /// </summary>
    public class NpcConversationTests : GameStateFixture
    {
        private static MiniEventData LoadEvent(string name)
        {
            MiniEventData data = AssetDatabase.LoadAssetAtPath<MiniEventData>(
                "Assets/Data/Events/" + name + ".asset");
            Assert.That(data, Is.Not.Null, name);
            return data;
        }

        private static DialogueData LoadDialogue(string name)
        {
            DialogueData data = AssetDatabase.LoadAssetAtPath<DialogueData>(
                "Assets/Data/Dialogue/" + name + ".asset");
            Assert.That(data, Is.Not.Null, name);
            return data;
        }

        private void Choose(DialogueData dialogue, int index)
        {
            foreach (ActionCommand action in dialogue.choices[index].actions)
            {
                action.Execute(State);
            }
        }

        // -------------------------------------------------------- talk angles

        [Test]
        public void SenaShowsADifferentAngleInEveryReplyUntilAllAreUsed()
        {
            // Playtest: with the angles listed in her style she only ever used
            // the first one (how short human lives are).
            var sena = KnowledgeLibrary.GetNpc("Sena");
            Assert.That(sena.talkAngles.Count, Is.GreaterThanOrEqualTo(15));
            Assert.That(sena.talkAngles, Is.Unique);
            foreach (string angle in sena.talkAngles)
                foreach (string lifespan in new[] { "อายุ", "ชีวิต", "ฤดู", "ความตาย", "เวลา" })
                    Assert.That(angle, Does.Not.Contain(lifespan));

            State.SetCurrentScene("Room02");
            sena.AdvanceTalkAngle(State);
            var seen = new List<string>();
            for (int reply = 0; reply < sena.talkAngles.Count; reply++)
            {
                var context = NpcKnowledgeContextBuilder.Build("Sena", "Room02", State, false);
                string prompt = AiDialogueGenerator.BuildReplyPrompt("Sena", "เซนะ", "", "เธอเป็นใคร", null, context);
                var shown = sena.talkAngles.FindAll(angle => prompt.Contains(angle));
                Assert.That(shown.Count, Is.EqualTo(1), "the AI is shown one angle, not the list");
                seen.Add(shown[0]);
                sena.AdvanceTalkAngle(State);
            }
            Assert.That(seen, Is.Unique, "no angle comes back before the others were used");
        }

        [Test]
        public void AnNpcWithoutAnglesGetsNoAngleSection()
        {
            var alice = KnowledgeLibrary.GetNpc("Alice");
            alice.AdvanceTalkAngle(State);
            Assert.That(alice.TalkAngleFor(State), Is.Empty);
            Assert.That(State.GetCounter(CounterIds.TalkAngle("Alice")), Is.Zero);
            Assert.That(NpcKnowledgeContextBuilder.Build("Alice", "Room01", State, false).ToCharacterSection(),
                Does.Not.Contain("แง่มุมสำหรับคำตอบนี้"));
        }

        // ------------------------------------------------------------ history

        [Test]
        public void HistoryKeepsTheNewestTurnsWithinBudget()
        {
            List<ConversationTurn> log = new List<ConversationTurn>();
            for (int i = 0; i < 30; i++)
            {
                log.Add(new ConversationTurn { SpeakerId = i % 2 == 0 ? "player" : "Alice", Text = "ข้อความที่ " + i });
            }

            List<ConversationTurn> picked = NpcKnowledgeContext.SelectRecentTurns(log, 10, 10000);
            Assert.That(picked.Count, Is.EqualTo(10));
            Assert.That(picked[0].Text, Is.EqualTo("ข้อความที่ 20"), "oldest first");
            Assert.That(picked[9].Text, Is.EqualTo("ข้อความที่ 29"));

            List<ConversationTurn> tight = NpcKnowledgeContext.SelectRecentTurns(log, 10, 40);
            Assert.That(tight.Count, Is.LessThan(10), "the character budget caps the prompt");
            Assert.That(tight[tight.Count - 1].Text, Is.EqualTo("ข้อความที่ 29"));
        }

        [Test]
        public void AVeryLongTurnIsClippedNotDropped()
        {
            List<ConversationTurn> log = new List<ConversationTurn>
            {
                new ConversationTurn { SpeakerId = "player", Text = new string('ก', 2000) },
            };

            List<ConversationTurn> picked = NpcKnowledgeContext.SelectRecentTurns(log, 10, 1400);
            Assert.That(picked.Count, Is.EqualTo(1));
            Assert.That(picked[0].Text.Length, Is.LessThanOrEqualTo(NpcKnowledgeContext.HistoryTurnCharLimit + 1));
        }

        [Test]
        public void TheConversationLogIsCappedPerNpc()
        {
            for (int i = 0; i < GameState.MaxConversationTurns + 15; i++)
            {
                State.AddConversationTurn("Alice", "player", "line " + i);
            }

            State.AddConversationTurn("Rina", "player", "hello");
            Assert.That(State.GetConversationLog("Alice").Count, Is.EqualTo(GameState.MaxConversationTurns));
            Assert.That(State.GetConversationLog("Rina").Count, Is.EqualTo(1));
        }

        [Test]
        public void ThePromptCarriesSeveralPreviousMessages()
        {
            State.AddConversationTurn("Alice", ConversationTurn.Player, "ชื่ออะไรเหรอ");
            State.AddConversationTurn("Alice", "Alice", "...อลิซ");
            State.AddConversationTurn("Alice", ConversationTurn.Player, "มาจากไหน");
            State.AddConversationTurn("Alice", "Alice", "...จำไม่ได้");

            NpcKnowledgeContext ctx = Build("Alice", "Room01", askedForHint: false);
            string prompt = AiDialogueGenerator.BuildReplyPrompt(
                "Alice", "Alice", "context", "แล้วตอนนี้รู้สึกยังไง", null, ctx);

            Assert.That(prompt, Does.Contain("ชื่ออะไรเหรอ"));
            Assert.That(prompt, Does.Contain("...จำไม่ได้"));
            Assert.That(prompt, Does.Contain("บทสนทนาล่าสุด"));
        }

        [Test]
        public void ThePromptIsBuiltFromTheProfileNotHardCodedText()
        {
            NpcKnowledgeContext ctx = Build("Rina", "Room03", askedForHint: false);
            string prompt = AiDialogueGenerator.BuildReplyPrompt(
                "Rina", "รินะ (Rina)", "context", "สวัสดี", null, ctx);

            Assert.That(prompt, Does.Contain(KnowledgeLibrary.GetNpc("Rina").speechStyle));
            Assert.That(prompt, Does.Contain("ห้องรับแขกร้าง"));
        }

        // ------------------------------------------------------------ offline replies

        [Test]
        public void OfflineRepliesComeFromTheNpcsOwnRules()
        {
            GeneratedChatReply sena = NpcOfflineReplies.Build(Build("Sena", "Room02", false), "หุบปากไปเลย", State);
            Assert.That(sena.reply, Does.Contain("มนุษย์ชั้นต่ำ"));
            Assert.That(sena.relationshipDelta, Is.LessThan(0));

            GeneratedChatReply alice = NpcOfflineReplies.Build(Build("Alice", "Room01", false), "สวัสดี", State);
            Assert.That(alice.reply, Does.Contain("สวัสดี"));
        }

        [Test]
        public void AHintRequestFallsThroughToTheRoomLadder()
        {
            NpcKnowledgeContext ctx = Build("Rina", "Room03", askedForHint: true);
            GeneratedChatReply reply = NpcOfflineReplies.Build(ctx, "ขอคำใบ้หน่อย ต้องทำอะไรต่อ", State);

            Assert.That(reply.reply, Is.EqualTo(ctx.DeterministicHint));
        }

        [Test]
        public void StelleIsShyAndShowsHerFeelingsFromTheFirstTalk()
        {
            NpcProfileData profile = KnowledgeLibrary.GetNpc("Stelle");
            foreach (string message in new[] { "กลัวไหม", "สวัสดี", "ชื่ออะไร", "อืม" })
            {
                GeneratedChatReply reply = NpcOfflineReplies.Build(Build("Stelle", "Room03", false), message, State);
                Assert.That(reply.emotion, Is.Not.Empty, message);
                Assert.That(profile.FindEmotion(reply.emotion), Is.Not.Null,
                            "every emotion a rule uses needs a face in the emotion box");
            }

            GeneratedChatReply greeting = NpcOfflineReplies.Build(Build("Stelle", "Room03", false), "สวัสดี", State);
            Assert.That(greeting.reply, Does.Contain("สะ...สวัสดี"), "she stammers before she warms up");

            State.ChangeRelationship("Stelle", 20);   // 35 -> 55, warmed up
            GeneratedChatReply friend = NpcOfflineReplies.Build(Build("Stelle", "Room03", false), "สวัสดี", State);
            Assert.That(friend.reply, Does.Not.Contain("สะ...สวัสดี"));
        }

        [Test]
        public void SenasRiddleAnswerIsOnlyPraisedAfterTheOffering()
        {
            GeneratedChatReply early = NpcOfflineReplies.Build(Build("Sena", "Room02", false), "พรุ่งนี้", State);
            Assert.That(early.reply, Does.Not.Contain("ตอบถูก"));

            State.SetFlag("sena_offering_given");
            GeneratedChatReply late = NpcOfflineReplies.Build(Build("Sena", "Room02", false), "พรุ่งนี้", State);
            Assert.That(late.reply, Does.Contain("ตอบถูก"));
        }

        [TestCase("พรุ่งนี้")]
        [TestCase("วันพรุ่งนี้")]
        [TestCase("วันถัดไป")]
        [TestCase("วันต่อไป")]
        [TestCase("วันรุ่งขึ้น")]
        [TestCase("Tomorrow")]
        [TestCase("the next day")]
        public void SenaAcceptsEveryWayOfSayingTomorrow(string answer)
        {
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<InputPuzzleData>("Assets/Data/Puzzles/Sena_Riddle.asset").Accepts(answer), Is.True, answer);

            // and what she says offline agrees with what the gate does
            State.SetFlag("sena_offering_given");
            GeneratedChatReply reply = NpcOfflineReplies.Build(Build("Sena", "Room02", false), answer, State);
            Assert.That(reply.reply, Does.Contain("ตอบถูก"), answer);
        }

        [Test]
        public void SpacesInsideTheAnswerDoNotMatter()
        {
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<InputPuzzleData>("Assets/Data/Puzzles/Sena_Riddle.asset").Accepts("วัน ถัด ไป"), Is.True);
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<InputPuzzleData>("Assets/Data/Puzzles/Sena_Riddle.asset").Accepts("พรุ่ง นี้"), Is.True);
        }

        [TestCase("หนังสือ")]
        [TestCase("เมื่อวาน")]
        [TestCase("")]
        public void SenaRejectsWrongAnswers(string answer)
        {
            Assert.That(UnityEditor.AssetDatabase.LoadAssetAtPath<InputPuzzleData>("Assets/Data/Puzzles/Sena_Riddle.asset").Accepts(answer), Is.False, answer);
        }

        [Test]
        public void SenaUsesPuzzleDataInsteadOfSendingTheAnswerListToTheModel()
        {
            var npc = KnowledgeLibrary.GetNpc("Sena");
            var rule = npc.fallbackReplies.Find(r => r.ruleId == "answered");
            Assert.That(rule.answerPuzzle, Is.Not.Null);
            Assert.That(rule.answerPuzzle.Accepts("Tomorrow"), Is.True);
            State.SetFlag("sena_offering_given");
            Assert.That(Build("Sena", "Room02", false).ToCharacterSection(), Does.Not.Contain("Tomorrow"));
        }

        [Test]
        public void Room03StoryBeatsPlayWithoutWaitingForThePlayer()
        {
            foreach (string name in new[] { "Stelle_Scare_Event", "Room03_Quarrel_Event", "Stelle_Relief_Event", "Stelle_Hurt_Event" })
            {
                MiniEventData data = LoadEvent(name);
                Assert.That(data.storyBeat && data.autoStart, Is.True, name);
            }
        }

        [Test]
        public void FirstMeetingChoicesAreNotOfferedAgain()
        {
            foreach (string name in new[] { "Rina_Room03", "Stelle_Room03", "Alice_Room03", "Alice_Intro", "Alice_Room02" })
            {
                Assert.That(LoadDialogue(name).firstMeetingChoicesOnly, Is.True, name);
            }
        }

        [Test]
        public void ReturnGreetingsFollowTheRelationship()
        {
            // Relationship first: changing it afterwards would count as "the
            // room changed since we last talked" and pick that greeting.
            State.ChangeRelationship("Alice", -30);
            State.RecordConversation("Alice");
            Assert.That(NpcOfflineReplies.ReturnGreeting(KnowledgeLibrary.GetNpc("Alice"), State),
                        Does.Contain("ยังไม่ลืม"));
        }

        // ------------------------------------------------------------ secrets

        [Test]
        public void SecretsUnlockWithRelationshipAndStayUnciteableBefore()
        {
            NpcKnowledgeContext before = Build("Rina", "Room03", false);
            string offending;
            Assert.That(before.ValidateReferences(new[] { "rina_fear" }, out offending), Is.False);
            Assert.That(before.ValidateReferences(new[] { "rina_halo" }, out offending), Is.True,
                        "backstory is always shareable");

            State.ChangeRelationship("Rina", 25);   // 45 -> 70
            NpcKnowledgeContext after = Build("Rina", "Room03", false);
            Assert.That(after.ValidateReferences(new[] { "rina_fear" }, out offending), Is.True);
            Assert.That(after.ValidateReferences(new[] { "rina_forgetting" }, out offending), Is.False,
                        "the deeper secret needs 75");
        }

        // ------------------------------------------------------------ NPC relationships and events

        [Test]
        public void NpcBondsStartFromTheAuthoredValues()
        {
            Assert.That(State.GetNpcRelationship("Rina", "Stelle"), Is.EqualTo(38));
            Assert.That(State.GetNpcRelationship("Stelle", "Rina"), Is.EqualTo(38));
            Assert.That(State.GetRelationship("Stelle"), Is.EqualTo(35), "Stelle starts shy with someone she just met");
        }

        [Test]
        public void TheQuarrelWaitsForTheMusicBoxAndHappensOnce()
        {
            State.SetCurrentScene("Room03");
            MiniEventData quarrel = LoadEvent("Room03_Quarrel_Event");
            Assert.That(quarrel.CanTrigger(State), Is.False, "nothing to argue about yet");

            State.SetFlag("saw_mirror_message");
            State.SetFlag("music_box_needs_key");
            Assert.That(quarrel.CanTrigger(State), Is.True);

            State.SetFlag(quarrel.CompletedFlag);
            Assert.That(quarrel.CanTrigger(State), Is.False);
        }

        [Test]
        public void MediatingMendsTheBondAndOpensStelleUp()
        {
            DialogueData quarrel = LoadDialogue("Room03_Quarrel");
            Assert.That(quarrel.choices.Count, Is.EqualTo(4), "listen / mediate / side with Rina / side with Stelle");

            Choose(quarrel, 1);
            Assert.That(State.HasFlag("room03_quarrel_mediated"), Is.True);
            Assert.That(State.GetNpcRelationship("Rina", "Stelle"), Is.GreaterThan(45),
                        "the conflict event must not re-trigger after a mediation");

            NpcKnowledgeContext stelle = Build("Stelle", "Room03", false);
            Assert.That(stelle.ActiveNotes.Exists(n => n.Contains("ไกล่เกลี่ย")), Is.True,
                        "the choice is remembered in how Stelle talks later");
        }

        [Test]
        public void SidingWithRinaHurtsStelleUntilThePlayerApologises()
        {
            State.SetCurrentScene("Room03");
            Choose(LoadDialogue("Room03_Quarrel"), 2);
            Assert.That(State.HasFlag("room03_sided_rina"), Is.True);
            Assert.That(State.GetRelationship("Stelle"), Is.LessThan(35));

            State.SetFlag("room03_door_unlocked");
            State.SetFlag("saw_mirror_message");
            State.SetFlag("music_box_needs_key");
            State.SetFlag("found_winding_key");
            State.SetFlag("ghost_lullaby_played");
            State.SetFlag("opened_toy_chest"); State.SetFlag("stelle_sang_verse"); State.SetFlag("lullaby_finished");
            Assert.That(LoadEvent("Stelle_Hurt_Event").CanTrigger(State), Is.True);
            Assert.That(LoadEvent("Stelle_Relief_Event").CanTrigger(State), Is.False);

            Choose(LoadDialogue("Stelle_Hurt"), 0);
            Assert.That(State.HasFlag("stelle_forgave"), Is.True);
        }

        [Test]
        public void StellesScareReactsToTheMirrorNotToAClock()
        {
            State.SetCurrentScene("Room03");
            MiniEventData scare = LoadEvent("Stelle_Scare_Event");
            Assert.That(scare.CanTrigger(State), Is.False);

            State.SetFlag("saw_mirror_message");
            Assert.That(scare.CanTrigger(State), Is.True, "fires the moment the mirror has been read");

            State.SetFlag("music_box_needs_key");
            Assert.That(scare.CanTrigger(State), Is.False, "and is stale once the player has moved on");
        }

        // ------------------------------------------------------------ save / load

        [Test]
        public void KindnessRaisesTheRelationshipFasterThanAuthored()
        {
            // a comforting choice worth +6 on paper
            new ActionCommand { type = ActionType.ChangeRelationship, targetId = "Stelle", amount = 6 }.Execute(State);
            Assert.That(State.GetRelationship("Stelle"), Is.EqualTo(35 + 9));

            // losses are not scaled
            new ActionCommand { type = ActionType.ChangeRelationship, targetId = "Stelle", amount = -6 }.Execute(State);
            Assert.That(State.GetRelationship("Stelle"), Is.EqualTo(35 + 9 - 6));

            Assert.That(RelationshipTuning.ScaleGain(2, RelationshipTuning.OfflineGainScale), Is.EqualTo(4));
            Assert.That(RelationshipTuning.ClampMessage(40), Is.EqualTo(RelationshipTuning.MaxGainPerMessage));
            Assert.That(RelationshipTuning.ClampMessage(-40), Is.EqualTo(-RelationshipTuning.MaxLossPerMessage));
        }

        [Test]
        public void OnlyStelleIsStartledByRoomNoisesAndOnlySometimes()
        {
            NpcProfileData stelle = KnowledgeLibrary.GetNpc("Stelle");
            Assert.That(stelle.startleLines, Is.Not.Empty);
            Assert.That(stelle.startleChance, Is.GreaterThan(0f).And.LessThanOrEqualTo(0.35f),
                        "a flinch now and then, not at every creak");

            foreach (string npcId in new[] { "Alice", "Sena", "Rina" })
            {
                Assert.That(KnowledgeLibrary.GetNpc(npcId).startleChance, Is.EqualTo(0f), npcId);
            }
        }

        [Test]
        public void EveryNpcCanCallThePlayerOverAboutATopicOfItsOwn()
        {
            string[] scenes = { "Room01", "Room02", "Room03", "Room04" };
            var homes = new Dictionary<string, string[]>
            {
                { "Alice", scenes },
                { "Sena", new[] { "Room02" } },
                { "Rina", new[] { "Room03", "Room04" } },
                { "Stelle", new[] { "Room03", "Room04" } },
            };

            foreach (KeyValuePair<string, string[]> npc in homes)
            {
                string name = npc.Key + "_Chatter_Event";
                MiniEventData chatter = LoadEvent(name);
                Assert.That(chatter.freeTopic, Is.True, name + " lets the AI pick the topic");
                Assert.That(chatter.storyBeat, Is.False, name + " waits for the random roll");
                Assert.That(chatter.autoStart, Is.False, name + " shows a \"!\" instead of starting by itself");
                Assert.That(chatter.repeatable, Is.True, name);
                Assert.That(chatter.npcId, Is.EqualTo(npc.Key), name);
                Assert.That(chatter.dialogue.speakerId, Is.EqualTo(npc.Key), name);

                // Warm, neutral, brush-off: whatever the topic, the effect follows the stance.
                List<DialogueChoiceData> choices = chatter.dialogue.choices;
                Assert.That(choices.Count, Is.EqualTo(3), name);
                Assert.That(choices[0].actions[0].amount, Is.GreaterThan(0), name);
                Assert.That(choices[2].actions[0].amount, Is.LessThan(0), name);

                string guid = AssetDatabase.AssetPathToGUID("Assets/Data/Events/" + name + ".asset");
                foreach (string room in npc.Value)
                {
                    Assert.That(System.IO.File.ReadAllText("Assets/Scenes/" + room + ".unity"), Does.Contain(guid),
                                name + " is on " + npc.Key + " in " + room);
                }
            }

            // The ones met in a room wait until the player has talked to them.
            MiniEventData stelle = LoadEvent("Stelle_Chatter_Event");
            Assert.That(ConditionRule.AllHold(stelle.conditions, State), Is.False);
            State.SetFlag("dialogue.stelle_room03.met");
            Assert.That(ConditionRule.AllHold(stelle.conditions, State), Is.True);
        }

        [Test]
        public void RecordedSoundsAreInPlaceAndShort()
        {
            AudioClip[] noises = Resources.LoadAll<AudioClip>("Audio/Noises");
            Assert.That(noises.Length, Is.GreaterThanOrEqualTo(9), "the knocks and the haunted-house sounds");
            foreach (AudioClip noise in noises)
            {
                Assert.That(noise.length, Is.LessThan(12f), noise.name);
            }

            Assert.That(Resources.Load<AudioClip>("Audio/Door"), Is.Not.Null);

            InteractionData fireplace = AssetDatabase.LoadAssetAtPath<InteractionData>(
                "Assets/Data/Interactions/Fireplace_R3_Data.asset");
            Assert.That(fireplace.successSound, Is.Not.Null, "the giggle when the key is found");
            Assert.That(fireplace.successSound.length, Is.LessThan(5f), "a short laugh");
            Assert.That(fireplace.successSoundVolume, Is.LessThanOrEqualTo(0.12f), "barely there");
        }

        [Test]
        public void ASavedKkuModelThatKkuRemovedFallsBackToTheDefault()
        {
            // PR #9 playtest (2026-12-06): gpt-5.6-terra is gone from IntelSphere.
            Assert.That(AiDialogueGenerator.IsRetiredKkuModel("gpt-5.6-terra"), Is.True);
            Assert.That(AiDialogueGenerator.IsRetiredKkuModel("gpt-5.6-luna"), Is.True);
            Assert.That(AiDialogueGenerator.IsRetiredKkuModel(AiDialogueGenerator.DefaultKkuModel), Is.False);
            Assert.That(AiDialogueGenerator.IsRetiredKkuModel("glm-5.2-maas"), Is.False);
            Assert.That(AiDialogueGenerator.IsRetiredKkuModel(null), Is.False);
        }

        [TestCase("gemini-4-argon")]
        [TestCase("gemini-4-carbon")]
        [TestCase("gemini-4-neon")]
        [TestCase("medgemma2-4b")]
        [TestCase("medgemma-latest")]
        [TestCase("qwen3.8-27b")]
        [TestCase("qwen4-35b")]
        [TestCase("qwen-latest")]
        public void ModelsThatDoNotWorkInTheGameAreNeverOffered(string id)
        {
            // PR #9 playtest (2026-12-12) and the 2026-12-29 benchmark, also after "โหลดรายชื่อล่าสุด".
            Assert.That(AiDialogueGenerator.IsUnusableKkuModel(id), Is.True);
            Assert.That(AiDialogueGenerator.IsRetiredKkuModel(id), Is.True, "a saved choice moves to the default");
            Assert.That(AiSettingsPanel.OfferedModels(AiProviderType.KkuIntelsphere, new[] { id, "glm-5.2-maas" }),
                Is.EqualTo(new[] { "glm-5.2-maas" }));
            Assert.That(AiSettingsPanel.OfferedModels(AiProviderType.OpenAiCompatible, new[] { id }),
                Is.EqualTo(new[] { id }), "only KKU's list is filtered");
        }

        [Test]
        public void ModelsSayHowSmartAndHowFastTheyAre()
        {
            bool warning;
            Assert.That(AiSettingsPanel.ModelTag(AiProviderType.KkuIntelsphere, AiDialogueGenerator.DefaultKkuModel, out warning),
                Is.EqualTo("ค่าเริ่มต้น  •  แนะนำมาก  •  ฉลาดที่สุด | ตอบไวมาก"));
            Assert.That(warning, Is.False);
            Assert.That(AiSettingsPanel.ModelTag(AiProviderType.KkuIntelsphere, "muse-spark-1.3", out warning),
                Is.EqualTo("แนะนำมาก  •  ฉลาดที่สุด | ตอบไวมาก"));
            foreach (string id in new[] { "muse-latest", "gemma-latest", "gemma4-26b", "deepseek-v4.1-flash-maas" })
                Assert.That(AiSettingsPanel.ModelTag(AiProviderType.KkuIntelsphere, id, out warning), Does.StartWith("แนะนำ  •  "), id);
            Assert.That(AiSettingsPanel.ModelTag(AiProviderType.KkuIntelsphere, "grok-latest", out warning),
                Is.EqualTo("ฉลาดที่สุด | ตอบช้ามาก"), "too slow to recommend");
            Assert.That(AiSettingsPanel.ModelTag(AiProviderType.KkuIntelsphere, "glm-5.2-maas", out warning), Does.Not.Contain("แนะนำ"));
            Assert.That(AiSettingsPanel.ModelTag(AiProviderType.KkuIntelsphere, "a-new-model", out warning), Is.Empty);
        }

        [TestCase("muse-wonder-1.0")]
        [TestCase("muse-spark-1.3")]
        [TestCase("muse-latest")]
        [TestCase("gemma-latest")]
        [TestCase("gemma4-26b")]
        [TestCase("gemini-latest")]
        public void ModelsThatAnswerAgainAreOfferedAndAChoiceOfThemIsKept(string id)
        {
            Assert.That(AiSettingsPanel.OfferedModels(AiProviderType.KkuIntelsphere, new[] { id }), Is.EqualTo(new[] { id }));
            Assert.That(AiDialogueGenerator.StartingKkuModel(id, AiDialogueGenerator.DefaultKkuModel), Is.EqualTo(id));
        }

        [Test]
        public void TheModelListFollowsTheRankingWhateverOrderTheServiceSendsIt()
        {
            List<string> makers = new List<string>();
            List<string> ids = new List<string>();
            foreach (KeyValuePair<string, List<string>> group in AiSettingsPanel.GroupByVendor(new[]
                     { "a-new-model", "deepseek-latest", "deepseek-v4.1-flash-maas", "gemini-latest", "gemma-latest",
                       "glm-latest", "grok-latest", "muse-latest", "muse-new", "muse-spark-1.3", "muse-wonder-1.0" }))
            {
                makers.Add(group.Key);
                ids.AddRange(group.Value);
            }

            Assert.That(makers, Is.EqualTo(new[] { "Meta", "Google", "DeepSeek", "xAI", "Z.ai", "อื่นๆ" }));
            Assert.That(ids, Is.EqualTo(new[]
            {
                "muse-wonder-1.0", "muse-spark-1.3", "muse-latest", "muse-new", "gemma-latest", "gemini-latest",
                "deepseek-v4.1-flash-maas", "deepseek-latest", "grok-latest", "glm-latest", "a-new-model",
            }));
        }

        [Test]
        public void StelleKnowsTheSongButNotItsWordsUntilSheSeesThem()
        {
            // PR #9 playtest: asked to sing after the music box played, she
            // answered nonsense because nothing told her what she knows.
            State.SetFlag("room03_entered");
            Assert.That(StelleNotes(), Does.Not.Contain("เนื้อเพลง"));

            State.SetFlag("ghost_lullaby_played");
            Assert.That(StelleNotes(), Does.Contain("รู้จักเพลงนี้").And.Contain("จำเนื้อร้องไม่ได้").And.Contain("ถ้ามีเนื้อเพลงให้ดู"));
            Assert.That(StelleNotes(), Does.Not.Contain("หลับเถิดนะ"), "the lost line stays hers to remember");

            State.SetFlag("stelle_sang_verse");
            Assert.That(StelleNotes(), Does.Contain("หลับเถิดนะ").And.Not.Contain("จำเนื้อร้องไม่ได้"));
        }

        [TestCase("ร้องเพลงให้ฟังหน่อยได้ไหม")]
        [TestCase("รู้จักเพลงนี้ไหม")]
        public void AskingAboutTheSongBringsTheRoomFactsAlong(string message)
        {
            State.SetFlag("room03_entered");
            State.SetFlag("ghost_lullaby_played");
            string prompt = AiDialogueGenerator.BuildReplyPrompt(
                "Stelle", "Stelle", "context", message, null, Build("Stelle", "Room03", askedForHint: false));
            Assert.That(prompt, Does.Contain("[lullaby_nights]").And.Contain("จำเนื้อร้องไม่ได้"));
        }

        [Test]
        public void SmallTalkStillCarriesWhatTheNpcKnows()
        {
            State.SetFlag("room03_entered");
            string prompt = AiDialogueGenerator.BuildReplyPrompt(
                "Stelle", "Stelle", "context", "หนาวไหม", null, Build("Stelle", "Room03", askedForHint: false));
            Assert.That(prompt, Does.Contain("[parlor_cold]"));
            Assert.That(prompt, Does.Not.Contain("[key_in_ashes]"));
        }

        private string StelleNotes()
        {
            return string.Join(" ", Build("Stelle", "Room03", askedForHint: false).ActiveNotes);
        }

        [Test]
        public void KkuModelsAreGroupedByTheirMaker()
        {
            Assert.That(AiSettingsPanel.VendorOf(AiDialogueGenerator.DefaultKkuModel), Is.EqualTo("Meta"));
            Assert.That(AiSettingsPanel.VendorOf("deepseek-latest"), Is.EqualTo("DeepSeek"));
            Assert.That(AiSettingsPanel.VendorOf("gpt-5.6-terra"), Is.EqualTo("OpenAI"));
            Assert.That(AiSettingsPanel.VendorOf("medgemma2-26b"), Is.EqualTo("Google"));
            Assert.That(AiSettingsPanel.VendorOf("glm-5.2-maas"), Is.EqualTo("Z.ai"));
            Assert.That(AiSettingsPanel.VendorOf("claude-sonnet-5"), Is.EqualTo("Anthropic"));
            Assert.That(AiSettingsPanel.VendorOf("gemini-3.8-flash"), Is.EqualTo("Google"));
            Assert.That(AiSettingsPanel.VendorOf("qwen3.7-max"), Is.EqualTo("Qwen"));
            Assert.That(AiSettingsPanel.VendorOf("12345"), Is.EqualTo("อื่นๆ"));
        }

        private static GeneratedChatReply Answer(string text, params string[] ids)
        {
            return new GeneratedChatReply { reply = text, playerTone = "neutral", referencedFactIds = ids };
        }

        [TestCase("{fact:alice_memory}", "{fact:alice_memory}")]
        [TestCase("...ไม่รู้สิ {fact:alice_memory}", "...ไม่รู้สิ\n{fact:alice_memory}")]
        [TestCase("...ไม่รู้สิ จำได้แค่ว่า {fact:alice_memory}", "...ไม่รู้สิ\n{fact:alice_memory}")]
        [TestCase("...จำไม่ได้หรอก {fact:alice_memory}", "...จำไม่ได้หรอก\n{fact:alice_memory}")]
        [TestCase("...ฉันก็ไม่รู้เหมือนกัน ที่นี่ไม่มีหน้าต่าง {fact:alice_memory}", "...ฉันก็ไม่รู้เหมือนกัน\n{fact:alice_memory}")]
        [TestCase("{fact:alice_memory} นะ", "{fact:alice_memory}")]
        [TestCase("- \"{fact:alice_memory}\"", "{fact:alice_memory}")]
        [TestCase("{fact:alice_memory} แล้วเธอล่ะ จำอะไรได้บ้าง", "{fact:alice_memory}\nแล้วเธอล่ะ จำอะไรได้บ้าง")]
        [TestCase("อย่ามองฉันแบบนั้น {fact:alice_memory}", "อย่ามองฉันแบบนั้น\n{fact:alice_memory}")]
        public void AFactInsideASentenceIsPutOnItsOwnLine(string said, string shown)
        {
            // The playtest: "เธออยู่ที่นี่มากี่วันแล้วเหรอ" got an unrelated stock line.
            State.SetCurrentScene("Room01");
            var context = AiDialogueGenerator.BuildKnowledgeContext("Alice", "เธออยู่ที่นี่มากี่วันแล้วเหรอ");
            GeneratedChatReply reply = Answer(said, "alice_memory"), grounded;
            string reason;
            Assert.That(NpcReplyPolicy.TryRepair(context, reply, out reason), Is.True, reason);
            Assert.That(reply.reply, Is.EqualTo(shown));
            Assert.That(NpcReplyPolicy.TryGroundReply(context, reply, out grounded, out reason), Is.True, reason);
            Assert.That(grounded.reply, Does.Contain("ความจำสุดท้าย"));
        }

        [TestCase("ฉันโกหก {fact:door_locked}")]
        [TestCase("ไม่จริงหรอกที่ {fact:door_locked}")]
        [TestCase("{fact:door_locked} แต่ก่อนหน้านี้อาจจะเปิดอยู่")]
        public void WordsThatWouldChangeAFactAreNotShownBesideIt(string said)
        {
            State.SetCurrentScene("Room01");
            GeneratedChatReply reply = Answer(said, "door_locked");
            string reason;
            Assert.That(NpcReplyPolicy.TryRepair(Build("Alice", "Room01", false), reply, out reason), Is.True, reason);
            Assert.That(reply.reply, Is.EqualTo("{fact:door_locked}"));
        }

        [Test]
        public void OnlyTheSentenceThatIsNotAllowedIsLeftOut()
        {
            State.SetCurrentScene("Room01");
            GeneratedChatReply reply = Answer("...ฉันก็คิดถึงบ้านเหมือนกัน\nรหัสคือ 4592");
            string reason;
            Assert.That(NpcReplyPolicy.TryRepair(Build("Alice", "Room01", false), reply, out reason), Is.True, reason);
            Assert.That(reply.reply, Is.EqualTo("...ฉันก็คิดถึงบ้านเหมือนกัน"));
        }

        [TestCase("รหัสคือ 4592")]
        [TestCase("...\nรหัสคือ 4592")]
        [TestCase("สี่\nห้า\nเก้า\nสอง")]
        [TestCase("{fact:drawer_code}")]
        [TestCase("ฉันจำได้ {fact:drawer_code} นะ")]
        [TestCase("ฉันมีน้องชายรออยู่ที่บ้าน")]
        [TestCase("{fact:alice_brother} นะ")]
        [TestCase("{fact:made_up} นะ")]
        public void RepairNeverLetsALockedDetailThrough(string said)
        {
            State.SetCurrentScene("Room01");
            GeneratedChatReply reply = Answer(said);
            string reason;
            Assert.That(NpcReplyPolicy.TryRepair(Build("Alice", "Room01", false), reply, out reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.That(reply.reply, Is.EqualTo(said), "an answer that cannot be used is left as it was");
        }

        // Sena is left out: restating her demand whatever is asked is her character.
        [TestCase("Alice", "Room01")]
        [TestCase("Rina", "Room03")]
        [TestCase("Stelle", "Room03")]
        public void AQuestionNeverGetsAStockLineThatIgnoresIt(string npc, string room)
        {
            State.SetCurrentScene(room);
            const string question = "เธออยู่ที่นี่มากี่วันแล้วเหรอ";
            NpcProfileData profile = KnowledgeLibrary.GetNpc(npc);
            var context = AiDialogueGenerator.BuildKnowledgeContext(npc, question);
            Assert.That(profile.questionReplies, Does.Contain(NpcOfflineReplies.Build(context, question, State).reply));
            const string remark = "ห้องนี้เงียบดีนะ";
            context = AiDialogueGenerator.BuildKnowledgeContext(npc, remark);
            Assert.That(profile.questionReplies, Does.Not.Contain(NpcOfflineReplies.Build(context, remark, State).reply));
        }

        [Test]
        public void EveryoneStartsOnTheDefaultModelOnceAndThenKeepsTheirChoice()
        {
            const string normal = AiDialogueGenerator.DefaultKkuModel;
            Assert.That(AiDialogueGenerator.StartingKkuModel("glm-5.2-maas", ""), Is.EqualTo(normal), "saved before this default");
            Assert.That(AiDialogueGenerator.StartingKkuModel("glm-5.2-maas", normal), Is.EqualTo("glm-5.2-maas"), "picked since");
            Assert.That(AiDialogueGenerator.StartingKkuModel("gemini-4-neon", normal), Is.EqualTo(normal), "does not work");
            Assert.That(AiDialogueGenerator.StartingKkuModel("", normal), Is.EqualTo(normal));
        }

        [Test]
        public void SenasRiddleAlwaysComesWithItsTranslation()
        {
            foreach (string name in new[] { "Sena_Riddle", "Sena_RiddleTaunt" })
            {
                DialogueData dialogue = LoadDialogue(name);
                List<string> all = new List<string>(dialogue.lines);
                all.AddRange(dialogue.returnLines);
                int restated = 0;
                foreach (string line in all)
                {
                    if (line.Contains("วิ่งนำหน้า"))
                    {
                        restated++;
                        Assert.That(line, Does.Contain(UnityEditor.AssetDatabase.LoadAssetAtPath<InputPuzzleData>("Assets/Data/Puzzles/Sena_Riddle.asset").translation), name);
                    }
                }

                Assert.That(restated, Is.GreaterThan(0), name + " should restate the riddle");
            }
        }

        [Test]
        public void ASnapshotRoundTripsThroughJson()
        {
            State.SetCurrentScene("Room03");
            State.SetFlag("saw_mirror_message");
            State.AddItem("winding_key");
            State.ChangeRelationship("Stelle", 10);
            State.ChangeNpcRelationship("Rina", "Stelle", 20);
            State.AddConversationTurn("Stelle", "player", "ไม่ต้องกลัว");
            State.RecordConversation("Stelle");

            string json = JsonUtility.ToJson(State.CreateSnapshot());

            GameObject other = new GameObject("RestoredState");
            GameState restored = other.AddComponent<GameState>();
            try
            {
                restored.RestoreSnapshot(JsonUtility.FromJson<StateSnapshot>(json));
                Assert.That(restored.GetCurrentScene(), Is.EqualTo("Room03"));
                Assert.That(restored.HasFlag("saw_mirror_message"), Is.True);
                Assert.That(restored.HasItem("winding_key"), Is.True);
                Assert.That(restored.GetRelationship("Stelle"), Is.EqualTo(45));
                Assert.That(restored.GetNpcRelationship("Stelle", "Rina"), Is.EqualTo(58));
                Assert.That(restored.GetConversationLog("Stelle")[0].Text, Is.EqualTo("ไม่ต้องกลัว"));
                Assert.That(restored.GetConversationCount("Stelle"), Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        }
    }
}
