using System;
using System.Collections.Generic;
using MysteryGame.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MysteryGame.Story
{
    /// <summary>
    /// The truth board (Room04): one question at a time, a conclusion on the
    /// left and the evidence that supports it on the right. It never says
    /// right or wrong before "สรุปความจริง" resolves an ending; after a
    /// looping night the questions already right are locked and only the
    /// wrong ones are asked again.
    /// Rules live in <see cref="DeductionEngine"/>; this only draws them.
    /// </summary>
    public class DeductionBoardUI : MonoBehaviour
    {
        private static DeductionBoardUI instance;
        public static bool IsOpen { get; private set; }

        private DeductionData data;
        private Action<DeductionEnding> onResolved;
        private int questionIndex;
        // What the player picked but has not confirmed yet, per question, so
        // looking at another question does not lose it.
        private readonly Dictionary<string, string> optionDrafts = new Dictionary<string, string>();
        private readonly Dictionary<string, List<string>> evidenceDrafts = new Dictionary<string, List<string>>();
        private string error = string.Empty;
        private Vector2 evidenceScroll;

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
            ui.optionDrafts.Clear();
            ui.evidenceDrafts.Clear();
            DeductionEngine.EnsureOptionOrder(GameState.Instance, board);
            ui.SelectQuestion(Mathf.Max(0, ui.NextOpenQuestion(0)));
            IsOpen = true;
        }

        public static void Close()
        {
            IsOpen = false;
            if (instance == null) return;
            instance.onResolved = null;
            instance.optionDrafts.Clear();
            instance.evidenceDrafts.Clear();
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

        // ------------------------------------------------------- selection

        private void SelectQuestion(int index)
        {
            questionIndex = Mathf.Clamp(index, 0, data.questions.Count - 1);
            error = string.Empty;
            evidenceScroll = Vector2.zero;
        }

        /// <summary>The first question from <paramref name="from"/> on (wrapping) without an answer, or -1.</summary>
        private int NextOpenQuestion(int from)
        {
            GameState state = GameState.Instance;
            for (int i = 0; i < data.questions.Count; i++)
            {
                int index = (from + i) % data.questions.Count;
                var q = data.questions[index];
                if (q != null && (state == null || !state.HasFlag(DeductionEngine.AnsweredFlag(data, q.questionId))))
                    return index;
            }
            return -1;
        }

        private string SelectedOption(GameState state, DeductionQuestion question)
        {
            string id;
            if (optionDrafts.TryGetValue(question.questionId, out id)) return id;
            var saved = DeductionEngine.ChosenOption(state, data, question);
            return saved != null ? saved.optionId : null;
        }

        private List<string> Picked(DeductionQuestion question)
        {
            List<string> list;
            if (!evidenceDrafts.TryGetValue(question.questionId, out list))
                evidenceDrafts[question.questionId] = list = new List<string>();
            return list;
        }

        // --------------------------------------------------------- drawing

        private const float BoardMagnify = 1.4f;
        private const float BoardHeight = 720f;
        private const float Pad = 28f;
        private static readonly string[] Letters = { "ก", "ข", "ค", "ง", "จ", "ฉ" };

        private static readonly Color Gold = new Color(0.93f, 0.80f, 0.50f);
        private static readonly Color Paper = new Color(0.95f, 0.93f, 0.88f);
        private static readonly Color Muted = new Color(0.66f, 0.64f, 0.70f);
        private static readonly Color Green = new Color(0.55f, 0.85f, 0.60f);
        private static readonly Color Red = new Color(0.96f, 0.55f, 0.50f);

        private GUIStyle titleStyle, promptStyle, sectionStyle, optionTextStyle, evidenceTextStyle, tabTitleStyle, smallStyle,
            noteStyle, badgeStyle, cardStyle, cardOnStyle, cardRightStyle, tabStyle, tabOnStyle, primaryStyle, plainStyle;
        private Texture2D dim, panel, line, badge, badgeOn, badgeRight;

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
            float w = Mathf.Min(1240f, UiScale.Width - 32f), h = Mathf.Min(BoardHeight, UiScale.Height - 32f);
            var box = new Rect((UiScale.Width - w) * 0.5f, (UiScale.Height - h) * 0.5f, w, h);
            ModalGui.DrawPanel(box, panel);
            float x = box.x + Pad, inner = w - Pad * 2f;

            GUI.Label(new Rect(x, box.y + 14f, inner * 0.6f, 40f),
                string.IsNullOrWhiteSpace(data.title) ? "สรุปความจริง" : data.title, titleStyle);
            int answered = data.questions.FindAll(q => q != null && state != null &&
                state.HasFlag(DeductionEngine.AnsweredFlag(data, q.questionId))).Count;
            Text(new Rect(x + inner * 0.6f, box.y + 14f, inner * 0.4f, 40f),
                "ตอบแล้ว " + answered + " / " + data.questions.Count + " ข้อ", smallStyle, Muted, TextAnchor.MiddleRight);

            DrawTabs(state, new Rect(x, box.y + 62f, inner, 62f));

            var question = data.questions[questionIndex];
            bool locked = DeductionEngine.IsConfirmedRight(state, data, question.questionId);
            GUI.Label(new Rect(x, box.y + 134f, inner, 46f), question.prompt, promptStyle);

            float top = box.y + 186f, bodyHeight = box.yMax - 88f - top, column = (inner - 24f) * 0.5f;
            DrawOptions(state, question, locked, new Rect(x, top, column, bodyHeight));
            DrawEvidence(state, question, locked, new Rect(x + column + 24f, top, column, bodyHeight));
            DrawFooter(state, question, locked, new Rect(x, box.yMax - 76f, inner, 62f));
            ModalGui.BlockMouse();
        }

        private void DrawTabs(GameState state, Rect area)
        {
            int count = data.questions.Count;
            float width = (area.width - 12f * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                var q = data.questions[i];
                if (q == null) continue;
                var rect = new Rect(area.x + i * (width + 12f), area.y, width, area.height);
                if (ModalGui.Button(rect, string.Empty, i == questionIndex ? tabOnStyle : tabStyle)) SelectQuestion(i);

                string label = "ยังไม่ได้ตอบ";
                Color color = Muted;
                if (DeductionEngine.IsConfirmedRight(state, data, q.questionId)) { label = "✓ ตอบถูกแล้ว"; color = Green; }
                else if (state != null && state.HasFlag(DeductionEngine.AnsweredFlag(data, q.questionId)))
                { label = "บันทึกคำตอบแล้ว"; color = Gold; }
                else if (state != null && state.HasFlag(DeductionEngine.WrongLastNightFlag(data, q.questionId)))
                { label = "✗ คืนก่อนตอบผิด"; color = Red; }
                GUI.Label(new Rect(rect.x + 16f, rect.y + 6f, width - 32f, 26f), "ข้อ " + (i + 1), tabTitleStyle);
                Text(new Rect(rect.x + 16f, rect.y + 31f, width - 32f, 24f), label, smallStyle, color, TextAnchor.MiddleLeft);
            }
        }

        private void DrawOptions(GameState state, DeductionQuestion question, bool locked, Rect area)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 28f), "ข้อสรุปของผม", sectionStyle);
            var options = DeductionEngine.OrderedOptions(state, data, question);
            if (options.Count == 0) return;
            string selected = SelectedOption(state, question);
            float height = Mathf.Min(86f, (area.height - 34f - 10f * (options.Count - 1)) / options.Count);
            for (int i = 0; i < options.Count; i++)
            {
                bool on = options[i].optionId == selected;
                var rect = new Rect(area.x, area.y + 34f + i * (height + 10f), area.width, height);
                Color old = GUI.color;
                if (locked)
                {
                    GUI.color = new Color(1f, 1f, 1f, on ? 1f : 0.45f);
                    if (Event.current.type == EventType.Repaint)
                        (on ? cardRightStyle : cardStyle).Draw(rect, GUIContent.none, false, false, false, false);
                }
                else if (ModalGui.Button(rect, string.Empty, on ? cardOnStyle : cardStyle))
                {
                    optionDrafts[question.questionId] = options[i].optionId;
                    error = string.Empty;
                }

                var mark = new Rect(rect.x + 16f, rect.y + (height - 38f) * 0.5f, 38f, 38f);
                ModalGui.DrawPanel(mark, !on ? badge : locked ? badgeRight : badgeOn);
                Text(mark, locked && on ? "✓" : Letters[Mathf.Min(i, Letters.Length - 1)], badgeStyle,
                    on ? new Color(0.10f, 0.08f, 0.06f) : Paper, TextAnchor.MiddleCenter);
                GUI.Label(new Rect(rect.x + 70f, rect.y, rect.width - 86f, height), options[i].text, optionTextStyle);
                GUI.color = old;
            }
        }

        private void DrawEvidence(GameState state, DeductionQuestion question, bool locked, Rect area)
        {
            int need = Mathf.Max(1, question.requiredEvidenceCount);
            GUI.Label(new Rect(area.x, area.y, area.width, 28f),
                locked ? "หลักฐาน" : "หลักฐานที่ยืนยัน (เลือก " + need + " ชิ้น)", sectionStyle);
            var list = new Rect(area.x, area.y + 34f, area.width, area.height - 34f);
            if (locked)
            {
                Notice(list, "✓ ข้อนี้ผมตอบถูกแล้วเมื่อคืนก่อน\nไม่ต้องตอบใหม่ ไปแก้ข้อที่ยังผิดต่อได้เลย", Green);
                return;
            }

            var evidence = DeductionEngine.AvailableEvidence(state, data);
            if (evidence.Count == 0)
            {
                Notice(list, "ยังไม่มีหลักฐานที่ใช้ได้\nลองสำรวจห้องและคุยกับทุกคนก่อน", Muted);
                return;
            }

            const float rowHeight = 54f, gap = 8f;
            int columns = area.width >= 440f ? 2 : 1;
            int rows = (evidence.Count + columns - 1) / columns;
            float contentHeight = rows * (rowHeight + gap) - gap;
            float viewWidth = area.width - (contentHeight > list.height ? 20f : 0f);
            float cell = (viewWidth - gap * (columns - 1)) / columns;
            // Rows scrolled out of sight still have a rect: without this a
            // click on the footer could pick the evidence hidden under it.
            bool reachable = list.Contains(Event.current.mousePosition) || Event.current.type != EventType.MouseDown;
            List<string> picked = Picked(question);
            evidenceScroll = GUI.BeginScrollView(list, evidenceScroll, new Rect(0f, 0f, viewWidth, contentHeight));
            for (int i = 0; i < evidence.Count; i++)
            {
                bool on = picked.Contains(evidence[i].Id);
                var rect = new Rect((i % columns) * (cell + gap), (i / columns) * (rowHeight + gap), cell, rowHeight);
                if (reachable && ModalGui.Button(rect, string.Empty, on ? cardOnStyle : cardStyle))
                {
                    if (on) picked.Remove(evidence[i].Id);
                    else
                    {
                        // One piece per question: picking another swaps it.
                        if (need == 1) picked.Clear();
                        if (picked.Count < need) picked.Add(evidence[i].Id);
                    }
                    error = string.Empty;
                }
                GUI.Label(new Rect(rect.x + 14f, rect.y, rect.width - 24f, rowHeight), evidence[i].Title, evidenceTextStyle);
            }
            GUI.EndScrollView();
        }

        private void DrawFooter(GameState state, DeductionQuestion question, bool locked, Rect area)
        {
            GUI.DrawTexture(new Rect(area.x, area.y, area.width, 1f), line, ScaleMode.StretchToFill);
            float y = area.y + 14f, right = area.xMax;
            const float buttonHeight = 48f;
            bool complete = DeductionEngine.IsComplete(state, data);
            string selected = SelectedOption(state, question);
            int missing = Mathf.Max(1, question.requiredEvidenceCount) - Picked(question).Count;
            bool ready = !locked && !string.IsNullOrEmpty(selected) && missing <= 0;

            if (ModalGui.Button(new Rect(right - 140f, y, 140f, buttonHeight), "ปิด  [ Esc ]", plainStyle)) { Close(); return; }

            GUI.enabled = complete;
            bool resolve = ModalGui.Button(new Rect(right - 340f, y, 188f, buttonHeight), "สรุปความจริง", complete ? primaryStyle : plainStyle);
            GUI.enabled = ready;
            bool confirm = ModalGui.Button(new Rect(right - 540f, y, 188f, buttonHeight), "ยืนยันข้อนี้", ready ? primaryStyle : plainStyle);
            GUI.enabled = true;

            Text(new Rect(area.x, y, area.width - 556f, buttonHeight),
                error.Length > 0 ? error : Guidance(state, question, locked, complete, selected, missing),
                noteStyle, error.Length > 0 ? Red : Paper, TextAnchor.MiddleLeft);

            if (confirm) Submit(state, question, selected);
            else if (resolve)
            {
                var resolved = onResolved;
                var ending = DeductionEngine.Resolve(state, data);
                Close();
                resolved?.Invoke(ending);
            }
        }

        /// <summary>One line on what to do next.</summary>
        private string Guidance(GameState state, DeductionQuestion question, bool locked, bool complete, string selected, int missing)
        {
            var saved = DeductionEngine.ChosenOption(state, data, question);
            bool unchanged = saved != null && saved.optionId == selected && Picked(question).Count == 0;
            if (complete && (locked || unchanged)) return "ครบทุกข้อแล้ว กด \"สรุปความจริง\" ได้เลย";
            if (locked) return string.Empty;
            if (unchanged) return "บันทึกข้อนี้แล้ว ยังเปลี่ยนคำตอบได้";
            if (string.IsNullOrEmpty(selected)) return "เลือกข้อสรุป แล้วเลือกหลักฐานที่ยืนยันมัน";
            if (missing > 0) return "เลือกหลักฐานอีก " + missing + " ชิ้น";
            return "กด \"ยืนยันข้อนี้\" เพื่อบันทึกคำตอบ";
        }

        private void Submit(GameState state, DeductionQuestion question, string optionId)
        {
            switch (DeductionEngine.Answer(state, data, question.questionId, optionId, Picked(question)))
            {
                case DeductionAnswerResult.Accepted:
                    optionDrafts.Remove(question.questionId);
                    evidenceDrafts.Remove(question.questionId);
                    int next = NextOpenQuestion(questionIndex + 1);
                    SelectQuestion(next >= 0 ? next : questionIndex);
                    break;
                case DeductionAnswerResult.NotEnoughEvidence:
                    error = "ต้องมีหลักฐาน " + question.requiredEvidenceCount + " ชิ้น";
                    break;
                default:
                    error = "ยังใช้หลักฐานนี้ไม่ได้";
                    break;
            }
        }

        private void Notice(Rect area, string text, Color color)
        {
            var rect = new Rect(area.x, area.y, area.width, Mathf.Min(120f, area.height));
            if (Event.current.type == EventType.Repaint) cardStyle.Draw(rect, GUIContent.none, false, false, false, false);
            Text(new Rect(rect.x + 20f, rect.y, rect.width - 40f, rect.height), text, noteStyle, color, TextAnchor.MiddleCenter);
        }

        /// <summary>A label in another colour and alignment than its style's own.</summary>
        private static void Text(Rect rect, string text, GUIStyle style, Color color, TextAnchor anchor)
        {
            style.normal.textColor = color;
            style.alignment = anchor;
            GUI.Label(rect, text, style);
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            var gold = new Color(0.78f, 0.62f, 0.30f);
            var edge = new Color(0.36f, 0.33f, 0.42f);
            var card = new Color(0.155f, 0.14f, 0.19f);
            var cardHover = new Color(0.21f, 0.19f, 0.26f);
            var cardOn = new Color(0.30f, 0.235f, 0.12f);

            dim = ModalGui.Solid(new Color(0f, 0f, 0f, 0.78f));
            line = ModalGui.Solid(new Color(0.78f, 0.62f, 0.30f, 0.35f));
            panel = ModalGui.Rounded(new Color(0.085f, 0.075f, 0.11f, 0.985f), 16, gold, 2f);
            badge = ModalGui.Rounded(new Color(0.26f, 0.24f, 0.32f), 18);
            badgeOn = ModalGui.Rounded(Gold, 18);
            badgeRight = ModalGui.Rounded(Green, 18);

            titleStyle = Label(26, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            promptStyle = Label(25, FontStyle.Bold, Paper, TextAnchor.MiddleLeft);
            sectionStyle = Label(17, FontStyle.Bold, Gold, TextAnchor.MiddleLeft);
            optionTextStyle = Label(19, FontStyle.Normal, Paper, TextAnchor.MiddleLeft);
            evidenceTextStyle = Label(16, FontStyle.Normal, Paper, TextAnchor.MiddleLeft);
            tabTitleStyle = Label(18, FontStyle.Bold, Paper, TextAnchor.MiddleLeft);
            smallStyle = Label(15, FontStyle.Normal, Muted, TextAnchor.MiddleLeft);
            noteStyle = Label(17, FontStyle.Normal, Paper, TextAnchor.MiddleLeft);
            badgeStyle = Label(18, FontStyle.Bold, Paper, TextAnchor.MiddleCenter);

            cardStyle = Box(card, cardHover, edge, 1.5f);
            cardOnStyle = Box(cardOn, cardOn, Gold, 2f);
            cardRightStyle = Box(new Color(0.12f, 0.24f, 0.16f), new Color(0.12f, 0.24f, 0.16f), Green, 2f);
            tabStyle = Box(card, cardHover, edge, 1.5f);
            tabOnStyle = Box(new Color(0.23f, 0.20f, 0.29f), new Color(0.23f, 0.20f, 0.29f), Gold, 2f);
            plainStyle = Box(new Color(0.20f, 0.18f, 0.25f), new Color(0.27f, 0.25f, 0.34f), edge, 1.5f);
            Caption(plainStyle, Paper);
            primaryStyle = Box(gold, Gold, Gold, 1.5f);
            Caption(primaryStyle, new Color(0.10f, 0.08f, 0.06f));
        }

        private static GUIStyle Label(int size, FontStyle weight, Color color, TextAnchor anchor)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, alignment = anchor, wordWrap = true };
            style.normal.textColor = color;
            return style;
        }

        private static GUIStyle Box(Color fill, Color hover, Color outline, float outlineWidth)
        {
            const int radius = 10;
            var style = new GUIStyle { border = new RectOffset(radius, radius, radius, radius) };
            style.normal.background = ModalGui.Rounded(fill, radius, outline, outlineWidth);
            style.hover.background = ModalGui.Rounded(hover, radius, outline, outlineWidth);
            return style;
        }

        private static void Caption(GUIStyle style, Color color)
        {
            style.font = GUI.skin.button.font;
            style.fontSize = 18;
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = color;
            style.hover.textColor = color;
        }
    }
}
