using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;

namespace Overpower.Abilities
{
    /// <summary>
    /// Lazer Larry's ultimate, Motion Sight (card B3): for Duration Seconds every enemy within Radius of him (following him as he
    /// walks) is outlined through walls and fog while it moves, for him and his team; an outline fades Fade Seconds after its owner
    /// stops. An outlined enemy reads a "seen" warning on their own screen. Ends early on his death.
    /// Nothing is sent after the cast: every client runs the window from the cast phase and measures movement from the positions it
    /// sees (MotionSightRule), so the outline on Larry's screen and the warning on the enemy's agree to within the usual lag.
    /// </summary>
    public sealed class MotionSightAbility : AbilityModule
    {
        [Header("Motion Sight")]
        [SerializeField, Min(0f), Tooltip("How far from Larry an enemy can be and still be outlined, in metres. The circle moves with him.")]
        private float radius = 20f;

        [SerializeField, Min(0f), Tooltip("How long Motion Sight lasts after he presses Space, in seconds.")]
        private float durationSeconds = 5f;

        [SerializeField, Min(0f), Tooltip("How long an enemy's outline takes to fade after they stop moving, in seconds. Standing still " +
                 "hides you again after this.")]
        private float fadeSeconds = 0.5f;

        [SerializeField, Min(0.01f), Tooltip("How fast an enemy must move to be outlined, in metres a second. Walking speed or faster " +
                 "counts; a body settling after a stop or being turned in place does not.")]
        private float movingSpeed = 1f;

        [SerializeField, Tooltip("On: Larry's whole team sees the outlines. Off: only Larry.")]
        private bool sharedWithTeam = true;

        private sealed class Tracked
        {
            public Vector3 lastPosition;
            public float lastMoved = float.NegativeInfinity;
            public MotionOutlineView outline;
        }

        // Every client: the window on screen for THIS module's caster.
        private bool running;
        private float started;
        private int casterTeam = -1;
        private bool viewerIsCaster;
        private bool localWasSeen;
        private LineRenderer reachRing;
        private readonly Dictionary<int, Tracked> tracked = new Dictionary<int, Tracked>();
        private readonly List<int> stale = new List<int>();

        // The local human's "seen" strength this frame (0..1), the strongest of every Motion Sight running on this client.
        private static float seenAlpha;
        private static int seenFrame = -1;

        /// <summary>0..1: how strongly an enemy's Motion Sight outlines the local human right now (their HUD warning). 0 when none does.</summary>
        public static float LocalSeenAlpha => seenFrame == Time.frameCount ? seenAlpha : 0f;

        public float Radius => radius;

        protected override void OnValidate()
        {
            base.OnValidate();
            radius = Mathf.Max(0f, radius);
            durationSeconds = Mathf.Max(0f, durationSeconds);
            fadeSeconds = Mathf.Max(0f, fadeSeconds);
            movingSpeed = Mathf.Max(0.01f, movingSpeed);
        }

        // ---- owner only ---------------------------------------------------------------------------

        /// <summary>Full meter only, like every ultimate.</summary>
        public override bool IsReady => Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull;

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            return Owner.UltimateCharge != null && Owner.UltimateCharge.Spend();
        }

        public override bool IsActive => running;

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;
            Stop();
            running = true;
            started = Time.time - cast.SecondsLate;
            casterTeam = cast.CasterTeam;
            viewerIsCaster = cast.IsCasterClient && BodyRole.IsLocalHuman(Owner.PhotonView);

            ArenaLook look = Look;
            bool heard = ViewerSharesSight() || TeamSight.Local == null || TeamSight.Local.CanSeePlayer(Owner.PhotonView);
            if (heard && look != null && look.motionSightCastSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.motionSightCastSound, Owner.Root.transform.position);
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Died || reason == InterruptReason.Unequipped)
                Stop();
        }

        private void OnDestroy() => Stop();

        private void Update()
        {
            if (!running || Owner == null)
                return;
            float now = Time.time;
            bool casterAlive = Owner.Lifecycle == null || Owner.Lifecycle.IsAlive;
            if (now - started >= durationSeconds || !casterAlive)
            {
                Stop();
                return;
            }

            bool viewerSees = ViewerSharesSight();
            Vector3 caster = Owner.Root.transform.position;
            UpdateReachRing(viewerSees, caster);
            foreach (int actor in tracked.Keys)
                stale.Add(actor);

            Photon.Realtime.Room room = PhotonNetwork.CurrentRoom;
            if (room != null)
            {
                foreach (KeyValuePair<int, Photon.Realtime.Player> pair in room.Players)
                {
                    PhotonView body = PlayerLookup.GetPhotonViewFor(pair.Key);
                    if (body == null || !Teams.TryGetPlayingTeam(pair.Value, out int team) || team == casterTeam)
                        continue;
                    stale.Remove(pair.Key);
                    TrackBody(pair.Key, body, caster, now, viewerSees);
                }
            }

            foreach (int actor in stale)
                Forget(actor);
            stale.Clear();
        }

        /// <summary>One enemy body this frame: is it moving inside the circle, how strong is its outline, who sees it.</summary>
        private void TrackBody(int actor, PhotonView body, Vector3 caster, float now, bool viewerSees)
        {
            Vector3 position = body.transform.position;
            if (!tracked.TryGetValue(actor, out Tracked t))
            {
                t = new Tracked { lastPosition = position };
                tracked.Add(actor, t);
            }

            PlayerLifecycle life = body.GetComponent<PlayerLifecycle>();
            bool alive = life == null || life.IsAlive;
            bool inRange = alive && MotionSightRule.InRange(caster, position, radius);
            Vector3 step = position - t.lastPosition;
            float moved = new Vector2(step.x, step.z).magnitude;
            t.lastPosition = position;
            if (MotionSightRule.IsMoving(moved, Time.deltaTime, movingSpeed))
            {
                if (inRange)
                    t.lastMoved = now;
            }

            float alpha = inRange ? MotionSightRule.OutlineAlpha(float.IsNegativeInfinity(t.lastMoved) ? -1f : now - t.lastMoved, fadeSeconds) : 0f;

            if (viewerSees)
            {
                if (alpha > 0f)
                {
                    TeamSight.Local?.Reveal(body, Time.deltaTime + 0.05f);
                    t.outline ??= MotionOutlineView.Create(body, Look, OutlineColour());
                }
                t.outline?.SetAlpha(alpha);
            }

            if (BodyRole.IsLocalHuman(body))
                MarkLocalSeen(alpha, position);
        }

        /// <summary>The enemy's own screen: the strongest outline on them this frame, and one sound when it starts.</summary>
        private void MarkLocalSeen(float alpha, Vector3 at)
        {
            if (seenFrame != Time.frameCount)
            {
                seenFrame = Time.frameCount;
                seenAlpha = 0f;
            }
            seenAlpha = Mathf.Max(seenAlpha, alpha);

            bool seen = alpha >= 1f;
            ArenaLook look = Look;
            if (seen && !localWasSeen && look != null && look.motionSeenSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.motionSeenSound, at);
            localWasSeen = seen;
        }

        /// <summary>Larry himself always; his team when Shared With Team is on (the team being watched while spectating counts).</summary>
        private bool ViewerSharesSight()
        {
            if (viewerIsCaster)
                return true;
            if (!sharedWithTeam)
                return false;
            if (TeamSight.Local != null)
                return TeamSight.Local.IsFriendlyTeam(casterTeam);
            return PhotonNetwork.LocalPlayer != null && Teams.TryGetTeam(PhotonNetwork.LocalPlayer, out int team) && team == casterTeam;
        }

        private void UpdateReachRing(bool viewerSees, Vector3 caster)
        {
            ArenaLook look = Look;
            if (!viewerSees || look == null || look.fxAlpha == null)
                return;
            if (reachRing == null)
            {
                var go = new GameObject("Motion Sight Reach");
                reachRing = go.AddComponent<LineRenderer>();
                reachRing.useWorldSpace = false;
                reachRing.sharedMaterial = look.fxAlpha;
                reachRing.widthMultiplier = look.motionReachRingWidth;
                reachRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                reachRing.receiveShadows = false;
                VisualTint.FillFlatCircle(reachRing, radius, 96);
                VisualTint.LayFlat(reachRing);
                VisualTint.SetLineColor(reachRing, VisualTint.WithAlpha(OutlineColour(), look.motionReachRingAlpha));
            }
            GroundSnap.TryFindGroundY(caster, out float groundY);
            reachRing.transform.position = new Vector3(caster.x, groundY + 0.05f, caster.z);
        }

        private Color OutlineColour()
        {
            UiTheme theme = Theme;
            return theme != null ? LookColours.ForAbility(theme, Definition.Id, casterTeam, LookFamily.Team) : Color.white;
        }

        private void Forget(int actor)
        {
            if (tracked.TryGetValue(actor, out Tracked t) && t.outline != null)
                Destroy(t.outline.gameObject);
            tracked.Remove(actor);
        }

        private void Stop()
        {
            running = false;
            localWasSeen = false;
            foreach (Tracked t in tracked.Values)
                if (t.outline != null)
                    Destroy(t.outline.gameObject);
            tracked.Clear();
            if (reachRing != null)
                Destroy(reachRing.gameObject);
            reachRing = null;
        }

        private UiTheme Theme => Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
        private ArenaLook Look => Theme != null ? Theme.arenaLook : null;

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Outlines moving enemies within {ShopNumberFormat.Compact(radius)}m for {ShopNumberFormat.Compact(durationSeconds)}s",
                                   $"Fades {ShopNumberFormat.Compact(fadeSeconds)}s after they stop");
    }
}
