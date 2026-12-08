using UnityEngine;
using Overpower.Combat;
using Overpower.Match;
using Photon.Pun;

namespace Overpower.Abilities
{
    /// <summary>
    /// Firebob's fire trail (card B4): for Active Seconds he runs faster and leaves fire behind him that burns enemies standing in it.
    /// The speed is the owner's (a keyed multiplier, like Sprint's); the fire is every client's own (FireTrail), dropped behind the body
    /// as that client sees it move, and it stays when he dies. Grounded ends it (the asset's Moves User): the owner says so with phase 1.
    /// </summary>
    public sealed class FireTrailAbility : AbilityModule
    {
        public const byte StoppedPhase = 1;

        [Header("Speed")]
        [SerializeField, Min(1f), Tooltip("How much faster Firebob runs while the trail is on: 1.3 is 30% faster. Composes with slows.")]
        private float speedMultiplier = 1.3f;

        [SerializeField, Min(0f), Tooltip("How long the trail is on after he presses Shift, in seconds.")]
        private float activeSeconds = 3f;

        [Header("Fire")]
        [SerializeField, Min(0f), Tooltip("How long each piece of fire he leaves burns, in seconds.")]
        private float pieceSeconds = 2f;

        [SerializeField, Min(0f), Tooltip("Damage a second to an enemy standing in his fire. Overlapping pieces do not add up.")]
        private float damagePerSecond = 6f;

        [SerializeField, Min(0.05f), Tooltip("How wide each piece of fire is, in metres from its middle. An enemy burns once their body touches it.")]
        private float pieceRadius = 0.9f;

        [SerializeField, Min(0.1f), Tooltip("How far he runs between two pieces of fire, in metres. Below twice the piece radius the pieces " +
                 "overlap into one unbroken trail.")]
        private float pieceSpacing = 1.2f;

        [SerializeField, Min(0f), Tooltip("How long a piece of fire burns before it spreads, in seconds: the trail he leaves creeps wider " +
                 "behind him. Longer than the piece burns and it never spreads.")]
        private float spreadAfterSeconds = 1.5f;

        [SerializeField, Min(0f), Tooltip("How much wider a piece of fire grows when it spreads, as a share of its width: 0.5 is half as " +
                 "wide again, both the fire you see and where it burns.")]
        private float spreadShare = 0.5f;

        [SerializeField, Min(0.01f), Tooltip("Burn stack every: an enemy in his fire gets one burn stack as they step in, then one more every " +
                 "this many seconds they stay.")]
        private float stackEverySeconds = 1f;

        [SerializeField, Min(0.05f), Tooltip("How often the fire hurts, in seconds. It does not change the damage a second, only how it is " +
                 "parcelled out.")]
        private float tickSeconds = 0.25f;

        // Owner only.
        private bool running;
        private float runningSince;

        // Every client: the fire this client is laying behind him now.
        private FireTrail trail;

        public override bool IsActive => running;

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = new CastPayload { IntArg = PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : 0 };
            return true;
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase == StoppedPhase)
            {
                StopTrail();
                return;
            }
            if (cast.Phase != 0)
                return;

            StopTrail();
            Arena.ArenaLook look = Owner.Health != null && Owner.Health.Theme != null ? Owner.Health.Theme.arenaLook : null;
            trail = FireTrail.Begin(Owner.Health != null ? Owner.Health.Theme : null, Owner.Root.transform, Definition.Id,
                                    cast.CasterActor, cast.CasterTeam, activeSeconds - cast.SecondsLate, pieceSeconds, damagePerSecond,
                                    pieceRadius, pieceSpacing, spreadAfterSeconds, spreadShare, stackEverySeconds, tickSeconds,
                                    cast.Payload.IntArg);
            if (look != null && look.fireTrailSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.fireTrailSound, Owner.Root.transform.position);

            if (cast.IsCasterClient)
            {
                running = true;
                runningSince = Time.time;
                Owner.Motor?.AddSpeedMultiplier(this, speedMultiplier);
            }
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (running && Time.time - runningSince >= activeSeconds)
                StopRunning(announce: false); // every client ends its own trail on the same clock
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Grounded)
            {
                // Owner only: the others hear it as the stopped phase.
                if (running)
                    StopRunning(announce: true);
                return;
            }
            if (reason == InterruptReason.Died || reason == InterruptReason.Unequipped)
            {
                StopRunning(announce: false);
                StopTrail(); // its fire already on the floor burns on
            }
        }

        public override void OnRespawned() => StopRunning(announce: false);

        private void OnDestroy() => StopTrail();

        private void StopRunning(bool announce)
        {
            if (!running)
                return;
            running = false;
            Owner.Motor?.RemoveSpeedMultiplier(this);
            if (announce)
                SendPhase(StoppedPhase, default);
        }

        private void StopTrail()
        {
            if (trail != null)
                trail.StopFollowing();
            trail = null;
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"+{ShopNumberFormat.Compact((speedMultiplier - 1f) * 100f)}% speed for {ShopNumberFormat.Compact(activeSeconds)}s",
                                   $"Fire burns {ShopNumberFormat.Compact(damagePerSecond)} damage/s for {ShopNumberFormat.Compact(pieceSeconds)}s and adds burn stacks");
    }
}
