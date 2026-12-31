using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Story v2 phase 3 in the real Room01 dialogue: a bought hint is charged
/// only once it is shown, never when the talk closes first, and a tier
/// already bought is free to read again.
/// </summary>
public class HintPurchasePlayTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private class Provider : IAiDialogueProvider
    {
        public bool Hang;
        public int Calls;
        public bool CanGenerate { get { return true; } }
        public string LastError { get { return string.Empty; } }
        public IEnumerator Generate(MiniEventData data, Action<GeneratedDialogueContent> done) { done(null); yield break; }
        public IEnumerator GenerateReply(string id, string name, string context, string message,
            Action<GeneratedChatReply> done, string personality = null)
        {
            Calls++;
            return Run(done);
        }
        private IEnumerator Run(Action<GeneratedChatReply> done)
        {
            if (Hang) { yield return new WaitForSecondsRealtime(60f); yield break; }
            done(null);   // no usable AI text: the authored hint is shown
        }
    }

    private Provider provider;
    private DialogueData dialogue;
    private bool originalPersistence, originalTitle, originalIntro;

    private static object Field(object target, string name)
    { return target.GetType().GetField(name, Private).GetValue(target); }

    private static GameState State { get { return GameState.Instance; } }
    private static DialogueManager Dialogue { get { return DialogueManager.Instance; } }

    [UnitySetUp]
    public IEnumerator Setup()
    {
        originalPersistence = SaveSystem.PersistenceEnabled; SaveSystem.PersistenceEnabled = false;
        originalTitle = TitleMenu.IsOpen; originalIntro = IntroSequence.IsPlaying;
        provider = new Provider(); DialogueProviders.Override = provider;
        GameDefinition.Override = null; KnowledgeLibrary.ClearCache(); RoomTransitionManager.CloseRoomOverlays();
        yield return SceneManager.LoadSceneAsync("Room01"); yield return null;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, false);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, false);
        RoomTransitionManager.CloseRoomOverlays(); State.ResetState();
        foreach (var item in UnityEngine.Object.FindObjectsOfType<NpcEventController>()) item.enabled = false;
        State.SetRelationship("Alice", 50);
        dialogue = ScriptableObject.CreateInstance<DialogueData>();
        dialogue.dialogueId = "hint_purchase_test"; dialogue.speakerId = "Alice";
        dialogue.speakerName = "Alice"; dialogue.lines.Add("บททดสอบ");
        Dialogue.StartDialogue(dialogue, null, isEvent: true);
        yield return null;
    }

    [TearDown]
    public void Cleanup()
    {
        if (Dialogue != null) Dialogue.HideDialogue();
        HintRequestPanel.Close(); HintShopUI.Close(); HintRequestScope.End(); HintStore.Current = null;
        if (dialogue != null) UnityEngine.Object.DestroyImmediate(dialogue);
        DialogueProviders.Override = null; GameDefinition.Override = null; KnowledgeLibrary.ClearCache();
        SaveSystem.PersistenceEnabled = originalPersistence;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, originalTitle);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, originalIntro);
    }

    private bool Busy { get { return (bool)Field(Dialogue, "chatRequestInProgress"); } }

    [UnityTest]
    public IEnumerator BoughtHintIsChargedOnceShown()
    {
        Assert.That(Dialogue.CanRequestHint, Is.True);
        Assert.That(HintWallet.Balance(State), Is.EqualTo(3));
        Assert.That(Dialogue.TryRequestTieredHint(HintTier.Link), Is.Null);
        yield return null; yield return null;
        Assert.That(Busy, Is.False);
        Assert.That(HintWallet.Balance(State), Is.EqualTo(1), "Link costs 2 at relationship 50");
        Assert.That(State.GetJournal().Any(e => e.Id.StartsWith("hint.Room01.") && e.Id.EndsWith(".Alice.T2")), Is.True);
        Assert.That(HintRequestScope.TryGet("Alice", out _), Is.False, "the scope ends with the reply");
        string text = ((TMP_Text)Field(Dialogue, "dialogueText")).text;
        Assert.That(text, Does.Contain(KnowledgeLibrary.GetRoom("Room01").steps[0].normalHint));
    }

    [UnityTest]
    public IEnumerator SameTierAgainIsFree()
    {
        Assert.That(Dialogue.TryRequestTieredHint(HintTier.Link), Is.Null);
        yield return null; yield return null;
        Assert.That(Dialogue.TryRequestTieredHint(HintTier.Link), Is.Null);
        yield return null; yield return null;
        Assert.That(HintWallet.Balance(State), Is.EqualTo(1));
        Assert.That(provider.Calls, Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator ClosingBeforeTheReplyChargesNothing()
    {
        provider.Hang = true;
        Assert.That(Dialogue.TryRequestTieredHint(HintTier.Link), Is.Null);
        yield return null;
        Assert.That(Busy, Is.True);
        Dialogue.HideDialogue();
        Assert.That(HintWallet.Balance(State), Is.EqualTo(3));
        Assert.That(HintRequestScope.TryGet("Alice", out _), Is.False);
    }

    [UnityTest]
    public IEnumerator AboveTheCapIsRefusedWithoutCharge()
    {
        string error = Dialogue.TryRequestTieredHint(HintTier.Solution);
        yield return null;
        Assert.That(error, Is.Not.Null.And.Not.Empty);
        Assert.That(Busy, Is.False);
        Assert.That(provider.Calls, Is.EqualTo(0));
        Assert.That(HintWallet.Balance(State), Is.EqualTo(3));
    }

    [UnityTest]
    public IEnumerator NotEnoughTokensPointsToTheShop()
    {
        HintWallet.TrySpend(State, 3);
        string error = Dialogue.TryRequestTieredHint(HintTier.Direction);
        yield return null;
        Assert.That(error, Does.Contain("ร้านค้า"));
        Assert.That(provider.Calls, Is.EqualTo(0));
        Assert.That(Dialogue.TryRequestTieredHint(HintTier.Nudge), Is.Null, "the free tier still works");
        yield return null; yield return null;
        Assert.That(HintWallet.Balance(State), Is.EqualTo(0));
    }

    [UnityTest]
    public IEnumerator TypedHintRequestsGiveNoHintAndPointToTheButton()
    {
        var input = (TMP_InputField)Field(Dialogue, "chatInput");
        foreach (string message in new[] { "ขอคำใบ้หน่อยได้ไหม", "อลิซ ประตูนั้น จะเปิดได้ยังไง" })
        {
            input.text = message;
            Dialogue.SendTypedMessage();
            yield return null; yield return null;
            Assert.That(Busy, Is.False);
            Assert.That(HintWallet.Balance(State), Is.EqualTo(3));
            Assert.That(State.GetJournal().Any(e => e.Id.StartsWith("hint.")), Is.False, message);
            string text = ((TMP_Text)Field(Dialogue, "dialogueText")).text;
            Assert.That(text, Does.Contain(DialogueManager.HintButtonNotice), message);
            foreach (PuzzleStep step in KnowledgeLibrary.GetRoom("Room01").steps)
                foreach (string hint in new[] { step.nudgeHint, step.vagueHint, step.normalHint, step.explicitHint })
                    if (!string.IsNullOrWhiteSpace(hint)) Assert.That(text, Does.Not.Contain(hint), message);
        }
        Assert.That(Dialogue.TryRequestTieredHint(HintTier.Nudge), Is.Null, "the button still gives one");
        yield return null; yield return null;
        Assert.That(State.GetJournal().Any(e => e.Id.StartsWith("hint.")), Is.True);
        Assert.That(((TMP_Text)Field(Dialogue, "dialogueText")).text, Does.Not.Contain(DialogueManager.HintButtonNotice));
    }
}
