using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Totem Tobias's three elements in shuffle order. The number crosses the network in a cast: append only.</summary>
    public enum TotemElement { None = -1, Fire = 0, Earth = 1, Ice = 2 }

    public enum ShufflePhase { Idle, Shuffling, Chosen }

    /// <summary>What his right click does to the shuffle: stops it while it runs, starts it again once it has stopped on one.</summary>
    public enum ShuffleClick { None, Stop, Restart }

    /// <summary>
    /// Tobias's shuffle (card B8): Shift starts it on one element and it steps Fire, Earth, Ice, Fire... every Step Seconds; right
    /// click (or the shuffle running out after Max Seconds) stops it on the element showing, which waits to be placed. Every client
    /// runs its own copy from the cast's start; the stop travels with the element, so all agree on it.
    /// </summary>
    public sealed class ElementShuffle
    {
        public const int ElementCount = 3;

        private int startIndex;
        private float startedAt;
        private TotemElement chosen = TotemElement.None;

        public ShufflePhase Phase { get; private set; } = ShufflePhase.Idle;

        public static int StartIndexFromSeed(int seed) => ((seed % ElementCount) + ElementCount) % ElementCount;

        public void Start(int fromIndex, float now)
        {
            startIndex = ((fromIndex % ElementCount) + ElementCount) % ElementCount;
            startedAt = now;
            chosen = TotemElement.None;
            Phase = ShufflePhase.Shuffling;
        }

        public TotemElement Showing(float now, float stepSeconds, float maxSeconds)
        {
            if (Phase == ShufflePhase.Chosen)
                return chosen;
            if (Phase == ShufflePhase.Idle)
                return TotemElement.None;
            int step = stepSeconds > 0f ? Mathf.FloorToInt(Mathf.Max(0f, now - startedAt) / stepSeconds) : 0;
            // The last step is the one that began before the end: the shuffle never shows an element past its time.
            int lastStep = stepSeconds > 0f ? Mathf.Max(0, Mathf.CeilToInt(maxSeconds / stepSeconds - 1e-4f) - 1) : 0;
            return (TotemElement)((startIndex + Mathf.Min(step, lastStep)) % ElementCount);
        }

        /// <summary>Right click while the shuffle runs stops it; on a chosen element it starts the cycling again from that element.</summary>
        public static ShuffleClick OnRightClick(ShufflePhase phase) =>
            phase == ShufflePhase.Shuffling ? ShuffleClick.Stop : phase == ShufflePhase.Chosen ? ShuffleClick.Restart : ShuffleClick.None;

        public bool RunsOut(float now, float maxSeconds) => Phase == ShufflePhase.Shuffling && now - startedAt >= maxSeconds;

        /// <summary>Stops on the element showing and keeps it; None when no shuffle runs.</summary>
        public TotemElement Stop(float now, float stepSeconds, float maxSeconds)
        {
            if (Phase == ShufflePhase.Idle)
                return TotemElement.None;
            Choose(Showing(now, stepSeconds, maxSeconds));
            return chosen;
        }

        /// <summary>The element the caster stopped on, as his stop message says.</summary>
        public void Choose(TotemElement element)
        {
            chosen = element;
            Phase = element == TotemElement.None ? ShufflePhase.Idle : ShufflePhase.Chosen;
        }

        /// <summary>Placed, or he died: nothing shuffles and nothing waits.</summary>
        public void Clear()
        {
            chosen = TotemElement.None;
            Phase = ShufflePhase.Idle;
        }
    }

    /// <summary>Where Tobias's totems go (card B8).</summary>
    public static class TotemPlacementRule
    {
        /// <summary>The element totem's spot: the cursor's, at most Max Toss from him on the floor plane.</summary>
        public static Vector3 ElementPoint(Vector3 origin, Vector3 target, float maxToss)
        {
            Vector3 flat = new Vector3(target.x - origin.x, 0f, target.z - origin.z);
            return origin + Vector3.ClampMagnitude(flat, Mathf.Max(0f, maxToss));
        }

        /// <summary>True when the totem is thrown in an arc rather than set down at his feet: the spot is beyond Toss Beyond.</summary>
        public static bool Tossed(Vector3 origin, Vector3 point, float tossBeyond) =>
            new Vector2(point.x - origin.x, point.z - origin.z).magnitude > tossBeyond;

        /// <summary>The air totem's place beside him, as an offset he carries: toward the cursor, between Min and Max metres, on the floor
        /// plane. A cursor on top of him uses the aim instead.</summary>
        public static Vector3 AirOffset(Vector3 origin, Vector3 target, Vector3 aim, float minMetres, float maxMetres)
        {
            Vector3 flat = new Vector3(target.x - origin.x, 0f, target.z - origin.z);
            float distance = flat.magnitude;
            if (distance < 0.0001f)
            {
                flat = new Vector3(aim.x, 0f, aim.z);
                distance = 0f;
                if (flat.sqrMagnitude < 0.0001f)
                    flat = Vector3.forward;
            }
            float metres = Mathf.Clamp(distance, Mathf.Max(0f, minMetres), Mathf.Max(minMetres, maxMetres));
            return flat.normalized * metres;
        }
    }

    /// <summary>Which element his next shot takes (card B8): the element totem's, while he stands within its range.</summary>
    public static class ElementShotRule
    {
        public static TotemElement ShotElement(TotemElement totem, Vector3 totemAt, Vector3 him, float range)
        {
            if (totem == TotemElement.None)
                return TotemElement.None;
            return new Vector2(him.x - totemAt.x, him.z - totemAt.z).magnitude <= range ? totem : TotemElement.None;
        }

        /// <summary>The air totem's copy of his shot: from the totem toward the cursor point on the floor plane; the shot's own heading if
        /// the cursor sits on the totem.</summary>
        /// <summary>The copy's damage: his shot's own multiplier times the air totem's share of it.</summary>
        public static float EchoDamageMultiplier(float shotMultiplier, float share) => shotMultiplier * Mathf.Clamp01(share);

        public static Vector3 EchoDirection(Vector3 totemAt, Vector3 targetPoint, Vector3 shotDirection)
        {
            Vector3 flat = new Vector3(targetPoint.x - totemAt.x, 0f, targetPoint.z - totemAt.z);
            return flat.sqrMagnitude > 0.0001f ? flat.normalized : shotDirection;
        }
    }

    /// <summary>The element totem's aura (card B8): who is inside it, and when the Ice barrier pulses.</summary>
    public static class TotemAuraRule
    {
        /// <summary>A body is inside once its centre is within the radius on the floor plane.</summary>
        public static bool Inside(Vector3 centre, Vector3 body, float radius) =>
            new Vector2(body.x - centre.x, body.z - centre.z).sqrMagnitude <= radius * radius;

        public static bool PulseDue(float lastPulseAt, float now, float everySeconds) => now - lastPulseAt >= everySeconds;

        /// <summary>How long the charges a pulse gives (and refreshes) last: Barrier Seconds, except the totem's last pulse, which keeps them
        /// until After Seconds past the totem's end.</summary>
        public static float BarrierSeconds(float totemSecondsLeft, float pulseEvery, float barrierSeconds, float afterSeconds) =>
            totemSecondsLeft <= pulseEvery ? Mathf.Max(barrierSeconds, totemSecondsLeft + Mathf.Max(0f, afterSeconds)) : barrierSeconds;

        /// <summary>One Ice totem gives each ally at most its cap of charges over its whole life: used charges do not come back.</summary>
        public static bool GivesCharge(int givenSoFar, int cap) => givenSoFar < cap;

        /// <summary>How long the charges last after this pulse: once an ally has had the last charge this totem gives, they keep them until
        /// After Seconds past the totem's end (no pulse will restart their time); before that, as BarrierSeconds.</summary>
        public static float ChargeSeconds(int givenAfterThis, int cap, float totemSecondsLeft, float pulseEvery, float barrierSeconds, float afterSeconds) =>
            givenAfterThis >= cap
                ? Mathf.Max(barrierSeconds, totemSecondsLeft + Mathf.Max(0f, afterSeconds))
                : BarrierSeconds(totemSecondsLeft, pulseEvery, barrierSeconds, afterSeconds);
    }

    /// <summary>
    /// The Ice totem's barrier: up to its cap of charges, each taking Barrier Share off one hit and then gone. A hit is a shot, a blast
    /// or a touch that lands; a burn, a zone's tick and his own blast pass by without using one.
    /// </summary>
    public static class BarrierRule
    {
        public static bool Takes(DamageSource source, float amount, bool selfHarm) =>
            !selfHarm && amount > 0f
            && (source == DamageSource.Projectile || source == DamageSource.Splash || source == DamageSource.Contact);

        public static float Reduced(float amount, float share) => amount * (1f - Mathf.Clamp01(share));
    }

    /// <summary>Tobias's ultimate (card B8): cast by the element totem that is out, never without one.</summary>
    public static class TotemUltimateRule
    {
        public static bool CanCast(bool meterFull, TotemElement totemOut) => meterFull && totemOut != TotemElement.None;

        /// <summary>How long the ultimate keeps the totem standing: the length of the one it casts.</summary>
        public static float HoldSeconds(TotemElement element, float fireSeconds, float earthSeconds, float iceSeconds) =>
            element == TotemElement.Fire ? fireSeconds : element == TotemElement.Earth ? earthSeconds : element == TotemElement.Ice ? iceSeconds : 0f;

        /// <summary>Where pillar <paramref name="index"/> of <paramref name="count"/> points after <paramref name="elapsed"/> seconds, in degrees
        /// about the vertical, 0 along +Z: evenly spread, all turning together.</summary>
        public static float PillarDegrees(int index, int count, float elapsed, float degreesPerSecond)
        {
            float start = count > 0 ? index * 360f / count : 0f;
            return Mathf.Repeat(start + elapsed * degreesPerSecond, 360f);
        }

        /// <summary>A pillar runs from the totem out to <paramref name="length"/> along its heading; a body touches it when its centre is
        /// along that stretch and within <paramref name="halfWidth"/> of its line, on the floor plane.</summary>
        public static bool PillarTouches(Vector3 centre, Vector3 body, float pillarDegrees, float length, float halfWidth)
        {
            float radians = pillarDegrees * Mathf.Deg2Rad;
            var heading = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
            var offset = new Vector2(body.x - centre.x, body.z - centre.z);
            float along = Vector2.Dot(offset, heading);
            if (along < 0f || along > length)
                return false;
            return (offset - heading * along).sqrMagnitude <= halfWidth * halfWidth;
        }

        /// <summary>One enemy is touched again only once 1 / <paramref name="touchesPerSecond"/> has passed; 0 = every touch counts.</summary>
        public static bool TouchReady(float lastTouchAt, float now, float touchesPerSecond) =>
            touchesPerSecond <= 0f || now - lastTouchAt >= 1f / touchesPerSecond - 1e-4f;
    }

    /// <summary>The Earth shot's boulder (card B8): it arcs over everything to where it lands, then hops on once.</summary>
    public static class BoulderRule
    {
        /// <summary>Height above the line from his hand to the landing, a parabola peaking at <paramref name="peak"/> halfway.</summary>
        public static float ArcHeight(float travelled, float distance, float peak)
        {
            if (distance <= 0f)
                return 0f;
            float t = Mathf.Clamp01(travelled / distance);
            return 4f * peak * t * (1f - t);
        }

        /// <summary>Where the bounce comes down: <paramref name="metres"/> on along the flat heading, at the landing's height.</summary>
        public static Vector3 BouncePoint(Vector3 landedAt, Vector3 heading, float metres)
        {
            var flat = new Vector3(heading.x, 0f, heading.z);
            return flat.sqrMagnitude > 0.0001f ? landedAt + flat.normalized * metres : landedAt;
        }
    }

    /// <summary>The barrier shell's goodbye: a barrier gone well before its end was used up by a hit (it bursts with a crack); one gone
    /// at its end ran out (it fades).</summary>
    public static class BarrierShellRule
    {
        // Not a design number: a published end is late by a message's trip, so a barrier gone this close to its end ran out.
        public const int ToleranceMs = 150;

        public static bool EndedEarly(int lastEndServerMs, int nowServerMs) =>
            lastEndServerMs != 0 && unchecked(lastEndServerMs - nowServerMs) > ToleranceMs;
    }
}
