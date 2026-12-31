using System.Collections.Generic;
using System.Text;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using UnityEngine;

/// <summary>
/// F11 (Editor and development builds only): what the hint system sees right
/// now. Open steps, the selector's score and reasons for each, how far the
/// NPC you talk to (or Alice) will go and at what price, tokens and loops.
/// For recording the "context changes, the hint changes" demo.
/// </summary>
public class HintDebugOverlay : MonoBehaviour
{
    private static HintDebugOverlay instance;
    private bool visible;
    private string text = string.Empty;
    private float refreshAt;
    private GUIStyle style;

    public static bool Available
    {
        get { return Application.isEditor || Debug.isDebugBuild; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (!Available || instance != null) return;
        instance = new GameObject("HintDebugOverlay").AddComponent<HintDebugOverlay>();
        DontDestroyOnLoad(instance.gameObject);
    }

    /// <summary>The overlay's text for one NPC and message (kept separate so it can be tested).</summary>
    public static string Describe(GameState state, string roomId, string npcId, string message)
    {
        var sb = new StringBuilder();
        RoomKnowledgeData room = KnowledgeLibrary.GetRoom(roomId);
        sb.AppendLine("ห้อง " + roomId + "   token " + HintWallet.Balance(state) +
                      "   วน " + state.GetCounter(CounterIds.LoopCount));
        if (room == null) return sb.ToString();
        sb.AppendLine("ข้อความล่าสุด: " + (string.IsNullOrWhiteSpace(message) ? "-" : message));
        sb.AppendLine("ขั้นที่เปิด (คะแนน / เหตุผล):");
        List<HintCandidate> ranked = HintTargetSelector.Rank(room, state, message);
        foreach (HintCandidate candidate in ranked)
            sb.AppendLine("  " + candidate.Score.ToString().PadLeft(3) + "  " + candidate.Step.stepId +
                          "  [" + string.Join(", ", candidate.Reasons) + "]");
        if (ranked.Count == 0) sb.AppendLine("  (ไม่มี)");

        PuzzleStep target;
        HintOffer offer = HintTierPolicy.OfferFor(npcId, roomId, state, message, out target);
        sb.Append(npcId + " ความชอบ " + state.GetRelationship(npcId) + "  ");
        if (!offer.MaxTier.HasValue) sb.AppendLine("ไม่ให้คำใบ้ (" + offer.BlockedReason + ")");
        else
        {
            sb.Append("ให้ได้ถึงขั้น " + (int)offer.MaxTier.Value + "  ราคา");
            for (int tier = 0; tier < HintOffer.TierCount; tier++)
                sb.Append(" " + (offer.Allows((HintTier)tier) ? offer.CostOf((HintTier)tier).ToString() : "-"));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F11)) visible = !visible;
        if (!visible || Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + 0.5f;
        GameState state = GameState.Instance;
        if (state == null) { text = "ไม่มี GameState"; return; }
        DialogueManager dialogue = DialogueManager.Instance;
        string npc = dialogue != null && DialogueManager.IsDialogueOpen && !string.IsNullOrWhiteSpace(dialogue.ActiveSpeakerId)
            ? dialogue.ActiveSpeakerId : "Alice";
        string message = dialogue != null ? dialogue.LastTypedMessage : null;
        text = Describe(state, state.GetCurrentScene(), npc, message);
    }

    private void OnGUI()
    {
        if (!visible) return;
        GUI.depth = -1000;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = false };
            style.normal.textColor = new Color(0.8f, 1f, 0.8f);
        }
        GUI.Box(new Rect(10f, 10f, 620f, 330f), "F11 hint debug\n" + text, style);
    }
}
