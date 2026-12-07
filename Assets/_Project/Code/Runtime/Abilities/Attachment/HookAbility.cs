using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;

namespace Overpower.Abilities
{
    /// <summary>
    /// Shotgun Silviu's Hook: a hook on a chain; the first enemy it hits is dragged to a point Stand Off in front of him in Pull
    /// Seconds through PlayerDisplacement.PullTo (walls stop the victim where they stand; the victim cannot move meanwhile and is
    /// free after). A wall or Cover stops the hook and nothing is pulled; the cooldown is spent either way.
    /// WHO DECIDES: every client throws its own copy, only the CASTER's copy reports a hit (as the Zip Gun) and sends
    /// PhaseLatched with the victim's view id. Every client then draws the chain on the victim; the machine that runs the
    /// victim's body (its owner, the host for a bot) starts the pull and keeps its id, so the caster's death, which every
    /// client hears as Interrupt(Died), ends that pull there.
    /// </summary>
    public sealed class HookAbility : AbilityModule
    {
        private const byte PhaseLatched = 1;

        // Not a design tunable: the Hook deals no damage, the Shotgun does.
        private const float NoDamage = 0f;

        [Header("Throw")]
        [SerializeField, Tooltip("Hook range: how far the hook flies before it falls short, in metres. Card B1 (estimate): 10.")]
        private float range = 10f;

        [SerializeField, Tooltip("How fast the hook flies, in metres per second. Slower gives the enemy time to step aside. " +
                 "Card B1 (estimate): 30.")]
        private float throwSpeed = 30f;

        [SerializeField, Tooltip("How fat the hook is for hitting, in metres (radius). Bigger forgives a near miss.")]
        private float hookRadius = 0.3f;

        [SerializeField, Tooltip("The hook in flight: Assets/_Project/Design/Weapons/Projectiles/Hook Bullet.prefab (a " +
                 "ProjectileMotor, the hit relay, the chain's look and the clank on impact).")]
        private GameObject projectilePrefab;

        [Header("Pull")]
        [SerializeField, Tooltip("How long the drag takes, in seconds, however far away the enemy was: short reads as a yank. " +
                 "Card B1 (estimate): 0.3.")]
        private float pullSeconds = 0.3f;

        [SerializeField, Tooltip("How far in front of Silviu the enemy ends up, in metres: inside the Shotgun's best range, so " +
                 "he can fire at once. Card B1 (estimate): 1.5.")]
        private float standOffMetres = 1.5f;

        [Header("Look and sound")]
        [SerializeField, Tooltip("How long the chain stays on the victim after the drag ends, in seconds, so the catch reads.")]
        private float chainLingerSeconds = 0.15f;

        [SerializeField, Tooltip("The hook head drawn on the victim while the chain drags them: the mesh the hook flies with " +
                 "(Assets/_Project/Shared/Art/HookHead.asset).")]
        private Mesh headMesh;

        [SerializeField, Tooltip("The hook head's material: Assets/_Project/Shared/FX/Materials/Zip Harpoon.mat, coloured per " +
                 "chain while playing.")]
        private Material headMaterial;

        [SerializeField, Tooltip("Heard at the victim the moment the hook bites and the chain starts reeling them in.")]
        private AudioClip reelSound;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // On the machine that runs the victim's body only: the pull this module started, for the caster's death to end.
        private PlayerDisplacement pulledBody;
        private int pullId;

        // Every client: the chain on the victim, built once and reused, unparented (this module's player changes layer on death).
        private LineRenderer chain;
        private MeshRenderer chainHead;
        private Transform victim;
        private PlayerLifecycle victimLifecycle;
        private float victimCentreY;
        private float chainUntil;
        private int chainTeam = -1;
        private Color chainColour = Color.white;
        private ArenaLook look;
        private MaterialPropertyBlock chainBlock;
        private MaterialPropertyBlock headBlock;

        public float Range => range;
        public float PullSeconds => pullSeconds;
        public float StandOffMetres => standOffMetres;

        public override void OnEquip()
        {
            if (projectilePrefab == null)
                Debug.LogError($"[HookAbility] {name}: Projectile Prefab is not assigned - the Hook throws nothing.");
            else if (projectilePrefab.GetComponent<ProjectileMotor>() == null)
                Debug.LogError($"[HookAbility] {name}: Projectile Prefab '{projectilePrefab.name}' has no ProjectileMotor.");
        }

        private void OnDestroy()
        {
            if (chain != null)
                Destroy(chain.gameObject);
        }

        protected override void OnValidate()
        {
            base.OnValidate();
            range = Mathf.Max(0.1f, range);
            throwSpeed = Mathf.Max(0.1f, throwSpeed);
            hookRadius = Mathf.Max(0.01f, hookRadius);
            pullSeconds = Mathf.Max(0.01f, pullSeconds);
            standOffMetres = Mathf.Max(0f, standOffMetres);
            chainLingerSeconds = Mathf.Max(0f, chainLingerSeconds);
        }

        // ---- owner only ---------------------------------------------------------------------------

        public override bool TryBuildCast(in CastContext ctx, out CastPayload payload)
        {
            payload = default;
            if (projectilePrefab == null)
                return false; // OnEquip already logged why.

            payload = new CastPayload { Origin = ctx.Muzzle, Direction = ctx.AimDirection };
            return true;
        }

        /// <summary>Caster only, through the projectile's hit relay. Only a player's body is pulled: a wall, Cover or anything
        /// else the hook stops on ends the throw there.</summary>
        private void HandleHookHit(ProjectileHitInfo hit)
        {
            if (!Owner.IsMine)
                return;
            Component struck = hit.Victim as Component;
            PhotonView view = struck != null ? struck.GetComponentInParent<PhotonView>() : null;
            if (view == null || view.GetComponent<PlayerDisplacement>() == null)
                return;

            SendPhase(PhaseLatched, new CastPayload { Origin = Owner.Root.transform.position, Point = hit.Point, IntArg = view.ViewID });
        }

        // ---- every client -------------------------------------------------------------------------

        public override void ExecuteCast(in CastEvent cast)
        {
            switch (cast.Phase)
            {
                case 0:
                    Throw(cast);
                    return;
                case PhaseLatched:
                    Latch(cast);
                    return;
            }
        }

        private void Throw(in CastEvent cast)
        {
            System.Action<ProjectileHitInfo> onHit = cast.IsCasterClient ? HandleHookHit : (System.Action<ProjectileHitInfo>)null;
            var shot = new ProjectileContext(Definition.Id, throwSpeed, hookRadius, range, NoDamage, cast.CasterActor,
                                             cast.CasterTeam, cast.Payload.Direction, cast.Payload.Origin, onHit);

            GameObject projectile = Instantiate(projectilePrefab, cast.Payload.Origin, Quaternion.LookRotation(cast.Payload.Direction));
            ProjectileMotor motor = projectile.GetComponent<ProjectileMotor>();
            if (motor == null)
            {
                Debug.LogError($"[HookAbility] {name}: projectile prefab '{projectilePrefab.name}' has no ProjectileMotor - destroying it.");
                Destroy(projectile);
                return;
            }

            motor.Initialize(shot);
            VisibleWhenSeen.Attach(projectile, cast.CasterTeam); // an enemy's hook is drawn only inside my team's sight
        }

        private void Latch(in CastEvent cast)
        {
            PhotonView view = PhotonView.Find(cast.Payload.IntArg);
            if (view == null)
                return;

            ShowChain(view, cast.CasterTeam);
            if (reelSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(reelSound, view.transform.position);

            // Only the machine that runs the victim moves it; a caster already dead by now pulls nobody.
            bool casterAlive = Owner.Lifecycle == null || Owner.Lifecycle.IsAlive;
            if (!view.IsMine || !casterAlive)
                return;
            PlayerDisplacement body = view.GetComponent<PlayerDisplacement>();
            if (body == null)
                return;

            Vector3 end = PullRule.StopShortOf(cast.Payload.Origin, body.transform.position, standOffMetres);
            pulledBody = body;
            pullId = body.PullTo(end, pullSeconds, cast.CasterActor, HandlePullEnd);
            if (pullId == 0)
                pulledBody = null; // invulnerable, shielded or already there: nothing to end later
        }

        private void HandlePullEnd(DisplaceEnd end)
        {
            pullId = 0;
            pulledBody = null;
            chainUntil = Mathf.Min(chainUntil, Time.time + chainLingerSeconds);
        }

        /// <summary>Every client hears its caster's death and unequip; the machine that runs the victim ends the pull this
        /// module started. A stun does not end it (only death does, card B1).</summary>
        public override void Interrupt(InterruptReason reason)
        {
            if (reason != InterruptReason.Died && reason != InterruptReason.Unequipped)
                return;

            if (pulledBody != null && pullId != 0)
                pulledBody.EndPull(pullId);
            pulledBody = null;
            pullId = 0;
            HideChain();
        }

        // ---- the chain on the victim ---------------------------------------------------------------

        private void ShowChain(PhotonView view, int casterTeam)
        {
            UiTheme theme = Owner != null && Owner.Health != null ? Owner.Health.Theme : null;
            look = theme != null ? theme.arenaLook : null;
            if (look == null)
                return;
            if (chain == null)
                BuildChain();

            victim = view.transform;
            victimLifecycle = view.GetComponent<PlayerLifecycle>();
            CapsuleCollider body = view.GetComponent<CapsuleCollider>();
            victimCentreY = body != null ? body.center.y * view.transform.lossyScale.y : 1f;
            chainTeam = casterTeam;
            chainColour = LookColours.ForAbility(theme, Definition.Id, casterTeam, LookFamily.ElectricBlue);
            chainUntil = Time.time + pullSeconds + chainLingerSeconds;

            ZipCableLook.ConfigureCable(chain, look.hookChain, look.hookChainWidth, look.hookLinkLength);
            if (headBlock == null)
                headBlock = new MaterialPropertyBlock();
            chainHead.GetPropertyBlock(headBlock);
            float glow = look.abilityShotGlow;
            headBlock.SetColor(BaseColorId, chainColour);
            headBlock.SetColor(EmissionColorId, new Color(chainColour.r * glow, chainColour.g * glow, chainColour.b * glow, 1f));
            chainHead.SetPropertyBlock(headBlock);
            float length = ZipCableLook.HarpoonLength(hookRadius, look.hookHeadSize);
            float modelLength = headMesh != null ? Mathf.Max(0.01f, headMesh.bounds.max.z) : 1f;
            chainHead.transform.localScale = Vector3.one * (length / modelLength);

            chain.enabled = true;
            chainHead.enabled = true;
            UpdateChain();
        }

        private void BuildChain()
        {
            var go = new GameObject("Hook Chain VFX (cheap, cosmetic only)");
            chain = go.AddComponent<LineRenderer>();
            chain.useWorldSpace = true;
            chain.positionCount = 2;
            chain.enabled = false;

            var headObject = new GameObject("Hook Head");
            headObject.transform.SetParent(go.transform, false);
            headObject.AddComponent<MeshFilter>().sharedMesh = headMesh;
            chainHead = headObject.AddComponent<MeshRenderer>();
            chainHead.sharedMaterial = headMaterial;
            chainHead.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            chainHead.receiveShadows = false;
            chainHead.enabled = false;
        }

        private void HideChain()
        {
            victim = null;
            if (chain != null)
                chain.enabled = false;
            if (chainHead != null)
                chainHead.enabled = false;
        }

        private void LateUpdate()
        {
            if (chain == null || victim == null)
                return;
            if (Time.time >= chainUntil || (victimLifecycle != null && !victimLifecycle.IsAlive))
            {
                HideChain();
                return;
            }
            UpdateChain();
        }

        private void UpdateChain()
        {
            Vector3 start = Owner.Weapon != null ? Owner.Weapon.MuzzlePosition : Owner.Root.transform.position;
            Vector3 end = victim.position + Vector3.up * victimCentreY;
            chain.SetPosition(0, start);
            chain.SetPosition(1, end);
            if (chainBlock == null)
                chainBlock = new MaterialPropertyBlock();
            // The links run back toward Silviu while the chain reels the victim in.
            ZipCableLook.Paint(chain, chainBlock, chainColour, -ZipCableLook.Scroll(Time.time, look.hookReelSpeed, look.hookLinkLength));

            Vector3 toVictim = end - start;
            if (toVictim.sqrMagnitude > 0.0001f)
                chainHead.transform.SetPositionAndRotation(end, Quaternion.LookRotation(toVictim));

            bool shown = TeamSight.ShotShownAlong(chainTeam, start, end); // an enemy's chain only where my team can see it
            chain.enabled = shown;
            chainHead.enabled = shown;
        }

        public override string ShopStatsText() =>
            ShopNumberFormat.Lines($"Range {ShopNumberFormat.Compact(range)}m",
                                   $"Pulls the first enemy hit to {ShopNumberFormat.Compact(standOffMetres)}m in front of you");
    }
}
