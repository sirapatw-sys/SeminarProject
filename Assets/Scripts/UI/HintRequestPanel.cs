using MysteryGame.Core;
using MysteryGame.Knowledge;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The 💡 panel in a conversation: five hint tiers with their price and
/// whether this NPC will give them now. Choosing one asks the dialogue
/// manager for that hint; tokens are taken only once the hint is shown.
/// </summary>
public class HintRequestPanel : MonoBehaviour
{
    private static HintRequestPanel instance;
    public static bool IsOpen { get; private set; }

    private static readonly string[] TierNames = { "ใบ้กว้างๆ", "บอกทิศทาง", "บอกว่าอะไรต่อกัน", "บอกวิธีทำ", "เฉลยขั้นนี้" };
    private static readonly string[] TierHelp =
    {
        "ชวนให้มองรอบตัว", "บอกว่าควรไปดูแถวไหน", "บอกว่าหลักฐานชิ้นไหนเกี่ยวกัน", "บอกวิธีใช้สิ่งที่มี", "บอกคำตอบของขั้นนี้",
    };

    private DialogueManager owner;
    private string status = string.Empty;
    // Building the NPC context is not free; OnGUI runs several times a frame.
    private HintOffer cachedOffer;
    private PuzzleStep cachedTarget;
    private float refreshAt;
    private GUIStyle titleStyle, textStyle, rowStyle, lockedStyle, buttonStyle;
    private Texture2D dim, panel;

    private static HintRequestPanel Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<HintRequestPanel>();
                if (instance == null) instance = new GameObject("HintRequestPanel").AddComponent<HintRequestPanel>();
            }
            return instance;
        }
    }

    public static void Show(DialogueManager dialogue)
    {
        if (dialogue == null || !dialogue.CanRequestHint) return;
        HintRequestPanel ui = Instance;
        ui.owner = dialogue;
        ui.status = string.Empty;
        ui.refreshAt = 0f;
        IsOpen = true;
        // An NPC that gives no hints (Sena) leaves nothing to click, so count
        // the refusal here for the playtest report.
        PuzzleStep target;
        HintOffer offer = dialogue.PreviewHintOffer(out target);
        if (!offer.MaxTier.HasValue && offer.BlockedReason == "refuses")
            MysteryGame.Companions.CompanionPlaytestTrace.Record("hint_request", GameState.Instance?.GetCurrentScene(),
                dialogue.ActiveSpeakerId, target: target != null ? target.stepId : null, request: "T0_cost0",
                outcome: "refuses", route: "refused");
    }

    public static void Close()
    {
        IsOpen = false;
        if (instance != null) instance.owner = null;
    }

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);
    }

    private void OnEnable() { SceneManager.sceneLoaded += HandleSceneLoaded; }
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (instance == this) Close();
    }
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode) { if (instance == this) Close(); }

    private void Update()
    {
        if (!IsOpen) return;
        if (owner == null || !owner.CanRequestHint) { Close(); return; }
        if (!HintShopUI.IsOpen && !AiSettingsPanel.HoldsKeyboard && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void OnGUI()
    {
        GUI.depth = ModalGui.FrontDepth;
        UiScale.Apply(1f, 720f);
        if (!IsOpen || owner == null || HintShopUI.IsOpen) return;
        EnsureStyles();
        GameState state = GameState.Instance;
        if (Time.unscaledTime >= refreshAt)
        {
            cachedOffer = owner.PreviewHintOffer(out cachedTarget);
            refreshAt = Time.unscaledTime + 0.5f;
        }
        PuzzleStep target = cachedTarget;
        HintOffer offer = cachedOffer;

        GUI.DrawTexture(new Rect(0f, 0f, UiScale.Width, UiScale.Height), dim, ScaleMode.StretchToFill);
        float w = Mathf.Min(640f, UiScale.Width - 30f), h = 520f;
        var box = new Rect((UiScale.Width - w) * 0.5f, (UiScale.Height - h) * 0.5f, w, h);
        GUI.DrawTexture(box, panel, ScaleMode.StretchToFill);
        GUI.Label(new Rect(box.x + 24f, box.y + 14f, w - 48f, 34f), "ขอคำใบ้จาก " + owner.ActiveSpeakerName, titleStyle);
        GUI.Label(new Rect(box.x + 24f, box.y + 50f, w - 48f, 26f), "token ที่มี: " + HintWallet.Balance(state), textStyle);

        float y = box.y + 88f;
        if (target == null || !offer.MaxTier.HasValue)
        {
            string why = target == null ? "ตอนนี้ไม่มีขั้นที่ต้องใบ้แล้ว" : "ตัวละครนี้ไม่ยอมให้คำใบ้ ลองถามคนอื่นดู";
            GUI.Label(new Rect(box.x + 24f, y, w - 48f, 60f), why, textStyle);
        }
        else
        {
            for (int tier = 0; tier < HintOffer.TierCount; tier++)
            {
                bool allowed = offer.Allows((HintTier)tier);
                int cost = offer.CostOf((HintTier)tier);
                string price = cost == 0 ? "ฟรี" : cost + " token";
                string locked = offer.CappedByEmotion ? "ตอนนี้ยังไม่สบายใจพอจะบอก" : "ยังไม่สนิทพอ";
                string label = TierNames[tier] + "  ·  " + (allowed ? price : locked) + "\n" + TierHelp[tier];
                GUI.enabled = allowed;
                if (ModalGui.Button(new Rect(box.x + 24f, y, w - 48f, 60f), label, allowed ? rowStyle : lockedStyle) && allowed)
                {
                    string error = owner.TryRequestTieredHint((HintTier)tier);
                    if (string.IsNullOrEmpty(error)) Close();
                    else { status = error; refreshAt = 0f; }
                }
                GUI.enabled = true;
                y += 66f;
            }
        }

        GUI.Label(new Rect(box.x + 24f, box.y + h - 96f, w - 48f, 30f), status, textStyle);
        if (ModalGui.Button(new Rect(box.x + 24f, box.y + h - 58f, 200f, 44f), "ร้านค้า", buttonStyle)) HintShopUI.Show();
        if (ModalGui.Button(new Rect(box.x + w - 204f, box.y + h - 58f, 180f, 44f), "ปิด  [ Esc ]", buttonStyle)) Close();
        ModalGui.BlockMouse();
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;
        dim = ModalGui.Solid(new Color(0f, 0f, 0f, 0.6f));
        panel = ModalGui.Rounded(new Color(0.09f, 0.08f, 0.11f, 0.97f), 14, new Color(0.75f, 0.62f, 0.32f), 2f);
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = new Color(0.93f, 0.82f, 0.55f);
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
        textStyle.normal.textColor = Color.white;
        rowStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft, wordWrap = true };
        lockedStyle = new GUIStyle(rowStyle);
        lockedStyle.normal.textColor = new Color(0.6f, 0.6f, 0.6f);
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
    }
}
