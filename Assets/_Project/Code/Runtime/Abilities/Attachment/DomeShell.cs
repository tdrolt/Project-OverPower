using System.Collections;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Heal Herbert's Dome once it has landed: it shoves enemies out (DomeRule), then its round wall stops every body both ways,
    /// and every projectile inside it flies Projectile Slow Percent slower (ProjectileSlowZones). DomeAbility only throws it.
    /// THE WALL IS ITS OWN LAYER (Dome), not Building like Cover: shots, beams and sight pass it (HitMasks strips it, sight looks
    /// at Building only), walking, Dash, Zip, a knockback and a pull stop at it (PlayerDisplacement's masks carry it), and a Blink
    /// crosses it because a blink only checks where it lands. The Hook's head stops on it (its ProjectileMotor asks for the layer).
    /// THE SHOVE IS VICTIM-SIDE, LIKE THE SONIC PULSE: every client runs it on landing and PlayerDisplacement acts only on the
    /// bodies that client runs. Each client raises the wall Wall Up delay after IT received the dome, never by the shared age,
    /// so a laggy victim is always out before its own copy of the wall closes. A late joiner's replay skips the shove.
    /// The slow ends at Lifetime Seconds from placement on every client alike; Herbert's death leaves the dome standing.
    /// </summary>
    public sealed class DomeShell : NetworkedDeployable
    {
        // Not design numbers: the wall is taller than a player and thick enough that no capsule step skips it.
        private const float WallHeight = 2.5f;
        private const float WallThickness = 0.3f;
        private const int WallPieces = 24;

        // A dome older than this when it reaches a client is a late joiner's replay: no shove, wall up at once.
        private const float LandingWindowSeconds = 1f;

        // The physics step the last bit of a shove lands on.
        private const float WallUpMargin = 0.04f;

        [Header("Dome")]
        [SerializeField, Tooltip("How wide the dome is, in metres, wall to wall. Card B2 (Tudor): 4.")]
        private float diameter = 4f;

        [SerializeField, Range(0f, 99f), Tooltip("How much slower every shot flies inside the dome, in percent: 90 means a bullet " +
                 "crawls at a tenth of its speed and takes about a second to cross, so it can be side-stepped. Lasers pass at full " +
                 "speed. Card B2 (Tudor): 90 to 95.")]
        private float projectileSlowPercent = 90f;

        [Header("Landing shove")]
        [SerializeField, Tooltip("How far clear of the wall, in metres, a shoved enemy ends up when the dome lands on them " +
                 "(a teammate on the wall line goes the same distance to whichever side is nearer).")]
        private float pushClearance = 0.15f;

        [SerializeField, Tooltip("How fast the landing shove moves an enemy out, in metres per second. Faster reads as a pop; " +
                 "the wall goes up as soon as the longest shove can have finished.")]
        private float pushSpeed = 24f;

        private readonly List<Collider> wallPieces = new List<Collider>(WallPieces);
        private int slowHandle;

        // Not a tuning value: bodies one landing can find; a 2 m dome never holds sixteen players.
        private static readonly Collider[] bodyBuffer = new Collider[16];
        private readonly HashSet<PlayerDisplacement> shoved = new HashSet<PlayerDisplacement>();

        public float Radius => diameter * 0.5f;
        public float ProjectileSpeedMultiplier => 1f - projectileSlowPercent * 0.01f;
        public float WallUpSeconds => DomeRule.WallUpDelay(Radius, WallThickness * 0.5f, pushClearance, pushSpeed, WallUpMargin);

        /// <summary>Visual-only: true when this client saw the dome land (not a late joiner's replay), so the view grows it and plays
        /// the landing; set before the views are told it was placed.</summary>
        public bool LandedHere { get; private set; }

        private void Awake() => BuildWall();

        private void OnValidate()
        {
            diameter = Mathf.Max(0.5f, diameter);
            pushClearance = Mathf.Max(0f, pushClearance);
            pushSpeed = Mathf.Max(1f, pushSpeed);
        }

        private void OnDestroy() => ProjectileSlowZones.Remove(slowHandle);

        protected override void OnPlaced(object[] data, PhotonMessageInfo info)
        {
            if (IsExpired)
                return;

            slowHandle = ProjectileSlowZones.Add(new SlowZone(transform.position, Radius, ProjectileSpeedMultiplier));
            StartCoroutine(EndSlowAfter(Mathf.Max(0f, LifetimeSeconds - (float)Age)));

            LandedHere = Age < LandingWindowSeconds;
            if (!LandedHere)
            {
                SetWall(true);
                return;
            }

            ShoveBodiesThisClientRuns();
            StartCoroutine(RaiseWallAfter(WallUpSeconds));
        }

        /// <summary>Every body near the landing, asked once; PlayerDisplacement moves only the ones this client runs.</summary>
        private void ShoveBodiesThisClientRuns()
        {
            Vector3 centre = transform.position;
            Vector3 fallback = transform.forward;
            int mask = LayerMask.GetMask("Default");
            int count = Physics.OverlapSphereNonAlloc(centre, Radius + DomeRule.WidestBodyRadius * 2f + WallHeight, bodyBuffer, mask,
                                                      QueryTriggerInteraction.Ignore);
            shoved.Clear();
            for (int i = 0; i < count; i++)
            {
                PlayerDisplacement body = bodyBuffer[i].GetComponentInParent<PlayerDisplacement>();
                if (body == null || !shoved.Add(body))
                    continue;
                IDamageable target = body.GetComponent<IDamageable>();
                CapsuleCollider capsule = body.GetComponent<CapsuleCollider>();
                if (target == null || capsule == null || !target.IsAlive)
                    continue;

                bool enemy = !FriendlyFire.IsSelfOrTeammate(OwnerActor, target.ActorNumber, OwnerTeam, target.TeamId);
                if (!DomeRule.PushPlan(centre, body.transform.position, capsule.radius, Radius, WallThickness * 0.5f, pushClearance, enemy, fallback,
                                       out Vector3 direction, out float distance))
                    continue;
                body.Displace(direction, distance, pushSpeed, null, OwnerActor);
            }
        }

        private IEnumerator RaiseWallAfter(float seconds)
        {
            SetWall(false);
            yield return new WaitForSeconds(seconds);
            SetWall(true);
        }

        private IEnumerator EndSlowAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            ProjectileSlowZones.Remove(slowHandle);
            slowHandle = 0;
        }

        private void SetWall(bool up)
        {
            for (int i = 0; i < wallPieces.Count; i++)
                wallPieces[i].enabled = up;
        }

        /// <summary>The round wall as a ring of boxes on the Dome layer, centred on the Diameter's circle, so the blocking and the look never
        /// disagree. Each box is a little longer than its share of the ring, so their outer corners overlap and no gap opens between two.</summary>
        private void BuildWall()
        {
            int layer = LayerMask.NameToLayer(ArenaLayers.DomeLayerName);
            if (layer < 0)
            {
                Debug.LogError($"[DomeShell] {name}: the '{ArenaLayers.DomeLayerName}' layer is missing - the dome has no wall.");
                return;
            }

            var holder = new GameObject("Wall");
            holder.layer = layer;
            holder.transform.SetParent(transform, false);
            float ringRadius = Radius;
            float pieceLength = 2f * ringRadius * Mathf.Tan(Mathf.PI / WallPieces) + WallThickness;
            for (int i = 0; i < WallPieces; i++)
            {
                float angle = i * 360f / WallPieces;
                var piece = new GameObject("Wall Piece");
                piece.layer = layer;
                piece.transform.SetParent(holder.transform, false);
                piece.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
                piece.transform.localPosition = piece.transform.localRotation * new Vector3(0f, WallHeight * 0.5f, ringRadius);
                BoxCollider box = piece.AddComponent<BoxCollider>();
                box.size = new Vector3(pieceLength, WallHeight, WallThickness);
                box.enabled = false;
                wallPieces.Add(box);
            }
        }
    }
}
