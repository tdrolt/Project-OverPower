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
    /// Nothing is sent after the cast: every client runs the window from the cast phase (MotionSightTracker, also used by Bruno's Bounce
    /// Ray), so the outline on Larry's screen and the warning on the enemy's agree to within the usual lag.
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

        // Every client: the window on screen for THIS module's caster.
        private bool running;
        private float started;
        private readonly MotionSightTracker sight = new MotionSightTracker();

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
            bool viewerIsCaster = cast.IsCasterClient && BodyRole.IsLocalHuman(Owner.PhotonView);
            sight.Begin(new MotionSightSettings(radius, fadeSeconds, movingSpeed, sharedWithTeam), cast.CasterTeam, viewerIsCaster,
                        OutlineColour(cast.CasterTeam), Look);

            ArenaLook look = Look;
            bool heard = sight.ViewerSharesSight() || TeamSight.Local == null || TeamSight.Local.CanSeePlayer(Owner.PhotonView);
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
            bool casterAlive = Owner.Lifecycle == null || Owner.Lifecycle.IsAlive;
            if (Time.time - started >= durationSeconds || !casterAlive)
            {
                Stop();
                return;
            }
            sight.Tick(Owner.Root.transform.position, Time.time, Time.deltaTime);
        }

        private Color OutlineColour(int casterTeam)
        {
            UiTheme theme = Theme;
            return theme != null ? LookColours.ForAbility(theme, Definition.Id, casterTeam, LookFamily.Team) : Color.white;
        }

        private void Stop()
        {
            running = false;
            sight.Stop();
        }

        private UiTheme Theme => Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
        private ArenaLook Look => Theme != null ? Theme.arenaLook : null;

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Outlines moving enemies within {ShopNumberFormat.Compact(radius)}m for {ShopNumberFormat.Compact(durationSeconds)}s",
                                   $"Fades {ShopNumberFormat.Compact(fadeSeconds)}s after they stop");
    }
}
