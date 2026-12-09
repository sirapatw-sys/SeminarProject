using System;
using System.Collections;
using System.Reflection;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Story v2 phase 8 in the real Room01 dialogue with Alice: she listens while
/// the player types, reacts the moment a message is sent, thinks while the
/// reply is pending, and settles when the talk closes.
/// </summary>
public class ExpressionPlayTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private class Provider : IAiDialogueProvider
    {
        public bool Hang = true;
        public bool CanGenerate { get { return true; } }
        public string LastError { get { return string.Empty; } }
        public IEnumerator Generate(MiniEventData data, Action<GeneratedDialogueContent> done) { done(null); yield break; }
        public IEnumerator GenerateReply(string id, string name, string context, string message,
            Action<GeneratedChatReply> done, string personality = null)
        {
            if (Hang) yield return new WaitForSecondsRealtime(60f);
            done(null);
        }
    }

    private Provider provider;
    private DialogueData dialogue;
    private bool originalPersistence, originalTitle, originalIntro;

    private static DialogueManager Dialogue { get { return DialogueManager.Instance; } }
    private static TMP_InputField Input { get { return (TMP_InputField)typeof(DialogueManager).GetField("chatInput", Private).GetValue(Dialogue); } }

    [UnitySetUp]
    public IEnumerator Setup()
    {
        originalPersistence = SaveSystem.PersistenceEnabled; SaveSystem.PersistenceEnabled = false;
        originalTitle = TitleMenu.IsOpen; originalIntro = IntroSequence.IsPlaying;
        provider = new Provider(); DialogueProviders.Override = provider;
        KnowledgeLibrary.ClearCache(); RoomTransitionManager.CloseRoomOverlays();
        yield return SceneManager.LoadSceneAsync("Room01"); yield return null;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, false);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, false);
        RoomTransitionManager.CloseRoomOverlays(); GameState.Instance.ResetState();
        foreach (var item in UnityEngine.Object.FindObjectsOfType<NpcEventController>()) item.enabled = false;
        dialogue = ScriptableObject.CreateInstance<DialogueData>();
        dialogue.dialogueId = "expression_test"; dialogue.speakerId = "Alice";
        dialogue.speakerName = "Alice"; dialogue.lines.Add("บททดสอบ");
        Dialogue.StartDialogue(dialogue, null, isEvent: true);
        yield return null;
    }

    [TearDown]
    public void Cleanup()
    {
        if (Dialogue != null) Dialogue.HideDialogue();
        if (dialogue != null) UnityEngine.Object.DestroyImmediate(dialogue);
        DialogueProviders.Override = null; KnowledgeLibrary.ClearCache();
        SaveSystem.PersistenceEnabled = originalPersistence;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, originalTitle);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, originalIntro);
    }

    private static NpcExpressionController Alice
    {
        get
        {
            var controller = NpcExpressionController.For("Alice");
            Assert.That(controller, Is.Not.Null, "NPCInteraction attaches the controller");
            return controller;
        }
    }

    [UnityTest]
    public IEnumerator TypingMakesHerListen()
    {
        Assert.That(Alice.Current, Is.EqualTo(NpcExpressionController.Mode.Idle));
        Input.text = "อลิ";
        yield return null;
        Assert.That(Alice.Current, Is.EqualTo(NpcExpressionController.Mode.Listening));
        Assert.That(Alice.GetComponent<CharacterVisualController>().Listening, Is.True);
    }

    [UnityTest]
    public IEnumerator SendingReactsAtOnceThenThinks()
    {
        Input.text = "ขอบคุณนะ";
        Dialogue.SendTypedMessage();
        Assert.That(Alice.LastEmotion, Is.EqualTo(KnowledgeLibrary.GetNpc("Alice")
            .ReactionFor(PlayerToneClassifier.Read("ขอบคุณนะ").Tone).emotionId), "reacted in the same frame");
        Assert.That(Alice.Current, Is.EqualTo(NpcExpressionController.Mode.Thinking));
        yield return null;
        Assert.That(Alice.GetComponent<CharacterVisualController>().Thinking, Is.True);
    }

    [UnityTest]
    public IEnumerator ClosingWhileThinkingReturnsToIdle()
    {
        Input.text = "ทำไงต่อดี";
        Dialogue.SendTypedMessage();
        yield return null;
        Assert.That(Alice.Current, Is.EqualTo(NpcExpressionController.Mode.Thinking));
        Dialogue.HideDialogue();
        yield return null;
        Assert.That(Alice.Current, Is.EqualTo(NpcExpressionController.Mode.Idle));
        Assert.That(Alice.GetComponent<CharacterVisualController>().Thinking, Is.False);
    }

    [UnityTest]
    public IEnumerator TheReplyEndsTheThinking()
    {
        provider.Hang = false;
        Input.text = "สวัสดี";
        Dialogue.SendTypedMessage();
        yield return null; yield return null;
        Assert.That(Alice.Current, Is.Not.EqualTo(NpcExpressionController.Mode.Thinking));
        Assert.That(Alice.GetComponent<CharacterVisualController>().Thinking, Is.False);
    }

    [UnityTest]
    public IEnumerator UnknownFacesAndGesturesNeverThrow()
    {
        Assert.DoesNotThrow(() => Alice.Play("no_such_face", "no_such_gesture", 99, PlayerTone.Neutral));
        Assert.DoesNotThrow(() => Alice.Play(null, null, 0, PlayerTone.Cold));
        yield return null;
        Assert.That(Alice.LastEmotion, Is.EqualTo(KnowledgeLibrary.GetNpc("Alice").ReactionFor(PlayerTone.Cold).emotionId));
    }
}
