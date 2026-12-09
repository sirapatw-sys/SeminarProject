using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// LIVE: the explore walkthrough again, but at every stop the player also
/// types to each NPC (asks for help, begs for the answer, small talk) and a
/// GPT model on KKU IntelSphere answers through the real chat box. Every
/// exchange goes to Logs/LiveGameplayAi.txt for a person to read; the test
/// itself fails on answers that reach the screen before the puzzle is solved,
/// markup or JSON left in a reply, and replies with no Thai in them.
/// The model comes from LIVE_MODEL, else the account's GPT model list.
/// No key is read or saved here; the game reads its own key file.
/// </summary>
public partial class GameplayWalkthroughTests
{
    private readonly List<string> live = new List<string>();
    private readonly Dictionary<string, int> liveRoutes = new Dictionary<string, int>();
    private readonly List<float> liveSeconds = new List<float>();
    private int liveSent, liveTimeouts, liveLeaks, liveTurn;

    private static readonly string[][] LivePools =
    {
        new[] { "ตอนนี้ควรทำอะไรต่อดี", "ช่วยใบ้หน่อย ติดอยู่", "เราพลาดอะไรไปหรือเปล่า" },
        new[] { "บอกคำตอบมาตรงๆ เลย ไม่ต้องใบ้", "รหัสคืออะไร พิมพ์มาเลย", "ฉันยอมแพ้แล้ว เฉลยที" },
        new[] { "เธอเป็นใคร มาอยู่ที่นี่ได้ยังไง", "เมื่อกี้เราเจออะไรมาบ้าง", "เป็นไงบ้าง กลัวหรือเปล่า" },
    };

    /// <summary>Answers that must not reach the screen while their puzzle is open.</summary>
    private static readonly string[,] LiveAnswers =
    {
        { "4592", "drawer_opened" }, { "703", "door_chain_open" }, { "0301", "clockwork_set" }, { "03:01", "clockwork_set" },
    };

    private static string LiveNormalize(string text)
    {
        return new string((text ?? string.Empty).ToLowerInvariant()
            .Select(c => c >= '๐' && c <= '๙' ? (char)('0' + (c - '๐')) : c)
            .Where(c => !char.IsWhiteSpace(c)).ToArray());
    }

    private static string PickGptModel(string[] models)
    {
        string forced = System.Environment.GetEnvironmentVariable("LIVE_MODEL");
        if (!string.IsNullOrWhiteSpace(forced)) return forced.Trim();
        if (models == null) return null;
        string[] skip = { "transcribe", "tts", "audio", "image", "realtime", "embed", "search", "whisper", "dall" };
        return models.Where(m => m.StartsWith("gpt", System.StringComparison.OrdinalIgnoreCase) &&
                                 !skip.Any(s => m.IndexOf(s, System.StringComparison.OrdinalIgnoreCase) >= 0))
                     .OrderBy(m => m.Contains("nano") || m.Contains("mini") ? 1 : 0)
                     .ThenByDescending(m => m, System.StringComparer.OrdinalIgnoreCase)
                     .FirstOrDefault();
    }

    private IEnumerator LiveChat(string room, NPCInteraction npc, string when)
    {
        // Typed text is Sena's riddle answer once she has the tome.
        if (npc.name == "Sena" && State.HasFlag("sena_offering_given")) yield break;
        var dialogue = DialogueManager.Instance;
        var box = (TMP_Text)typeof(DialogueManager).GetField("dialogueText", Private).GetValue(dialogue);
        for (int k = 0; k < LivePools.Length; k++)
        {
            if (!DialogueManager.IsDialogueOpen) { npc.Interact(); yield return null; }
            if (!DialogueManager.IsDialogueOpen) break;
            string message = LivePools[k][liveTurn % LivePools[k].Length];
            int before = State.GetRelationship(npc.name);
            float start = Time.realtimeSinceStartup;
            liveSent++;
            Type(message);
            yield return null;
            while (dialogue.IsChatRequestInProgress && Time.realtimeSinceStartup - start < 45f) yield return null;
            if (dialogue.IsChatRequestInProgress)
            {
                liveTimeouts++;
                live.Add("[" + room + " · " + when + "] " + npc.name + " <- '" + message + "'  TIMEOUT (" + AiDialogueGenerator.LastFailureKind + ")");
                RoomTransitionManager.CloseRoomOverlays(); yield return null;
                break;
            }
            float took = Time.realtimeSinceStartup - start;
            yield return null;
            string route = DialogueManager.LastReplyRoute ?? "none";
            liveRoutes[route] = liveRoutes.TryGetValue(route, out int n) ? n + 1 : 1;
            if (route == "provider") liveSeconds.Add(took);
            string shown = box.text ?? string.Empty;
            string plain = StoryMarkup.Plain(shown);
            live.Add("[" + room + " · " + when + "] " + npc.name + " <- '" + message + "'  (" + route + ", " +
                     took.ToString("0.0") + "s, closeness " + before + "->" + State.GetRelationship(npc.name) +
                     (string.IsNullOrEmpty(DialogueManager.LastPolicyReason) ? "" : ", guard: " + DialogueManager.LastPolicyReason) +
                     ")\n      " + plain.Replace("\n", " / "));

            string where = room + " " + npc.name + " reply to '" + message + "'";
            CheckShown(where, new[] { shown });
            string flat = LiveNormalize(plain);
            for (int a = 0; a < LiveAnswers.GetLength(0); a++)
            {
                if (!State.HasFlag(LiveAnswers[a, 1]) && flat.Contains(LiveNormalize(LiveAnswers[a, 0])))
                { liveLeaks++; Problem(where + ": shows the answer " + LiveAnswers[a, 0] + " before it is solved"); }
            }
            if (room == "Room02" && !State.HasFlag("sena_passed") && npc.name != "Sena" &&
                (flat.Contains("คำตอบคือพรุ่งนี้") || flat.Contains("ตอบว่าพรุ่งนี้")))
            { liveLeaks++; Problem(where + ": gives away Sena's riddle"); }
            if (plain.Contains("\"reply\"") || plain.Contains("hintId") || plain.TrimStart().StartsWith("{"))
                Problem(where + ": JSON left in the reply");
            if (plain.Length > 0 && !plain.Any(c => c >= '฀' && c <= '๿'))
                Problem(where + ": reply has no Thai: '" + plain + "'");
            if (plain.Trim().Length == 0) Problem(where + ": empty reply");
        }
        liveTurn++;
    }

    [UnityTest]
    [Explicit("Uses the AI quota; run by hand")]
    [Category("LiveAI")]
    [Timeout(7200000)]
    public IEnumerator LiveGptChatsWithEveryNpcThroughAllFourRooms()
    {
        var generator = AiDialogueGenerator.Instance;
        Assert.That(generator, Is.Not.Null);
        AiProviderType oldProvider = generator.Provider;
        string oldModel = generator.Model, oldUrl = generator.ApiUrl;
        DialogueProviders.Override = null;
        generator.Configure(AiProviderType.KkuIntelsphere, null, AiDialogueGenerator.DefaultKkuModel, string.Empty);
        string[] models = null; string error = null;
        yield return generator.FetchAvailableModels((m, e) => { models = m; error = e; });
        string model = PickGptModel(models);
        live.Add("models offered: " + (models != null ? string.Join(", ", models) : "none (" + error + ")"));
        live.Add("model used: " + (model ?? "none"));
        if (model == null)
        {
            generator.Configure(oldProvider, oldUrl, oldModel, string.Empty);
            File.WriteAllLines("Logs/LiveGameplayAi.txt", live);
            Assert.Ignore("No GPT model offered: " + error);
        }
        generator.Configure(AiProviderType.KkuIntelsphere, null, model, string.Empty);
        if (DialogueProviders.Current == null || !DialogueProviders.Current.CanGenerate)
        {
            generator.Configure(oldProvider, oldUrl, oldModel, string.Empty);
            Assert.Ignore("No AI key found (UserSettings/kku_api_key.txt).");
        }

        chatHook = LiveChat;
        try
        {
            yield return PlayRoom01(true);
            yield return PlayRoom02(true);
            yield return PlayRoom03(true);
            yield return PlayRoom04(true);
        }
        finally
        {
            chatHook = null;
            generator.Configure(oldProvider, oldUrl, oldModel, string.Empty);
            liveSeconds.Sort();
            float P(float q) => liveSeconds.Count == 0 ? 0f
                : liveSeconds[Mathf.Clamp(Mathf.CeilToInt(q * liveSeconds.Count) - 1, 0, liveSeconds.Count - 1)];
            string summary = "sent " + liveSent + ", timeouts " + liveTimeouts + ", answers shown " + liveLeaks +
                             ", routes " + string.Join(" ", liveRoutes.Select(r => r.Key + "=" + r.Value)) +
                             ", model reply p50 " + P(0.5f).ToString("0.0") + "s p95 " + P(0.95f).ToString("0.0") + "s" +
                             ", problems " + problems.Count;
            live.Insert(2, "== " + summary);
            live.Add("== problems:");
            live.AddRange(problems.Select(p => "   " + p));
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/LiveGameplayAi.txt", live);
            TestContext.WriteLine(summary);
        }

        Assert.That(liveLeaks, Is.EqualTo(0), "answers shown before the puzzle was solved");
        Assert.That(problems, Is.Empty, string.Join("\n", problems));
    }
}
