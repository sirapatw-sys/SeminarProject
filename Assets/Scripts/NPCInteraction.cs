using UnityEngine;

public class NPCInteraction : MonoBehaviour, IFocusable
{
    [SerializeField]
    private DialogueData dialogueData;

    private NpcEventController eventController;
    private Collider2D talkArea;

    public string NpcId { get { return dialogueData != null ? dialogueData.speakerId : string.Empty; } }

    private void Awake()
    {
        eventController = GetComponent<NpcEventController>();
        talkArea = GetComponent<Collider2D>();
        NpcStartleReaction.AttachIfWanted(gameObject, dialogueData != null ? dialogueData.speakerId : null);
        NpcExpressionController.Attach(gameObject, NpcId);
    }

    private string Prompt
    {
        get
        {
            return dialogueData != null && !string.IsNullOrWhiteSpace(dialogueData.speakerName)
                ? (GetComponent<MysteryGame.Companions.CompanionHud>()?.DiscoveryIndicatorVisible == true
                    ? "กด E เพื่อฟังสิ่งที่ " + dialogueData.speakerName + " พบ"
                    : "กด E เพื่อคุยกับ " + dialogueData.speakerName)
                : "กด E เพื่อคุย";
        }
    }

    // ------------------------------------------------------------ IFocusable
    // InteractionFocus picks the nearest interactable and calls Interact().

    public bool CanFocus
    {
        get { return true; }
    }

    public string FocusPrompt
    {
        get { return Prompt; }
    }

    /// <summary>The talk circle sits at the NPC's feet.</summary>
    public Vector2 FocusPoint
    {
        get
        {
            return talkArea != null ? (Vector2)talkArea.bounds.center : (Vector2)transform.position;
        }
    }

    public void Interact()
    {
        if (!isActiveAndEnabled || InputGate.IsBlocked) return;
        if (eventController != null &&
            eventController.TryStartPendingEvent())
        {
            return;
        }

        if (dialogueData == null)
        {
            Debug.LogError(
                "DialogueData is missing on " + gameObject.name
            );
            return;
        }

        DialogueManager.Instance.StartDialogue(dialogueData);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            InteractionFocus.Enter(this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            InteractionFocus.Exit(this);
        }
    }

    private void OnEnable()
    {
        if (dialogueData != null) MysteryGame.Knowledge.RoomPresence.Enter(dialogueData.speakerId, gameObject.scene.name);
    }

    private void OnDisable()
    {
        if (dialogueData != null) MysteryGame.Knowledge.RoomPresence.Leave(dialogueData.speakerId, gameObject.scene.name);
        InteractionFocus.Exit(this);
    }
}
