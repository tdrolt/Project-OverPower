using System.Collections;
using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Missile Marcel's Link (card B7): two marker shots. The first opens a window for the second; if both land, a line joins the two
    /// marks and they are pulled together (LinkRule): two players meet in the middle, a player and a wall: the player goes to the wall;
    /// both are stunned for the pair's time. Walls stop a pull where they stand (PlayerDisplacement.PullTo). The cooldown starts at the
    /// second shot or when the window runs out.
    /// WHO DECIDES: every client throws its own markers; only the CASTER's copy reports a hit (as the Hook) and sends PhaseMarked for the
    /// first mark, then PhaseLinked (the two marks, the pair) or PhaseCleared. Every client draws the marks and the line (LinkView); the
    /// machine that runs each marked body (its owner, the host for a bot) pulls it and stuns it as the pull ends.
    /// </summary>
    public sealed class LinkAbility : AbilityModule
    {
        private const byte PhaseMarked = 1;
        private const byte PhaseLinked = 2;
        private const byte PhaseCleared = 3;

        // Not a design tunable: the markers deal no damage.
        private const float NoDamage = 0f;

        // Not a design number: how long past its flight the second marker may still report a hit before the link is called off.
        private const float LateHitMargin = 0.25f;

        [Header("Marker shots")]
        [SerializeField, Min(0.1f), Tooltip("How long after the first marker shot the second can be fired, in seconds. The first mark shows a " +
                 "countdown of it; when it runs out the mark goes and the cooldown starts.")]
        private float windowSeconds = 4.5f;

        [SerializeField, Min(0.1f), Tooltip("How far each marker shot flies, in metres, before it falls short.")]
        private float markerRange = 18f;

        [SerializeField, Min(0.1f), Tooltip("How fast the marker shots fly, in metres a second. Slower gives an enemy time to step aside.")]
        private float markerSpeed = 40f;

        [SerializeField, Min(0.01f), Tooltip("How fat a marker shot is for hitting, in metres (radius). Bigger forgives a near miss.")]
        private float markerRadius = 0.25f;

        [SerializeField, Min(0.1f), Tooltip("How far apart the two marks may be, in metres. Farther apart, nothing is pulled and the marks go.")]
        private float maxApart = 12f;

        [SerializeField, Tooltip("The marker in flight: Assets/_Project/Design/Weapons/Projectiles/Link Marker Bullet.prefab (a ProjectileMotor, " +
                 "the hit relay and its look).")]
        private GameObject projectilePrefab;

        [Header("Pull and stun")]
        [SerializeField, Min(0f), Tooltip("How long the line joins the two marks before they are pulled, in seconds: the moment to see it coming.")]
        private float lineSeconds = 0.3f;

        [SerializeField, Min(0.01f), Tooltip("How long the pull takes, in seconds, however far apart the marks were: short reads as a yank.")]
        private float pullSeconds = 0.35f;

        [SerializeField, Min(0f), Tooltip("How far apart two linked players end up, in metres, side by side in the middle.")]
        private float meetGapMetres = 1.1f;

        [SerializeField, Min(0f), Tooltip("Stun on two linked players when they meet, in seconds (Tenacity shortens it).")]
        private float playersStunSeconds = 2f;

        [SerializeField, Min(0f), Tooltip("Stun on a player linked to a wall when they reach it, in seconds (Tenacity shortens it).")]
        private float wallStunSeconds = 1f;

        // Owner only: this Link's number (stale marker hits are dropped), the shots fired so far, and the first mark.
        private int linkNumber;
        private int shotsFired;
        private float firstAt;
        private float secondAt;
        private int windowEndMs;
        private bool firstLanded;
        private bool firstIsPlayer;
        private int firstViewId;
        private Vector3 firstPoint;

        // Every client: the marks and the line.
        private LinkView view;

        public float WindowSeconds => windowSeconds;
        public float MaxApart => maxApart;
        public float MarkerRange => markerRange;
        public float MarkerRadius => markerRadius;
        public float MarkerSpeed => markerSpeed;

        /// <summary>Owner only, for counting: first markers that marked an enemy player, Links that pulled, Links called off.</summary>
        public int FirstMarksOnEnemy { get; private set; }
        public int Links { get; private set; }
        public int CallOffs { get; private set; }
        /// <summary>Owner only: the first marker of the open Link has landed, on an enemy player or not (a wall), and where.</summary>
        public bool FirstMarkLanded => shotsFired >= 1 && firstLanded;
        public bool FirstMarkOnPlayer => FirstMarkLanded && firstIsPlayer;
        public Vector3 FirstMarkPoint => firstPoint;

        /// <summary>Owner only, for counting: why Links were called off. No second marker in the window; the second marker flew out
        /// without landing; the first mark did not hold (it never landed, or its enemy died); the marks were too far apart or no pair.</summary>
        public int CallOffsNoSecond { get; private set; }
        public int CallOffsSecondFlewOut { get; private set; }
        public int CallOffsFirstMissing { get; private set; }
        public int CallOffsApartOrNoPair { get; private set; }

        /// <summary>Owner only: the window for the second shot is open.</summary>
        public override bool IsActive => shotsFired == 1;

        // The charge is spent at the second shot or when the window runs out (LinkRule.CooldownStarts), not on the first press.
        protected override bool SpendsChargeOnCast => false;

        public override void OnEquip()
        {
            if (projectilePrefab == null || projectilePrefab.GetComponent<ProjectileMotor>() == null)
                Debug.LogError($"[LinkAbility] {name}: Projectile Prefab is missing or has no ProjectileMotor - the Link fires nothing.");
        }

        private void OnDestroy()
        {
            if (view != null)
                Destroy(view.gameObject);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (projectilePrefab == null)
                return false;

            int index;
            if (shotsFired == 0)
            {
                index = 0;
                linkNumber++;
                firstAt = Time.time;
                firstLanded = false;
                windowEndMs = unchecked(ServerMs() + Mathf.RoundToInt(windowSeconds * 1000f));
            }
            else if (shotsFired == 1)
            {
                if (!LinkRule.SecondShotOpen(Time.time - firstAt, windowSeconds))
                    return false;
                index = 1;
                secondAt = Time.time;
                SpendCharge();
            }
            else
            {
                return false;
            }

            shotsFired = index + 1;
            payload = new CastPayload { Origin = ctx.Muzzle, Direction = ctx.AimDirection, IntArg = index, Seed = windowEndMs, FloatArg = linkNumber };
            return true;
        }

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (shotsFired == 1)
            {
                if (LinkRule.CooldownStarts(false, Time.time - firstAt, windowSeconds))
                {
                    SpendCharge();
                    CallOffsNoSecond++;
                    CallOff();
                }
            }
            else if (shotsFired == 2 && Time.time - secondAt > markerRange / markerSpeed + LateHitMargin)
            {
                CallOffsSecondFlewOut++;
                CallOff(); // the second marker flew out without landing
            }
        }

        /// <summary>Caster only, through the marker's hit relay. A player's body or anything else solid (a wall, Cover) takes the mark;
        /// an ally never does (the marker flies through them).</summary>
        private void HandleMarkerHit(int index, int number, ProjectileHitInfo hit)
        {
            if (!Owner.IsMine || number != linkNumber || shotsFired == 0)
                return;

            PhotonView body = BodyOf(hit.Victim);
            bool isPlayer = body != null;
            bool friendly = isPlayer && Teams.TryGetTeam(body.Owner, out int team)
                            && FriendlyFire.IsSelfOrTeammate(Owner.ActorNumber, body.OwnerActorNr, Owner.TeamId, team);
            if (isPlayer && body.OwnerActorNr == Owner.ActorNumber)
                friendly = true;
            if (!LinkRule.CanMark(isPlayer, friendly))
                return;
            int viewId = isPlayer ? body.ViewID : 0;

            if (index == 0)
            {
                firstLanded = true;
                firstIsPlayer = isPlayer;
                if (isPlayer) FirstMarksOnEnemy++;
                firstViewId = viewId;
                firstPoint = hit.Point;
                SendPhase(PhaseMarked, new CastPayload { Point = hit.Point, Direction = hit.Normal, IntArg = viewId, Seed = windowEndMs });
                return;
            }

            if (shotsFired != 2)
                return;

            PhotonView first = firstIsPlayer ? PhotonView.Find(firstViewId) : null;
            bool firstHolds = firstLanded && LinkRule.MarkHolds(firstIsPlayer, first != null && IsAlive(first));
            Vector3 firstAtNow = first != null ? first.transform.position : firstPoint;
            Vector3 secondAtNow = isPlayer ? body.transform.position : hit.Point;
            LinkRule.Pair pair = LinkRule.Resolve(firstIsPlayer, isPlayer, isPlayer && firstIsPlayer && viewId == firstViewId);
            if (!firstHolds || pair == LinkRule.Pair.Nothing || !LinkRule.InReach(firstAtNow, secondAtNow, maxApart))
            {
                if (!firstHolds) CallOffsFirstMissing++;
                else CallOffsApartOrNoPair++;
                CallOff();
                return;
            }

            SendPhase(PhaseLinked, new CastPayload { Origin = firstPoint, Point = hit.Point, Direction = hit.Normal, IntArg = firstViewId, Seed = viewId,
                                                     FloatArg = (float)pair });
            Links++;
            ResetOwner();
        }

        private void CallOff()
        {
            CallOffs++;
            SendPhase(PhaseCleared, new CastPayload { FloatArg = linkNumber });
            ResetOwner();
        }

        private void ResetOwner()
        {
            shotsFired = 0;
            firstLanded = false;
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            switch (cast.Phase)
            {
                case 0:
                    Throw(cast);
                    return;
                case PhaseMarked:
                    Mark(cast);
                    return;
                case PhaseLinked:
                    StartCoroutine(Link(cast));
                    return;
                case PhaseCleared:
                    View()?.Clear();
                    return;
            }
        }

        private void Throw(in CastEvent cast)
        {
            int index = cast.Payload.IntArg;
            int number = Mathf.RoundToInt(cast.Payload.FloatArg);
            System.Action<ProjectileHitInfo> onHit = cast.IsCasterClient ? hit => HandleMarkerHit(index, number, hit) : (System.Action<ProjectileHitInfo>)null;
            var shot = new ProjectileContext(Definition.Id, markerSpeed, markerRadius, markerRange, NoDamage, cast.CasterActor, cast.CasterTeam,
                                             cast.Payload.Direction, cast.Payload.Origin, onHit);

            GameObject projectile = Instantiate(projectilePrefab, cast.Payload.Origin, Quaternion.LookRotation(cast.Payload.Direction));
            ProjectileMotor motor = projectile.GetComponent<ProjectileMotor>();
            if (motor == null)
            {
                Destroy(projectile);
                return;
            }
            motor.Initialize(shot);
            VisibleWhenSeen.Attach(projectile, cast.CasterTeam);

            if (index == 0)
                View()?.Clear(); // a new Link takes the last one's marks away
            ArenaLookSound(l => l.linkShotSound, cast.Payload.Origin);
        }

        private void Mark(in CastEvent cast)
        {
            PhotonView marked = cast.Payload.IntArg != 0 ? PhotonView.Find(cast.Payload.IntArg) : null;
            View()?.ShowMark(0, marked, cast.Payload.Point, cast.Payload.Direction, cast.Payload.Seed);
            ArenaLookSound(l => l.linkMarkSound, marked != null ? marked.transform.position : cast.Payload.Point);
        }

        /// <summary>Every client: both marks and the line for Line Seconds, then the machine running each marked body pulls it.</summary>
        private IEnumerator Link(CastEvent cast)
        {
            var pair = (LinkRule.Pair)Mathf.RoundToInt(cast.Payload.FloatArg);
            PhotonView first = cast.Payload.IntArg != 0 ? PhotonView.Find(cast.Payload.IntArg) : null;
            PhotonView second = cast.Payload.Seed != 0 ? PhotonView.Find(cast.Payload.Seed) : null;
            LinkView shown = View();
            if (shown != null)
            {
                shown.ShowMark(0, first, cast.Payload.Origin, Vector3.zero, 0);
                shown.ShowMark(1, second, cast.Payload.Point, cast.Payload.Direction, 0);
                shown.ShowLine(lineSeconds + pullSeconds);
            }

            if (lineSeconds > 0f)
                yield return new WaitForSeconds(lineSeconds);

            Vector3 snapAt = first != null ? first.transform.position : cast.Payload.Origin;
            ArenaLookSound(l => l.linkSnapSound, snapAt);

            float stun = LinkRule.StunSeconds(pair, playersStunSeconds, wallStunSeconds);
            if (pair == LinkRule.Pair.TwoPlayers && first != null && second != null)
            {
                PullRule.TowardEachOther(first.transform.position, second.transform.position, meetGapMetres, out Vector3 endFirst, out Vector3 endSecond);
                Pull(first, endFirst, stun, cast.CasterActor);
                Pull(second, endSecond, stun, cast.CasterActor);
            }
            else if (pair == LinkRule.Pair.PlayerToWall)
            {
                // The wall point as it is: the pull stops on the wall's face.
                if (first != null)
                    Pull(first, cast.Payload.Point, stun, cast.CasterActor);
                else if (second != null)
                    Pull(second, cast.Payload.Origin, stun, cast.CasterActor);
            }
        }

        /// <summary>On the machine that runs this body only: drag it there, then stun it as the pull ends (at once when it is already
        /// there). A body the pull refuses (dead, invulnerable, inside an enemy-proof bubble) is not stunned either.</summary>
        private void Pull(PhotonView body, Vector3 to, float stunSeconds, int casterActor)
        {
            if (body == null || !body.IsMine)
                return;
            PlayerDisplacement mover = body.GetComponent<PlayerDisplacement>();
            PlayerStatusEffects status = body.GetComponent<PlayerStatusEffects>();
            if (mover == null || status == null || !IsAlive(body) || status.IsInvulnerable)
                return;

            var spec = new StatusEffectSpec { kind = StatusKind.Stun, duration = stunSeconds, abilityId = Definition.Id };
            int pullId = mover.PullTo(to, pullSeconds, casterActor, end =>
            {
                if (status != null && IsAlive(body))
                    status.Apply(spec, casterActor);
            });
            if (pullId == 0)
                status.Apply(spec, casterActor);
        }

        /// <summary>Every client hears its caster's death and unequip: the marks go. On the owner a window still open is closed and the
        /// cooldown starts. A link already joined still pulls.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Died && reason != InterruptReason.Unequipped)
                return;
            if (Owner != null && Owner.IsMine && shotsFired == 1)
                SpendCharge();
            if (Owner != null && Owner.IsMine)
                ResetOwner();
            if (view != null && !view.Linking)
                view.Clear();
        }

        // ---- helpers ------------------------------------------------------------------------------

        private LinkView View()
        {
            if (view == null)
            {
                UiTheme theme = Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
                view = LinkView.Create(theme, Definition.Id, Owner != null ? Owner.TeamId : -1);
            }
            return view;
        }

        private static PhotonView BodyOf(IDamageable victim)
        {
            Component struck = victim as Component;
            PhotonView body = struck != null ? struck.GetComponentInParent<PhotonView>() : null;
            return body != null && body.GetComponent<PlayerDisplacement>() != null ? body : null;
        }

        private static bool IsAlive(PhotonView body)
        {
            PlayerLifecycle life = body != null ? body.GetComponent<PlayerLifecycle>() : null;
            return life == null || life.IsAlive;
        }

        private void ArenaLookSound(System.Func<Overpower.Arena.ArenaLook, AudioClip> pick, Vector3 at)
        {
            UiTheme theme = Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
            AudioClip clip = theme != null && theme.arenaLook != null ? pick(theme.arenaLook) : null;
            if (clip != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(clip, at);
        }

        private static int ServerMs() => PhotonNetwork.InRoom ? PhotonNetwork.ServerTimestamp : Mathf.RoundToInt(Time.time * 1000f);

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Two marker shots, {ShopNumberFormat.Compact(markerRange)}m, the second within {ShopNumberFormat.Compact(windowSeconds)}s",
                                   $"Two players meet: stunned {ShopNumberFormat.Compact(playersStunSeconds)}s · a player to a wall: {ShopNumberFormat.Compact(wallStunSeconds)}s");
    }
}
