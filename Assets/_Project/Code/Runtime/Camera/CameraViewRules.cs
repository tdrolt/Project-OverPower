using UnityEngine;

/// <summary>
/// How the match camera starts, turns and slides. A match starts at the farthest wheel zoom; holding Q and moving the mouse turns
/// the view around the player on top of the team's starting angle (CameraTracking's team yaw), which the minimap keeps as its fixed
/// "up"; the mouse near a screen edge slides the view a little that way.
/// </summary>
public static class CameraViewRules
{
    /// <summary>The scroll zoom a match starts at: the farthest the wheel reaches.</summary>
    public static float StartZoom(float closest, float farthest) => Mathf.Max(closest, farthest);

    /// <summary>The turn after the mouse moved this many pixels sideways, kept within -180..180 degrees. Measured as a share of the
    /// screen's width, so the same hand movement turns the same on any screen; a faster mouse covers more pixels a frame, so it
    /// turns faster.</summary>
    public static float TurnedByMouse(float turnDegrees, float mouseDeltaX, float screenWidth, float degreesPerScreenWidth)
    {
        if (screenWidth <= 0f)
            return turnDegrees;
        return Mathf.Repeat(turnDegrees + mouseDeltaX / screenWidth * degreesPerScreenWidth + 180f, 360f) - 180f;
    }

    /// <summary>Whether the mouse turns the view: only while Q is held, never in a spectator seat (Q picks the player there) or
    /// while typing or a panel holds input.</summary>
    public static bool TurnsWithMouse(bool turnHeld, bool spectatorSeat, bool keysBlocked) => turnHeld && !spectatorSeat && !keysBlocked;

    /// <summary>The angle the screen looks along: the team's starting angle plus the player's own turn.</summary>
    public static float ScreenYaw(float teamYaw, float turnDegrees) => teamYaw + turnDegrees;

    /// <summary>How far the view slides for a mouse at this spot of the screen (0..1 each way), in metres along the screen's right
    /// (x) and up (y): nothing outside the edge zone, easing up to the whole slide at the edge itself.</summary>
    public static Vector2 EdgePan(Vector2 pointer01, float zone01, float maxMetres)
    {
        if (zone01 <= 0f)
            return Vector2.zero;
        return new Vector2(EdgeAxis(pointer01.x, zone01), EdgeAxis(pointer01.y, zone01)) * maxMetres;
    }

    private static float EdgeAxis(float p, float zone)
    {
        float low = Mathf.Clamp01((zone - p) / zone), high = Mathf.Clamp01((p - (1f - zone)) / zone);
        return Mathf.SmoothStep(0f, 1f, high) - Mathf.SmoothStep(0f, 1f, low);
    }

    /// <summary>Whether the view slides at all: the game is the window in use, the mouse is over it, the player is playing (not in a
    /// spectator seat) and not turning the view with Q.</summary>
    public static bool PansAtEdges(bool focused, bool pointerInside, bool spectatorSeat, bool turning) =>
        focused && pointerInside && !spectatorSeat && !turning;

    /// <summary>One frame of the slide toward where it is going, at the pace that covers the whole slide in the set time.</summary>
    public static Vector2 PanStep(Vector2 current, Vector2 target, float maxMetres, float seconds, float deltaSeconds)
    {
        if (seconds <= 0f)
            return target;
        return Vector2.MoveTowards(current, target, maxMetres / seconds * deltaSeconds);
    }

    /// <summary>One frame of the view easing toward where it should look (a flown drone, then back to the player): most of the way in
    /// Seconds, never overshooting; 0 seconds snaps.</summary>
    public static Vector3 FocusStep(Vector3 current, Vector3 goal, float seconds, float deltaSeconds)
    {
        if (seconds <= 0f)
            return goal;
        return Vector3.Lerp(current, goal, 1f - Mathf.Exp(-3f * Mathf.Max(0f, deltaSeconds) / seconds));
    }

    /// <summary>The slide as a world move along the ground: the screen's right and up at this yaw, grown with the camera's zoom so it
    /// covers the same share of the screen however far out the camera is.</summary>
    public static Vector3 PanWorld(Vector2 pan, float yawDegrees, float zoom)
    {
        float yaw = yawDegrees * Mathf.Deg2Rad, sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
        return new Vector3(cos * pan.x + sin * pan.y, 0f, -sin * pan.x + cos * pan.y) * zoom;
    }
}
