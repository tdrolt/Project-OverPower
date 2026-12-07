using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.Match;
using Overpower.UI;
using Overpower.Vision;

namespace Overpower.Abilities
{
    /// <summary>
    /// Charge Charlie's Scout drone (card B6). Right click starts the aim: the minimap shows his reach and takes one click (right click
    /// again cancels); the clicked spot, pulled back to Max Range, is the cast. On every client the circle shows at once (enemies see
    /// it from the start of the wait), the drone arrives, and after Wait Seconds the circle becomes an eye for his team for Vision
    /// Seconds (DroneSight): fog lifted, enemies inside drawn and on the minimap. Vision only. He moves and shoots meanwhile; his
    /// death does not end it (it lives on every client from the cast, not on him).
    /// </summary>
    public sealed class ScoutDroneAbility : AbilityModule, IMinimapAim
    {
        [Header("Drone")]
        [SerializeField, Min(1f), Tooltip("How far from you the drone can go, in metres. A click further away on the minimap sends it this far " +
                 "in that direction.")]
        private float maxRange = 30f;

        [SerializeField, Min(0f), Tooltip("Seconds between the click and the drone showing its circle. Enemies see the circle from the " +
                 "click, so this is their time to leave it.")]
        private float waitSeconds = 1.5f;

        [SerializeField, Min(0.1f), Tooltip("How long the drone shows its circle to your team, in seconds.")]
        private float visionSeconds = 4f;

        [SerializeField, Min(0.5f), Tooltip("How far the drone sees from the middle of its circle, in metres.")]
        private float radius = 6f;

        [SerializeField, Min(2f), Tooltip("How high the drone looks down from, in metres above the floor. High enough that walls inside " +
                 "the circle hide nothing; lower lets tall walls hide what stands right behind them.")]
        private float sightHeight = 30f;

        // Owner only.
        private bool aiming;
        private bool hasPick;
        private Vector3 picked;

        public float WaitSeconds => waitSeconds;
        public float VisionSeconds => visionSeconds;
        public float Radius => radius;
        public float MaxRange => maxRange;

        public override bool IsActive => aiming;

        // ---- the minimap aim (owner) ----------------------------------------------------------------

        public Vector3 AimOrigin => Owner != null ? Owner.Root.transform.position : Vector3.zero;
        public float AimRange => maxRange;

        /// <summary>The minimap's click: kept for the cast, which goes through the same press a right click makes (so every gate holds).</summary>
        public void Pick(Vector3 worldPoint)
        {
            if (!aiming)
                return;
            picked = worldPoint;
            hasPick = true;
            StopAiming();
            AbilityRunner runner = Owner.Root.GetComponent<AbilityRunner>();
            if (runner != null)
                runner.PressSlot(Definition.Slot);
        }

        private void StartAiming()
        {
            aiming = true;
            MinimapTargeting.Begin(this);
        }

        private void StopAiming()
        {
            aiming = false;
            MinimapTargeting.End(this);
        }

        // ---- owner only -----------------------------------------------------------------------------

        /// <summary>A press with a picked spot sends the drone; otherwise a press starts the aim, or cancels a running one.</summary>
        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (hasPick)
            {
                hasPick = false;
                Vector3 at = AoeZoneRecast.LandingPoint(ctx.Origin, picked, maxRange);
                if (GroundSnap.TryFindGroundY(at + Vector3.up * 3f, out float y))
                    at.y = y;
                payload = new CastPayload { Point = at, IntArg = PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : 0 };
                return true;
            }

            if (aiming)
                StopAiming();
            else
                StartAiming();
            return false;
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (aiming && !canAct)
                StopAiming();
        }

        public override void Interrupt(InterruptReason reason)
        {
            StopAiming();
            hasPick = false;
        }

        private void OnDestroy() => StopAiming();

        // ---- every client -----------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;

            float startedAt = Time.time - cast.SecondsLate;
            DroneSight.Add(cast.CasterTeam, cast.Payload.Point, radius, sightHeight, startedAt + waitSeconds, startedAt + waitSeconds + visionSeconds);
            ScoutDroneView.Begin(cast.Payload.Point, Owner.Health != null ? Owner.Health.Theme : null, Definition.Id, cast.CasterTeam,
                                 radius, waitSeconds, visionSeconds, cast.SecondsLate);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Anywhere within {ShopNumberFormat.Compact(maxRange)}m: click the minimap",
                                   $"After {ShopNumberFormat.Compact(waitSeconds)}s shows {ShopNumberFormat.Compact(radius)}m round it for {ShopNumberFormat.Compact(visionSeconds)}s");
    }
}
