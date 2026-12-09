using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Weapons
{
    /// <summary>
    /// Missile Marcel's guided rocket (card B7), on its projectile prefab beside ExplodeOnImpact. Every frame it sets the bonus
    /// (GuidedRocketRule.Bonus, from the metres flown and the turn) on the shot's damage, the motor's speed and the blast's radius, and
    /// grows the flame behind it. Redirect turns it flat toward a point and gives it a new flight that ends there, so the motor's usual
    /// range expiry airbursts it at the cursor. Every client runs the same rocket from the same fire RPC; the turn reaches every client
    /// as a fire RPC carrying GuidedRocketRule.RedirectMarker (WeaponFiring), so each one turns its own copy at the same cursor point.
    /// Runs before the motor (as ScaleDamageWithDistance) so a frame's hit already sees that frame's bonus.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class GuidedRocket : MonoBehaviour, IProjectileBehaviour
    {
        [SerializeField, Tooltip("Assets/_Project/Design/Settings/UiTheme.asset: the flame's size, growth and glow are on its Arena Look " +
                 "(Missile Marcel), its colours are the theme's fire in the shooter's team hue.")]
        private UiTheme theme;

        private const float FlameLife = 0.22f;          // seconds a flame puff lives; not a look number
        private const float FlamePuffsPerMetre = 7f;
        private const float FlamePuffsPerSecond = 30f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ProjectileMotor motor;
        private ProjectileContext context;
        private ExplodeOnImpact blast;
        private float launchSpeed;
        private float flownBeforeTurn;
        private bool expired;
        private bool leftReach;
        private Transform shooter;

        private ParticleSystem flame;
        private TrailRenderer trail;
        private float trailWidth = 1f;
        private ArenaLook look;

        /// <summary>True once turned toward the cursor; a rocket turns once.</summary>
        public bool Redirected { get; private set; }

        /// <summary>The bonus right now, as a fraction (0.5 = +50%).</summary>
        public float Bonus { get; private set; }

        /// <summary>Still flying on this client.</summary>
        public bool Alive => motor != null && !expired;

        /// <summary>Raised once on every client as this rocket goes away, however it went.</summary>
        public event System.Action<GuidedRocket> Expired;

        public void OnSpawned(ProjectileMotor projectileMotor, ProjectileContext shot)
        {
            motor = projectileMotor;
            context = shot;
            blast = GetComponent<ExplodeOnImpact>();
            launchSpeed = shot.ProjectileSpeed;
            flownBeforeTurn = 0f;
            Redirected = false;
            expired = false;
            leftReach = false;
            PhotonView shooterView = PlayerLookup.GetPhotonViewFor(shot.ShooterActorNumber);
            shooter = shooterView != null ? shooterView.transform : null;
            look = theme != null ? theme.arenaLook : null;
            trail = GetComponentInChildren<TrailRenderer>(true);
            trailWidth = trail != null ? trail.widthMultiplier : 1f;
            BuildFlame(shot.ShooterTeamId);
            ApplyBonus();
        }

        private void Update()
        {
            CapOutsideReach();
            ApplyBonus();
        }

        /// <summary>The moment the rocket leaves his turning reach, its flight is cut to the metres it may still fly out there. Each client
        /// measures from his body as it sees it.</summary>
        private void CapOutsideReach()
        {
            if (leftReach || expired || motor == null || context == null || context.Weapon == null || shooter == null)
                return;
            float reach = context.Weapon.GuidedRedirectRange;
            if (GuidedRocketRule.InRedirectReach(transform.position, shooter.position, reach))
                return;
            leftReach = true;
            float left = GuidedRocketRule.MetresLeftOutsideReach(motor.Range.MaxRange - motor.Range.Travelled, reach, context.Weapon.GuidedBeyondReachMetres);
            if (left < 0f)
                return;
            flownBeforeTurn += motor.Range.Travelled;
            motor.RestartRange(left);
        }

        private void ApplyBonus()
        {
            if (motor == null || context == null || context.Weapon == null || expired)
                return;

            float flown = flownBeforeTurn + motor.Range.Travelled;
            Bonus = GuidedRocketRule.Bonus(flown, context.MaxRange, context.Weapon.GuidedMaxBonus, Redirected, context.Weapon.GuidedRedirectBonus);
            float scale = GuidedRocketRule.Scale(Bonus);
            context.SetDamageMultiplier(GuidedRocketRule.DamageScale(Bonus, context.Weapon.GuidedMaxBonus, context.Weapon.GuidedMaxDamageBonus));
            motor.SetSpeed(launchSpeed * scale);
            if (blast != null)
                blast.SetRadiusMultiplier(scale);
            GrowFlame();
        }

        /// <summary>Turns the rocket flat toward <paramref name="cursor"/>: the redirect's points land at once, and it flies there (at most a
        /// whole flight) and goes off. False when it has already turned or gone.</summary>
        public bool Redirect(Vector3 cursor)
        {
            if (!Alive || Redirected)
                return false;

            flownBeforeTurn += motor.Range.Travelled;
            Redirected = true;
            Vector3 from = transform.position;
            motor.Redirect(GuidedRocketRule.LegDirection(from, cursor, motor.Direction), Vector3.zero, null);
            motor.RestartRange(GuidedRocketRule.LegMetres(from, cursor, context.MaxRange));
            if (blast != null)
                blast.RestartFlightClock();
            ApplyBonus();

            if (look != null && look.fxAlpha != null)
                FuseFlash.Begin(from - Vector3.up * 0.08f, look, FlameColour(), look.guidedTurnFlashRadius);
            if (context.Weapon.RedirectSfx != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(context.Weapon.RedirectSfx, from);
            return true;
        }

        public ProjectileHitResponse OnHit(ProjectileMotor projectileMotor, ProjectileContext shot, RaycastHit hit, IDamageable victim) =>
            ProjectileHitResponse.Despawn;

        public void OnExpired(ProjectileMotor projectileMotor, ProjectileContext shot)
        {
            if (expired)
                return;
            expired = true;
            LeaveFlameBehind();
            Expired?.Invoke(this);
        }

        // ---- the flame ------------------------------------------------------------------------------------

        private Color FlameColour() => theme != null && context != null
            ? FlameLook.Colours(theme, FlameLook.Edge(theme, -1), context.ShooterTeamId).Hot
            : new Color(1f, 0.6f, 0.2f);

        private void BuildFlame(int team)
        {
            if (flame != null || look == null || theme == null)
                return;

            var go = new GameObject("Guided Flame");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.back * 0.6f / Mathf.Max(0.01f, transform.lossyScale.z);
            flame = go.AddComponent<ParticleSystem>();
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = flame.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = FlameLife;
            main.startSpeed = 0f;
            main.startSize = look.guidedFlameSize;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.maxParticles = 96;
            main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);

            ParticleSystem.EmissionModule emission = flame.emission;
            emission.rateOverTime = FlamePuffsPerSecond;
            emission.rateOverDistance = FlamePuffsPerMetre;

            ParticleSystem.ShapeModule shape = flame.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.04f;

            FlameLook.FireColours colours = FlameLook.Colours(theme, FlameLook.Edge(theme, -1), team);
            ParticleSystem.ColorOverLifetimeModule colour = flame.colorOverLifetime;
            colour.enabled = true;
            colour.color = new ParticleSystem.MinMaxGradient(colours.Core);

            ParticleSystem.SizeOverLifetimeModule size = flame.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));

            ParticleSystem.TextureSheetAnimationModule sheet = flame.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = FlameLook.FireSheetTiles;
            sheet.numTilesY = FlameLook.FireSheetTiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
            sheet.fps = Mathf.Max(1f, look.flameFlickerFps);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = FlameLook.SheetMaterial(look, true, colours.TeamSheets);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            float glow = look.guidedFlameGlow;
            block.SetVector(BaseColorId, new Vector4(glow, glow, glow, 1f));
            renderer.SetPropertyBlock(block);

            flame.Play(true);
        }

        private void GrowFlame()
        {
            float maxBonus = context.Weapon.GuidedMaxBonus;
            float share = maxBonus > 0f ? Mathf.Clamp01(Bonus / maxBonus) : 0f;
            float growth = look != null ? 1f + look.guidedFlameGrowth * share : 1f;
            if (flame != null)
            {
                ParticleSystem.MainModule main = flame.main;
                main.startSize = look.guidedFlameSize * growth;
            }
            if (trail != null)
                trail.widthMultiplier = trailWidth * Mathf.Lerp(1f, growth, 0.5f);
        }

        /// <summary>The flame's last puffs burn out where the rocket went off instead of vanishing with it.</summary>
        private void LeaveFlameBehind()
        {
            if (flame == null)
                return;
            flame.transform.SetParent(null, true);
            flame.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(flame.gameObject, FlameLife + 0.05f);
            flame = null;
        }

        private void OnDestroy()
        {
            if (flame != null)
                Destroy(flame.gameObject);
        }
    }
}
