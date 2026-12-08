using Overpower.Data;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CameraTracking : MonoBehaviour
{
    public Transform target;
    /// <summary>Whose team decides the view angle. Null means the followed target (the normal case). A knocked-out
    /// player watching someone else (SpectateView) sets their own body here, so the arena does not turn round to that
    /// player's team angle and the minimap's "up" stays where it was.</summary>
    [System.NonSerialized] public Transform yawSource;
    /// <summary>A spectator seat has no body, so no team decides the view angle; the camera turns this many degrees
    /// (Unity yaw) whoever it follows, so the arena never swings round between one team's player and the next. Null
    /// (the normal case) leaves the team-based angle in charge.</summary>
    [System.NonSerialized] public float? fixedYaw;
    public Vector3 baseOffset = new Vector3(0f, 10f, -5f);
    public float zoomSpeed = 2f;
    [Tooltip("Closest the camera can zoom in with the scroll wheel, as a multiple of Base Offset. " +
             "0.5 = half the normal distance.")]
    public float minZoomMultiplier = 0.5f;
    [Tooltip("Farthest the camera can zoom out with the scroll wheel, as a multiple of Base Offset. " +
             "2 = twice the normal distance. Every match starts here; the wheel zooms in from it. Zooming out also lets " +
             "the cursor reach further from the player, so this limits how far cursor-aimed abilities can be placed.")]
    public float maxZoomMultiplier = 2f;
    [Tooltip("How far the camera turns around the player when you hold Q and move the mouse across the whole width of the " +
             "screen, in degrees. 312 = most of a circle for one full sweep, so a fast flick turns a lot and a slow " +
             "drag a little. A negative number turns the other way. Letting go of Q keeps the angle; the turn is kept " +
             "through a respawn and starts again from the team's angle each match.")]
    public float turnDegreesPerScreenWidth = 312f;

    [Header("Edge pan")]
    [Tooltip("How far the view slides when the mouse is at the very edge of the screen, in metres at the normal camera " +
             "distance. It grows with the zoom (the wheel, Scope), so it always covers the same share of the screen. 0 = off.")]
    [Min(0f)] public float edgePanMetres = 4f;
    [Tooltip("How close to a screen edge the mouse must be before the view starts to slide, as a share of the screen: " +
             "0.17 = the outer 17% on each side. The slide grows from nothing at the inner border to its full length at the edge.")]
    [Range(0f, 0.45f)] public float edgePanZone = 0.17f;
    [Tooltip("How long the view takes to slide its full length and back, in seconds. Shorter is snappier.")]
    [Min(0f)] public float edgePanSeconds = 0.25f;

    [Header("Per-team orientation")]
    // Every team should see the arena from the same relative angle, so that "toward the centre"
    // is the same direction on screen for everyone. The rotation for each team is derived from
    // where its spawn actually sits, so it stays correct if the map moves.
    //
    // This offset rotates all three together. It is the one value to nudge if the bases do not
    // sit where you want them on screen; 0 leaves the team whose spawn is due north looking
    // exactly as the camera did before.
    public float teamYawOffset = 0f;
    [Tooltip("Ticked: every match starts with your own base at the bottom of the screen, so you push up the screen and " +
             "enemies come from the top half, on every map. Unticked: each map's own older view (the arena's angled one " +
             "set by Team Yaw Offset, the lane's with your spawn on the left).")]
    public bool ownBaseAtBottom = true;

    private Vector2 edgePan;        // the eased slide, in metres along the screen's right and up
    private Vector3 lastPointer;    // last frame's mouse position, for the Q turn
    private bool hasLastPointer;
    private Vector3 currentOffset;
    private float currentZoom = 1f; // Default zoom level (1 = baseOffset)
    private float yaw = 0f;         // the team's starting angle around the player
    private float turnDegrees = 0f; // the player's own turn (Q held, mouse moved), on top of yaw
    private PlayerInputRouter turnKeys;
    private bool teamYawResolved = false;
    // Which team teamYawResolved was resolved FOR, so ResolveTeamYaw can tell a body that moved onto another team
    // (a safety net: seats are locked at Start) from "already resolved". PlayerTeam.NoTeam until the first resolve.
    private int teamYawResolvedForTeam = PlayerTeam.NoTeam;

    // Scope ability: a SEPARATE keyed stack from currentZoom, on purpose (see CameraZoomStack's class comment).
    // Mirrors PlayerMotor.speedMultipliers: a duplicate key overwrites rather than stacking, removing an absent key
    // is a no-op, and keying lets independent systems each own an entry without knowing about each other.
    private readonly Dictionary<object, float> zoomMultipliers = new Dictionary<object, float>();

    /// <summary>The camera following the local player (there is one, on the scene's main camera). The capture rings and
    /// the minimap read its Yaw, so "up" on them is "up" on screen.</summary>
    public static CameraTracking Instance { get; private set; }

    /// <summary>Degrees this camera is turned about the vertical axis (Unity yaw: clockwise seen from above; 0 = looking
    /// toward +Z): the team's angle (MapYaw) plus the player's Q/E turn. World direction (sin Yaw, cos Yaw) is the top of the
    /// screen, so whatever is drawn "up on screen" (the capture and charge rings) reads this one.</summary>
    public float Yaw => CameraViewRules.ScreenYaw(yaw, turnDegrees);

    /// <summary>The team's starting angle without the Q/E turn: the minimap's fixed "up". 0 until this player's team is known - see
    /// ResolveTeamYaw - then fixed for the match.</summary>
    public float MapYaw => yaw;

    /// <summary>The scroll wheel's own zoom back to the normal distance (1 x Base Offset). A spectator's Space frames the whole map from
    /// a known zoom; extra-zoom multipliers (AddZoomMultiplier) are not touched.</summary>
    public void ResetScrollZoom() => currentZoom = 1f;

    /// <summary>The camera's tilt: degrees the view looks down below the horizon, from Base Offset (it looks from there at the target).</summary>
    public float TiltDegrees => Mathf.Atan2(baseOffset.y, new Vector2(baseOffset.x, baseOffset.z).magnitude) * Mathf.Rad2Deg;

    public bool YawResolved => teamYawResolved;

    /// <summary>Diagnostic only: the product of every active extra-zoom multiplier (1 when nothing is scoping).
    /// Tests read this instead of reflecting into the private stack.</summary>
    public float ZoomMultiplierProduct => CameraZoomStack.Product(zoomMultipliers.Values);

    /// <summary>Diagnostic only: how many keyed extra-zoom multipliers are active. 0 means the stack is genuinely
    /// empty, not merely "at 1x"; a snap-back test checks this, not just the product.</summary>
    public int ActiveZoomMultiplierCount => zoomMultipliers.Count;

    /// <summary>
    /// Lets another component (the Scope ability) add an extra zoom-out on top of the scroll wheel's clamp. A
    /// duplicate key overwrites its previous value rather than stacking (as PlayerMotor.AddSpeedMultiplier). Composes
    /// AFTER the clamp (CameraZoomStack.ApplyZoom, called from LateUpdate) and is NEVER folded into currentZoom.
    /// </summary>
    public void AddZoomMultiplier(object key, float multiplier) => zoomMultipliers[key] = multiplier;

    /// <summary>Removing a key that was never added is a no-op (as PlayerMotor.RemoveSpeedMultiplier), so a module
    /// can call this defensively, e.g. on every Interrupt reason.</summary>
    public void RemoveZoomMultiplier(object key) => zoomMultipliers.Remove(key);

    // A shake in progress (StunShakeRule); a negative start means none.
    private float shakeStartedAt = -1f;
    private float shakeSeconds;
    private float shakeStrength;
    private float shakeFrequency;

    /// <summary>A short jolt of this camera's view, on this screen only (the numbers are the Arena Look's Stun Shake ones). A new shake
    /// replaces one still running.</summary>
    public void Shake(float seconds, float strength, float frequency)
    {
        shakeSeconds = seconds;
        shakeStrength = strength;
        shakeFrequency = frequency;
        shakeStartedAt = Time.time;
    }

    // Charlie's drone: while set, the view looks at this point instead of the body, easing there and back (SetFocusPoint).
    private Vector3? focusPoint;
    private float focusSeconds;
    private Vector3 focusShift; // the eased distance from the body to where the view looks

    /// <summary>Looks at this point instead of the followed body (the drone Charlie flies) until given null, easing there and back over
    /// about Ease Seconds. The listener stays on the body.</summary>
    public void SetFocusPoint(Vector3? point, float easeSeconds)
    {
        focusPoint = point;
        focusSeconds = easeSeconds;
    }

    /// <summary>Where the view looks now: the followed body, or eased toward a focus point (the play check reads it).</summary>
    public Vector3 LookPoint => target != null ? target.position + focusShift : transform.position;

    // Where gun sounds are heard from: the followed player, not this camera (see ListenerRig).
    private Transform listener;

    void Awake()
    {
        Instance = this;
        listener = ListenerRig.MoveListenerToChild(gameObject);
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    void Start()
    {
        // The scene is loaded fresh for each match, so this is "every match starts far"; a respawn keeps the zoom and the turn.
        currentZoom = CameraViewRules.StartZoom(1f, maxZoomMultiplier);
        currentOffset = baseOffset;
        if (target != null)
        {
            transform.position = target.position + currentOffset;
            transform.LookAt(target);
        }
    }

    void LateUpdate()
    {
        if (target == null)
        {
            // No one to follow: the listener goes back onto the camera (ListenerRig.Follow's no-target branch).
            ListenerRig.Follow(listener, null);
            return;
        }

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        float closest = DevelopmentTools.ClosestScrollZoom(Debug.isDebugBuild, fixedYaw.HasValue, minZoomMultiplier);
        currentZoom = Mathf.Clamp(currentZoom - scroll * zoomSpeed, closest, maxZoomMultiplier);

        ResolveTeamYaw();

        // Q is read from the local player's own body: the followed one, or yawSource while watching someone else.
        Transform own = yawSource != null ? yawSource : target;
        if (turnKeys == null || turnKeys.transform != own)
            turnKeys = own.GetComponent<PlayerInputRouter>();
        bool keysBlocked = turnKeys == null || turnKeys.CameraKeysBlocked;
        bool turnHeld = turnKeys != null && turnKeys.CameraTurnHeld;
        Vector3 pointer = Input.mousePosition;
        // The pointer's own travel since last frame, in pixels: the same on a desktop and in a browser, and it needs no locked cursor.
        float pointerDeltaX = hasLastPointer ? pointer.x - lastPointer.x : 0f;
        lastPointer = pointer;
        hasLastPointer = true;
        bool turning = false;
        if (CameraViewRules.TurnsWithMouse(turnHeld, fixedYaw.HasValue, keysBlocked))
        {
            turning = true;
            turnDegrees = CameraViewRules.TurnedByMouse(turnDegrees, pointerDeltaX, Screen.width, turnDegreesPerScreenWidth);
        }

        // Scroll clamp, then every active extra-zoom multiplier (CameraZoomStack), then rotation.
        float extraZoom = CameraZoomStack.Product(zoomMultipliers.Values);
        Vector3 zoomedOffset = CameraZoomStack.ApplyZoom(baseOffset, currentZoom, extraZoom);
        currentOffset = Quaternion.AngleAxis(Yaw, Vector3.up) * zoomedOffset;

        var pointer01 = new Vector2(Screen.width > 0 ? pointer.x / Screen.width : 0.5f, Screen.height > 0 ? pointer.y / Screen.height : 0.5f);
        bool pointerInside = pointer01.x >= 0f && pointer01.x <= 1f && pointer01.y >= 0f && pointer01.y <= 1f;
        Vector2 panTarget = Vector2.zero;
        if (CameraViewRules.PansAtEdges(Application.isFocused, pointerInside, fixedYaw.HasValue, turning))
            panTarget = CameraViewRules.EdgePan(pointer01, edgePanZone, edgePanMetres);
        edgePan = CameraViewRules.PanStep(edgePan, panTarget, edgePanMetres, edgePanSeconds, Time.unscaledDeltaTime);

        Vector3 focusGoal = focusPoint.HasValue ? focusPoint.Value - target.position : Vector3.zero;
        focusShift = CameraViewRules.FocusStep(focusShift, focusGoal, focusSeconds, Time.unscaledDeltaTime);
        Vector3 look = target.position + focusShift;
        transform.position = look + currentOffset;
        transform.LookAt(look);
        // Slid after LookAt, so the view moves without tilting; grown with the zoom so Scope and the wheel keep its share of the screen.
        transform.position += CameraViewRules.PanWorld(edgePan, Yaw, currentZoom * extraZoom);
        if (shakeStartedAt >= 0f)
        {
            // Moved after LookAt, along its own right and up, so the view slides without turning.
            Vector2 shake = StunShakeRule.Offset(Time.time - shakeStartedAt, shakeSeconds, shakeStrength, shakeFrequency);
            transform.position += transform.right * shake.x + transform.up * shake.y;
        }
        ListenerRig.Follow(listener, target);
    }

    /// Works out this player's camera rotation from where their team spawns, so all three teams get the same view
    /// of the arena relative to their own base. Runs until it succeeds: the team arrives as a network property
    /// and is not known on the first frame.
    void ResolveTeamYaw()
    {
        if (fixedYaw.HasValue)
        {
            yaw = fixedYaw.Value;
            teamYawResolved = true;
            teamYawResolvedForTeam = PlayerTeam.NoTeam;
            return;
        }

        Transform yawFrom = yawSource != null ? yawSource : target;
        if (yawFrom == null)
            return;

        PlayerTeam team = yawFrom.GetComponent<PlayerTeam>();
        if (team == null || !team.HasTeam)
            return;

        // If the LOCAL player's body ends up on a different team after this camera already resolved (a safety net:
        // seats are locked at Start), re-resolve the same way as the first time, or the first team's angle sticks for
        // the match. CaptureRingView self-corrects off Yaw changing (BuildingCapture.cs), not off this flag, so a
        // moment unresolved here breaks nothing.
        if (teamYawResolved)
        {
            if (team.teamID == teamYawResolvedForTeam)
                return;
            teamYawResolved = false;
        }

        RoomManager room = FindObjectOfType<RoomManager>();
        if (room == null || room.teamSpawnPoints == null || team.teamID >= room.teamSpawnPoints.Length)
            return;

        if (!CameraYawRules.ToSpawnFromCentre(room.teamSpawnPoints, team.teamID, out Vector2 toSpawn))
            return;

        yaw = CameraYawRules.StartYaw(ownBaseAtBottom, SceneCameraConfig.SceneWantsOwnSpawnOnLeft(), toSpawn.x, toSpawn.y, teamYawOffset);
        teamYawResolved = true;
        teamYawResolvedForTeam = team.teamID;

        Debug.Log($"[TEAM] camera yaw {yaw:0} deg for team {team.teamID}");
    }
}