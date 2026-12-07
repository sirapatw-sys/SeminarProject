using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using MysteryGame.Story;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Plays the game from Room01 to the Room04 truth board through the real
/// scene objects, the way a player does: walk up, press E, type codes, talk.
/// Only the critical path is taken (no optional clue), which is the case the
/// PR #9 playtest worried about ("played to the end but the evidence seemed
/// short"). What the player would read at each step goes to
/// Logs/Walkthrough.txt.
/// </summary>
public class GameplayWalkthroughTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<string> report = new List<string>();
    private bool originalPersistence, originalTitle, originalIntro;

    private static GameState State { get { return GameState.Instance; } }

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
        originalPersistence = SaveSystem.PersistenceEnabled; SaveSystem.PersistenceEnabled = false;
        originalTitle = TitleMenu.IsOpen; originalIntro = IntroSequence.IsPlaying;
        DialogueProviders.Override = new NoAi();
        GameDefinition.Override = null; KnowledgeLibrary.ClearCache();
        RoomTransitionManager.CloseRoomOverlays();
        yield return SceneManager.LoadSceneAsync("Room01"); yield return null;
        Settle(false);
        State.ResetState(); State.SetCurrentScene("Room01");
        yield return null;
    }

    [TearDown]
    public void Cleanup()
    {
        RoomTransitionManager.CloseRoomOverlays(); DeductionBoardUI.Close();
        DialogueProviders.Override = null; KnowledgeLibrary.ClearCache();
        SaveSystem.PersistenceEnabled = originalPersistence;
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, originalTitle);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, originalIntro);
        Directory.CreateDirectory("Logs");
        File.WriteAllLines("Logs/Walkthrough.txt", report);
    }

    private void Log(string line) { report.Add(line); Debug.Log("WALK: " + line); }

    private static void Settle(bool events)
    {
        typeof(TitleMenu).GetProperty("IsOpen").SetValue(null, false);
        typeof(IntroSequence).GetProperty("IsPlaying").SetValue(null, false);
        RoomTransitionManager.CloseRoomOverlays();
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = events;
    }

    private static string[] ShownLines()
    {
        return DialogueManager.IsDialogueOpen
            ? (string[])typeof(DialogueManager).GetField("dialogueLines", Private).GetValue(DialogueManager.Instance)
            : new string[0];
    }

    private static ObjectInteraction Find(string interactionId)
    {
        return Object.FindObjectsOfType<ObjectInteraction>()
            .FirstOrDefault(o => o.ActiveData != null && o.ActiveData.interactionId == interactionId);
    }

    private static void StandAt(Vector2 point)
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        var area = player.GetComponent<Collider2D>();
        Vector2 feet = area != null ? (Vector2)area.bounds.center : (Vector2)player.transform.position;
        player.transform.position += (Vector3)(point - feet);
        Physics2D.SyncTransforms();
    }

    /// <summary>Walk up and press E. Returns what was shown, page by page.</summary>
    private IEnumerator Use(string interactionId, string code = null, bool expectSuccess = true)
    {
        RoomTransitionManager.CloseRoomOverlays();
        yield return null;
        var target = Find(interactionId);
        Assert.That(target, Is.Not.Null, interactionId + " is not in " + SceneManager.GetActiveScene().name);
        Assert.That(target.CanFocus, Is.True, interactionId + " offers no prompt");
        StandAt(target.FocusPoint);
        yield return null;
        var data = target.ActiveData;
        target.Interact();
        if (data.soloPreparationSeconds > 0f) yield return new WaitForSeconds(data.soloPreparationSeconds + 0.4f);
        if (KeypadLockUI.IsOpen)
        {
            Assert.That(code, Is.Not.Null, interactionId + " asks for a code");
            var keypad = Object.FindObjectOfType<KeypadLockUI>();
            typeof(KeypadLockUI).GetField("currentInput", Private).SetValue(keypad, code);
            typeof(KeypadLockUI).GetMethod("TrySubmit", Private).Invoke(keypad, null);
            yield return null;
            if (KeypadLockUI.IsOpen)
                Log("   keypad says: " + typeof(KeypadLockUI).GetField("statusMessage", Private).GetValue(keypad));
        }
        yield return null;
        string[] lines = ShownLines();
        Log("[" + SceneManager.GetActiveScene().name + "] E on " + interactionId + (code != null ? " (" + code + ")" : "") +
            ": " + string.Join(" / ", lines.Select(StoryMarkup.Plain)));
        bool done = State.HasFlag("interaction." + interactionId + ".completed") || data.repeatable;
        if (expectSuccess) Assert.That(done || !string.IsNullOrEmpty(data.transitionScene), Is.True, interactionId + " did not complete");
        RoomTransitionManager.CloseRoomOverlays();
    }

    private IEnumerator WaitForRoom(string room)
    {
        float until = Time.realtimeSinceStartup + 20f;
        for (int f = 0; f < 3000 && Time.realtimeSinceStartup < until &&
             (SceneManager.GetActiveScene().name != room || RoomTransitionManager.IsBusy); f++)
            yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(room));
        yield return null;
        Settle(room == "Room04");
        Log("---- entered " + room);
    }

    private static void Type(string message)
    {
        var input = (TMP_InputField)typeof(DialogueManager).GetField("chatInput", Private).GetValue(DialogueManager.Instance);
        input.text = message;
        DialogueManager.Instance.SendTypedMessage();
    }

    private void LogEvidence(DeductionData board)
    {
        var held = DeductionEngine.AvailableEvidence(State, board);
        Log("evidence on the board: " + string.Join(", ", held.Select(e => e.Id)));
        foreach (var q in board.questions)
        {
            var right = q.options.First(o => o.correct);
            var usable = right.acceptedEvidence.Where(id => DeductionEngine.IsHeld(State, id)).ToList();
            Log("  " + q.questionId + " '" + q.prompt + "' right answer has " + usable.Count + "/" + q.requiredEvidenceCount +
                " needed: " + string.Join(", ", usable) + (usable.Count < q.requiredEvidenceCount ? "   <-- NOT ENOUGH" : ""));
        }
    }

    [UnityTest]
    [Timeout(600000)]
    public IEnumerator CriticalPathFromRoom01ToTheTruthBoard()
    {
        // ------------------------------------------------------------ Room01
        Log("---- entered Room01");
        yield return Use("inspect_painting");
        yield return Use("inspect_desk");
        Assert.That(State.HasFlag("found_note"), Is.True);
        yield return Use("open_drawer", "4592");
        Assert.That(State.HasItem("key"), Is.True);
        yield return Use("inspect_door_chain");
        yield return Use("inspect_tally_marks");
        yield return Use("inspect_wall_clock");
        yield return Use("open_door_chain", "703");
        Assert.That(State.HasFlag("door_chain_open"), Is.True);
        yield return Use("unlock_door");
        yield return WaitForRoom("Room02");

        // ------------------------------------------------------------ Room02
        var sena = Object.FindObjectOfType<NpcPuzzleInteraction>();
        Assert.That(sena, Is.Not.Null);
        RoomTransitionManager.CloseRoomOverlays(); StandAt(sena.transform.position); sena.Interact(); yield return null;
        Log("[Room02] talk to Sena: " + string.Join(" / ", ShownLines()));
        Assert.That(State.HasFlag("sena_wants_tome"), Is.True);
        yield return Use("read_ledger");
        yield return Use("take_tome");
        Assert.That(State.HasItem("tome"), Is.True);
        RoomTransitionManager.CloseRoomOverlays(); yield return null;
        sena.Interact(); yield return null;
        Log("[Room02] give the tome: " + string.Join(" / ", ShownLines()));
        Type("พรุ่งนี้"); yield return new WaitForSeconds(0.6f);
        Log("[Room02] answer 'พรุ่งนี้': passed=" + State.HasFlag("sena_passed"));
        Assert.That(State.HasFlag("sena_passed"), Is.True);
        RoomTransitionManager.CloseRoomOverlays(); yield return null;

        // The gate after Sena, before the gears (PR #9 playtest).
        var gate = Find("unlock_celestial_door");
        Assert.That(gate, Is.Not.Null);
        Assert.That(gate.CanFocus, Is.True, "the gate takes E once Sena has stepped aside");
        StandAt(gate.FocusPoint); gate.Interact(); yield return null;
        Log("[Room02] E on the gate before the gears: " + string.Join(" / ", ShownLines()));
        Assert.That(string.Join(" ", ShownLines()), Does.Contain("แผงเฟือง"));

        yield return Use("inspect_clockwork");
        for (int miss = 1; miss <= 4; miss++)
        {
            yield return Use("set_clockwork", "0300", expectSuccess: false);
        }
        yield return Use("set_clockwork", "0301");
        Assert.That(State.HasFlag("clockwork_set"), Is.True);
        yield return Use("unlock_celestial_door");
        yield return WaitForRoom("Room03");

        // ------------------------------------------------------------ Room03
        yield return Use("read_mirror");
        yield return Use("inspect_music_box");
        yield return Use("search_fireplace");
        Assert.That(State.HasItem("winding_key"), Is.True);
        yield return Use("wind_music_box");
        Assert.That(State.HasFlag("ghost_lullaby_played"), Is.True);
        yield return Use("open_toy_chest");

        // Ask Stelle for the verse with the torn sheet, as she starts.
        var stelle = GameObject.Find("Stelle").GetComponent<NPCInteraction>();
        Log("[Room03] Stelle fear=" + State.GetNpcEmotion("Stelle", "fear") + " closeness=" + State.GetRelationship("Stelle"));
        RoomTransitionManager.CloseRoomOverlays(); yield return null;
        stelle.Interact(); yield return null;
        for (int i = 0; i < 6 && !DialogueManager.Instance.CanShareEvidence; i++) { DialogueManager.Instance.NextLine(); yield return null; }
        Assert.That(DialogueManager.Instance.TryShareEvidence("torn_lullaby"), Is.True);
        yield return null;
        Log("[Room03] show Stelle the torn lullaby: " + State.GetConversationLog("Stelle").Last().Text.Replace("\n", " "));
        Log("   sang the verse: " + State.HasFlag("stelle_sang_verse"));
        if (!State.HasFlag("stelle_sang_verse"))
        {
            // What a player must do: wait for her to calm down (3 per minute)
            // or calm her in the quarrel. Model the quarrel's kindest answer.
            State.ChangeNpcEmotion("Stelle", "fear", -30);
            RoomTransitionManager.CloseRoomOverlays(); yield return null;
            stelle.Interact(); yield return null;
            for (int i = 0; i < 6 && !DialogueManager.Instance.CanShareEvidence; i++) { DialogueManager.Instance.NextLine(); yield return null; }
            DialogueManager.Instance.TryShareEvidence("torn_lullaby"); yield return null;
            Log("   after calming her (fear " + State.GetNpcEmotion("Stelle", "fear") + "): sang=" + State.HasFlag("stelle_sang_verse"));
        }
        Assert.That(State.HasFlag("stelle_sang_verse"), Is.True);
        yield return Use("finish_lullaby");
        Assert.That(State.HasFlag("lullaby_finished"), Is.True);
        yield return Use("open_exit_r3");
        yield return WaitForRoom("Room04");

        // ------------------------------------------------------------ Room04
        // Everyone should react to being back in the first room.
        bool reacted = false;
        float giveUp = Time.realtimeSinceStartup + 9f;
        for (int f = 0; f < 2000 && !reacted && Time.realtimeSinceStartup < giveUp; f++)
        {
            reacted = ShownLines().Any(l => l.Contains("ห้องแรก"));
            yield return null;
        }
        Log("[Room04] return scene played by itself: " + reacted + "  " + string.Join(" / ", ShownLines().Select(StoryMarkup.Plain)));
        Assert.That(reacted, Is.True);
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;
        for (int i = 0; i < 8 && DialogueManager.IsDialogueOpen; i++) { DialogueManager.Instance.NextLine(); yield return null; }
        Log("   after reading every line the box is " + (DialogueManager.IsDialogueOpen ? "still open (closed with X)" : "closed"));
        DialogueManager.Instance.HideDialogue(); yield return null;
        Log("   event done flag: " + State.HasFlag("mini_event.room04_return.completed"));
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = true;
        yield return new WaitForSecondsRealtime(7f);
        Log("   plays again after closing: " + ShownLines().Any(l => l.Contains("ห้องแรก")));
        Assert.That(ShownLines().Any(l => l.Contains("ห้องแรก")), Is.False, "the return scene plays once");
        foreach (var e in Object.FindObjectsOfType<NpcEventController>()) e.enabled = false;

        yield return Use("inspect_tally_r4");
        yield return Use("compare_handwriting");
        yield return Use("open_drawer_r4");
        yield return Use("wind_pocket_watch");
        Assert.That(State.HasFlag("pocket_watch_running"), Is.True);
        yield return Use("open_truth_board");
        Assert.That(DeductionBoardUI.IsOpen, Is.True);
        var board = UnityEditor.AssetDatabase.LoadAssetAtPath<DeductionData>("Assets/Data/Story/Room04_Truth.asset");
        DeductionBoardUI.Close();
        LogEvidence(board);

        // A wrong night: the loop, its note in J and the marks on the board.
        foreach (var q in board.questions)
        {
            var option = q.questionId == "q2" ? q.options.First(o => !o.correct) : q.options.First(o => o.correct);
            var picks = DeductionEngine.AvailableEvidence(State, board).Select(e => e.Id)
                .OrderByDescending(id => option.acceptedEvidence.Contains(id)).Take(q.requiredEvidenceCount).ToList();
            DeductionEngine.Answer(State, board, q.questionId, option.optionId, picks);
        }
        var ending = DeductionEngine.Resolve(State, board);
        Log("[Room04] a night with q2 wrong ends: " + (ending != null ? ending.endingId : "none"));
        var note = State.GetJournal().LastOrDefault(e => e.Id.StartsWith("loop."));
        Log("   J note: " + (note != null ? note.Text.Replace("\n", " | ") : "(none)"));
        if (ending != null && ending.loopsBack)
        {
            EndingPlayer.Play(board, ending);
            yield return null;
            for (int i = 0; i < 40 && DialogueManager.IsDialogueOpen; i++) { DialogueManager.Instance.NextLine(); yield return null; }
            Log("   ending lines read, box " + (DialogueManager.IsDialogueOpen ? "still open" : "closed"));
            if (DialogueManager.IsDialogueOpen) DialogueManager.Instance.HideDialogue();
            float wait = Time.realtimeSinceStartup + 20f;
            for (int f = 0; f < 3000 && !RoomTransitionManager.IsBusy && Time.realtimeSinceStartup < wait; f++) yield return null;
            Log("   the night restarts: " + RoomTransitionManager.IsBusy);
            yield return WaitForRoom("Room04");
            Assert.That(Find("open_truth_board"), Is.Not.Null);
            Assert.That(Find("open_truth_board").CanFocus, Is.True, "the board can be tried again");
            Log("   after the loop: board offered again, q2 marked = " +
                State.HasFlag(DeductionEngine.WrongLastNightFlag(board, "q2")));
            LogEvidence(board);
        }

        // The best night the critical path allows.
        foreach (var q in board.questions)
        {
            var right = q.options.First(o => o.correct);
            var picks = right.acceptedEvidence.Where(id => DeductionEngine.IsHeld(State, id)).Take(q.requiredEvidenceCount).ToList();
            var result = DeductionEngine.Answer(State, board, q.questionId, right.optionId, picks);
            Log("   answer " + q.questionId + " right with " + string.Join(", ", picks) + " -> " + result +
                " correct=" + DeductionEngine.IsCorrect(State, board, q.questionId));
        }
        var best = DeductionEngine.Preview(State, board);
        Log("[Room04] best ending on the critical path: " + (best != null ? best.endingId : "none"));
        // PR #9 playtest: "played to the end but the evidence seemed short".
        // The critical path alone must be enough to answer every question.
        foreach (var q in board.questions)
            Assert.That(DeductionEngine.IsCorrect(State, board, q.questionId), Is.True, q.questionId + " cannot be answered right");
        Assert.That(best, Is.Not.Null);
    }
}
