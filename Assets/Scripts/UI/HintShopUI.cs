using MysteryGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The token shop (simulated). Always labelled as a test mode: no payment
/// details are asked for and no money is charged. Buying goes through
/// <see cref="HintStore.Buy"/>, so a real store can replace the mock later.
/// </summary>
public class HintShopUI : MonoBehaviour
{
    private static HintShopUI instance;
    public static bool IsOpen { get; private set; }

    private HintPack confirming;
    private string status = string.Empty;
    private GUIStyle titleStyle, textStyle, buttonStyle, noteStyle;
    private Texture2D dim, panel;

    private static HintShopUI Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<HintShopUI>();
                if (instance == null) instance = new GameObject("HintShopUI").AddComponent<HintShopUI>();
            }
            return instance;
        }
    }

    public static void Show()
    {
        HintShopUI ui = Instance;
        ui.confirming = null;
        ui.status = string.Empty;
        IsOpen = true;
    }

    public static void Close()
    {
        IsOpen = false;
        if (instance != null) instance.confirming = null;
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
        if (IsOpen && !AiSettingsPanel.HoldsKeyboard && Input.GetKeyDown(KeyCode.Escape))
        {
            if (confirming != null) confirming = null;
            else Close();
        }
    }

    private void OnGUI()
    {
        GUI.depth = ModalGui.FrontDepth - 1;   // above the hint panel that opened it
        UiScale.Apply(1f, 720f);
        if (!IsOpen) return;
        EnsureStyles();
        GameState state = GameState.Instance;

        GUI.DrawTexture(new Rect(0f, 0f, UiScale.Width, UiScale.Height), dim, ScaleMode.StretchToFill);
        float w = Mathf.Min(560f, UiScale.Width - 30f), h = 440f;
        var box = new Rect((UiScale.Width - w) * 0.5f, (UiScale.Height - h) * 0.5f, w, h);
        GUI.DrawTexture(box, panel, ScaleMode.StretchToFill);
        GUI.Label(new Rect(box.x + 24f, box.y + 16f, w - 48f, 34f), "ร้านคำใบ้", titleStyle);
        GUI.Label(new Rect(box.x + 24f, box.y + 52f, w - 48f, 24f),
            "โหมดทดลอง — ไม่มีการตัดเงินจริง และไม่ขอข้อมูลการชำระเงินใดๆ", noteStyle);
        GUI.Label(new Rect(box.x + 24f, box.y + 80f, w - 48f, 26f),
            "token ที่มี: " + HintWallet.Balance(state), textStyle);

        float y = box.y + 120f;
        if (confirming == null)
        {
            foreach (HintPack pack in HintStore.Current.Packs)
            {
                if (ModalGui.Button(new Rect(box.x + 24f, y, w - 48f, 52f),
                        pack.Tokens + " token   ·   " + pack.PriceBaht + " บาท", buttonStyle))
                { confirming = pack; status = string.Empty; }
                y += 62f;
            }
        }
        else
        {
            GUI.Label(new Rect(box.x + 24f, y, w - 48f, 60f),
                "ยืนยันซื้อ " + confirming.Tokens + " token ราคา " + confirming.PriceBaht + " บาท (จำลอง)?", textStyle);
            if (ModalGui.Button(new Rect(box.x + 24f, y + 70f, 200f, 48f), "ยืนยัน", buttonStyle))
            {
                HintPack pack = confirming;
                confirming = null;
                HintStore.Buy(state, pack, (ok, message) =>
                {
                    status = message;
                    if (ok) JournalUI.NotifyNewEntry();
                });
            }
            if (ModalGui.Button(new Rect(box.x + 240f, y + 70f, 160f, 48f), "ยกเลิก", buttonStyle)) confirming = null;
        }

        GUI.Label(new Rect(box.x + 24f, box.y + h - 104f, w - 48f, 40f), status, textStyle);
        if (ModalGui.Button(new Rect(box.x + w - 204f, box.y + h - 62f, 180f, 44f), "ปิด  [ Esc ]", buttonStyle)) Close();
        ModalGui.BlockMouse();
    }

    private void EnsureStyles()
    {
        if (titleStyle != null) return;
        dim = ModalGui.Solid(new Color(0f, 0f, 0f, 0.7f));
        panel = ModalGui.Rounded(new Color(0.09f, 0.08f, 0.11f, 0.98f), 14, new Color(0.75f, 0.62f, 0.32f), 2f);
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
        titleStyle.normal.textColor = new Color(0.93f, 0.82f, 0.55f);
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
        textStyle.normal.textColor = Color.white;
        noteStyle = new GUIStyle(textStyle) { fontSize = 14 };
        noteStyle.normal.textColor = new Color(1f, 0.75f, 0.6f);
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
    }
}
