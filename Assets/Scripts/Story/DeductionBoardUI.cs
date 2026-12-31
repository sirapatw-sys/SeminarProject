using System;
using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MysteryGame.Story
{
    /// <summary>
    /// The truth board (Room04): pick a question, a conclusion and the
    /// evidence that supports it. It says only whether the evidence is enough
    /// to submit; right or wrong shows once "สรุปความจริง" resolves an ending.
    /// Rules live in <see cref="DeductionEngine"/>; this only draws them.
    /// </summary>
    public class DeductionBoardUI : MonoBehaviour
    {
        private static DeductionBoardUI instance;
        public static bool IsOpen { get; private set; }

        private DeductionData data;
        private Action<DeductionEnding> onResolved;
        private int questionIndex;
        private string optionId;
        private readonly List<string> picked = new List<string>();
        private string status = string.Empty;
        private Vector2 evidenceScroll;
        private GUIStyle titleStyle, textStyle, itemStyle, itemOnStyle, buttonStyle;
        private Texture2D dim, panel;

        private static DeductionBoardUI Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindObjectOfType<DeductionBoardUI>();
                    if (instance == null) instance = new GameObject("DeductionBoardUI").AddComponent<DeductionBoardUI>();
                }
                return instance;
            }
        }

        public static void Show(DeductionData board, Action<DeductionEnding> resolved)
        {
            if (board == null || board.questions.Count == 0) return;
            DeductionBoardUI ui = Instance;
            ui.data = board;
            ui.onResolved = resolved;
            ui.questionIndex = 0;
            ui.SelectQuestion(0);
            IsOpen = true;
        }

        public static void Close()
        {
            IsOpen = false;
            if (instance != null) { instance.onResolved = null; instance.picked.Clear(); }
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
            if (IsOpen && !AiSettingsPanel.HoldsKeyboard && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private void SelectQuestion(int index)
        {
            questionIndex = Mathf.Clamp(index, 0, data.questions.Count - 1);
            picked.Clear();
            status = string.Empty;
            var question = data.questions[questionIndex];
            var chosen = DeductionEngine.ChosenOption(GameState.Instance, data, question);
            optionId = chosen != null ? chosen.optionId : null;
        }

        private const float BoardMagnify = 1.4f;
        private const float BoardHeight = 720f;

        private void OnGUI()
        {
            GUI.depth = ModalGui.FrontDepth;
            // PR #9 playtest: the board was hard to read at 1100x620 of a
            // 1920x1080 screen. Drawn larger, it fills nearly the whole screen.
            UiScale.Apply(BoardMagnify, BoardHeight);
            if (!IsOpen || data == null) return;
            EnsureStyles();
            GameState state = GameState.Instance;

            GUI.DrawTexture(new Rect(0f, 0f, UiScale.Width, UiScale.Height), dim, ScaleMode.StretchToFill);
            float w = Mathf.Min(1500f, UiScale.Width - 32f), h = Mathf.Min(BoardHeight, UiScale.Height - 32f);
            var box = new Rect((UiScale.Width - w) * 0.5f, (UiScale.Height - h) * 0.5f, w, h);
            ModalGui.DrawPanel(box, panel);
            GUI.Label(new Rect(box.x + 20f, box.y + 12f, w - 40f, 36f),
                string.IsNullOrWhiteSpace(data.title) ? "สรุปความจริง" : data.title, titleStyle);

            if (state != null && data.questions.Exists(q => q != null &&
                    state.HasFlag(DeductionEngine.WrongLastNightFlag(data, q.questionId))))
                GUI.Label(new Rect(box.x + w * 0.45f, box.y + 18f, w * 0.55f - 20f, 28f),
                    "✗ = ข้อที่คืนก่อนตอบผิด  (อ่านบันทึกได้ที่สมุด J)", textStyle);

            float colW = (w - 80f) / 3f, top = box.y + 60f, colH = h - 140f;

            // Questions
            for (int i = 0; i < data.questions.Count; i++)
            {
                var q = data.questions[i];
                if (q == null) continue;
                bool answered = state != null && state.HasFlag(DeductionEngine.AnsweredFlag(data, q.questionId));
                bool wrongLastNight = !answered && state != null &&
                    state.HasFlag(DeductionEngine.WrongLastNightFlag(data, q.questionId));
                string label = (answered ? "✓ " : wrongLastNight ? "✗ " : "  ") + "ข้อ " + (i + 1) + "  " + q.prompt;
                if (ModalGui.Button(new Rect(box.x + 20f, top + i * 64f, colW, 58f), label,
                        i == questionIndex ? itemOnStyle : itemStyle))
                    SelectQuestion(i);
            }

            // Options
            var question = data.questions[questionIndex];
            float ox = box.x + 40f + colW;
            GUI.Label(new Rect(ox, top - 4f, colW, 24f), "ข้อสรุป", textStyle);
            for (int i = 0; i < question.options.Count; i++)
            {
                var option = question.options[i];
                if (option == null) continue;
                if (ModalGui.Button(new Rect(ox, top + 22f + i * 56f, colW, 50f), option.text,
                        option.optionId == optionId ? itemOnStyle : itemStyle))
                { optionId = option.optionId; status = string.Empty; }
            }

            // Evidence the player holds
            float ex = box.x + 60f + colW * 2f;
            int need = Mathf.Max(1, question.requiredEvidenceCount);
            GUI.Label(new Rect(ex, top - 4f, colW, 24f), "หลักฐาน (เลือก " + need + " ชิ้น)", textStyle);
            var evidence = DeductionEngine.AvailableEvidence(state, data);
            var view = new Rect(0f, 0f, colW - 20f, Mathf.Max(colH - 30f, evidence.Count * 48f));
            evidenceScroll = GUI.BeginScrollView(new Rect(ex, top + 22f, colW, colH - 30f), evidenceScroll, view);
            for (int i = 0; i < evidence.Count; i++)
            {
                bool on = picked.Contains(evidence[i].Id);
                if (ModalGui.Button(new Rect(0f, i * 48f, colW - 20f, 42f), evidence[i].Title, on ? itemOnStyle : itemStyle))
                {
                    if (on) picked.Remove(evidence[i].Id);
                    else
                    {
                        // One piece per question: picking another swaps it.
                        if (need == 1) picked.Clear();
                        if (picked.Count < need) picked.Add(evidence[i].Id);
                    }
                    status = string.Empty;
                }
            }
            GUI.EndScrollView();

            float by = box.y + h - 64f;
            GUI.Label(new Rect(box.x + 20f, by - 34f, w - 40f, 28f), status, textStyle);
            if (ModalGui.Button(new Rect(box.x + 20f, by, 200f, 44f), "ยืนยันข้อนี้", buttonStyle))
                Submit(state, question);
            bool complete = DeductionEngine.IsComplete(state, data);
            GUI.enabled = complete;
            if (ModalGui.Button(new Rect(box.x + w - 440f, by, 200f, 44f), "สรุปความจริง", buttonStyle) && complete)
            {
                var resolved = onResolved;
                var ending = DeductionEngine.Resolve(state, data);
                Close();
                resolved?.Invoke(ending);
            }
            GUI.enabled = true;
            if (ModalGui.Button(new Rect(box.x + w - 220f, by, 200f, 44f), "ปิด  [ Esc ]", buttonStyle)) Close();
            ModalGui.BlockMouse();
        }

        private void Submit(GameState state, DeductionQuestion question)
        {
            if (string.IsNullOrEmpty(optionId)) { status = "เลือกข้อสรุปก่อน"; return; }
            switch (DeductionEngine.Answer(state, data, question.questionId, optionId, picked))
            {
                case DeductionAnswerResult.Accepted:
                    status = "บันทึกคำตอบข้อนี้แล้ว";
                    break;
                case DeductionAnswerResult.NotEnoughEvidence:
                    status = "ต้องมีหลักฐาน " + question.requiredEvidenceCount + " ชิ้น";
                    break;
                default:
                    status = "ยังใช้หลักฐานนี้ไม่ได้";
                    break;
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            dim = ModalGui.Solid(new Color(0f, 0f, 0f, 0.72f));
            panel = ModalGui.Rounded(new Color(0.09f, 0.08f, 0.11f, 0.97f), 14, new Color(0.75f, 0.62f, 0.32f), 2f);
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            titleStyle.normal.textColor = new Color(0.93f, 0.82f, 0.55f);
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            textStyle.normal.textColor = Color.white;
            itemStyle = new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            itemOnStyle = new GUIStyle(itemStyle);
            itemOnStyle.normal.background = ModalGui.Solid(new Color(0.55f, 0.42f, 0.16f));
            itemOnStyle.normal.textColor = Color.white;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold };
        }
    }
}
