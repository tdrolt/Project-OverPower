using UnityEngine;

/// <summary>Brings a body to rest. A kinematic body (a dead player, a remote copy) has no velocity to clear, and Unity logs a
/// warning for every write to one: that was 1,800 warnings a day of play in the match logs, each one costing a frame's
/// worth of log work on a slow machine.</summary>
public static class RigidbodyRest
{
    public static void Stop(Rigidbody body, bool turningToo)
    {
        if (body == null || body.isKinematic)
            return;
        body.linearVelocity = Vector3.zero;
        if (turningToo)
            body.angularVelocity = Vector3.zero;
    }
}
