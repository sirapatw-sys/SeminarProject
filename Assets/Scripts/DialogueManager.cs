using UnityEngine;
using TMPro;
using UnityEngine.UI;
using MysteryGame.Core;
using MysteryGame.Knowledge;
using System.Collections.Generic;
using System.Text.RegularExpressions;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    /// <summary>Who worded the last typed reply: provider, hint, authored, companion or fallback (diagnostics).</summary>
    public static string LastReplyRoute { get; private set; }

    /// <summary>Why the model's last reply was rejected, or null (diagnostics).</summary>
    public static string LastPolicyReason { get; private set; }

    /// <summary>What the player last typed in this talk, for the debug overlay.</summary>
    public string LastTypedMessage { get { return lastTypedMessage; } }

    public static bool IsDialogueOpen
    {
        get
        {
            return Instance != null &&
                   Instance.dialoguePanel != null &&
                   Instance.dialoguePanel.activeSelf;
        }
    }

    [Header("Dialogue UI")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Button continueButton;

    [Header("Choice UI")]
    [SerializeField] private GameObject choicePanel;
    [SerializeField] private Button choiceButton1;
    [SerializeField] private Button choiceButton2;
    [SerializeField] private Button choiceButton3;

    [Header("Character Portraits")]
    [SerializeField] private Sprite defaultPlayerPortrait;

    private Image speakerPortraitImage;
    private Image playerPortraitImage;
    private Vector2 speakerPortraitBasePosition;
    private Vector2 playerPortraitBasePosition;
    private float speakerTalkingUntil;
    private float playerTalkingUntil;
    private float speakerTalkAmount;
    private float playerTalkAmount;

    // The talking portrait bobs gently: under one bob a second, a few pixels
    // high, easing in and out instead of hopping and snapping back.
    private const float TalkBobPerSecond = 0.9f;
    private const float TalkBobPixels = 6f;
    private TMP_InputField chatInput;
    private Button sendButton;
    private Button hintButton;
    private Button closeButton;
    private GameObject chatComposerObject;
    private bool chatRequestInProgress;
    private AiRequestOperation chatOperation;

    // A typed request that never calls back (a crashed parser, a hung
    // socket) must not leave the chat box locked, so each request carries a
    // serial and a deadline; a late answer to an abandoned request is dropped.
    private const float ChatRequestTimeoutSeconds = 30f;
    private int chatRequestSerial;
    private float chatRequestDeadline;
    private string pendingPlayerMessage;
    // The last thing the player typed, used as the topic when they press
    // the hint button ("how do I open this chain?" then 💡).
    private string lastTypedMessage = string.Empty;
    private float chatTraceStartedAt;
    private string chatTraceRequest;
    internal MysteryGame.Companions.PendingCompanionHelp PendingCompanionHelp;
    internal MysteryGame.Companions.CompanionReadingContext ReadingContext;
    private EvidencePickerUI evidencePicker;
    private DialogueTextScroll dialogueScroll;
    private string choiceCompletionFlag;

    // The emotion box: a small face card that pops up beside the text when a
    // line carries [:emotion] or the AI reply names one.
    private RectTransform emotionBoxRect;
    private Image emotionBoxImage;
    private float emotionBoxShownAt;

    // Heart + "x/100": how the NPC speaking this line feels about the player.
    private GameObject relationshipBadge;
    private RectTransform relationshipHeart;
    private TMP_Text relationshipText;
    // An emotion that gates what the NPC will do (Stelle's fear), shown
    // under the heart. PR #9 playtest: "what is Stelle's fear, where is it?"
    private TMP_Text moodText;
    private string badgeNpcId;
    private int badgeShownValue = -1;
    private float badgePulseStart = -10f;

    private Button choiceButton4;
    private Sprite activeSpeakerSprite;

    private static readonly Regex LineTag = new Regex(
        @"^\s*\[(?<who>[A-Za-z0-9_]*)(?::(?<emo>[A-Za-z0-9_]+))?\]\s*");

    // =========================================================
    // Dialogue Data
    // =========================================================

    private string[] dialogueLines;
    private int currentLine = 0;

    // กำลังแสดงคำตอบหลังจากเลือก Choice
    private bool showingChoiceResponse = false;

    private List<DialogueChoiceData> activeChoices;
    private string activeDialogueId;
    private string activeNpcId;
    private string activeSpeakerName;
    private string activePersonalityPrompt;
    private string activeDialogueContext;

    public int ConversationVersion { get; private set; }
    public string ActiveNpcId { get { return activeNpcId; } }
    internal readonly MysteryGame.Companions.CompanionWorldSession WorldCommandSession = new MysteryGame.Companions.CompanionWorldSession();

    public bool CanShareEvidence
    {
        get { return Instance == this && IsDialogueOpen && GameState.Instance != null &&
            !chatRequestInProgress && !showingChoiceResponse && string.IsNullOrEmpty(choiceCompletionFlag) &&
            chatComposerObject != null && chatComposerObject.activeSelf &&
            KnowledgeLibrary.GetNpc(activeNpcId) != null; }
    }

    public string ActiveSpeakerName { get { return activeSpeakerName; } }
    public string ActiveSpeakerId { get { return activeNpcId; } }
    public bool IsChatRequestInProgress { get { return chatRequestInProgress; } }

    /// <summary>The hint button can be used: a talk with a known NPC, nothing pending.</summary>
    public bool CanRequestHint
    {
        get { return CanShareEvidence && KnowledgeLibrary.GetRoom(GameState.Instance.GetCurrentScene()) != null; }
    }

    /// <summary>What the current NPC offers for the step the context points at.</summary>
    public HintOffer PreviewHintOffer(out PuzzleStep target)
    {
        target = null;
        GameState state = GameState.Instance;
        if (!CanRequestHint || state == null) return default(HintOffer);
        return HintTierPolicy.OfferFor(activeNpcId, state.GetCurrentScene(), state, lastTypedMessage, out target);
    }

    /// <summary>
    /// Asks the current NPC for a hint of this tier. Returns null when the
    /// request started, else why it did not (nothing is charged then).
    /// Tokens are taken in CompleteTypedReply, once a hint was really shown.
    /// </summary>
    public string TryRequestTieredHint(HintTier tier)
    {
        if (!CanRequestHint || chatInput == null) return "ตอนนี้ขอคำใบ้ไม่ได้";
        GameState state = GameState.Instance;
        PuzzleStep target;
        HintOffer offer = PreviewHintOffer(out target);
        if (target == null) return "ตอนนี้ไม่มีขั้นที่ต้องใบ้แล้ว";
        if (!offer.Allows(tier)) return RefuseHint(target, tier, "above_cap", "ตัวละครนี้ยังไม่ยอมบอกละเอียดขนาดนั้น");
        if (!HintWallet.CanAfford(state, offer.CostOf(tier)))
            return RefuseHint(target, tier, "no_tokens", "token ไม่พอ ซื้อเพิ่มได้ที่ร้านค้า");

        HintRequestScope.Begin(activeNpcId, new HintRequest { Tier = tier, Message = lastTypedMessage });
        chatInput.text = "(ขอคำใบ้: " + HintTierLabel(tier) + ")";
        // A started request bumps the serial; an offline or authored reply
        // may already have completed (and charged) by the time this returns.
        int serialBefore = chatRequestSerial;
        SendTypedMessage();
        if (chatRequestSerial == serialBefore)
        {
            HintRequestScope.End();
            return "ตอนนี้ขอคำใบ้ไม่ได้";
        }
        return null;
    }

    public const string HintButtonNotice =
        "\n<size=75%><color=#8E97AD>อยากได้คำใบ้ กดปุ่ม \"ใบ้\" ด้านล่าง</color></size>";

    public static string HintTierLabel(HintTier tier)
    {
        switch (tier)
        {
            case HintTier.Nudge: return "ใบ้กว้างๆ";
            case HintTier.Direction: return "บอกทิศทาง";
            case HintTier.Link: return "บอกว่าอะไรต่อกัน";
            case HintTier.Method: return "บอกวิธีทำ";
            default: return "เฉลยขั้นนี้";
        }
    }

    public bool TryShareEvidence(string factId)
    {
        if (!CanShareEvidence) return false;
        int closenessBefore = GameState.Instance.GetRelationship(activeNpcId);
        EvidenceShareResult result;
        if (!EvidenceSharing.TryShare(GameState.Instance, activeNpcId, factId, out result)) return false;
        MysteryGame.Companions.CompanionNaturalRequests.RememberShared(this, factId);
        if (evidencePicker != null) evidencePicker.Close();
        if (result.JournalEntryAdded) JournalUI.NotifyNewEntry();
        choicePanel.SetActive(false);
        showingChoiceResponse = false;
        ShowSpeaker(activeNpcId);
        // A reaction's face tag ([Stelle:cry]) arrives as result.Emotion; the
        // reply text itself is already clean.
        string shownReply = result.Reply ?? string.Empty;
        if (string.IsNullOrEmpty(result.Emotion)) HideEmotion();
        else ShowEmotion(activeNpcId, result.Emotion);
        // Preserve ordinary greeting choices; the next button resumes them.
        dialogueLines = new[] { shownReply };
        currentLine = 0;
        activeDialogueContext = shownReply;
        SetDialogueText(EscapeRichText(shownReply) + InsightFor(0, closenessBefore));
        AnimateSpeakerForText(shownReply);
        continueButton.gameObject.SetActive(activeChoices != null && activeChoices.Count > 0);
        SfxPlayer.Play(SfxPlayer.Cue.Talk);
        if (evidencePicker != null) evidencePicker.RefreshAvailability();
        return true;
    }

    public bool IsCurrentConversation(int version, string npcId)
    {
        return Instance == this && IsDialogueOpen &&
            ConversationVersion == version && activeNpcId == npcId;
    }

    /// <summary>A delayed story line must never reopen or replace another conversation.</summary>
    public bool TryReplaceConversation(int version, string npcId, DialogueData data)
    {
        if (data == null || data.lines.Count == 0 || data.speakerId != npcId ||
            !IsCurrentConversation(version, npcId)) return false;
        HideDialogue();
        StartDialogue(data, null, isEvent: true);
        return true;
    }

    // =========================================================
    // Awake
    // =========================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildVisualNovelLayout();
    }

    private void Update()
    {
        if (IsDialogueOpen && !AiSettingsPanel.HoldsKeyboard &&
            Input.GetKeyDown(KeyCode.Escape))
        {
            // The hint panel and shop close themselves on Escape.
            if (HintRequestPanel.IsOpen || HintShopUI.IsOpen) return;
            if (evidencePicker != null && evidencePicker.IsOpen)
            {
                evidencePicker.Close();
                return;
            }
            HideDialogue();
            return;
        }

        if (chatRequestInProgress && Time.unscaledTime > chatRequestDeadline)
        {
            Debug.LogWarning("Typed reply timed out; answering with the fallback.");
            chatRequestSerial++; // the late answer, if any, is now stale
            CompleteTypedReply(pendingPlayerMessage, null, chatRequestSerial);
        }

        AnimateEmotionBox();
        UpdateRelationshipBadge();

        AnimatePortrait(
            speakerPortraitImage,
            speakerPortraitBasePosition,
            speakerTalkingUntil,
            ref speakerTalkAmount
        );
        AnimatePortrait(
            playerPortraitImage,
            playerPortraitBasePosition,
            playerTalkingUntil,
            ref playerTalkAmount
        );
    }

    // =========================================================
    // Start Dialogue
    // =========================================================

    public void StartDialogue(
        string characterName,
        string[] lines,
        bool showChoicesAfterDialogue = true)
    {
        StartDialogue(characterName, lines, showChoicesAfterDialogue, null);
    }

    public void StartDialogue(
        string characterName,
        string[] lines,
        bool showChoicesAfterDialogue,
        Sprite speakerPortrait)
    {
        if (IsDialogueOpen)
        {
            return;
        }

        if (lines == null || lines.Length == 0)
        {
            Debug.LogWarning("Dialogue has no lines.");
            return;
        }

        MysteryGame.Companions.CompanionChatPanel.CloseActive();
        ConversationVersion++;
        dialoguePanel.SetActive(true);
        choicePanel.SetActive(false);
        continueButton.gameObject.SetActive(true);

        showingChoiceResponse = false;

        activeChoices = null;
        activeDialogueId = string.Empty;
        choiceCompletionFlag = null;
        activeNpcId = characterName;
        activeSpeakerName = characterName;
        activePersonalityPrompt = string.Empty;
        activeDialogueContext = string.Join(" ", lines);
        SetPortraits(speakerPortrait);
        if (chatComposerObject != null)
        {
            chatComposerObject.SetActive(false);
        }

        nameText.text = characterName;

        dialogueLines = lines;
        currentLine = 0;

        ShowCurrentLine();
        if (evidencePicker != null) evidencePicker.RefreshAvailability();

        // Player History
        if (GameState.Instance != null)
        {
            GameState.Instance.AddHistory(
                "Started dialogue with " + characterName
            );
        }
    }

    public void StartDialogue(DialogueData data)
    {
        StartDialogue(data, null);
    }

    /// <param name="isEvent">
    /// A mini event (the quarrel, Stelle's fright) always plays its own
    /// lines; only a plain talk is swapped for a "you're back" greeting.
    /// </param>
    public void StartDialogue(
        DialogueData data,
        GeneratedDialogueContent generated,
        bool isEvent = false,
        string completeOnChoiceFlag = null,
        bool useGeneratedChoices = false,
        DialogueData authoredChoiceSource = null)
    {
        if (data == null)
        {
            Debug.LogError("DialogueData is null.");
            return;
        }

        if (IsDialogueOpen || data.lines.Count == 0)
        {
            return;
        }

        OpenDialogue(data, generated, isEvent, completeOnChoiceFlag, useGeneratedChoices, authoredChoiceSource);
    }

    /// <param name="useGeneratedChoices">
    /// Retained for callers using authored offline topic variants. Generated
    /// JSON never supplies actionable choice text; a separate DialogueData
    /// supplies the authored labels, responses and their matching effects.
    /// </param>
    private void OpenDialogue(
        DialogueData data,
        GeneratedDialogueContent generated,
        bool isEvent,
        string completeOnChoiceFlag,
        bool useGeneratedChoices,
        DialogueData authoredChoiceSource)
    {
        MysteryGame.Companions.CompanionChatPanel.CloseActive();
        string companionInvitation = null;
        var companion = GameState.Instance == null ? null : MysteryGame.Companions.NpcCompanionController.Find(
            data.speakerId, GameState.Instance.GetCurrentScene());
        if (!isEvent && companion != null && companion.CanCommand)
        {
            companion.RefreshInvitation();
            companionInvitation = companion.ReadDiscoveryReport() ?? companion.ReadInvitation();
        }
        ConversationVersion++;
        dialoguePanel.SetActive(true);
        choicePanel.SetActive(false);
        continueButton.gameObject.SetActive(true);

        showingChoiceResponse = false;
        choiceCompletionFlag = completeOnChoiceFlag;
        // Story events keep their authored labels and responses, which stay
        // paired with their effects (and any completion flag).
        activeChoices = useGeneratedChoices && authoredChoiceSource != null &&
            authoredChoiceSource.speakerId == data.speakerId && authoredChoiceSource.choices != null &&
            authoredChoiceSource.choices.Count == data.choices.Count
            ? authoredChoiceSource.choices : data.choices;
        // Per dialogue, not per speaker: Alice's Room02 choices must still
        // appear the first time even though she was met in Room01.
        string metFlag = "dialogue." + data.dialogueId + ".met";
        if (GameState.Instance != null)
        {
            if (data.firstMeetingChoicesOnly && GameState.Instance.HasFlag(metFlag) &&
                string.IsNullOrEmpty(choiceCompletionFlag))
            {
                activeChoices = new List<DialogueChoiceData>();
            }
            GameState.Instance.SetFlag(metFlag);
        }
        activeDialogueId = data.dialogueId;
        activeNpcId = data.speakerId;
        activeSpeakerName = data.speakerName;
        activePersonalityPrompt = data.personalityPrompt;
        if (chatComposerObject != null)
        {
            chatComposerObject.SetActive(string.IsNullOrEmpty(choiceCompletionFlag));
        }

        nameText.text = data.speakerName;
        Sprite portrait = data.speakerPortrait;
        NpcProfileData profile = KnowledgeLibrary.GetNpc(data.speakerId);
        if (portrait == null && profile != null)
        {
            portrait = profile.portrait;
        }
        SetPortraits(portrait);
        dialogueLines = generated != null && generated.IsValid(data.choices.Count)
            ? generated.lines
            : BuildContextualLines(data, isEvent);
        if (!string.IsNullOrWhiteSpace(companionInvitation))
        {
            var invitedLines = new List<string> { companionInvitation };
            invitedLines.AddRange(dialogueLines);
            dialogueLines = invitedLines.ToArray();
        }
        activeDialogueContext = StripLineTags(string.Join(" ", dialogueLines));
        currentLine = 0;

        if (GameState.Instance != null)
        {
            GameState.Instance.RecordConversation(data.speakerId);
            GameState.Instance.AddConversationTurn(
                data.speakerId, data.speakerId, activeDialogueContext);
            KnowledgeLibrary.GetNpc(data.speakerId)?.AdvanceTalkAngle(GameState.Instance);
        }

        ShowCurrentLine();
        if (evidencePicker != null) evidencePicker.RefreshAvailability();
        if (chatInput != null)
        {
            chatInput.ActivateInputField();
        }

        if (GameState.Instance != null)
        {
            GameState.Instance.AddHistory(
                "Started dialogue: " + data.dialogueId
            );
        }
    }

    /// <summary>The numbers line for a reply to a choice or shared evidence.</summary>
    private string InsightFor(int hintPercent, int closenessBefore)
    {
        GameState state = GameState.Instance;
        if (!ResponseInsights.Enabled || state == null || KnowledgeLibrary.GetNpc(activeNpcId) == null)
        {
            return string.Empty;
        }

        int closeness = state.GetRelationship(activeNpcId);
        return ResponseInsights.Format(hintPercent, ResponseInsights.KindPercent(closeness - closenessBefore), closeness);
    }

    private void BuildVisualNovelLayout()
    {
        if (dialoguePanel == null)
        {
            return;
        }

        RectTransform panelRect = dialoguePanel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(1f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 175f);
        panelRect.sizeDelta = new Vector2(-48f, 310f);

        Image panelImage = dialoguePanel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.color = new Color(0.025f, 0.045f, 0.075f, 0.975f);
        }

        speakerPortraitImage = CreatePortraitImage(
            "SpeakerPortrait",
            new Vector2(0f, 0f),
            new Vector2(175f, 0f),
            false
        );
        playerPortraitImage = CreatePortraitImage(
            "PlayerPortrait",
            new Vector2(1f, 0f),
            new Vector2(-175f, 0f),
            true
        );

        RectTransform nameRect = nameText.GetComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0.21f, 1f);
        nameRect.anchorMax = new Vector2(0.79f, 1f);
        nameRect.anchoredPosition = new Vector2(0f, -30f);
        nameRect.sizeDelta = new Vector2(0f, 46f);
        nameText.fontSize = 31f;
        nameText.fontStyle = FontStyles.Bold;
        nameText.alignment = TextAlignmentOptions.Left;
        nameText.color = new Color(0.94f, 0.73f, 0.28f);

        RectTransform textRect = dialogueText.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.21f, 0f);
        textRect.anchorMax = new Vector2(0.79f, 1f);
        textRect.offsetMin = new Vector2(0f, 92f);
        textRect.offsetMax = new Vector2(-150f, -72f);
        dialogueText.fontSize = 25f;
        dialogueText.enableAutoSizing = false;
        dialogueText.fontSizeMax = 25f;
        dialogueText.fontSizeMin = 15f;
        dialogueText.enableWordWrapping = true;
        dialogueText.overflowMode = TextOverflowModes.Overflow;
        dialogueText.lineSpacing = 5f;
        dialogueText.color = new Color(1f, 1f, 1f, 1f);
        DialogueTextScroll.Install(dialogueText);
        dialogueScroll = dialogueText.GetComponentInParent<DialogueTextScroll>(true);

        RectTransform continueRect =
            continueButton.GetComponent<RectTransform>();
        continueRect.anchorMin = new Vector2(0.79f, 0f);
        continueRect.anchorMax = new Vector2(0.79f, 0f);
        continueRect.anchoredPosition = new Vector2(-72f, 118f);
        continueRect.sizeDelta = new Vector2(132f, 48f);
        StyleButton(continueButton, new Color(0.12f, 0.38f, 0.48f));
        SetButtonText(continueButton, "ถัดไป  ›");

        CreateChatComposer();
        CreateCloseButton();
        CreateEmotionBox();
        CreateRelationshipBadge();

        if (choicePanel != null)
        {
            RectTransform choiceRect = choicePanel.GetComponent<RectTransform>();
            choiceRect.anchorMin = new Vector2(0.5f, 0f);
            choiceRect.anchorMax = new Vector2(0.5f, 0f);
            choiceRect.pivot = new Vector2(0.5f, 0f);
            choiceRect.anchoredPosition = new Vector2(0f, 345f);

            Image choiceImage = choicePanel.GetComponent<Image>();
            if (choiceImage != null)
            {
                choiceImage.color = new Color(0.035f, 0.065f, 0.1f, 0.975f);
            }

            // The fourth option exists for events such as a quarrel, where
            // the player can listen, mediate, or side with either person.
            choiceButton4 = CreateRuntimeButton(
                choicePanel.transform,
                "ChoiceButton4",
                string.Empty,
                new Color(0.08f, 0.2f, 0.28f)
            );
            choiceButton4.onClick.AddListener(() => SelectChoice(3));

            LayoutChoices(3);
        }
    }

    private const float ChoiceSpacing = 70f;

    /// <summary>Stacks the visible choice buttons and sizes the panel to fit.</summary>
    private void LayoutChoices(int count)
    {
        if (choicePanel == null)
        {
            return;
        }

        count = Mathf.Clamp(count, 1, 4);
        RectTransform choiceRect = choicePanel.GetComponent<RectTransform>();
        choiceRect.sizeDelta = new Vector2(760f, count * ChoiceSpacing + 34f);

        Button[] buttons = { choiceButton1, choiceButton2, choiceButton3, choiceButton4 };
        float top = (count - 1) * 0.5f * ChoiceSpacing;
        for (int index = 0; index < buttons.Length; index++)
        {
            LayoutChoiceButton(buttons[index], top - index * ChoiceSpacing);
        }
    }

    private void CreateEmotionBox()
    {
        GameObject frame = new GameObject(
            "EmotionBox",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        frame.layer = dialoguePanel.layer;
        frame.transform.SetParent(dialoguePanel.transform, false);
        emotionBoxRect = frame.GetComponent<RectTransform>();
        emotionBoxRect.anchorMin = new Vector2(0.21f, 1f);
        emotionBoxRect.anchorMax = new Vector2(0.21f, 1f);
        emotionBoxRect.pivot = new Vector2(0f, 0f);
        emotionBoxRect.anchoredPosition = new Vector2(0f, 12f);
        emotionBoxRect.sizeDelta = new Vector2(196f, 196f);
        // No frame: the faces have transparent backgrounds and float on
        // their own above the dialogue box.
        Image frameImage = frame.GetComponent<Image>();
        frameImage.enabled = false;
        frameImage.raycastTarget = false;

        GameObject face = new GameObject(
            "EmotionFace",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        face.layer = dialoguePanel.layer;
        face.transform.SetParent(frame.transform, false);
        RectTransform faceRect = face.GetComponent<RectTransform>();
        faceRect.anchorMin = Vector2.zero;
        faceRect.anchorMax = Vector2.one;
        faceRect.offsetMin = Vector2.zero;
        faceRect.offsetMax = Vector2.zero;
        emotionBoxImage = face.GetComponent<Image>();
        emotionBoxImage.preserveAspect = true;
        emotionBoxImage.raycastTarget = false;

        frame.SetActive(false);
    }

    private void CreateRelationshipBadge()
    {
        relationshipBadge = new GameObject("RelationshipBadge", typeof(RectTransform));
        relationshipBadge.layer = dialoguePanel.layer;
        relationshipBadge.transform.SetParent(dialoguePanel.transform, false);
        RectTransform badgeRect = relationshipBadge.GetComponent<RectTransform>();
        // Right end of the name row.
        badgeRect.anchorMin = new Vector2(0.79f, 1f);
        badgeRect.anchorMax = new Vector2(0.79f, 1f);
        badgeRect.pivot = new Vector2(1f, 0.5f);
        badgeRect.anchoredPosition = new Vector2(-8f, -30f);
        badgeRect.sizeDelta = new Vector2(160f, 40f);

        GameObject heart = new GameObject(
            "Heart", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        heart.layer = dialoguePanel.layer;
        heart.transform.SetParent(relationshipBadge.transform, false);
        relationshipHeart = heart.GetComponent<RectTransform>();
        relationshipHeart.anchorMin = new Vector2(0f, 0.5f);
        relationshipHeart.anchorMax = new Vector2(0f, 0.5f);
        relationshipHeart.pivot = new Vector2(0.5f, 0.5f);
        relationshipHeart.anchoredPosition = new Vector2(20f, 0f);
        relationshipHeart.sizeDelta = new Vector2(34f, 30f);   // the art is 15 x 13
        Image heartImage = heart.GetComponent<Image>();
        heartImage.sprite = Resources.Load<Sprite>("UI/pixel_heart");
        heartImage.preserveAspect = true;
        heartImage.raycastTarget = false;

        GameObject label = new GameObject("Value", typeof(RectTransform));
        label.layer = dialoguePanel.layer;
        label.transform.SetParent(relationshipBadge.transform, false);
        RectTransform labelRect = label.GetComponent<RectTransform>();
        labelRect.anchorMin = new Vector2(0f, 0f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.offsetMin = new Vector2(44f, 0f);
        labelRect.offsetMax = Vector2.zero;
        relationshipText = label.AddComponent<TextMeshProUGUI>();
        relationshipText.font = nameText.font;
        relationshipText.fontSize = 24f;
        relationshipText.fontStyle = FontStyles.Bold;
        relationshipText.alignment = TextAlignmentOptions.Left;
        relationshipText.color = new Color(1f, 0.9f, 0.9f);
        relationshipText.raycastTarget = false;

        GameObject mood = new GameObject("Mood", typeof(RectTransform));
        mood.layer = dialoguePanel.layer;
        mood.transform.SetParent(relationshipBadge.transform, false);
        RectTransform moodRect = mood.GetComponent<RectTransform>();
        moodRect.anchorMin = new Vector2(0f, 0f);
        moodRect.anchorMax = new Vector2(1f, 0f);
        moodRect.pivot = new Vector2(1f, 1f);
        moodRect.anchoredPosition = new Vector2(0f, -2f);
        moodRect.sizeDelta = new Vector2(60f, 26f);
        moodText = mood.AddComponent<TextMeshProUGUI>();
        moodText.font = nameText.font;
        moodText.fontSize = 18f;
        moodText.alignment = TextAlignmentOptions.Right;
        moodText.enableWordWrapping = false;
        moodText.raycastTarget = false;
        moodText.text = string.Empty;

        relationshipBadge.SetActive(false);
    }

    /// <summary>Shows the badge for an NPC with a profile; hides it for objects and narration.</summary>
    private void ShowRelationshipFor(string npcId)
    {
        if (relationshipBadge == null)
        {
            return;
        }

        bool isNpc = !string.IsNullOrEmpty(npcId) && GameState.Instance != null &&
                     KnowledgeLibrary.GetNpc(npcId) != null;
        if (npcId != badgeNpcId)
        {
            badgeShownValue = -1;   // a different NPC: no pulse for the switch
        }

        badgeNpcId = isNpc ? npcId : null;
        relationshipBadge.SetActive(isNpc);
        UpdateRelationshipBadge();
    }

    private void UpdateRelationshipBadge()
    {
        if (relationshipBadge == null || !relationshipBadge.activeInHierarchy ||
            badgeNpcId == null || GameState.Instance == null)
        {
            return;
        }

        int value = GameState.Instance.GetRelationship(badgeNpcId);
        if (value != badgeShownValue)
        {
            if (badgeShownValue >= 0)
            {
                badgePulseStart = Time.unscaledTime;   // it just went up or down
            }

            badgeShownValue = value;
            relationshipText.text = value + "/100";
        }

        float t = (Time.unscaledTime - badgePulseStart) / 0.4f;
        float pulse = t >= 0f && t < 1f ? Mathf.Sin(t * Mathf.PI) * 0.35f : 0f;
        relationshipHeart.localScale = Vector3.one * (1f + pulse);
        UpdateMood();
    }

    private static readonly Dictionary<string, string> MoodLabels = new Dictionary<string, string>
    {
        { "fear", "ความกลัว" }, { "homesickness", "คิดถึงบ้าน" }, { "anger", "ความโกรธ" },
    };

    /// <summary>The emotions this NPC's profile says change what they will do (emotionHintCaps).</summary>
    public static string MoodLine(string npcId, GameState state, out float strongest)
    {
        strongest = 0f;
        NpcProfileData profile = KnowledgeLibrary.GetNpc(npcId);
        if (profile == null || profile.emotionHintCaps == null || state == null) return string.Empty;
        var line = new System.Text.StringBuilder();
        foreach (var cap in profile.emotionHintCaps)
        {
            if (cap == null || string.IsNullOrWhiteSpace(cap.emotionId) || !state.HasNpcEmotion(npcId, cap.emotionId)) continue;
            float value = Mathf.Clamp(state.GetNpcEmotion(npcId, cap.emotionId), 0f, 100f);
            strongest = Mathf.Max(strongest, value);
            string label;
            if (!MoodLabels.TryGetValue(cap.emotionId, out label)) label = cap.emotionId;
            if (line.Length > 0) line.Append("  ");
            line.Append(label).Append(' ').Append(Mathf.RoundToInt(value)).Append("/100");
        }
        return line.ToString();
    }

    private void UpdateMood()
    {
        if (moodText == null) return;
        float strongest;
        string line = MoodLine(badgeNpcId, GameState.Instance, out strongest);
        if (moodText.text != line) moodText.text = line;
        moodText.color = Color.Lerp(new Color(0.82f, 0.88f, 0.96f), new Color(1f, 0.45f, 0.4f), strongest / 100f);
    }

    private void ShowEmotion(string speakerId, string emotionId)
    {
        if (emotionBoxRect == null)
        {
            return;
        }

        NpcProfileData profile = KnowledgeLibrary.GetNpc(speakerId);
        EmotionPortrait emotion = profile != null
            ? profile.FindEmotion(emotionId)
            : null;
        if (emotion == null)
        {
            HideEmotion();
            return;
        }

        emotionBoxImage.sprite = emotion.sprite;
        emotionBoxRect.gameObject.SetActive(true);
        emotionBoxShownAt = Time.unscaledTime;
    }

    private void HideEmotion()
    {
        if (emotionBoxRect != null)
        {
            emotionBoxRect.gameObject.SetActive(false);
        }
    }

    private void AnimateEmotionBox()
    {
        if (emotionBoxRect == null || !emotionBoxRect.gameObject.activeInHierarchy)
        {
            return;
        }

        // A quick overshoot so the face "pops" like a reaction bubble.
        float t = Mathf.Clamp01((Time.unscaledTime - emotionBoxShownAt) / 0.22f);
        float scale = t < 1f
            ? Mathf.Lerp(0.55f, 1.08f, t)
            : 1f + 0.08f * Mathf.Exp(-(Time.unscaledTime - emotionBoxShownAt - 0.22f) * 18f);
        emotionBoxRect.localScale = new Vector3(scale, scale, 1f);
    }

    /// <summary>
    /// Applies a line's leading tag and returns the text to show. [Stelle]
    /// switches the name and portrait to that NPC for this line, [:shock]
    /// pops the emotion box, and [Stelle:shock] does both.
    /// </summary>
    private string ApplyLineTag(string line)
    {
        string speakerId = activeNpcId;
        string emotionId = null;
        string text = line ?? string.Empty;

        Match match = LineTag.Match(text);
        if (match.Success)
        {
            text = text.Substring(match.Length);
            string who = match.Groups["who"].Value;
            if (!string.IsNullOrEmpty(who))
            {
                speakerId = who;
            }
            emotionId = match.Groups["emo"].Success
                ? match.Groups["emo"].Value
                : null;
        }

        // An AI-written event line may put a face mid-line or twice: never
        // show one; use it when the line had no leading face.
        string laterEmotion;
        text = FaceTags.Remove(text, out laterEmotion);
        if (string.IsNullOrEmpty(emotionId)) emotionId = laterEmotion;

        string unmarked;
        nextLineEmphasis = StoryMarkup.IsEmphasis(text, out unmarked);
        text = unmarked;

        ShowSpeaker(speakerId);
        if (string.IsNullOrEmpty(emotionId))
        {
            HideEmotion();
        }
        else
        {
            ShowEmotion(speakerId, emotionId);
        }

        return StoryMarkup.ToRich(text);
    }

    private void ShowSpeaker(string speakerId)
    {
        ShowRelationshipFor(string.IsNullOrEmpty(speakerId) ? activeNpcId : speakerId);
        if (string.IsNullOrEmpty(speakerId) || speakerId == activeNpcId)
        {
            nameText.text = activeSpeakerName;
            if (speakerPortraitImage != null)
            {
                speakerPortraitImage.sprite = activeSpeakerSprite;
                speakerPortraitImage.gameObject.SetActive(activeSpeakerSprite != null);
            }
            return;
        }

        NpcProfileData profile = KnowledgeLibrary.GetNpc(speakerId);
        nameText.text = profile != null && !string.IsNullOrWhiteSpace(profile.displayName)
            ? profile.displayName
            : speakerId;
        if (speakerPortraitImage != null && profile != null && profile.portrait != null)
        {
            speakerPortraitImage.sprite = profile.portrait;
            speakerPortraitImage.gameObject.SetActive(true);
        }
    }

    /// <summary>See <see cref="FaceTags.Remove"/>.</summary>
    public static string RemoveFaceTags(string text, out string emotion)
    {
        return FaceTags.Remove(text, out emotion);
    }

    /// <summary>Line text for logs and prompts: [Who] becomes "Who: ", faces vanish.</summary>
    public static string StripLineTags(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return Regex.Replace(
            text,
            @"\[(?<who>[A-Za-z0-9_]*)(?::[A-Za-z0-9_]+)?\]\s*",
            m => string.IsNullOrEmpty(m.Groups["who"].Value)
                ? string.Empty
                : m.Groups["who"].Value + ": ");
    }

    private void CreateCloseButton()
    {
        closeButton = CreateRuntimeButton(
            dialoguePanel.transform,
            "CloseDialogueButton",
            "ปิด  ×",
            new Color(0.32f, 0.12f, 0.15f)
        );
        closeButton.transform.SetAsLastSibling();
        RectTransform rect = closeButton.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = new Vector2(-14f, -14f);
        rect.sizeDelta = new Vector2(112f, 42f);
        closeButton.onClick.AddListener(HideDialogue);
    }

    private void CreateChatComposer()
    {
        GameObject composer = new GameObject(
            "ChatComposer",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        composer.layer = dialoguePanel.layer;
        chatComposerObject = composer;
        composer.transform.SetParent(dialoguePanel.transform, false);
        RectTransform composerRect = composer.GetComponent<RectTransform>();
        composerRect.anchorMin = new Vector2(0.21f, 0f);
        composerRect.anchorMax = new Vector2(0.79f, 0f);
        composerRect.anchoredPosition = new Vector2(0f, 24f);
        composerRect.sizeDelta = new Vector2(0f, 56f);
        Image composerImage = composer.GetComponent<Image>();
        composerImage.color = new Color(0.055f, 0.09f, 0.13f, 1f);

        GameObject inputObject = new GameObject(
            "TypedDialogueInput",
            typeof(RectTransform),
            typeof(TMP_InputField)
        );
        inputObject.layer = dialoguePanel.layer;
        inputObject.transform.SetParent(composer.transform, false);
        RectTransform inputRect = inputObject.GetComponent<RectTransform>();
        inputRect.anchorMin = Vector2.zero;
        inputRect.anchorMax = Vector2.one;
        inputRect.offsetMin = new Vector2(18f, 6f);
        inputRect.offsetMax = new Vector2(-410f, -6f); // room for ใบ้, the mic, หลักฐาน and ส่ง

        TMP_Text inputText = CreateInputText(
            inputObject.transform,
            "Text",
            "",
            Color.white
        );
        TMP_Text placeholder = CreateInputText(
            inputObject.transform,
            "Placeholder",
            "พิมพ์สิ่งที่อยากพูดกับ NPC...",
            new Color(0.78f, 0.84f, 0.9f, 1f)
        );
        placeholder.fontStyle = FontStyles.Italic;

        chatInput = inputObject.GetComponent<TMP_InputField>();
        chatInput.textComponent = inputText;
        chatInput.placeholder = placeholder;
        chatInput.textViewport = inputRect;
        chatInput.characterLimit = 400;
        chatInput.lineType = TMP_InputField.LineType.SingleLine;
        chatInput.onEndEdit.AddListener(HandleChatEndEdit);
        chatInput.onValueChanged.AddListener(HandleChatTyping);

        sendButton = CreateRuntimeButton(
            composer.transform,
            "SendButton",
            "ส่ง",
            new Color(0.78f, 0.55f, 0.2f)
        );
        TMP_Text sendLabel = sendButton.GetComponentInChildren<TMP_Text>();
        if (sendLabel != null)
        {
            sendLabel.color = new Color(0.03f, 0.045f, 0.06f);
        }
        RectTransform sendRect = sendButton.GetComponent<RectTransform>();
        sendRect.anchorMin = new Vector2(1f, 0f);
        sendRect.anchorMax = new Vector2(1f, 1f);
        sendRect.pivot = new Vector2(1f, 0.5f);
        sendRect.anchoredPosition = new Vector2(-6f, 0f);
        sendRect.sizeDelta = new Vector2(108f, -12f);
        sendButton.onClick.AddListener(SendTypedMessage);
        evidencePicker = composer.AddComponent<EvidencePickerUI>();
        evidencePicker.Configure(this, composer.transform, dialoguePanel.transform, nameText.font);
        composer.AddComponent<VoiceInputButton>().Configure(this, composer.transform, chatInput, nameText.font);

        hintButton = CreateRuntimeButton(composer.transform, "HintButton", "ใบ้", new Color(0.55f, 0.42f, 0.16f));
        RectTransform hintRect = hintButton.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(1f, 0f);
        hintRect.anchorMax = new Vector2(1f, 1f);
        hintRect.pivot = new Vector2(1f, 0.5f);
        hintRect.anchoredPosition = new Vector2(-342f, 0f);
        hintRect.sizeDelta = new Vector2(60f, -12f);
        hintButton.onClick.AddListener(() => HintRequestPanel.Show(this));
    }

    private TMP_Text CreateInputText(
        Transform parent,
        string objectName,
        string value,
        Color color)
    {
        GameObject textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(TextMeshProUGUI)
        );
        textObject.layer = dialoguePanel.layer;
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(4f, 0f);
        rect.offsetMax = new Vector2(-4f, 0f);
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.fontSize = 22f;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = false;
        return text;
    }

    private Button CreateRuntimeButton(
        Transform parent,
        string objectName,
        string label,
        Color color)
    {
        GameObject buttonObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Button)
        );
        buttonObject.layer = dialoguePanel.layer;
        buttonObject.transform.SetParent(parent, false);
        Button button = buttonObject.GetComponent<Button>();
        StyleButton(button, color);

        TMP_Text text = CreateInputText(
            buttonObject.transform,
            "Label",
            label,
            Color.white
        );
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private Image CreatePortraitImage(
        string objectName,
        Vector2 anchor,
        Vector2 position,
        bool flipHorizontally)
    {
        GameObject portraitObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)
        );
        portraitObject.layer = dialoguePanel.layer;
        portraitObject.transform.SetParent(dialoguePanel.transform, false);
        portraitObject.transform.SetAsFirstSibling();

        RectTransform portraitRect = portraitObject.GetComponent<RectTransform>();
        portraitRect.anchorMin = anchor;
        portraitRect.anchorMax = anchor;
        portraitRect.pivot = new Vector2(0.5f, 0f);
        portraitRect.anchoredPosition = position;
        portraitRect.sizeDelta = new Vector2(330f, 500f);
        portraitRect.localScale = new Vector3(flipHorizontally ? -1f : 1f, 1f, 1f);

        Image portrait = portraitObject.GetComponent<Image>();
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        portraitObject.SetActive(false);

        if (!flipHorizontally)
        {
            speakerPortraitBasePosition = position;
        }
        else
        {
            playerPortraitBasePosition = position;
        }
        return portrait;
    }

    private static void LayoutChoiceButton(Button button, float y)
    {
        if (button == null)
        {
            return;
        }

        RectTransform rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(700f, 58f);
        StyleButton(button, new Color(0.08f, 0.2f, 0.28f));
        TMP_Text text = button.GetComponentInChildren<TMP_Text>();
        if (text != null)
        {
            text.fontSize = 22f;
            text.enableAutoSizing = true;
            text.fontSizeMax = 22f;
            text.fontSizeMin = 14f;
            text.enableWordWrapping = true;
            text.color = new Color(0.92f, 0.95f, 1f);
        }
    }

    private static void StyleButton(Button button, Color normal)
    {
        if (button == null)
        {
            return;
        }

        Image image = button.GetComponent<Image>();
        if (image != null)
        {
            image.color = normal;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = Color.Lerp(normal, Color.white, 0.18f);
        colors.pressedColor = Color.Lerp(normal, Color.black, 0.2f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(normal.r, normal.g, normal.b, 0.4f);
        colors.colorMultiplier = 1f;
        button.colors = colors;

        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.color = Color.white;
        }
    }

    private void SetPortraits(Sprite speakerPortrait)
    {
        if (speakerPortraitImage == null || playerPortraitImage == null)
        {
            return;
        }

        activeSpeakerSprite = speakerPortrait;
        speakerPortraitImage.sprite = speakerPortrait;
        speakerPortraitImage.gameObject.SetActive(speakerPortrait != null);

        playerPortraitImage.sprite = defaultPlayerPortrait;
        playerPortraitImage.gameObject.SetActive(defaultPlayerPortrait != null);
    }

    private string[] BuildContextualLines(DialogueData data, bool isEvent)
    {
        GameState state = GameState.Instance;
        if (isEvent)
        {
            return data.lines.ToArray();
        }

        // Authored repeat lines are tracked per dialogue, not per speaker:
        // Sena owns several dialogues and each stage needs its own
        // "you are back" variant, and none of them may fall through to the
        // generic friendly greeting.
        if (data.overrideReturnLines && data.returnLines.Count > 0)
        {
            if (state == null)
            {
                return data.lines.ToArray();
            }

            string seenFlag = "dialogue." + data.dialogueId + ".seen";
            bool alreadySeen = state.HasFlag(seenFlag);
            state.SetFlag(seenFlag);

            return alreadySeen
                ? data.returnLines.ToArray()
                : data.lines.ToArray();
        }

        if (state == null || state.GetConversationCount(data.speakerId) == 0)
        {
            return data.lines.ToArray();
        }

        // Repeat visits open with the NPC's own authored greeting, chosen by
        // relationship and by whether the room changed since the last talk.
        NpcProfileData profile = KnowledgeLibrary.GetNpc(data.speakerId);
        string greeting = NpcOfflineReplies.ReturnGreeting(profile, state);
        if (string.IsNullOrWhiteSpace(greeting))
        {
            return data.lines.ToArray();
        }

        // The greeting alone: what the player said before still reaches the
        // AI through the conversation log, so she can bring it up herself.
        return new[] { greeting };
    }

    private const string ChoicePrefix = "(เลือก) ";

    // =========================================================
    // Show Current Line
    // =========================================================

    // A "##" line (StoryMarkup) is shown larger and a little lower, so a
    // moment such as Room04's "this is your own handwriting" lands.
    private const float LineFontSize = 25f;
    // Larger, not bold: faux bold breaks Thai tone marks in this font.
    private const float EmphasisFontSize = 38f;
    private const float EmphasisTopMargin = 18f;
    private bool nextLineEmphasis;

    private void SetDialogueText(string value)
    {
        bool emphasis = nextLineEmphasis;
        nextLineEmphasis = false;
        dialogueText.fontSize = emphasis ? EmphasisFontSize : LineFontSize;
        dialogueText.fontSizeMax = dialogueText.fontSize;
        dialogueText.margin = new Vector4(0f, emphasis ? EmphasisTopMargin : 0f, 0f, 0f);
        dialogueText.text = value;
        if (dialogueScroll != null) dialogueScroll.ResetToTop();
    }

    private void ShowCurrentLine()
    {
        if (dialogueLines == null || dialogueLines.Length == 0)
        {
            HideDialogue();
            return;
        }

        if (currentLine < 0 || currentLine >= dialogueLines.Length)
        {
            HideDialogue();
            return;
        }

        SetDialogueText(ApplyLineTag(dialogueLines[currentLine]));
        AnimateSpeakerForText(dialogueText.text);
        SfxPlayer.Play(SfxPlayer.Cue.Talk);
    }

    // =========================================================
    // Next Line
    // =========================================================

    public void NextLine()
    {
        // ถ้ากำลังแสดงคำตอบหลัง Choice
        if (showingChoiceResponse)
        {
            HideDialogue();
            return;
        }

        currentLine++;

        // ยังมีบทสนทนาเหลือ
        if (currentLine < dialogueLines.Length)
        {
            ShowCurrentLine();
            return;
        }

        // Dialogue จบแล้ว
        continueButton.gameObject.SetActive(false);

        if (activeChoices == null || activeChoices.Count == 0)
        {
            // A conversation with a chat box stays open on its last line so
            // the player can type; plain descriptions simply close.
            if (chatComposerObject != null && chatComposerObject.activeSelf)
            {
                currentLine = dialogueLines.Length - 1;
                if (chatInput != null)
                {
                    chatInput.ActivateInputField();
                }
                return;
            }

            HideDialogue();
            return;
        }

        ShowChoices();
    }

    // =========================================================
    // Show Choices
    // =========================================================

    private void ShowChoices()
    {
        dialoguePanel.SetActive(true);
        choicePanel.SetActive(true);

        continueButton.gameObject.SetActive(false);
        HideEmotion();

        LayoutChoices(activeChoices != null ? activeChoices.Count : 1);
        ConfigureChoiceButton(choiceButton1, 0);
        ConfigureChoiceButton(choiceButton2, 1);
        ConfigureChoiceButton(choiceButton3, 2);
        ConfigureChoiceButton(choiceButton4, 3);
    }

    private void ConfigureChoiceButton(Button button, int index)
    {
        if (button == null)
        {
            return;
        }

        bool isAvailable =
            activeChoices != null && index < activeChoices.Count;

        button.gameObject.SetActive(isAvailable);

        if (isAvailable)
        {
            SetButtonText(button, activeChoices[index].optionText);
        }
    }

    // =========================================================
    // Set Choice Button Text
    // =========================================================

    private void SetButtonText(Button button, string text)
    {
        if (button == null)
        {
            Debug.LogError("Choice button is not assigned.");
            return;
        }

        TMP_Text buttonText =
            button.GetComponentInChildren<TMP_Text>();

        if (buttonText == null)
        {
            Debug.LogError(
                "TMP Text not found inside button: " +
                button.name
            );

            return;
        }

        buttonText.text = text;
    }

    // =========================================================
    // Select Choice
    // =========================================================

    public void SelectChoice(int choiceIndex)
    {
        // A double click or stale button must never award the same choice twice.
        if (!IsDialogueOpen || showingChoiceResponse || activeChoices == null ||
            choiceIndex < 0 || choiceIndex >= activeChoices.Count) return;
        // ซ่อน Choice
        choicePanel.SetActive(false);

        // แสดงปุ่มต่อ
        continueButton.gameObject.SetActive(true);

        // ตอนนี้กำลังแสดงคำตอบหลัง Choice
        showingChoiceResponse = true;

        DialogueChoiceData selectedChoice =
            activeChoices[choiceIndex];
        activeChoices = null;

        SetDialogueText(ApplyLineTag(selectedChoice.responseText));
        AnimateSpeakerForText(dialogueText.text);
        SfxPlayer.Play(SfxPlayer.Cue.Talk);

        if (GameState.Instance != null && !string.IsNullOrWhiteSpace(activeNpcId))
        {
            GameState.Instance.AddConversationTurn(
                activeNpcId, ConversationTurn.Player,
                ChoicePrefix + selectedChoice.optionText);
            GameState.Instance.AddConversationTurn(
                activeNpcId, activeNpcId,
                StripLineTags(selectedChoice.responseText));
        }

        // ---------------------------------------------
        // Relationship
        // ---------------------------------------------

        if (GameState.Instance == null)
        {
            Debug.LogError("GameState.Instance is null.");
        }
        else
        {
            int closenessBefore = GameState.Instance.GetRelationship(activeNpcId);
            foreach (ActionCommand action in selectedChoice.actions)
            {
                if (action != null)
                {
                    action.Execute(GameState.Instance);
                }
            }

            GameState.Instance.AddHistory(
                "Selected " + activeDialogueId + " choice " +
                (choiceIndex + 1)
            );
            if (!string.IsNullOrWhiteSpace(choiceCompletionFlag))
                GameState.Instance.SetFlag(choiceCompletionFlag);
            dialogueText.text += InsightFor(0, closenessBefore);
        }
        choiceCompletionFlag = null;
        if (evidencePicker != null) evidencePicker.RefreshAvailability();

        Debug.Log(
            "Dialogue choice selected: " +
            activeDialogueId + "[" + choiceIndex + "]"
        );
    }

    public void SendTypedMessage()
    {
        if (!IsDialogueOpen || chatInput == null || chatRequestInProgress ||
            !string.IsNullOrEmpty(choiceCompletionFlag))
        {
            return;
        }

        string playerMessage = chatInput.text.Trim();
        if (string.IsNullOrEmpty(playerMessage))
        {
            chatInput.ActivateInputField();
            return;
        }

        chatInput.text = string.Empty;
        HintRequest activeHint;
        if (!HintRequestScope.TryGet(activeNpcId, out activeHint)) lastTypedMessage = playerMessage;
        chatRequestInProgress = true;
        ReactToSentMessage(playerMessage);
        if (evidencePicker != null) evidencePicker.RefreshAvailability();
        chatRequestSerial++;
        chatRequestDeadline = Time.unscaledTime + ChatRequestTimeoutSeconds;
        pendingPlayerMessage = playerMessage;
        int serial = chatRequestSerial;
        chatTraceStartedAt = Time.realtimeSinceStartup;
        chatTraceRequest = ConversationVersion + ":" + serial;
        MysteryGame.Companions.CompanionPlaytestTrace.Record("request", GameState.Instance?.GetCurrentScene(),
            activeNpcId, request: chatTraceRequest, outcome: "received");
        chatInput.interactable = false;
        sendButton.interactable = false;
        choicePanel.SetActive(false);
        continueButton.gameObject.SetActive(false);
        HideEmotion();
        ShowSpeaker(activeNpcId);
        playerTalkingUntil = Time.unscaledTime +
                             Mathf.Clamp(playerMessage.Length * 0.025f, 0.5f, 2f);

        SetDialogueText(
            "<color=#69D0D8><b>คุณ:</b></color> " +
            EscapeRichText(playerMessage) +
            "\n\n<color=#E8B950><b>" +
            EscapeRichText(activeSpeakerName) +
            ":</b></color> กำลังคิด...");

        // Only an actual player send can start a bounded companion action.
        // Model output, prompt building and repeated callbacks cannot execute it.
        GeneratedChatReply companionCommand;
        if (MysteryGame.Companions.CompanionDialogueCommands.TryReply(this, playerMessage, out companionCommand))
        {
            CompleteTypedReply(playerMessage, null, serial, companionCommand);
            return;
        }
        // Activity instructions/state are authored, not a model command.
        // Resolve locally even when a third-party provider is configured.
        if (NpcReplyPolicy.CompanionReply(AiDialogueGenerator.BuildKnowledgeContext(activeNpcId, playerMessage)) != null)
        {
            CompleteTypedReply(playerMessage, null, serial);
            return;
        }

        IAiDialogueProvider generator = DialogueProviders.Current;
        if (generator != null && generator.CanGenerate)
        {
            var operation = new AiRequestOperation(this);
            chatOperation = operation;
            operation.Start(
                () => generator.GenerateReply(
                    activeNpcId,
                    activeSpeakerName,
                    activeDialogueContext + "\n" + CompanionWorldFocusContext(),
                    playerMessage,
                    reply => CompleteTypedReply(playerMessage, reply, serial),
                    activePersonalityPrompt
                ),
                error =>
                {
                    Debug.LogWarning("Typed reply provider failed: " + error.GetType().Name);
                    CompleteTypedReply(playerMessage, null, serial);
                },
                () => CompleteTypedReply(playerMessage, null, serial)
            );
            return;
        }

        CompleteTypedReply(playerMessage, null, serial);
    }

    private string CompanionWorldFocusContext()
    {
        var actor = MysteryGame.Companions.NpcCompanionController.Find(activeNpcId, GameState.Instance?.GetCurrentScene());
        return actor == null ? string.Empty : MysteryGame.Companions.CompanionWorldCommands.FocusContext(actor, WorldCommandSession);
    }

    private string RefuseHint(PuzzleStep target, HintTier tier, string why, string message)
    {
        MysteryGame.Companions.CompanionPlaytestTrace.Record("hint_request", GameState.Instance?.GetCurrentScene(), activeNpcId,
            target: target != null ? target.stepId : null, request: "T" + (int)tier + "_cost0", outcome: why, route: "refused");
        return message;
    }

    /// <summary>The NPC leans in to listen once the player starts typing.</summary>
    private void HandleChatTyping(string value)
    {
        if (string.IsNullOrEmpty(value) || !IsDialogueOpen || chatRequestInProgress) return;
        NpcExpressionController expression = NpcExpressionController.For(activeNpcId);
        if (expression != null && expression.Current == NpcExpressionController.Mode.Idle) expression.Listen();
    }

    /// <summary>
    /// The instant reaction to a sent message (face and gesture from the
    /// message's tone), then thinking until the reply arrives.
    /// </summary>
    private void ReactToSentMessage(string playerMessage)
    {
        PlayerTone tone = PlayerToneClassifier.Read(playerMessage).Tone;
        NpcProfileData profile = KnowledgeLibrary.GetNpc(activeNpcId);
        ToneReaction reaction = profile != null ? profile.ReactionFor(tone) : null;
        if (reaction != null && profile.FindEmotion(reaction.emotionId) != null) ShowEmotion(activeNpcId, reaction.emotionId);
        NpcExpressionController expression = NpcExpressionController.For(activeNpcId);
        if (expression == null) return;
        expression.React(tone);
        expression.Think();
    }

    private void HandleChatEndEdit(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            (Input.GetKeyDown(KeyCode.Return) ||
             Input.GetKeyDown(KeyCode.KeypadEnter)))
        {
            SendTypedMessage();
        }
    }

    private void CompleteTypedReply(
        string playerMessage,
        GeneratedChatReply generated,
        int serial,
        GeneratedChatReply companionCommand = null)
    {
        // A reply to a request that timed out or belongs to a conversation
        // the player already closed.
        if (serial != chatRequestSerial || !chatRequestInProgress)
        {
            return;
        }

        chatRequestInProgress = false;
        CancelChatOperation();
        if (!IsDialogueOpen)
        {
            HintRequestScope.End();
            return;
        }

        // The model may have read a companion request the rules missed. It is
        // applied only through the same validation as a parsed command, and the
        // answer then becomes the companion's authored line.
        GeneratedChatReply proposedAction;
        MysteryGame.Companions.CompanionSemanticIntent.SanitizeProposal(generated, AiDialogueGenerator.CompanionActionIds(
            AiDialogueGenerator.BuildKnowledgeContext(activeNpcId, playerMessage)));
        if (companionCommand == null && generated?.worldIntent?.speechAct == "request")
        {
            var actor = MysteryGame.Companions.NpcCompanionController.Find(activeNpcId, GameState.Instance?.GetCurrentScene());
            if (actor != null && actor.CanConverse(this) && MysteryGame.Companions.CompanionWorldCommands.TrySemantic(
                actor, WorldCommandSession, playerMessage, generated.worldIntent, out proposedAction)) companionCommand = proposedAction;
            else companionCommand = MysteryGame.Companions.CompanionWorldCommands.Reply("ฉันยังระบุงานหรือตำแหน่งนั้นอย่างมั่นใจไม่ได้ บอกเป้าหมายอีกครั้งนะ");
            generated = null;
        }
        if (companionCommand == null && generated != null &&
            generated.worldIntent == null &&
            MysteryGame.Companions.CompanionDialogueCommands.TryApplyProposedAction(
                this, playerMessage, generated.companionAction, out proposedAction, generated.actionQuote))
        {
            companionCommand = proposedAction;
            generated = null;
        }

        var knowledge = AiDialogueGenerator.BuildKnowledgeContext(activeNpcId, playerMessage);
        string policyReason = null;
        var answerReply = companionCommand ?? NpcReplyPolicy.CompanionReply(knowledge) ??
            NpcReplyPolicy.AnswerReply(knowledge, playerMessage, GameState.Instance);
        var hintReply = answerReply ?? NpcReplyPolicy.HintReply(knowledge);
        if (generated != null && answerReply == null)
        {
            GeneratedChatReply grounded;
            generated = NpcReplyPolicy.TryGroundReply(knowledge, generated, out grounded, out policyReason)
                ? grounded : null;
        }
        bool usedFallback = generated == null && hintReply == null;
        GeneratedChatReply reply = answerReply ?? generated ?? hintReply;
        if (reply == null)
        {
            // An unclear request to a companion asks back instead of getting an
            // unrelated neutral line when the model's answer was unusable.
            GeneratedChatReply askBack;
            if (MysteryGame.Companions.CompanionDialogueCommands.TryAskBack(this, playerMessage, out askBack))
            { reply = askBack; companionCommand = askBack; }
            else reply = BuildFallbackReply(playerMessage);
        }
        // A face tag in the reply ([:shock]) becomes its emotion; it is never
        // shown, logged in the conversation or fed back to the model.
        string tagEmotion;
        reply.reply = FaceTags.Remove(reply.reply, out tagEmotion);
        if (string.IsNullOrWhiteSpace(reply.emotion) && !string.IsNullOrEmpty(tagEmotion)) reply.emotion = tagEmotion;
        LastReplyRoute = companionCommand != null ? "companion" : answerReply != null ? "authored" :
            generated != null ? "provider" : hintReply != null ? "hint" : "fallback";
        LastPolicyReason = policyReason;
        MysteryGame.Companions.CompanionPlaytestTrace.Record("reply", GameState.Instance?.GetCurrentScene(), activeNpcId,
            request: chatTraceRequest, outcome: string.IsNullOrWhiteSpace(policyReason) ? "completed" : "policy_rejected",
            route: LastReplyRoute, duration: Time.realtimeSinceStartup - chatTraceStartedAt);
        // Offline replies author small gains (+1 to +4), so they count double.
        // The AI's reading and the rules' reading are combined there; a rude
        // or distancing message never raises the relationship.
        int relationshipDelta = RelationshipTuning.Judge(
            usedFallback
                ? RelationshipTuning.ScaleGain(reply.relationshipDelta, RelationshipTuning.OfflineGainScale)
                : reply.relationshipDelta,
            usedFallback ? null : reply.playerTone,
            PlayerToneClassifier.Read(playerMessage));
        // Commands are not a repeatable affection button. Comfort/completion
        // rewards are awarded once by the controller, not also by chat tone.
        if (companionCommand != null) relationshipDelta = Mathf.Min(0, relationshipDelta);
        // How the message read, before the hint and repeat rules hold gains back.
        int judgedDelta = relationshipDelta;

        GameState state = GameState.Instance;
        if (state != null && !string.IsNullOrWhiteSpace(activeNpcId))
        {
            if (answerReply == null && knowledge.HasData && knowledge.AskedAboutPuzzle)
                relationshipDelta = Mathf.Min(0, relationshipDelta);
            relationshipDelta = NpcReplyPolicy.RepetitionAdjustedGain(
                state, activeNpcId, playerMessage, relationshipDelta);
            if (relationshipDelta != 0) state.ChangeRelationship(activeNpcId, relationshipDelta);
            if (!string.IsNullOrWhiteSpace(reply.hintId) &&
                state.AddJournalEntry(reply.hintId, "คำใบ้จาก " + activeSpeakerName,
                    hintReply != null && hintReply.hintId == reply.hintId ? hintReply.reply : reply.reply))
                JournalUI.NotifyNewEntry();
            // A bought hint is paid for only now that it is on screen.
            if (knowledge.RequestedTier.HasValue && !string.IsNullOrWhiteSpace(reply.hintId))
            {
                bool charged = HintWallet.TrySpend(state, knowledge.HintCost);
                if (charged)
                    HintTierPolicy.RecordGiven(state, knowledge.Room, knowledge.HintTarget, knowledge.RequestedTier.Value);
                else Debug.LogWarning("Hint shown but the wallet no longer covers it; not charged.");
                // For the playtest report: which step, tier and why, what it cost, who worded it.
                MysteryGame.Companions.CompanionPlaytestTrace.Record("hint_request", state.GetCurrentScene(), activeNpcId,
                    target: knowledge.HintTarget != null ? knowledge.HintTarget.stepId : null,
                    request: "T" + (int)knowledge.RequestedTier.Value + "_cost" + (charged ? knowledge.HintCost : 0),
                    outcome: string.Join("+", knowledge.HintReasons), route: LastReplyRoute);
            }
            state.AddConversationTurn(
                activeNpcId, ConversationTurn.Player, playerMessage);
            state.AddConversationTurn(activeNpcId, activeNpcId, reply.reply);
            knowledge.Npc?.AdvanceTalkAngle(state);
            state.AddHistory(
                "Typed dialogue with " + activeNpcId +
                " (relationship " + relationshipDelta + ")"
            );
            RememberToldSecrets(state, reply);
        }

        string serviceNotice = string.Empty;
        IAiDialogueProvider generator = DialogueProviders.Current;
        if (!string.IsNullOrWhiteSpace(policyReason))
        {
            Debug.LogWarning("AI reply rejected by knowledge policy: " + policyReason);
        }
        else if (usedFallback && generator != null && generator.CanGenerate &&
            !string.IsNullOrWhiteSpace(generator.LastError))
        {
            serviceNotice =
                "\n\n<color=#FFB4A2><size=18>AI ใช้งานไม่ได้: " +
                EscapeRichText(generator.LastError) +
                " — จึงใช้คำตอบสำรอง</size></color>";
        }

        string insight = ResponseInsights.Enabled && state != null && !string.IsNullOrWhiteSpace(activeNpcId)
            ? ResponseInsights.Format(
                string.IsNullOrWhiteSpace(reply.hintId) ? 0 : ResponseInsights.HintPercent(knowledge.AllowedHintLevel),
                ResponseInsights.KindPercent(judgedDelta),
                state.GetRelationship(activeNpcId))
            : string.Empty;
        // Typing gives no hints, so a puzzle question says where they are.
        string hintNotice = answerReply == null && knowledge.HasData && knowledge.AskedAboutPuzzle &&
            !knowledge.PlayerAskedForHint && knowledge.Npc != null && knowledge.Npc.givesHints
            ? HintButtonNotice : string.Empty;
        SetDialogueText(
            "<color=#69D0D8><b>คุณ:</b></color> " +
            EscapeRichText(playerMessage) +
            "\n\n<color=#E8B950><b>" +
            EscapeRichText(activeSpeakerName) +
            ":</b></color> " + EscapeRichText(reply.reply) +
            insight + hintNotice + serviceNotice);
        AnimateSpeakerForText(reply.reply);
        // The reply's own face and gesture when the NPC has them, otherwise
        // the reaction to how the player spoke.
        PlayerTone replyTone = PlayerToneClassifier.Read(playerMessage).Tone;
        string shownEmotion;
        GestureCue replyGesture;
        NpcExpressionController.Resolve(KnowledgeLibrary.GetNpc(activeNpcId), reply.emotion, reply.gesture,
            replyTone, out shownEmotion, out replyGesture);
        if (string.IsNullOrWhiteSpace(shownEmotion))
        {
            HideEmotion();
        }
        else
        {
            ShowEmotion(activeNpcId, shownEmotion);
        }
        NpcExpressionController.For(activeNpcId)?.Play(reply.emotion, reply.gesture, reply.intensity, replyTone);

        DialogueSignals.PublishTypedReply(activeNpcId, playerMessage);
        HintRequestScope.End();

        chatInput.interactable = true;
        sendButton.interactable = true;
        chatInput.ActivateInputField();
        if (evidencePicker != null) evidencePicker.RefreshAvailability();
    }

    /// <summary>
    /// A secret the NPC actually told becomes a lasting flag
    /// (secret.&lt;npc&gt;.&lt;id&gt;.told) and a memory, so later dialogue and
    /// conditions can react to the player knowing it.
    /// </summary>
    private void RememberToldSecrets(GameState state, GeneratedChatReply reply)
    {
        if (reply.referencedFactIds == null)
        {
            return;
        }

        NpcProfileData profile = KnowledgeLibrary.GetNpc(activeNpcId);
        if (profile == null)
        {
            return;
        }

        foreach (string factId in reply.referencedFactIds)
        {
            if (string.IsNullOrWhiteSpace(factId) || !profile.IsSecret(factId))
            {
                continue;
            }

            string flag = "secret." + profile.npcId + "." + factId + ".told";
            if (!state.HasFlag(flag))
            {
                state.SetFlag(flag);
                state.AddNpcMemory(
                    profile.npcId,
                    "เล่าความลับเรื่อง " + factId + " ให้ผู้เล่นฟังแล้ว");
            }
        }
    }

    /// <summary>
    /// Offline reply, entirely from data: the NPC's own reply rules, then the
    /// room's hint ladder, then her neutral lines. See NpcOfflineReplies.
    /// </summary>
    private GeneratedChatReply BuildFallbackReply(string playerMessage)
    {
        NpcKnowledgeContext knowledge =
            AiDialogueGenerator.BuildKnowledgeContext(activeNpcId, playerMessage);
        return NpcOfflineReplies.Build(knowledge, playerMessage, GameState.Instance);
    }

    private static string EscapeRichText(string value)
    {
        return (value ?? string.Empty)
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
    }

    // =========================================================
    // Hide Dialogue
    // =========================================================

    public void HideDialogue()
    {
        if (chatRequestInProgress)
            MysteryGame.Companions.CompanionPlaytestTrace.Record("request_end", GameState.Instance?.GetCurrentScene(),
                activeNpcId, request: chatTraceRequest, outcome: "cancelled", duration: Time.realtimeSinceStartup - chatTraceStartedAt);
        PendingCompanionHelp = null;
        ReadingContext = null;
        WorldCommandSession.Clear();
        NpcExpressionController.For(activeNpcId)?.Idle();
        HintRequestScope.End();
        HintRequestPanel.Close();
        HintShopUI.Close();
        lastTypedMessage = string.Empty;
        ConversationVersion++;
        chatRequestSerial++;
        chatRequestInProgress = false;
        CancelChatOperation();
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (choicePanel != null) choicePanel.SetActive(false);
        if (continueButton != null) continueButton.gameObject.SetActive(false);

        showingChoiceResponse = false;
        activeChoices = null;
        activeDialogueId = string.Empty;
        choiceCompletionFlag = null;
        activeNpcId = string.Empty;
        activeSpeakerName = string.Empty;
        activePersonalityPrompt = string.Empty;
        activeDialogueContext = string.Empty;
        speakerTalkingUntil = 0f;
        playerTalkingUntil = 0f;
        chatRequestInProgress = false;
        if (evidencePicker != null) evidencePicker.Close();
        pendingPlayerMessage = string.Empty;
        HideEmotion();
        if (chatInput != null)
        {
            chatInput.text = string.Empty;
            chatInput.interactable = true;
        }
        if (sendButton != null)
        {
            sendButton.interactable = true;
        }
    }

    private void CancelChatOperation()
    {
        var abandoned = chatOperation;
        chatOperation = null;
        abandoned?.Cancel();
    }

    private void OnDisable()
    {
        if (Instance == this) HideDialogue();
        else CancelChatOperation();
    }

    private void OnDestroy()
    {
        CancelChatOperation();
        if (Instance == this) Instance = null;
    }

    private void AnimateSpeakerForText(string text)
    {
        int length = string.IsNullOrEmpty(text) ? 0 : text.Length;
        speakerTalkingUntil = Time.unscaledTime +
                              Mathf.Clamp(length * 0.035f, 0.7f, 2.8f);
    }

    private static void AnimatePortrait(
        Image portrait,
        Vector2 basePosition,
        float talkingUntil,
        ref float talkAmount)
    {
        if (portrait == null || !portrait.gameObject.activeInHierarchy)
        {
            talkAmount = 0f;
            return;
        }

        float target = Time.unscaledTime < talkingUntil ? 1f : 0f;
        talkAmount = Mathf.MoveTowards(talkAmount, target, Time.unscaledDeltaTime * 2.5f);

        float wave = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * TalkBobPerSecond * 2f * Mathf.PI);
        float bob = wave * TalkBobPixels * Mathf.SmoothStep(0f, 1f, talkAmount);
        portrait.GetComponent<RectTransform>().anchoredPosition =
            basePosition + new Vector2(0f, bob);
    }
}
