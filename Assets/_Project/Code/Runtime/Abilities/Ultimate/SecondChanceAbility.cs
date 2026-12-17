using UnityEngine;
using Overpower.Match;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>
    /// Missile Marcel's ultimate, Second Chance (Tudor, round 7): the cast leaves an after-image where he stands and puts a glowing halo over
    /// him for Window Seconds, seen by everyone. If he dies inside that window he comes back at the after-image, after Delay Seconds, with the
    /// health and shield he had at the cast (SecondChanceRule), once.
    /// WHO DECIDES: the owner's machine keeps the cast's spot and numbers and is asked by its own PlayerLifecycle when the body dies
    /// (IReviveOnDeath), so the revive runs the owner's ordinary respawn path at another spot; phase 1 tells every client it was used, which
    /// takes the halo and the after-image away. No new message.
    /// </summary>
    public sealed class SecondChanceAbility : AbilityModule, IReviveOnDeath
    {
        private const byte PhaseUsed = 1;

        [SerializeField, Min(0.5f), Tooltip("How long after the cast a death brings him back, in seconds.")]
        private float windowSeconds = 12f;

        [SerializeField, Min(0f), Tooltip("How long he stays down before he comes back at the after-image, in seconds.")]
        private float delaySeconds = 1f;

        [SerializeField, Min(0.1f), Tooltip("The halo's size across, in metres.")]
        private float haloDiameter = 0.9f;

        [SerializeField, Min(0f), Tooltip("How high above his feet the halo floats, in metres.")]
        private float haloHeight = 2.7f;

        [SerializeField, Min(0.005f), Tooltip("The halo's line width, in metres.")]
        private float haloWidth = 0.09f;

        [SerializeField, Tooltip("Played where he stands at the cast. Empty = silent.")]
        private AudioClip castSound;

        [SerializeField, Tooltip("Played at the after-image when he comes back. Empty = silent.")]
        private AudioClip returnSound;

        private bool cast;
        private bool used;
        private float castAt;
        private Vector3 castPoint;
        private float castHealth;
        private float castShield;
        private AfterImageView afterImage;
        private HaloView halo;

        public float DelaySeconds => delaySeconds;

        /// <summary>Owner only, for counting: casts, and deaths it brought him back from.</summary>
        public int Casts { get; private set; }
        public int Revives { get; private set; }
        public override bool IsActive => SecondChanceRule.Armed(cast, used, Time.time - castAt, windowSeconds);
        public override bool IsReady => Owner.UltimateCharge != null && Owner.UltimateCharge.IsFull;

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (Owner.UltimateCharge == null || !Owner.UltimateCharge.Spend())
                return false;
            cast = true;
            used = false;
            castAt = Time.time;
            castPoint = ctx.Origin;
            castHealth = Owner.Health != null ? Owner.Health.Health : 0f;
            castShield = Owner.Health != null ? Owner.Health.Armor : 0f;
            Casts++;
            payload = new CastPayload { Origin = ctx.Origin, Point = ctx.Origin };
            return true;
        }

        public bool TryTakeRevive(out Vector3 at, out float health, out float shield)
        {
            at = castPoint;
            health = SecondChanceRule.ReviveHealth(castHealth, Owner.Health != null ? Owner.Health.MaxHealth : castHealth);
            shield = castShield;
            if (!SecondChanceRule.Armed(cast, used, Time.time - castAt, windowSeconds))
                return false;
            used = true;
            Revives++;
            SendPhase(PhaseUsed, new CastPayload { Point = castPoint });
            return true;
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            UiTheme theme = Owner.Health != null ? Owner.Health.Theme : null;
            if (cast.Phase == PhaseUsed)
            {
                EndLook();
                PlaySound(returnSound, cast.Payload.Point);
                return;
            }
            float left = Mathf.Max(0f, windowSeconds - cast.SecondsLate);
            EndLook();
            afterImage = AfterImageView.Create(Owner.Root.transform, cast.Payload.Point, theme, Definition.Id, cast.CasterTeam, left);
            halo = HaloView.Create(Owner.Root.transform, theme, Definition.Id, cast.CasterTeam, left, haloDiameter, haloHeight, haloWidth);
            PlaySound(castSound, cast.Payload.Point);
        }

        public override void OnRespawned()
        {
            // A respawn that was not the revive (the window ran out, or a fresh start) leaves nothing behind.
            if (!IsActive) EndLook();
        }

        private void EndLook()
        {
            if (afterImage != null) Destroy(afterImage.gameObject);
            if (halo != null) Destroy(halo.gameObject);
            afterImage = null;
            halo = null;
        }

        private void OnDestroy() => EndLook();

        private static void PlaySound(AudioClip clip, Vector3 at)
        {
            if (clip != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(clip, at);
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"For {ShopNumberFormat.Compact(windowSeconds)}s a death brings you back at your after-image",
                                   "with the health you had when you cast it");
    }
}
