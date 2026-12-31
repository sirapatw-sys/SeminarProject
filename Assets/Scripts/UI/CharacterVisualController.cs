using UnityEngine;
using MysteryGame.Companions;

public class CharacterVisualController : MonoBehaviour
{
    [Header("2D Character Artwork")]
    [SerializeField] private Sprite worldSprite;
    [SerializeField, Min(0.1f)] private float targetWorldHeight = 2.4f;
    [SerializeField] private Vector3 visualOffset;
    [SerializeField] private int sortingOrder = 10;

    [Header("Chibi Motion")]
    [SerializeField, Min(0f)] private float walkBounceHeight = 0.09f;
    [SerializeField, Min(0.1f)] private float walkCyclesPerSecond = 5f;
    [SerializeField, Min(0f)] private float idleBounceHeight = 0.015f;

    [Header("4-Directional Walk Animation (Optional)")]
    // Off means worldSprite is drawn with the procedural bounce instead of
    // the 8-frame cycle, which is what a character with no walk sheet wants.
    [SerializeField] private bool useWalkFrames = true;
    [SerializeField] private Sprite[] walkRightFrames;
    [SerializeField] private Sprite[] walkLeftFrames;
    [SerializeField] private Sprite[] walkDownFrames;
    [SerializeField] private Sprite[] walkUpFrames;
    [SerializeField] private Sprite idleSprite;
    [SerializeField, Min(1f)] private float animationFps = 10f;
    [SerializeField] private bool initialFacingLeft = false;

    private Transform visualTransform;
    private SpriteRenderer visualRenderer;
    private Vector3 baseLocalPosition;
    private Vector3 baseLocalScale;
    private Vector3 lastWorldPosition;
    private Vector3 lastMoveDelta;
    private float movingTimer;
    private float animationTime;
    private float frameTimer;
    private int currentFrameIndex;
    private PlayerMovement playerMovement;
    private NpcCompanionController companion;
    private float companionWalkBlend;
    private float inspectionBlend;
    private CompanionInspectionPose inspectionPose;
    private float inspectionLeanSide = -1f;
    private float startledAt = -10f;
    public int ArtworkSortingOrder { get { return visualRenderer != null ? visualRenderer.sortingOrder : sortingOrder; } }
    public Bounds ArtworkBounds => visualRenderer != null ? visualRenderer.bounds : new Bounds(transform.position, Vector3.zero);

    private const float StartleSeconds = 0.45f;

    public enum Direction { Down, Up, Left, Right }
    private Direction currentDirection = Direction.Down;

    public bool HasWalkFrames
    {
        get
        {
            if (!useWalkFrames)
            {
                return false;
            }

            return (walkRightFrames != null && walkRightFrames.Length > 0) ||
                   (walkLeftFrames != null && walkLeftFrames.Length > 0) ||
                   (walkDownFrames != null && walkDownFrames.Length > 0) ||
                   (walkUpFrames != null && walkUpFrames.Length > 0);
        }
    }

    private void Start()
    {
        TryAutoLoadPlayerFrames();

        playerMovement = GetComponent<PlayerMovement>();
        companion = GetComponent<NpcCompanionController>();

        Sprite refSprite = null;
        if (HasWalkFrames && walkDownFrames != null && walkDownFrames.Length > 0 && walkDownFrames[0] != null)
        {
            refSprite = walkDownFrames[0];
        }
        else if (worldSprite != null)
        {
            refSprite = worldSprite;
        }
        else if (idleSprite != null)
        {
            refSprite = idleSprite;
        }

        if (refSprite == null)
        {
            return;
        }

        SpriteRenderer originalRenderer = GetComponent<SpriteRenderer>();
        if (originalRenderer != null)
        {
            originalRenderer.enabled = false;
        }

        GameObject visualObject = new GameObject("ChibiCharacterArtwork");
        visualObject.transform.SetParent(transform, false);
        visualObject.transform.localPosition = visualOffset;

        float parentScaleX = Mathf.Abs(transform.lossyScale.x);
        float parentScaleY = Mathf.Abs(transform.lossyScale.y);
        float localScaleX = targetWorldHeight /
                           (refSprite.bounds.size.y * Mathf.Max(parentScaleX, 0.01f));
        float localScaleY = targetWorldHeight /
                           (refSprite.bounds.size.y * Mathf.Max(parentScaleY, 0.01f));
        visualObject.transform.localScale = new Vector3(localScaleX, localScaleY, 1f);

        visualRenderer = visualObject.AddComponent<SpriteRenderer>();
        visualRenderer.sprite = refSprite;
        visualRenderer.sortingOrder = sortingOrder;

        visualTransform = visualObject.transform;
        baseLocalPosition = visualTransform.localPosition;
        baseLocalScale = visualTransform.localScale;
        lastWorldPosition = transform.position;
    }

    private void TryAutoLoadPlayerFrames()
    {
        if (!useWalkFrames)
        {
            return;
        }

        if (HasWalkFrames)
        {
            return;
        }

        if (!gameObject.name.ToLowerInvariant().Contains("player"))
        {
            return;
        }

        walkRightFrames = LoadFrames("Right");
        walkLeftFrames = LoadFrames("Left");
        walkDownFrames = LoadFrames("Down");
        walkUpFrames = LoadFrames("Up");
    }

    private static Sprite[] LoadFrames(string direction)
    {
        Sprite[] frames = new Sprite[8];
        bool anyLoaded = false;
        for (int i = 0; i < 8; i++)
        {
            frames[i] = Resources.Load<Sprite>($"Player_Walk/Player_{direction}_{i}");
            if (frames[i] != null)
            {
                anyLoaded = true;
            }
        }
        return anyLoaded ? frames : null;
    }

    private Sprite[] GetFramesForDirection(Direction dir)
    {
        switch (dir)
        {
            case Direction.Right:
                return walkRightFrames ?? walkDownFrames;
            case Direction.Left:
                return walkLeftFrames ?? walkDownFrames;
            case Direction.Up:
                return walkUpFrames ?? walkDownFrames;
            case Direction.Down:
            default:
                return walkDownFrames ?? walkRightFrames ?? walkLeftFrames;
        }
    }

    private void Update()
    {
        if (visualTransform == null || visualRenderer == null)
        {
            return;
        }

        Vector3 worldDelta = transform.position - lastWorldPosition;
        lastWorldPosition = transform.position;

        Vector2 moveVector = Vector2.zero;
        bool isMoving = false;

        if (playerMovement != null)
        {
            moveVector = playerMovement.Movement;
            isMoving = playerMovement.IsMoving;
        }
        else
        {
            if (worldDelta.sqrMagnitude > 0.00001f)
            {
                lastMoveDelta = worldDelta;
                movingTimer = 0.08f;
            }
            else
            {
                movingTimer -= Time.deltaTime;
            }
            isMoving = movingTimer > 0f;
            moveVector = new Vector2(lastMoveDelta.x, lastMoveDelta.y);
        }

        if (companion != null && companion.Scenario != null)
        {
            float pace = isMoving ? Mathf.Clamp01(companion.MovementSpeed / companion.Scenario.moveSpeed) : 0f;
            companionWalkBlend = Mathf.MoveTowards(companionWalkBlend, pace, Time.deltaTime * 5f);
        }

        bool working = companion != null && (companion.IsInspecting ||
            (companion.Mode == CompanionMode.Helping && companion.ActiveStation != null));
        if (working && !isMoving)
        {
            Vector2 attention = companion.IsInspecting ? companion.InspectionPoint - companion.Feet : companion.ActiveStation.playerPoint - companion.Feet;
            currentDirection = Mathf.Abs(attention.x) >= Mathf.Abs(attention.y) ?
                (attention.x >= 0f ? Direction.Right : Direction.Left) : (attention.y >= 0f ? Direction.Up : Direction.Down);
            // Near a vertical target, tiny collider-center differences must not flip the sprite.
            worldDelta.x = Mathf.Abs(attention.x) > 0.05f ? (attention.x > 0f ? 0.001f : -0.001f) : 0f;
        }
        if (HasWalkFrames)
        {
            UpdateWalkAnimation(moveVector, isMoving);
        }
        else
        {
            UpdateProceduralMotion(worldDelta, isMoving);
        }

        // Inspection has a settle/look/reach/check/retract cycle instead of the
        // same waving loop as holding. All offsets belong to the artwork only.
        bool inspecting = companion != null && companion.IsInspecting && !isMoving;
        inspectionBlend = Mathf.MoveTowards(inspectionBlend, inspecting ? 1f : 0f, Time.deltaTime * 8f);
        if (inspecting) inspectionPose = CompanionWorkVisuals.EvaluateInspection(companion.WorkAnimationTime);
        var inspection = inspectionPose;
        if (inspecting && Mathf.Abs(companion.InspectionPoint.x - companion.Feet.x) > 0.05f)
            inspectionLeanSide = companion.InspectionPoint.x < companion.Feet.x ? 1f : -1f;
        float leanSide = inspectionLeanSide;
        bool holding = working && companion != null && !companion.IsInspecting;
        float workWave = working ? Mathf.Sin(companion.WorkAnimationTime * 5.5f) : 0f;
        float inspectLean = leanSide * (2.2f * inspection.Ready + 3.5f * inspection.Bend + 0.6f * inspection.Sweep);
        // Holding: a slight lean towards the handle and a squat that pulses
        // with the pull (PR #9 playtest: the old fixed 5-9 degree tilt read as
        // falling over, not lifting).
        float holdSide = 0f;
        if (holding && companion.ActiveStation != null)
        {
            Vector2 center = (companion.ActiveStation.companionPoint + companion.ActiveStation.playerPoint) * 0.5f;
            holdSide = Mathf.Abs(center.x - companion.Feet.x) > 0.05f ? Mathf.Sign(center.x - companion.Feet.x) : 0f;
        }
        visualTransform.localRotation = Quaternion.Euler(0f, 0f,
            holding ? -holdSide * (2f + Mathf.Abs(workWave) * 1.2f) : inspectLean * inspectionBlend);
        if (holding && !isMoving)
            visualTransform.localScale = new Vector3(visualTransform.localScale.x * (1.02f + 0.008f * Mathf.Abs(workWave)),
                visualTransform.localScale.y * (0.965f - 0.012f * Mathf.Abs(workWave)), visualTransform.localScale.z);
        else if (inspectionBlend > 0f)
        {
            float bend = inspection.Bend * inspectionBlend;
            visualTransform.localScale = new Vector3(visualTransform.localScale.x * (1f + 0.018f * bend),
                visualTransform.localScale.y * (1f - 0.035f * bend), visualTransform.localScale.z);
            visualTransform.localPosition += transform.InverseTransformVector(new Vector3(-leanSide * 0.018f * bend, -0.02f * bend, 0f));
        }
        ApplyStartle();
        ApplyGesture();

        // Lower characters render in front, matching a top-down room.
        visualRenderer.sortingOrder =
            sortingOrder - Mathf.RoundToInt(transform.position.y * 10f);
    }

    /// <summary>A small jump and shiver, for when something makes them flinch.</summary>
    public void Startle()
    {
        startledAt = Time.time;
    }

    private void ApplyStartle()
    {
        float t = Time.time - startledAt;
        if (visualTransform == null || t < 0f || t > StartleSeconds)
        {
            return;
        }

        // Offsets are in world units: undo the character's own scale.
        float sx = Mathf.Max(Mathf.Abs(transform.lossyScale.x), 0.01f);
        float sy = Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.01f);
        float hop = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.28f)) * 0.16f;
        float shiver = Mathf.Sin(t * 75f) * 0.025f * (1f - t / StartleSeconds);
        visualTransform.localPosition += new Vector3(shiver / sx, hop / sy, 0f);
    }

    // ---------------------------------------------------------- gestures
    // Talking body language (NpcExpressionController): a one-off gesture
    // tween plus a held pose while listening or thinking. Offsets apply to the
    // artwork only, after the walk/idle motion, like the startle.
    private const float GestureSeconds = 0.9f;
    private MysteryGame.Knowledge.GestureKind gesture;
    private float gestureAt = -10f;
    private float gestureStrength = 1f;
    private float listenBlend, thinkBlend;
    public bool Listening { get; set; }
    public bool Thinking { get; set; }
    public MysteryGame.Knowledge.GestureKind CurrentGesture
    {
        get { return Time.time - gestureAt <= GestureSeconds ? gesture : MysteryGame.Knowledge.GestureKind.None; }
    }

    public void PlayGesture(MysteryGame.Knowledge.GestureKind kind, float strength)
    {
        gesture = kind;
        gestureStrength = Mathf.Clamp(strength, 0.2f, 2f);
        gestureAt = Time.time;
    }

    private void ApplyGesture()
    {
        if (visualTransform == null) return;
        listenBlend = Mathf.MoveTowards(listenBlend, Listening ? 1f : 0f, Time.deltaTime * 4f);
        thinkBlend = Mathf.MoveTowards(thinkBlend, Thinking ? 1f : 0f, Time.deltaTime * 4f);
        float sx = Mathf.Max(Mathf.Abs(transform.lossyScale.x), 0.01f);
        float sy = Mathf.Max(Mathf.Abs(transform.lossyScale.y), 0.01f);
        float facing = visualTransform.localScale.x < 0f ? -1f : 1f;
        float angle = listenBlend * 3f * facing + thinkBlend * Mathf.Sin(Time.time * 2.2f) * 3f;
        Vector3 offset = Vector3.zero;
        float stretchX = 1f, stretchY = 1f;

        float t = Time.time - gestureAt;
        if (t >= 0f && t <= GestureSeconds && gesture != MysteryGame.Knowledge.GestureKind.None)
        {
            float k = gestureStrength * (1f - t / GestureSeconds);
            float wave = Mathf.Sin(t / GestureSeconds * Mathf.PI * 4f);
            float once = Mathf.Sin(Mathf.Clamp01(t / GestureSeconds) * Mathf.PI);
            switch (gesture)
            {
                case MysteryGame.Knowledge.GestureKind.Nod: offset.y -= Mathf.Abs(wave) * 0.05f * k; break;
                case MysteryGame.Knowledge.GestureKind.ShakeHead: angle += wave * 6f * k; break;
                case MysteryGame.Knowledge.GestureKind.Shrug: stretchY += once * 0.06f * gestureStrength; offset.y += once * 0.03f * gestureStrength; break;
                case MysteryGame.Knowledge.GestureKind.CrossArms: stretchX -= once * 0.05f * gestureStrength; break;
                case MysteryGame.Knowledge.GestureKind.Point: angle -= once * 8f * facing * gestureStrength; break;
                case MysteryGame.Knowledge.GestureKind.StepBack: offset.x -= once * 0.14f * facing * gestureStrength; break;
                case MysteryGame.Knowledge.GestureKind.Hop: offset.y += Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.35f)) * 0.18f * gestureStrength; break;
                case MysteryGame.Knowledge.GestureKind.LookAway: angle += once * 5f * facing * gestureStrength; offset.x += once * 0.05f * facing * gestureStrength; break;
            }
        }

        visualTransform.localRotation *= Quaternion.Euler(0f, 0f, angle);
        visualTransform.localPosition += new Vector3(offset.x / sx, offset.y / sy, 0f);
        visualTransform.localScale = new Vector3(visualTransform.localScale.x * stretchX,
            visualTransform.localScale.y * stretchY, visualTransform.localScale.z);
    }

    private void UpdateWalkAnimation(Vector2 moveVector, bool isMoving)
    {
        if (isMoving)
        {
            if (Mathf.Abs(moveVector.x) > Mathf.Abs(moveVector.y))
            {
                currentDirection = moveVector.x > 0f ? Direction.Right : Direction.Left;
            }
            else if (Mathf.Abs(moveVector.y) > 0.0001f)
            {
                currentDirection = moveVector.y > 0f ? Direction.Up : Direction.Down;
            }

            float pace = companion != null && companion.Scenario != null
                ? companion.Scenario.walkAnimationPace * Mathf.Lerp(0.3f, 1f, companionWalkBlend) : 1f;
            frameTimer += Time.deltaTime * animationFps * pace;
            if (frameTimer >= 1f)
            {
                frameTimer -= 1f;
                currentFrameIndex++;
            }

            Sprite[] activeFrames = GetFramesForDirection(currentDirection);
            if (activeFrames != null && activeFrames.Length > 0)
            {
                visualRenderer.sprite = activeFrames[currentFrameIndex % activeFrames.Length];
            }
        }
        else
        {
            currentFrameIndex = 0;
            frameTimer = 0f;

            Sprite[] activeFrames = GetFramesForDirection(currentDirection);
            if (activeFrames != null && activeFrames.Length > 0)
            {
                visualRenderer.sprite = activeFrames[0];
            }
            else if (idleSprite != null)
            {
                visualRenderer.sprite = idleSprite;
            }
        }

        visualTransform.localScale = baseLocalScale;
        visualTransform.localPosition = baseLocalPosition;
    }

    private void UpdateProceduralMotion(Vector3 worldDelta, bool isMoving)
    {
        bool companionGait = companion != null && companion.Scenario != null;
        float blend = companionGait ? companionWalkBlend : (isMoving ? 1f : 0f);
        float speed = companionGait
            ? Mathf.Lerp(1.2f, walkCyclesPerSecond * companion.Scenario.walkAnimationPace, blend)
            : (isMoving ? walkCyclesPerSecond : 1.2f);
        animationTime += Time.deltaTime * speed * Mathf.PI * 2f;

        float wave = Mathf.Sin(animationTime);
        float bounce = Mathf.Lerp(wave * idleBounceHeight,
            Mathf.Abs(wave) * walkBounceHeight * (companionGait ? 0.55f : 1f), blend);
        float squash = Mathf.Abs(wave) * (companionGait ? 0.025f : 0.06f) * blend;

        visualTransform.localPosition =
            baseLocalPosition + new Vector3(0f, bounce, 0f);

        float facing = visualTransform.localScale.x < 0f ? -1f : 1f;
        if (Mathf.Abs(worldDelta.x) > 0.0001f)
        {
            if (initialFacingLeft)
            {
                facing = worldDelta.x > 0f ? -1f : 1f;
            }
            else
            {
                facing = worldDelta.x > 0f ? 1f : -1f;
            }
        }

        visualTransform.localScale = new Vector3(
            Mathf.Abs(baseLocalScale.x) * facing * (1f + squash),
            baseLocalScale.y * (1f - squash),
            baseLocalScale.z
        );
    }
}
