using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;

namespace Overpower.Weapons
{
    /// <summary>
    /// A patch of burning ground that hurts enemies standing in it, then goes out. Left behind by the cursor rocket (DetonateAtCursor).
    /// A real NETWORKED object, unlike projectiles: it lives long enough that somebody joining mid-fire must see it, which PhotonNetwork.Instantiate
    /// gives and a local spawn does not.
    /// Its numbers arrive as instantiationData, NOT field assignments: Instantiate returns only the CALLER's copy, so a field written to it is dead
    /// on every other machine (an ability here once did that, and the damage that landed was the victim's own prefab value). Spawn() packs the
    /// numbers, OnPhotonInstantiate unpacks them, so all machines burn for the same amount.
    /// Damage is victim-side like every other path: each client ticks its own copy and calls ApplyDamage, only the victim's PlayerHealth acts.
    /// Destruction is NOT: only the owner may PhotonNetwork.Destroy, or each of nine clients tries and eight log an error.
    /// Never log per tick: each console write hits the disk before returning, and per-tick logging in an earlier area-of-effect froze builds.
    /// One line when the field lights up is the whole budget.
    /// </summary>
    [RequireComponent(typeof(PhotonView))]
    public class FireField : MonoBehaviourPun, IPunInstantiateMagicCallback
    {
        [SerializeField, Tooltip("How long the ground burns, in seconds, before the field goes " +
                 "out and deletes itself.")]
        private float duration = 3f;

        [SerializeField, Tooltip("Damage an enemy standing in the fire takes per second. What " +
                 "lands on any one tick is this multiplied by Tick Interval, so changing the " +
                 "tick rate changes how the damage is parcelled up but not how much of it there " +
                 "is in total.")]
        private float damagePerSecond = 12f;

        [SerializeField, Tooltip("How far the fire reaches from its centre, in metres. The flames are " +
                 "laid out over exactly this radius, so the burning patch is always exactly as big as it " +
                 "looks.")]
        private float radius = 2.5f;

        [SerializeField, Tooltip("Seconds between damage ticks. Bigger means chunkier, more " +
                 "readable hits that are easier to react to; smaller means a smooth burn that " +
                 "punishes clipping the edge. It does not change total damage - see Damage Per " +
                 "Second.")]
        private float tickInterval = 1f;

        [SerializeField, Tooltip("Which layers can catch fire. Default is where living players " +
                 "and practice dummies are; nothing on any other layer has health to lose.")]
        private LayerMask burnMask = ~0;

        [Header("Look (visual only)")]
        [SerializeField, Tooltip("The floor flames and their embers (a child particle system, the Flamethrower's flickering fire, standing up, with their hearts in the Flame Core child). " +
                 "They rise from the whole circle of Radius when the field lights, catching one after another, in the fire colours of the " +
                 "UiTheme; how many and how fast each catches come from its Arena Look; their size and growth, life and upward drift are " +
                 "authored here.")]
        private ParticleSystem flames;

        [SerializeField, Tooltip("The bright ring drawn at the fire's true edge - Assets/_Project/Features/UI/Aim Cone Line.mat. " +
                 "It is in the SHOOTER's team colour, so a player can tell whose fire they are standing in; the flames say it is fire.")]
        private LineRenderer rim;
        private FireGlow glow;

        [SerializeField, Tooltip("Assets/_Project/Design/Settings/UiTheme.asset: the fire colours and Arena Look for the flames, and the team " +
                 "colours (Shot Color For) for the rim.")]
        private UiTheme theme;

        [SerializeField, Range(0f, 1f), Tooltip("Opacity of the rim outline at the fire's true edge: the flames are scattered over " +
                 "the ground, so the rim carries the sharp 'this is where it stops burning' read.")]
        private float rimOpacity = 0.95f;

        [SerializeField, Tooltip("Points on the rim circle. 48 reads as round at the game camera's distance.")]
        private int rimSegments = 48;

        public const string FlamesChildName = "Floor Flames";

        // Not a tuning value: how many colliders one tick considers, matching ExplodeOnImpact.
        private const int MaxBurningColliders = 32;
        private static readonly Collider[] OverlapBuffer = new Collider[MaxBurningColliders];

        // Not a design tunable: the burn area is an upright cylinder standing on the field's own floor position, so "standing in the drawn circle" is
        // exactly "being burned" whatever a player's height. 2 m comfortably covers a standing player's whole body (ankles to well over head).
        private const float BurnHeightMetres = 2f;

        // One tick, one hit per victim - a player is several colliders to Physics. Same reasoning
        // as ExplodeOnImpact.caught, and reused across ticks rather than reallocated per tick.
        private readonly HashSet<IDamageable> burning = new HashSet<IDamageable>();

        private int weaponId = -1;
        private int sourceActorNumber = -1;
        private int placedServerTimestampMs;
        private int sourceTeamId = -1;

        /// <summary>
        /// Puts a fire field on the ground for every client. Call it on the ONE client that
        /// decided the fire should exist - PhotonNetwork.Instantiate is not a broadcast you can
        /// safely repeat, and nine callers means nine fires.
        ///
        /// The numbers come off the prefab's own FireField and are then sent explicitly over the
        /// wire, which looks like a round trip and is not: it keeps a single tuning home (the
        /// prefab) while making the transfer the kind that actually reaches other machines. A
        /// caller that later wants a bigger or shorter-lived fire overrides them here instead of
        /// needing a second prefab.
        /// </summary>
        /// <param name="prefab">The fire field prefab. It must live under a Resources folder -
        /// PhotonNetwork.Instantiate resolves prefabs by name through PUN's default pool, which
        /// loads them with Resources.Load.</param>
        /// <param name="damageMultiplier">
        /// The shot's combined damage multiplier (ProjectileContext.DamageMultiplier * FireTimeDamageMultiplier, the same product Damage and
        /// ExplodeOnImpact.SplashDamageAt apply) - 1 for a shot nothing has boosted. Multiplies damagePerSecond BEFORE it is packed into
        /// instantiationData, so every client, remote copies included (they only ever read the packed value), burns for the same already-scaled
        /// number. Clamped to >= 0 like WeaponFiring.SetStatMultipliers.
        /// </param>
        /// <param name="placerActor">Who fired the rocket (ProjectileContext.ShooterActorNumber). Sent because the client spawning a bot's
        /// field is the host, so the object's sender would be the host.</param>
        public static void Spawn(GameObject prefab, Vector3 position, int weaponId, int placerActor, float damageMultiplier = 1f)
        {
            if (prefab == null)
                return;

            FireField template = prefab.GetComponent<FireField>();
            if (template == null)
            {
                Debug.LogError($"[FireField] prefab '{prefab.name}' has no FireField component - " +
                                "nothing was spawned.");
                return;
            }

            // Networked spawns need a room. Outside one this would throw from deep inside PUN
            // with nothing pointing back here, so say so plainly instead.
            if (!PhotonNetwork.InRoom)
            {
                Debug.LogWarning("[FireField] not in a Photon room, so no fire field was spawned. " +
                                  "Join a match before firing a weapon that leaves one.");
                return;
            }

            object[] data =
            {
                template.radius,
                template.damagePerSecond * Mathf.Max(0f, damageMultiplier),
                template.duration,
                weaponId,
                placerActor,
            };

            PhotonNetwork.Instantiate(prefab.name, position, Quaternion.identity, 0, data);
        }

        /// <summary>Runs on every client, including the one that called Spawn, once the object
        /// exists there. This is the only place the field's numbers are set - see the class
        /// comment on why assigning them to the object Spawn returned would not work.</summary>
        public void OnPhotonInstantiate(PhotonMessageInfo info)
        {
            object[] data = info.photonView.InstantiationData;
            if (data != null && data.Length >= 4)
            {
                radius = (float)data[0];
                damagePerSecond = (float)data[1];
                duration = (float)data[2];
                weaponId = (int)data[3];
            }
            else
            {
                // Falling back to the prefab's own values keeps the fire burning rather than
                // silently doing nothing, but it means this client may disagree with the others -
                // which is the exact failure this data is here to prevent, so it is loud.
                Debug.LogError($"[FireField] {name} was spawned without its instantiation data, so " +
                                "it is falling back to the prefab's numbers and may not match the " +
                                "other clients.");
            }

            // Kill credit, the no-friendly-fire rule and the TEAM COLOUR below all come from whoever fired the rocket.
            sourceActorNumber = PlacerActor(data, info.Sender != null ? info.Sender.ActorNumber : -1);
            Teams.TryGetTeam(sourceActorNumber, out sourceTeamId);
            // When this field was set up, so its burn can say whether it predates its owner's respawn. A late joiner's replay of an old field reads a later
            // time here; fields are short-lived and the worst case is one tick counted as new. (A26)
            placedServerTimestampMs = info.SentServerTimestamp;

            ShowLook();
            if (flames != null && flames.gameObject.activeSelf)
                StartCoroutine(BurnOut());

            // Vision: shown when any part of the disc is in sight, or it reaches my team (it burns us).
            VisibleWhenSeen gate = GetComponent<VisibleWhenSeen>();
            if (gate != null)
                gate.RefreshRenderers(); // the fire's light was added by ShowLook
            if (gate != null)
                gate.SetSeenRadius(radius, true);
                gate.SetPlacerTeam(sourceTeamId);

            Debug.Log($"[FireField] lit at {transform.position} - {radius:0.##}m, " +
                       $"{damagePerSecond:0.#} dmg/s for {duration:0.##}s");

            StartCoroutine(Burn());
        }

        /// <summary>Who fired the rocket: Spawn's placer slot (a bot's actor, though the host spawned it), else the sender.</summary>
        public static int PlacerActor(object[] data, int senderActor) =>
            data != null && data.Length >= 5 && data[4] is int placer ? placer : senderActor;

        /// <summary>The floor flames over exactly the radius this field was sent, burning in the shooter's team hue, and the rim at its edge:
        /// the shooter's team accent.</summary>
        private void ShowLook()
        {
            Color fire = theme != null ? LookColours.For(LookFamily.Fire, sourceTeamId, theme) : Color.white;
            if (flames != null)
            {
                // Flames never laid over the radius would burn the prefab's own shape, not this field's ground.
                bool laidOut = theme != null && theme.arenaLook != null;
                flames.gameObject.SetActive(laidOut);
                if (laidOut)
                {
                    FlameLook.FireColours colours = FlameLook.Colours(theme, fire, sourceTeamId);
                    FlameLook.ApplyFloor(flames, radius, colours, theme.arenaLook);
                    if (glow == null)
                        glow = FireGlow.Attach(transform, theme.arenaLook);
                    if (glow != null)
                    {
                        float burnsOut = FlameLook.FloorBurnsOutAt(duration, flames);
                        glow.Light(Vector2.one * (2f * radius * theme.arenaLook.fireGlowReach), colours.Body.Evaluate(0.25f), theme.arenaLook,
                                   Time.time + burnsOut, duration - burnsOut);
                    }
                }
            }

            if (rim != null)
            {
                Color teamColor = theme != null ? LookColours.Accent(sourceTeamId, theme, fire) : Color.white;
                VisualTint.FillFlatCircle(rim, radius, rimSegments);
                VisualTint.SetLineColor(rim, VisualTint.WithAlpha(teamColor, rimOpacity));
            }
        }

        // Look only: the flames die down while the ground still burns, and the rim keeps marking it to the end.
        private IEnumerator BurnOut()
        {
            yield return new WaitForSeconds(FlameLook.FloorBurnsOutAt(duration, flames));
            if (flames != null)
                flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>
        /// Burns for Duration, dealing Damage Per Second in Tick Interval helpings, then puts
        /// itself out.
        ///
        /// The last helping is shortened rather than skipped, so a three second fire on a two
        /// second tick deals its full three seconds of damage instead of quietly losing the
        /// remainder. Every client runs this; only the owner deletes the object at the end.
        /// </summary>
        private IEnumerator Burn()
        {
            if (tickInterval <= 0f)
            {
                // A zero interval would spin this loop forever without ever advancing. One tick at
                // the end is the least surprising reading of "no interval".
                Debug.LogError($"[FireField] {name} has a Tick Interval of {tickInterval}, which " +
                                "cannot advance - burning as a single tick at the end instead.");
                tickInterval = duration;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float step = Mathf.Min(tickInterval, duration - elapsed);
                yield return new WaitForSeconds(step);
                elapsed += step;

                BurnEveryoneInside(damagePerSecond * step);
            }

            // Owner only. Nine clients each calling this is the bug that produced eight errors per
            // cast in the ability this rule was learned from.
            if (photonView.IsMine)
                PhotonNetwork.Destroy(gameObject);
        }

        private void BurnEveryoneInside(float amount)
        {
            if (amount <= 0f || radius <= 0f)
                return;

            burning.Clear();

            // An upright capsule over the drawn disc, not a sphere at this field's own centre - see OverlapBurnZone. Still runs on every client; damage
            // stays victim-side, so this only changes WHICH colliders the query considers, never who applies the result.
            int count = OverlapBurnZone(Physics.defaultPhysicsScene, transform.position, radius, OverlapBuffer, burnMask);

            for (int i = 0; i < count; i++)
            {
                Collider collider = OverlapBuffer[i];
                if (collider == null)
                    continue;

                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target == null || IsFriendly(target) || !burning.Add(target))
                    continue;

                // abilityId -1: FireField's DoT is always a weapon's cursor leaf (the rocket), so the weapon id stays.
                target.ApplyDamage(PlacedEffects.FireFieldBurn(amount, sourceActorNumber, sourceTeamId, weaponId, transform.position, placedServerTimestampMs));
            }
        }

        /// <summary>
        /// The upright capsule a standing player's whole body sits in, over the field's own drawn disc. <paramref name="floorCentre"/> is this field's
        /// transform.position, which sits on the floor (DetonateAtCursor.OnExpired), so the capsule's base is on the ground it burns.
        /// Static with an explicit PhysicsScene (the seam GroundSnap.TryFindGroundY uses) so FireFieldBurnZoneTests can query real colliders in an
        /// edit-mode preview scene; BurnEveryoneInside calls it with Physics.defaultPhysicsScene.
        /// </summary>
        public static int OverlapBurnZone(PhysicsScene physics, Vector3 floorCentre, float radius, Collider[] results, int mask) =>
            physics.OverlapCapsule(floorCentre, floorCentre + Vector3.up * BurnHeightMetres, radius, results, mask,
                                    QueryTriggerInteraction.Ignore);

        /// <summary>The same no-friendly-fire rule as the rest of the damage paths, so you cannot
        /// set your own team on fire. Unknown teams fail OPEN and stay valid targets, matching
        /// ProjectileMotor.FliesThrough and Teams.AreSameTeam.</summary>
        private bool IsFriendly(IDamageable target)
        {
            if (target.ActorNumber == sourceActorNumber)
                return true;

            return sourceTeamId >= 0 && target.TeamId == sourceTeamId;
        }
    }
}
