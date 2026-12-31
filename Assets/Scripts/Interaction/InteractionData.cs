using System.Collections.Generic;
using UnityEngine;

public enum CompanionInteractionOperation { Inspect, Open }

[CreateAssetMenu(
    fileName = "NewInteractionData",
    menuName = "Game/Interaction Data"
)]
public class InteractionData : ScriptableObject
{
    [Header("Identity")]
    public string interactionId;
    [Header("Companion access")]
    [Tooltip("Explicit opt-in. NPC execution never reads acceptedAnswers or starts a scene transition.")]
    public bool allowCompanionExecution;
    [Tooltip("The operation these authored effects perform. Inspect requests must never run Open effects.")]
    public CompanionInteractionOperation companionOperation;
    [TextArea] public string companionMessage;
    public string displayName;
    public InputPuzzleData inputPuzzle;
    [Tooltip("Hide from focus selection until conditions hold (e.g. a guarded door).")]
    public bool hideFocusUntilAvailable;
    [Tooltip("With hideFocusUntilAvailable: offer the prompt once this flag holds even if other " +
             "conditions do not, so pressing E says what is still missing (Room02's gate after Sena).")]
    public string revealFocusWhenFlag;
    [Tooltip("Optional preparation time when inspecting alone; an active companion hold skips it.")]
    [Min(0f)] public float soloPreparationSeconds;
    public string helperNpcId;
    public string preparationLabel = "กำลังเตรียมสำรวจ";
    [TextArea] public string assistedMessage;

    [Header("Dialogue")]
    [TextArea(2, 5)]
    public string interactionMessage;

    [TextArea(2, 4)]
    public string failureMessage = "ตอนนี้ฉันยังทำสิ่งนี้ไม่ได้...";

    [Header("Repeat")]
    public bool repeatable = true;

    [TextArea(2, 4)]
    public string alreadyCompletedMessage = "ฉันตรวจสอบสิ่งนี้ไปแล้ว";

    [Header("Conditions")]
    public List<ConditionRule> conditions =
        new List<ConditionRule>();

    [Header("Actions")]
    public List<ActionCommand> actions =
        new List<ActionCommand>();

    [Header("Item Popup")]
    [Tooltip(
        "Item id to show in the item popup after a successful interaction. " +
        "Leave empty for interactions that hand out nothing."
    )]
    public string popupItemId;

    public string popupItemName;

    [TextArea(2, 4)]
    public string popupItemDescription;

    [Header("Room Transition")]
    [Tooltip(
        "Scene to move to after a successful interaction, e.g. Room02. " +
        "Leave empty to stay in the room."
    )]
    public string transitionScene;

    [TextArea(2, 4)]
    public string transitionMessage;

    [Tooltip("Ends the demo instead of loading a scene: fades out on the message.")]
    public bool endsDemo;

    [Tooltip("Opens this truth board on success (Room04's wall clock); its ending plays through EndingPlayer.")]
    public MysteryGame.Story.DeductionData deductionBoard;

    [Header("Feedback")]
    [Tooltip("The haunted room sometimes answers: after a success there is a chance a quiet room noise follows a few seconds later.")]
    public bool scareOnSuccess;

    [Tooltip("A short sound on success heard from somewhere in the room (the fireplace's giggle). Plays as-is, not as music.")]
    public AudioClip successSound;

    [Range(0f, 1f)]
    public float successSoundVolume = 0.1f;

    [Tooltip("Music played once on success (the music box's lullaby); room loops duck under it.")]
    public AudioClip successClip;

    [Range(0f, 1f)]
    public float successClipVolume = 0.8f;
}
