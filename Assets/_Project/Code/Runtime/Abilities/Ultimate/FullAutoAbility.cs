using Overpower.Match;
using Overpower.Weapons;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// Bouncey Bruno's Full Auto (card B5): for Seconds his gun fires its Full Auto Form (WeaponDefinition) - a round at a time at the pace of
    /// the rounds inside one burst, each bouncing once more - and nothing else changes. Heat builds as normal, so holding the trigger can lock
    /// him out. The owner's WeaponFiring swaps the form (the form's id crosses the wire with each shot); every client shows the ring at his
    /// feet emptying with the time and hears the start. Death ends it on every client (Interrupt Died); the meter, spent at the cast, stays spent.
    /// </summary>
    public sealed class FullAutoAbility : AbilityModule
    {
        [Header("Full Auto")]
        [SerializeField, Min(0f), Tooltip("How long Full Auto lasts, in seconds. How fast it fires and how much heat each round costs are on his " +
                 "gun's Full Auto Form.")]
        private float seconds = 6f;

        // Owner only.
        private WeaponFiring firing;

        // Every client.
        private FullAutoView view;

        public override bool IsReady => Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull;

        public override bool IsActive => view != null;

        public override void OnEquip() => firing = Owner.Root.GetComponent<WeaponFiring>();

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            return Owner.UltimateCharge != null && Owner.UltimateCharge.Spend();
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            if (cast.Phase != 0)
                return;

            Stop();
            view = FullAutoView.Begin(Owner.Root.transform, Owner.PhotonView, Owner.Health != null ? Owner.Health.Theme : null, cast.CasterTeam,
                                      seconds, cast.SecondsLate);
            if (cast.IsCasterClient && firing != null)
                firing.StartFullAuto(seconds);
        }

        public override void Interrupt(InterruptReason reason)
        {
            if (reason == InterruptReason.Died || reason == InterruptReason.Unequipped)
                Stop();
        }

        public override void OnRespawned() => Stop();

        private void OnDestroy() => Stop();

        private void Stop()
        {
            if (firing != null && Owner != null && Owner.IsMine)
                firing.EndFullAuto();
            if (view != null)
                view.End();
            view = null;
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"{ShopNumberFormat.Compact(seconds)}s of fire without pause",
                                   "Every round bounces once more · heat builds as normal");
    }
}
