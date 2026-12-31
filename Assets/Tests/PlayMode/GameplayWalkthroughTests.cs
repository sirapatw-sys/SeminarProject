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
public partial class GameplayWalkthroughTests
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
        problems.Clear(); seen.Clear();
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

    // ---------------------------------------------------------- exploring
    // What a curious player finds by pressing E on everything: text that
    // leaks markup, objects that say nothing, a reload that changes the room.
    private readonly List<string> problems = new List<string>();
    private readonly HashSet<string> seen = new HashSet<string>();
    private string lastKeypadMessage = string.Empty;
    /// <summary>Set by the live AI test: typed chat at every stop of the sweep.</summary>
    private System.Func<string, NPCInteraction, string, IEnumerator> chatHook;

    private void Problem(string what) { problems.Add(what); Log("   !! " + what); }

    private void CheckShown(string where, IEnumerable<string> raw)
    {
        foreach (string line in raw)
        {
            if (string.IsNullOrEmpty(line)) continue;
            string plain = StoryMarkup.Plain(line);
            if (plain.Contains("[[") || plain.Contains("]]")) Problem(where + ": unpaired [[ ]] in '" + plain + "'");
            if (line.Contains("\\n") || line.Contains("\\u")) Problem(where + ": escaped text shown as is: '" + line + "'");
            if (System.Text.RegularExpressions.Regex.IsMatch(plain, @"\{[A-Za-z0-9_]*\}")) Problem(where + ": placeholder left in '" + plain + "'");
        }
        var box = DialogueManager.Instance != null
            ? (TMP_Text)typeof(DialogueManager).GetField("dialogueText", Private).GetValue(DialogueManager.Instance)
            : null;
        if (DialogueManager.IsDialogueOpen && box != null &&
            (box.text.Contains("[[") || box.text.TrimStart().StartsWith("##")))
            Problem(where + ": the dialogue box shows markup: '" + box.text + "'");
    }

    private static bool Leaves(InteractionData d)
    {
        return d == null || !string.IsNullOrEmpty(d.transitionScene) || d.deductionBoard != null || d.endsDemo;
    }

    /// <summary>Press E on every object that offers a prompt and talk to every NPC once.</summary>
    private IEnumerator Sweep(string when)
    {
        string room = SceneManager.GetActiveScene().name;
        Log("  -- " + room + " look at everything (" + when + ")");
        var objects = Object.FindObjectsOfType<ObjectInteraction>()
            .Where(o => o.ActiveData != null).OrderBy(o => o.ActiveData.interactionId).ToList();
        foreach (var o in objects)
        {
            if (o == null || !o.isActiveAndEnabled || !o.CanFocus || Leaves(o.ActiveData)) continue;
            var d = o.ActiveData;
            bool doneBefore = State.HasFlag("interaction." + d.interactionId + ".completed");
            string key = room + "|" + d.interactionId + "|" + doneBefore + "|" + State.HasFlag(d.revealFocusWhenFlag ?? "");
            if (!seen.Add(key)) continue;
            RoomTransitionManager.CloseRoomOverlays(); yield return null;
            StandAt(o.FocusPoint); yield return null;
            o.Interact();
            if (d.soloPreparationSeconds > 0f) yield return new WaitForSeconds(d.soloPreparationSeconds + 0.4f);
            yield return null;
            string[] lines = ShownLines();
            bool keypad = KeypadLockUI.IsOpen, popup = ItemPopupUI.IsBusy;
            CheckShown(room + " " + d.interactionId, lines);
            string shown = string.Join(" / ", lines.Select(StoryMarkup.Plain));
            Log("   E " + d.interactionId + (doneBefore ? " (again)" : "") + ": " +
                (keypad ? "[keypad] " : "") + (popup ? "[item] " : "") + shown);
            if (!keypad && !popup && lines.Length == 0)
                Problem(room + " " + d.interactionId + " shows nothing when pressed");
            RoomTransitionManager.CloseRoomOverlays(); yield return null;
        }

        foreach (var npc in Object.FindObjectsOfType<NPCInteraction>().OrderBy(n => n.name))
        {
            if (npc == null || !npc.isActiveAndEnabled || !seen.Add(room + "|npc|" + npc.name + "|" + when)) continue;
            RoomTransitionManager.CloseRoomOverlays(); yield return null;
            StandAt(npc.transform.position); yield return null;
            npc.Interact(); yield return null;
            string[] lines = ShownLines();
            CheckShown(room + " talk " + npc.name, lines);
            Log("   talk " + npc.name + ": " + string.Join(" / ", lines.Select(StoryMarkup.Plain)));
            if (lines.Length == 0) Problem(room + " " + npc.name + " says nothing");
            if (chatHook != null) yield return chatHook(room, npc, when);
            RoomTransitionManager.CloseRoomOverlays(); yield return null;
        }
    }

    private static HashSet<string> Focusable()
    {
        return new HashSet<string>(Object.FindObjectsOfType<ObjectInteraction>()
            .Where(o => o.ActiveData != null && o.isActiveAndEnabled && o.CanFocus)
            .Select(o => o.ActiveData.interactionId));
    }

    /// <summary>Save here and load it back: the room must come back the same.</summary>
    private IEnumerator SaveAndReload()
    {
        string room = SceneManager.GetActiveScene().name;
        RoomTransitionManager.CloseRoomOverlays(); yield return null;
        var before = Focusable();
        var snapshot = State.CreateSnapshot();
        int flags = snapshot.Flags.Count;
        Assert.That(SaveSystem.TryLoadSnapshot(snapshot), Is.True, "load in " + room + ": " + SaveSystem.LastError);
        yield return null;
        yield return WaitForRoom(room);
        var after = Focusable();
        Log("   saved and loaded in " + room + ": " + flags + " flags, prompts " + before.Count + " -> " + after.Count);
        foreach (string id in before.Except(after)) Problem("after loading " + room + ", " + id + " no longer offers a prompt");
        foreach (string id in after.Except(before)) Problem("after loading " + room + ", " + id + " offers a prompt it did not before");
        Assert.That(State.CreateSnapshot().Flags.Count, Is.EqualTo(flags), "flags survive the reload");
    }

    /// <summary>Walk up and press E. Returns what was shown, page by page.</summary>
    private IEnumerator Use(string interactionId, string code = null, bool expectSuccess = true)
    {
        RoomTransitionManager.CloseRoomOverlays();
        yield return null;
        var target = Find(interactionId);
        // Done already: completed, or the object has moved on to its follow-up.
        bool superseded = target == null && Object.FindObjectsOfType<ObjectInteraction>().Any(o =>
            ((InteractionData)typeof(ObjectInteraction).GetField("interactionData", Private).GetValue(o))?.interactionId == interactionId);
        if (expectSuccess && (superseded ||
            (State.HasFlag("interaction." + interactionId + ".completed") && target != null && !target.ActiveData.repeatable)))
        {
            Log("[" + SceneManager.GetActiveScene().name + "] " + interactionId + " already done");
            yield break;
        }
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
            lastKeypadMessage = KeypadLockUI.IsOpen
                ? (string)typeof(KeypadLockUI).GetField("statusMessage", Private).GetValue(keypad) : string.Empty;
            if (KeypadLockUI.IsOpen) Log("   keypad says: " + lastKeypadMessage);
        }
        yield return null;
        string[] lines = ShownLines();
        CheckShown(SceneManager.GetActiveScene().name + " " + interactionId, lines);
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

    // ------------------------------------------------------------ rooms

    private IEnumerator PlayRoom01(bool explore)
    {
        Log("---- entered Room01");
        if (explore)
        {
            yield return Sweep("on arrival");
            yield return Use("inspect_painting");
            yield return Use("inspect_desk");
            yield return Use("open_drawer", "1111", expectSuccess: false);
            Assert.That(State.HasItem("key"), Is.False, "a wrong code opens nothing");
            // The code as the note reads it, the usual mistake: the second miss points at the lamp.
            yield return Use("open_drawer", "2954", expectSuccess: false);
            Assert.That(lastKeypadMessage, Does.Contain("โคมไฟ"), "the drawer hints after two misses");
        }
        yield return Use("inspect_painting");
        yield return Use("inspect_desk");
        Assert.That(State.HasFlag("found_note"), Is.True);
        yield return Use("open_drawer", "4592");
        Assert.That(State.HasItem("key"), Is.True);
        yield return Use("inspect_door_chain");
        yield return Use("inspect_tally_marks");
        yield return Use("inspect_wall_clock");
        if (explore)
        {
            yield return Use("open_door_chain", "300", expectSuccess: false);
            Assert.That(State.HasFlag("door_chain_open"), Is.False);
            yield return Use("open_door_chain", "730", expectSuccess: false);
            Assert.That(lastKeypadMessage, Does.Contain("รอยขีด"), "the chain hints after two misses");
        }
        yield return Use("open_door_chain", "703");
        Assert.That(State.HasFlag("door_chain_open"), Is.True);
        if (explore)
        {
            yield return Sweep("before leaving");
            yield return SaveAndReload();
        }
        yield return Use("unlock_door");
        yield return WaitForRoom("Room02");
    }

    private IEnumerator PlayRoom02(bool explore)
    {
        if (explore) yield return Sweep("on arrival");
        var sena = Object.FindObjectOfType<NpcPuzzleInteraction>();
        Assert.That(sena, Is.Not.Null);
        RoomTransitionManager.CloseRoomOverlays(); yield return null;
        StandAt(sena.transform.position); sena.Interact(); yield return null;
        Log("[Room02] talk to Sena: " + string.Join(" / ", ShownLines()));
        CheckShown("Room02 Sena", ShownLines());
        Assert.That(State.HasFlag("sena_wants_tome"), Is.True);
        yield return Use("read_ledger");
        yield return Use("take_tome");
        Assert.That(State.HasItem("tome"), Is.True);
        if (explore) yield return Sweep("holding the tome");
        RoomTransitionManager.CloseRoomOverlays(); yield return null;
        StandAt(sena.transform.position); sena.Interact(); yield return null;
        Log("[Room02] give the tome: " + string.Join(" / ", ShownLines()));
        CheckShown("Room02 Sena riddle", ShownLines());
        if (explore)
        {
            Type("เมื่อวาน"); yield return new WaitForSeconds(0.6f);
            Log("[Room02] answer 'เมื่อวาน': passed=" + State.HasFlag("sena_passed") + "  Sena: " +
                StoryMarkup.Plain(State.GetConversationLog("Sena").Last().Text.Replace("\n", " ")));
            Assert.That(State.HasFlag("sena_passed"), Is.False, "a wrong answer does not pass");
            if (!DialogueManager.IsDialogueOpen)
            {
                StandAt(sena.transform.position); sena.Interact(); yield return null;
                Log("   asked again: " + string.Join(" / ", ShownLines().Select(StoryMarkup.Plain)));
            }
        }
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
        if (explore)
        {
            yield return Sweep("before leaving");
            yield return SaveAndReload();
        }
        yield return Use("unlock_celestial_door");
        yield return WaitForRoom("Room03");
    }

    private IEnumerator PlayRoom03(bool explore)
    {
        if (explore) yield return Sweep("on arrival");
        yield return Use("read_mirror");
        yield return Use("inspect_music_box");
        yield return Use("search_fireplace");
        Assert.That(State.HasItem("winding_key"), Is.True);
        yield return Use("wind_music_box");
        Assert.That(State.HasFlag("ghost_lullaby_played"), Is.True);
        yield return Use("open_toy_chest");
        if (explore) yield return Sweep("after the music box");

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
        if (explore)
        {
            yield return Sweep("before leaving");
            yield return SaveAndReload();
        }
        yield return Use("open_exit_r3");
        yield return WaitForRoom("Room04");
    }

    /// <summary>Room04 up to the truth board; returns once the board has been opened.</summary>
    private IEnumerator PlayRoom04(bool explore)
    {
        // Everyone should react to being back in the first room.
        bool reacted = false;
        float giveUp = Time.realtimeSinceStartup + 9f;
        for (int f = 0; f < 2000 && !reacted && Time.realtimeSinceStartup < giveUp; f++)
        {
            reacted = ShownLines().Any(l => l.Contains("ห้องแรก"));
            yield return null;
        }
        Log("[Room04] return scene played by itself: " + reacted + "  " + string.Join(" / ", ShownLines().Select(StoryMarkup.Plain)));
        CheckShown("Room04 return scene", ShownLines());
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
        RoomTransitionManager.CloseRoomOverlays(); yield return null;

        if (explore) yield return Sweep("on arrival");
        yield return Use("inspect_tally_r4");
        yield return Use("compare_handwriting");
        yield return Use("open_drawer_r4");
        yield return Use("wind_pocket_watch");
        Assert.That(State.HasFlag("pocket_watch_running"), Is.True);
        if (explore)
        {
            yield return Sweep("with the watch running");
            yield return SaveAndReload();
        }
        yield return Use("open_truth_board");
        Assert.That(DeductionBoardUI.IsOpen, Is.True);
        DeductionBoardUI.Close();
    }

    private static DeductionData Board()
    {
        return UnityEditor.AssetDatabase.LoadAssetAtPath<DeductionData>("Assets/Data/Story/Room04_Truth.asset");
    }

    private void AnswerEverythingRight(DeductionData board)
    {
        foreach (var q in board.questions)
        {
            var right = q.options.First(o => o.correct);
            var picks = right.acceptedEvidence.Where(id => DeductionEngine.IsHeld(State, id)).Take(q.requiredEvidenceCount).ToList();
            var result = DeductionEngine.Answer(State, board, q.questionId, right.optionId, picks);
            Log("   answer " + q.questionId + " right with " + string.Join(", ", picks) + " -> " + result +
                " correct=" + DeductionEngine.IsCorrect(State, board, q.questionId));
        }
    }

    [UnityTest]
    [Timeout(600000)]
    public IEnumerator CriticalPathFromRoom01ToTheTruthBoard()
    {
        yield return PlayRoom01(false);
        yield return PlayRoom02(false);
        yield return PlayRoom03(false);
        yield return PlayRoom04(false);
        var board = Board();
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
        AnswerEverythingRight(board);
        var best = DeductionEngine.Preview(State, board);
        Log("[Room04] best ending on the critical path: " + (best != null ? best.endingId : "none"));
        // PR #9 playtest: "played to the end but the evidence seemed short".
        // The critical path alone must be enough to answer every question.
        foreach (var q in board.questions)
            Assert.That(DeductionEngine.IsCorrect(State, board, q.questionId), Is.True, q.questionId + " cannot be answered right");
        Assert.That(best, Is.Not.Null);
    }

    /// <summary>
    /// The curious player: E on every object and a word with every NPC in
    /// each room, wrong codes and a wrong riddle answer first, a save and a
    /// reload in every room, then Alice's story and the true ending.
    /// </summary>
    [UnityTest]
    [Timeout(900000)]
    public IEnumerator EveryObjectEveryRoomAndTheTrueEnding()
    {
        yield return PlayRoom01(true);
        yield return PlayRoom02(true);
        yield return PlayRoom03(true);
        yield return PlayRoom04(true);
        var board = Board();
        LogEvidence(board);

        // Alice opens up about her brother once she trusts the player (60).
        var alice = GameObject.Find("Alice");
        Assert.That(alice, Is.Not.Null);
        var aliceTalk = alice.GetComponent<NPCInteraction>();
        var aliceEvents = alice.GetComponent<NpcEventController>();
        Log("[Room04] Alice closeness " + State.GetRelationship("Alice"));
        string[] kind = { "ขอบคุณนะที่อยู่ด้วยกันมาตลอด", "เธอเก่งมากเลย ถ้าไม่มีเธอเราคงไม่รอด", "ขอบใจนะอลิซ เธอใจดีจริงๆ",
                          "ไม่ต้องห่วงนะ เราจะออกไปด้วยกัน", "ดีใจที่ได้เจอเธอนะ", "ขอบคุณที่ช่วยเราทุกห้องเลย" };
        for (int i = 0; i < 12 && State.GetRelationship("Alice") < 60; i++)
        {
            RoomTransitionManager.CloseRoomOverlays(); yield return null;
            StandAt(alice.transform.position); aliceTalk.Interact(); yield return null;
            if (!DialogueManager.IsDialogueOpen) continue;
            Type(kind[i % kind.Length]); yield return new WaitForSeconds(0.6f);
            Log("   said '" + kind[i % kind.Length] + "' -> closeness " + State.GetRelationship("Alice"));
        }
        RoomTransitionManager.CloseRoomOverlays(); yield return null;
        Assert.That(State.GetRelationship("Alice"), Is.GreaterThanOrEqualTo(60), "kind words reach 60");

        // Her event waits for a minute in the room; let game time run fast.
        aliceEvents.enabled = true;
        float realLimit = Time.realtimeSinceStartup + 30f;
        Time.timeScale = 20f;
        try
        {
            for (int round = 0; round < 6 && !State.HasFlag("alice_brother_unlocked") && Time.realtimeSinceStartup < realLimit; round++)
            {
                for (int f = 0; f < 3000 && !aliceEvents.HasPendingEvent && Time.realtimeSinceStartup < realLimit; f++) yield return null;
                if (!aliceEvents.HasPendingEvent) break;
                StandAt(alice.transform.position);
                Assert.That(aliceEvents.TryStartPendingEvent(), Is.True);
                yield return null;
                Log("   Alice event: " + string.Join(" / ", ShownLines().Select(StoryMarkup.Plain)));
                CheckShown("Room04 Alice event", ShownLines());
                var choices = typeof(DialogueManager).GetField("activeChoices", Private);
                for (int i = 0; i < 10 && DialogueManager.IsDialogueOpen && choices.GetValue(DialogueManager.Instance) == null; i++)
                { DialogueManager.Instance.NextLine(); yield return null; }
                if (choices.GetValue(DialogueManager.Instance) != null) { DialogueManager.Instance.SelectChoice(0); yield return null; }
                RoomTransitionManager.CloseRoomOverlays(); yield return null;
            }
        }
        finally { Time.timeScale = 1f; }
        aliceEvents.enabled = false;
        Assert.That(State.HasFlag("alice_brother_unlocked"), Is.True, "Alice tells the player about her brother");

        AnswerEverythingRight(board);
        var ending = DeductionEngine.Preview(State, board);
        Log("[Room04] ending with every answer right and Alice's story: " + (ending != null ? ending.endingId : "none"));
        Assert.That(ending, Is.Not.Null);
        Assert.That(ending.endingId, Is.EqualTo("true_morning"));
        ending = DeductionEngine.Resolve(State, board);
        EndingPlayer.Play(board, ending);
        yield return null;
        var lines = new List<string>();
        for (int i = 0; i < 40 && DialogueManager.IsDialogueOpen; i++)
        {
            string[] shown = ShownLines();
            if (shown.Length > 0 && lines.Count == 0) lines.AddRange(shown);
            DialogueManager.Instance.NextLine(); yield return null;
        }
        CheckShown("true ending", lines);
        Log("   true ending lines: " + string.Join(" / ", lines.Select(StoryMarkup.Plain)));
        float until = Time.realtimeSinceStartup + 10f;
        var manager = RoomTransitionManager.Instance;
        var showing = typeof(RoomTransitionManager).GetField("showingEnding", Private);
        for (int f = 0; f < 2000 && !(bool)showing.GetValue(manager) && Time.realtimeSinceStartup < until; f++) yield return null;
        Log("   closing card shown: " + showing.GetValue(manager) + "  night_ended=" + State.HasFlag("night_ended"));
        Assert.That((bool)showing.GetValue(manager), Is.True);
        // Later tests share this manager: take the card down again.
        showing.SetValue(manager, false);
        typeof(RoomTransitionManager).GetField("currentAlpha", Private).SetValue(manager, 0f);
        typeof(RoomTransitionManager).GetField("isTransitioning", Private).SetValue(manager, false);

        Log("== problems found: " + problems.Count);
        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }
}
