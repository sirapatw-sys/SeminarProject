using System.Collections.Generic;
using MysteryGame.Knowledge;
using UnityEngine;

/// <summary>
/// An NPC's face and body language during a conversation: leaning in while
/// the player types, reacting the moment a message is sent, thinking while
/// the reply is generated, then the reply's own expression and gesture.
/// The face goes to the dialogue's emotion box; the body to the NPC's
/// CharacterVisualController. Added automatically by NPCInteraction.
/// </summary>
public class NpcExpressionController : MonoBehaviour
{
    public enum Mode { Idle, Listening, Thinking, Reacting }

    private static readonly Dictionary<string, NpcExpressionController> active =
        new Dictionary<string, NpcExpressionController>(System.StringComparer.Ordinal);

    private string npcId;
    private CharacterVisualController visual;
    private TextMesh emote;
    private float emoteUntil;

    public string NpcId { get { return npcId; } }
    public Mode Current { get; private set; }
    public string LastEmotion { get; private set; }
    public GestureKind LastGesture { get; private set; }

    /// <summary>The controller of the NPC in the loaded room, or null.</summary>
    public static NpcExpressionController For(string id)
    {
        NpcExpressionController controller;
        return !string.IsNullOrWhiteSpace(id) && active.TryGetValue(id, out controller) && controller != null
            ? controller : null;
    }

    public static NpcExpressionController Attach(GameObject host, string id)
    {
        if (host == null || string.IsNullOrWhiteSpace(id)) return null;
        var controller = host.GetComponent<NpcExpressionController>();
        if (controller == null) controller = host.AddComponent<NpcExpressionController>();
        controller.npcId = id;
        if (controller.isActiveAndEnabled) active[id] = controller;
        return controller;
    }

    /// <summary>
    /// What the NPC shows for a reply: the AI's emotion and gesture when this
    /// NPC has them, otherwise the reaction to the player's tone.
    /// </summary>
    public static void Resolve(NpcProfileData profile, string emotionId, string gestureId, PlayerTone tone,
        out string emotion, out GestureCue gesture)
    {
        ToneReaction reaction = profile != null ? profile.ReactionFor(tone) : null;
        emotion = profile != null && profile.FindEmotion(emotionId) != null ? emotionId.Trim()
            : reaction != null && profile != null && profile.FindEmotion(reaction.emotionId) != null ? reaction.emotionId : null;
        gesture = profile != null ? profile.FindGesture(gestureId) : null;
        if (gesture == null && reaction != null && profile != null) gesture = profile.FindGesture(reaction.gestureId);
    }

    /// <summary>1 subtle, 2 normal, 3 strong; anything else counts as normal.</summary>
    public static float Strength(int intensity)
    {
        return intensity == 1 ? 0.6f : intensity == 3 ? 1.5f : 1f;
    }

    private void OnEnable()
    {
        if (!string.IsNullOrWhiteSpace(npcId)) active[npcId] = this;
    }

    private void OnDisable()
    {
        NpcExpressionController current;
        if (!string.IsNullOrWhiteSpace(npcId) && active.TryGetValue(npcId, out current) && current == this)
            active.Remove(npcId);
        SetPose(false, false);
    }

    private CharacterVisualController Visual
    {
        get { if (visual == null) visual = GetComponent<CharacterVisualController>(); return visual; }
    }

    public void Listen()
    {
        if (Current == Mode.Thinking) return;
        Current = Mode.Listening;
        SetPose(true, false);
    }

    public void React(PlayerTone tone)
    {
        var profile = KnowledgeLibrary.GetNpc(npcId);
        ToneReaction reaction = profile != null ? profile.ReactionFor(tone) : null;
        Current = Mode.Reacting;
        SetPose(false, false);
        GestureCue cue = profile != null && reaction != null ? profile.FindGesture(reaction.gestureId) : null;
        LastEmotion = reaction != null ? reaction.emotionId : null;
        Move(cue, 1f);
        ShowEmote(tone == PlayerTone.Hostile ? "!" : tone == PlayerTone.Kind || tone == PlayerTone.Friendly ? "~" : null, 0.8f);
    }

    public void Think()
    {
        Current = Mode.Thinking;
        SetPose(false, true);
        ShowEmote("...", 30f);
    }

    public void Play(string emotionId, string gestureId, int intensity, PlayerTone tone)
    {
        string emotion;
        GestureCue cue;
        Resolve(KnowledgeLibrary.GetNpc(npcId), emotionId, gestureId, tone, out emotion, out cue);
        Current = Mode.Reacting;
        SetPose(false, false);
        LastEmotion = emotion;
        Move(cue, Strength(intensity));
        HideEmote();
    }

    public void Idle()
    {
        Current = Mode.Idle;
        SetPose(false, false);
        HideEmote();
    }

    private void Move(GestureCue cue, float strength)
    {
        LastGesture = cue != null ? cue.kind : GestureKind.None;
        if (cue != null && Visual != null) Visual.PlayGesture(cue.kind, cue.strength * strength);
    }

    private void SetPose(bool listening, bool thinking)
    {
        if (Visual == null) return;
        Visual.Listening = listening;
        Visual.Thinking = thinking;
    }

    // ------------------------------------------------------------ emote above the head
    private void ShowEmote(string text, float seconds)
    {
        if (string.IsNullOrEmpty(text)) { HideEmote(); return; }
        if (emote == null)
        {
            var go = new GameObject("Emote");
            go.transform.SetParent(transform, false);
            emote = go.AddComponent<TextMesh>();
            emote.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (emote.font != null) go.GetComponent<MeshRenderer>().sharedMaterial = emote.font.material;
            emote.anchor = TextAnchor.LowerCenter;
            emote.characterSize = 0.08f;
            emote.fontSize = 48;
            emote.color = new Color(1f, 0.95f, 0.8f);
        }
        float height = Visual != null ? Visual.ArtworkBounds.size.y : 2.4f;
        emote.transform.position = transform.position + new Vector3(0f, Mathf.Max(1.2f, height) + 0.1f, 0f);
        emote.text = text;
        emote.gameObject.SetActive(true);
        emoteUntil = Time.time + seconds;
        var renderer = emote.GetComponent<MeshRenderer>();
        if (renderer != null && Visual != null) renderer.sortingOrder = Visual.ArtworkSortingOrder + 1;
    }

    private void HideEmote()
    {
        if (emote != null) emote.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (emote != null && emote.gameObject.activeSelf)
        {
            if (Time.time > emoteUntil) HideEmote();
            else if (Current == Mode.Thinking)
                emote.text = new string('.', 1 + (int)(Time.time * 3f) % 3);
        }
        if (Current == Mode.Reacting && Visual != null && Visual.CurrentGesture == GestureKind.None &&
            !DialogueManager.IsDialogueOpen)
            Current = Mode.Idle;
    }
}
