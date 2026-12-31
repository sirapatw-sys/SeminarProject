using System.Collections;
using System.IO;
using System.Reflection;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Not a check: saves screenshots of the screens fixed after the PR #9
/// playtest to Logs/UiCapture so a person can look at them. Explicit, so
/// it runs only when asked for by name.
/// </summary>
[Explicit]
public class UiCaptureTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Logs/UiCapture";
    private bool originalPersistence, originalTitle, originalIntro;
    private DialogueData dialogue;

    private static GameState State { get { return GameState.Instance; } }
    private static DialogueManager Dialogue { get { return DialogueManager.Instance; } }

    private class NoAi : IAiDialogueProvider
    {
        public bool CanGenerate { get { return false; } }
        public string LastError { get { return string.Empty; } }
        public IEnumerator Generate(MiniEventData data, System.Action<GeneratedDialogueContent> done) { done(null); yield break; }
        public IEnumerator GenerateReply(string id, string name, string context, string message,
            System.Action<GeneratedChatReply> done, string personality = null) { done(null); yield break; }
    }

    [UnitySetUp]
    public IEnumerator Setup()
    {
        Directory.CreateDirectory(Folder);
        originalPersistence = SaveSystem.PersistenceEnabled; SaveSystem.PersistenceEnabled = false;
        originalTitle = TitleMenu.IsOpen; originalIntro = IntroSequence.IsPlaying;
        DialogueProviders.Override = new NoAi();
        GameDefinition.Override = null; KnowledgeLibrary.ClearCache();
        yield break;
    }

    [TearDown]
    public void Cleanup()
    {
        if (Dialogue != null) Dialogue.HideDialogue();
        HintRequestPanel.Close(); HintShopUI.Close(); KeypadLockUI.Close(); MysteryGame.Story.DeductionBoardUI.Close();
        if (dialogue != null) Object.DestroyImmediate(dialogue);
        DialogueProviders.Override = null; KnowledgeLibrary.ClearCache();
        SaveSystem.PersistenceEnabled = originalPersistence;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, originalTitle);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, originalIntro);
    }

    private IEnumerator Enter(string scene)
    {
        RoomTransitionManager.CloseRoomOverlays();
        yield return SceneManager.LoadSceneAsync(scene); yield return null;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, false);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, false);
        RoomTransitionManager.CloseRoomOverlays(); State.ResetState(); State.SetCurrentScene(scene);
        yield return null;
    }

    private static IEnumerator Shot(string name)
    {
        for (int i = 0; i < 6; i++) yield return null;
        yield return new WaitForEndOfFrame();
        Texture2D texture = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), texture.EncodeToPNG());
        Object.Destroy(texture);
    }

    private void Talk(string npc)
    {
        if (dialogue != null) Object.DestroyImmediate(dialogue);
        dialogue = ScriptableObject.CreateInstance<DialogueData>();
        dialogue.dialogueId = "ui_capture_" + npc; dialogue.speakerId = npc; dialogue.speakerName = npc;
        dialogue.lines.Add("...");
        Dialogue.StartDialogue(dialogue, null, isEvent: true);
    }

    private static T Load<T>(string path) where T : Object
    {
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
    }

    [UnityTest]
    public IEnumerator CaptureFixedScreens()
    {
        // 1. Room01: Alice's bubble while her event "!" is up.
        yield return Enter("Room01");
        var events = Object.FindObjectsOfType<NpcEventController>();
        foreach (var e in events) e.enabled = false;
        foreach (var actor in Object.FindObjectsOfType<MysteryGame.Companions.NpcCompanionController>())
        {
            if (actor.Scenario == null || actor.Scenario.npcId != "Alice") continue;
            var controller = actor.GetComponent<NpcEventController>();
            if (controller != null)
            {
                controller.enabled = true;
                var list = (System.Collections.Generic.List<MiniEventData>)typeof(NpcEventController)
                    .GetField("events", Private).GetValue(controller);
                typeof(NpcEventController).GetMethod("SetPendingEvent", Private)
                    .Invoke(controller, new object[] { list[0], null, false, null });
            }
            typeof(MysteryGame.Companions.NpcCompanionController).GetMethod("Say", Private)
                .Invoke(actor, new object[] { "ฉันจะช่วยดูกล่องตรงนั้นให้นะ ถ้าเจออะไรจะบอกทันที" });
            Camera.main.transform.position = new Vector3(actor.transform.position.x, actor.transform.position.y,
                Camera.main.transform.position.z);
        }
        yield return Shot("1_room01_alice_bubble_and_event");

        // 1b. A regenerated placeholder face in the emotion box (was white
        // with a black "placeholder" strip).
        Talk("Alice");
        yield return null;
        typeof(DialogueManager).GetMethod("ShowEmotion", Private).Invoke(Dialogue, new object[] { "Alice", "happy" });
        yield return new WaitForSecondsRealtime(0.4f);
        yield return Shot("1b_room01_alice_placeholder_face");
        Dialogue.HideDialogue();

        // 2. Room03: showing the torn lullaby to a calm Stelle (reply had [Stelle:cry]).
        yield return Enter("Room03");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        var system = new GameObject("CaptureInteractions").AddComponent<InteractionSystem>();
        string response;
        State.SetFlag("saw_mirror_message");
        system.TryExecute(Load<InteractionData>("Assets/Data/Interactions/MusicBox_R3_Data.asset"), out response);
        State.SetFlag("found_winding_key"); State.AddItem("winding_key");
        system.TryExecute(Load<InteractionData>("Assets/Data/Interactions/MusicBoxWind_R3_Data.asset"), out response);
        system.TryExecute(Load<InteractionData>("Assets/Data/Interactions/ToyChest_R3_Data.asset"), out response);
        State.SetRelationship("Stelle", 55);
        Talk("Stelle");
        for (int i = 0; i < 4 && !Dialogue.CanShareEvidence; i++)
        {
            Dialogue.NextLine();
            yield return null;
        }
        Debug.Log("UiCapture: share torn_lullaby = " + Dialogue.TryShareEvidence("torn_lullaby"));
        yield return Shot("2_room03_stelle_lullaby_reaction");
        Dialogue.HideDialogue();

        // 3. Room02: the hint window when asking Sena.
        yield return Enter("Room02");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        Talk("Sena");
        yield return null;
        HintRequestPanel.Show(Dialogue);
        yield return Shot("3_room02_sena_hint_window");
        HintRequestPanel.Close();
        Dialogue.HideDialogue();

        // 4. Every keypad puzzle (Room02's clockwork panel was cut off), with
        // its failure message showing.
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:InputPuzzleData"))
        {
            var puzzle = Load<InputPuzzleData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (puzzle == null || !puzzle.numeric || puzzle.acceptedAnswers == null || puzzle.acceptedAnswers.Count != 1) continue;
            KeypadLockUI.Show(puzzle.acceptedAnswers[0], puzzle.title, puzzle.question);
            yield return null;
            var keypad = Object.FindObjectOfType<KeypadLockUI>();
            typeof(KeypadLockUI).GetField("statusMessage", Private).SetValue(keypad, puzzle.failureMessage);
            typeof(KeypadLockUI).GetField("statusColor", Private).SetValue(keypad, new Color(1f, 0.55f, 0.45f));
            yield return Shot("4_keypad_" + puzzle.puzzleId);
            KeypadLockUI.Close();
        }

        // 4b. The hint shop (same rounded panel as the hint window).
        HintShopUI.Show();
        yield return Shot("4b_hint_shop");
        HintShopUI.Close();

        // 5. Room04: the truth board.
        yield return Enter("Room04");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        MysteryGame.Story.DeductionBoardUI.Show(Load<MysteryGame.Story.DeductionData>("Assets/Data/Story/Room04_Truth.asset"), null);
        yield return Shot("5_room04_truth_board");
    }

    private static string[] Pages(string interaction)
    {
        return Load<InteractionData>("Assets/Data/Interactions/" + interaction + "_Data.asset").interactionMessage
            .Split(new[] { '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>The second PR #9 playtest (2026-12-06).</summary>
    [UnityTest]
    public IEnumerator CaptureSecondPlaytestScreens()
    {
        // 6. Room04: "this is your own handwriting" larger, under the name.
        yield return Enter("Room04");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        string[] desk = Pages("Desk_R4");
        Dialogue.StartDialogue("สมุดบันทึกบนโต๊ะ", desk, false);
        for (int i = 1; i < desk.Length; i++) { yield return null; Dialogue.NextLine(); }
        yield return Shot("6_room04_own_handwriting");
        Dialogue.HideDialogue();

        // 7. A highlighted item name (the pocket watch).
        Dialogue.StartDialogue("ลิ้นชัก", Pages("Drawer_R4"), false);
        yield return Shot("7_room04_highlighted_item");
        Dialogue.HideDialogue();

        // 8. Everyone reacts to being back in the first room.
        var back = Load<DialogueData>("Assets/Data/Dialogue/Room04_Return.asset");
        Dialogue.StartDialogue(back, null, isEvent: true);
        yield return Shot("8a_room04_return_alice");
        Dialogue.NextLine(); yield return null;
        yield return Shot("8b_room04_return_rina");
        Dialogue.HideDialogue();

        // 9. The truth board after a looping night: wrong answers marked.
        var board = Load<MysteryGame.Story.DeductionData>("Assets/Data/Story/Room04_Truth.asset");
        State.SetFlag(MysteryGame.Story.DeductionEngine.WrongLastNightFlag(board, "q2"));
        State.SetFlag(MysteryGame.Story.DeductionEngine.WrongLastNightFlag(board, "q4"));
        foreach (string flag in new[] { "compared_handwriting", "counted_tally", "inspected_wall_clock", "inspected_clock_r3", "inspected_family_photo",
                                        "read_ledger", "lullaby_finished", "pocket_watch_running", "sena_passed", "inspected_chest_r2" })
            State.SetFlag(flag);
        foreach (string q in new[] { "q1", "q3" })
        {
            var right = board.FindQuestion(q).options.Find(o => o.correct);
            State.SetFlag(MysteryGame.Story.DeductionEngine.AnsweredFlag(board, q));
            State.SetFlag(MysteryGame.Story.DeductionEngine.CorrectFlag(board, q));
            State.SetFlag(MysteryGame.Story.DeductionEngine.ChoseFlag(board, q, right.optionId));
            State.SetFlag(MysteryGame.Story.DeductionEngine.ConfirmedRightFlag(board, q));
        }
        MysteryGame.Story.DeductionBoardUI.Show(board, null);
        yield return Shot("9_room04_board_wrong_marks");
        MysteryGame.Story.DeductionBoardUI.Close();

        // 10. Room02: the gear panel after four wrong times.
        yield return Enter("Room02");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        var gears = Load<InputPuzzleData>("Assets/Data/Puzzles/Clockwork_Code.asset");
        KeypadLockUI.Show(gears.acceptedAnswers[0], gears.title, gears.question);
        yield return null;
        KeypadLockUI.ShowFailureMessage(gears.FailureMessageAfter(4));
        yield return Shot("10_room02_gear_panel_hint");
        KeypadLockUI.Close();

        // 11. The AI settings window, wider, with the new default.
        AiSettingsPanel.Open();
        yield return Shot("11_ai_settings");
        AiSettingsPanel.Close();

        // 12. The redrawn item pictures.
        foreach (string item in new[] { "paper", "pocket_watch" })
        {
            ItemPopupUI.ShowItem(item);
            for (int i = 0; i < 30 && !ItemPopupUI.IsBusy; i++) yield return null;
            yield return Shot("12_item_" + item);
            typeof(ItemPopupUI).GetMethod("ClosePopup", Private).Invoke(Object.FindObjectOfType<ItemPopupUI>(), new object[] { false });
        }
    }

    /// <summary>Room01's two-hand box: Alice holding her side, then the box open.</summary>
    [UnityTest]
    public IEnumerator CaptureTwoHandBox()
    {
        yield return Enter("Room01");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        MysteryGame.Companions.NpcCompanionController alice = null;
        foreach (var actor in Object.FindObjectsOfType<MysteryGame.Companions.NpcCompanionController>())
            if (actor.Scenario != null && actor.Scenario.npcId == "Alice") alice = actor;
        Assert.That(alice, Is.Not.Null);
        var box = alice.Scenario.stations.Find(s => s.id == "two_hands_box");
        var player = GameObject.FindGameObjectWithTag("Player");
        alice.transform.position += (Vector3)(box.companionPoint - alice.Feet);
        player.transform.position += (Vector3)(box.playerPoint - alice.PlayerFeet);
        Vector2 center = (box.companionPoint + box.playerPoint) * 0.5f;
        Camera.main.transform.position = new Vector3(center.x, center.y + 0.6f, Camera.main.transform.position.z);
        Camera.main.orthographicSize *= 0.6f;
        yield return null;
        yield return Shot("13a_box_idle");
        Assert.That(alice.RequestHelp(box), Is.True);
        for (int i = 0; i < 40 && alice.Mode != MysteryGame.Companions.CompanionMode.Helping; i++) { alice.Tick(0.1f); yield return null; }
        player.transform.position += (Vector3)(box.playerPoint - alice.PlayerFeet);
        alice.Tick(1.2f); yield return null;
        yield return Shot("13b_box_holding");
        alice.Tick(0.9f); yield return null;
        yield return Shot("13c_box_holding_later");
        alice.Tick(1.5f); yield return null;
        Assert.That(alice.IsCompleted(box), Is.True);
        DialogueManager.Instance.HideDialogue();
        yield return Shot("13d_box_open");
    }
}
