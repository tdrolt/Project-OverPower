using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Vision;
using Overpower.Match;
using Overpower.UI;

namespace Overpower.Abilities
{
    /// <summary>
    /// An instant reposition toward the cursor: lands EXACTLY on the cursor point when within range, otherwise `range` metres
    /// toward it [C]. It never travels the space in between, so only the destination has to be standable and inside the
    /// arena outline. The destination search is pure logic in BlinkDestinationSearch; this class supplies the physics half
    /// (the probe, using the caster's own capsule; ground via GroundProbe.TryFindGround, shared with Teleport's placement).
    /// The jump itself belongs to PlayerDisplacement: this module only decides WHERE it goes and whether it may happen.
    /// With After-image Seconds above 0 (Missile Marcel's Blink) the blink leaves an after-image where he stood (AfterImageView, on every
    /// client that sees the spot); pressing again while it stands sends him back to it for free (BlinkAfterImageRule), and the cooldown
    /// starts at that return or when the after-image fades. The return is a cast of its own (Action Return) carrying the spot.
    /// </summary>
    public sealed class BlinkAbility : AbilityModule
    {
        [Header("Range")]
        [SerializeField, Tooltip("How far a blink can reach, in metres, measured horizontally from " +
                 "the player. Lands exactly on the cursor when the cursor is within this range; " +
                 "beyond it, lands this full distance toward the cursor instead. Blink is instant, " +
                 "so a valid spot just past a thin wall is still reachable - only the destination is " +
                 "checked, never the path to it.")]
        private float range = 9f;

        [Header("Destination search")]
        [SerializeField, Tooltip("How far, in metres, the destination is walked back toward the " +
                 "player when the requested spot is inside geometry or off the map, before giving " +
                 "up and refusing the cast entirely. Smaller finds a tighter fit hugging a wall; " +
                 "larger is cheaper to compute but can skip past a narrow valid gap.")]
        private float searchStep = 0.25f;

        [SerializeField, Tooltip("How far, in metres, BELOW the player's OWN current height the " +
                 "ground is allowed to be for a candidate spot to count as solid ground. Too small " +
                 "refuses valid spots on a gentle slope or staircase down; too large can accept a " +
                 "spot far below the arena - past a thin floor - as if it were ground.")]
        private float groundProbeDistance = 2f;

        [SerializeField, Tooltip("How far, in metres, ABOVE the player's OWN current height the " +
                 "ground is allowed to be - a small step or curb, not a roof. Blink stays at roughly " +
                 "the caster's own level; it is not a way onto a rooftop. Keep this well under a " +
                 "typical building's floor-to-ceiling height, or a candidate under a roof will read " +
                 "the roof's top as ground and land the caster on top of the building instead of the " +
                 "floor beneath it.")]
        private float maxStepUp = 0.6f;

        [Header("After-image")]
        [SerializeField, Min(0f), Tooltip("How long the after-image stands where he blinked from, in seconds; pressing Blink again meanwhile " +
                 "sends him back to it for free, and the cooldown starts when he goes back or it fades. 0 = no after-image (the plain Blink).")]
        private float afterImageSeconds = 0f;

        private const int ActionBlink = 0;
        private const int ActionReturn = 1;

        // Owner: the after-image he can go back to. Every client: the one drawn.
        private bool afterImageOut;
        private float blinkedAt;
        private Vector3 afterImageAt;
        private AfterImageView afterImage;

        // Not a design tunable (like PlayerDisplacement's blockMask): a designer could mis-set it into a blink through the
        // arena floor. Computed in Awake, not a static initializer: LayerMask.GetMask there crashes on spawn.
        private int blockMask;

        // The player's own capsule, read once in OnEquip (Owner is not bound yet in Awake). Blink
        // validates against THIS shape rather than a separate Inspector radius, so retuning the
        // player's hitbox can never quietly disagree with what blink thinks it needs to fit into.
        private CapsuleCollider capsule;

        // Every other client: the shards where the blink left and the ring where it landed, on this prefab (none without the view). The
        // caster's own screen already shows the real teleport and draws none.
        private BlinkMarkView marks;

        private void Awake()
        {
            blockMask = LayerMask.GetMask("Default", "Building");
            marks = GetComponent<BlinkMarkView>();
        }

        public override void OnEquip()
        {
            capsule = Owner.Root.GetComponent<CapsuleCollider>();
            if (capsule == null)
                Debug.LogError($"[BlinkAbility] {name}: the player has no CapsuleCollider - blink " +
                                "cannot validate a destination and will always refuse to cast.");
        }

        private bool LeavesAfterImage => afterImageSeconds > 0f;

        // With an after-image the cooldown waits for the return or the fade (SpendCharge then).
        protected override bool SpendsChargeOnCast => !LeavesAfterImage;

        /// <summary>Owner: his after-image still stands, so the next press sends him back.</summary>
        public bool AfterImageStands => afterImageOut && BlinkAfterImageRule.Stands(Time.time - blinkedAt, afterImageSeconds);

        public override bool IsActive => afterImageOut;

        public float AfterImageSeconds => afterImageSeconds;

        public override void OwnerTick(float deltaTime, bool held, bool canAct)
        {
            if (!afterImageOut)
                return;
            if (!AfterImageStands)
                EndAfterImage();
        }

        /// <summary>Owner: the after-image is used or gone, and the cooldown starts.</summary>
        private void EndAfterImage()
        {
            afterImageOut = false;
            SpendCharge();
        }

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;

            if (LeavesAfterImage && BlinkAfterImageRule.OnPress(AfterImageStands) == BlinkAfterImageRule.Press.Return)
            {
                var back = Owner.Displacement as PlayerDisplacement;
                if (back == null || !back.CanTeleport)
                    return false;
                payload = new CastPayload { Origin = ctx.Origin, Point = afterImageAt, IntArg = ActionReturn };
                EndAfterImage();
                return true;
            }

            // Checked here, not in ExecuteCast: the charge is already spent by then (AbilityRunner.TryCast spends before
            // sending) and cannot be refunded, so this is the only safe point to refuse - see PlayerDisplacement.CanTeleport.
            var displacement = Owner.Displacement as PlayerDisplacement;
            if (displacement == null || !displacement.CanTeleport)
                return false;

            if (capsule == null || Owner.Motor == null)
                return false; // OnEquip already logged why; refuse rather than land somewhere unvalidated.

            float killHeight = Owner.Motor.KillHeight;
            float originHeight = ctx.Origin.y;

            bool Probe(Vector3 candidateXZ, out Vector3 landingPoint)
            {
                landingPoint = default;

                // Never outside the arena. The terrain carries on past the boundary walls, so the ground probe alone can't
                // tell; the search's own walk back toward the caster then finds the last spot inside. Blinking PAST a crate
                // or a house inside the arena is allowed.
                if (!Overpower.Arena.ArenaSymmetry.IsInsideArena(candidateXZ, capsule.radius))
                    return false;

                // See GroundProbe's own class comment for why the ray starts only maxStepUp above the
                // CASTER'S OWN current height (not the candidate's unknown one) rather than further up.
                if (!GroundProbe.TryFindGround(originHeight, candidateXZ, maxStepUp, groundProbeDistance,
                        killHeight, blockMask, Owner.Root.transform, out Vector3 ground))
                    return false; // no ground within reach, or it sits at/below the kill plane.

                // Root position such that the capsule's OWN bottom sits exactly on the ground found above - shared with
                // portal arrival, so the two can't drift apart.
                Vector3 rootPosition = PlayerSpaceProbe.RootOnGround(capsule, new Vector3(candidateXZ.x, ground.y, candidateXZ.z));

                // The fit check sees barriers (BodiesWallsAndBarriers) even though the ground probe above keeps blockMask
                // (a barrier's top is never floor): a blink aimed into one lands on the near side, as it does for a wall.
                if (PlayerSpaceProbe.IsCapsuleBlocked(capsule, rootPosition, ArenaLayers.BodiesWallsAndBarriers, Owner.Root.transform))
                    return false;

                landingPoint = rootPosition;
                return true;
            }

            BlinkDestinationSearch.Result result =
                BlinkDestinationSearch.Find(ctx.Origin, ctx.TargetPoint, range, searchStep, Probe);
            if (!result.Found)
                return false; // nothing valid anywhere, including the player's own spot - refuse, nothing spent.

            payload = new CastPayload { Origin = ctx.Origin, Point = result.Destination, IntArg = ActionBlink };
            if (LeavesAfterImage)
            {
                afterImageOut = true;
                blinkedAt = Time.time;
                afterImageAt = ctx.Origin;
            }
            LogBlink(HorizontalDistance(ctx.Origin, result.Destination),
                     HorizontalDistance(ctx.Origin, ctx.TargetPoint), result.Adjusted);
            return true;
        }

        public override void ExecuteCast(in CastEvent cast)
        {
            if (LeavesAfterImage)
                ShowAfterImage(cast);

            if (cast.IsCasterClient)
            {
                var displacement = Owner.Displacement as PlayerDisplacement;
                if (displacement == null || !displacement.TeleportTo(cast.Payload.Point))
                {
                    // Only possible if a knockback started between TryBuildCast's CanTeleport check and here (same race
                    // as DashAbility's); the charge is already spent and cannot be refunded.
                    Debug.LogWarning($"[BlinkAbility] {name}: teleport refused at execute time - " +
                                      "a knockback must have started after the cast was already sent.");
                }
                return;
            }

            if (marks == null)
                return;

            // Vision: an enemy's Blink is seen leaving only if the start is in my team's sight, and arriving only if
            // the landing is (they can Blink into the fog and be gone). My own team's always show.
            if (TeamSight.ShotShownAt(cast.CasterTeam, cast.Payload.Origin))
                marks.PlayDeparture(cast.Payload.Origin, cast.CasterTeam);
            if (TeamSight.ShotShownAt(cast.CasterTeam, cast.Payload.Point))
                marks.PlayArrival(cast.Payload.Point, cast.CasterTeam);
        }

        /// <summary>Every client, before the blink moves him: a blink leaves the after-image where he stood (if this client's team sees the
        /// spot); a return takes it away.</summary>
        private void ShowAfterImage(in CastEvent cast)
        {
            if (afterImage != null)
                afterImage.End();
            afterImage = null;
            UiTheme theme = Owner.Health != null ? Owner.Health.Theme : null;
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (cast.Payload.IntArg == ActionReturn)
            {
                if (look != null && look.afterImageReturnSound != null && AudioManager.Instance != null && TeamSight.ShotShownAt(cast.CasterTeam, cast.Payload.Point))
                    AudioManager.Instance.Play3D(look.afterImageReturnSound, cast.Payload.Point);
                return;
            }
            if (!TeamSight.ShotShownAt(cast.CasterTeam, cast.Payload.Origin))
                return;
            afterImage = AfterImageView.Create(Owner.Root.transform, cast.Payload.Origin, theme, Definition.Id, cast.CasterTeam,
                                               afterImageSeconds - cast.SecondsLate);
            if (look != null && look.afterImageSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.afterImageSound, cast.Payload.Origin);
        }

        /// <summary>A death takes the after-image away on every client (the owner's cooldown starts); a new life starts with none.</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Died && reason != InterruptReason.Unequipped)
                return;
            if (afterImageOut)
                EndAfterImage();
            if (afterImage != null)
                afterImage.End();
            afterImage = null;
        }

        private void OnDestroy()
        {
            if (afterImage != null)
                afterImage.End();
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            Vector3 flat = b - a;
            flat.y = 0f;
            return flat.magnitude;
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void LogBlink(float dist, float requested, bool adjusted)
        {
            Debug.Log($"[BLINK] dist={dist:F2} requested={requested:F2} adjusted={adjusted}");
        }

        public override string ShopStatsText() => LeavesAfterImage
            ? ShopNumberFormat.Lines($"Range {ShopNumberFormat.Compact(range)}m",
                                     $"Press again within {ShopNumberFormat.Compact(afterImageSeconds)}s to go back to your after-image")
            : $"Range {ShopNumberFormat.Compact(range)}m";
    }
}
