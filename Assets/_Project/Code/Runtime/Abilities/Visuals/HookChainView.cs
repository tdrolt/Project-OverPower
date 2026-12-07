using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Weapons;
using Photon.Pun;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// Shotgun Silviu's hook in flight: a grappling hook facing its flight and a chain of links back to the thrower's muzzle,
    /// in the Hook's row of the look table. Every client spawns this projectile from the cast, so every client draws the same.
    /// The head is drawn Hook Head Size times the hit sphere's width with its point at the sphere's front (ZipCableLook's
    /// harpoon rule), so it touches a target exactly when the hit lands. Visual only: it never keeps a shot flying.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HookChainView : MonoBehaviour, IProjectileBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField, Tooltip("Where the chain's colour (the Hook row of the look table), material and sizes come from: " +
                 "Assets/_Project/Design/Settings/UiTheme.asset and its Arena Look.")]
        private UiTheme theme;

        [SerializeField, Tooltip("The hook head. Its origin is the back of its shank, where the chain ties on.")]
        private Renderer head;

        [SerializeField, Tooltip("The chain from the thrower's muzzle to the back of the hook while it flies.")]
        private LineRenderer chain;

        private WeaponFiring throwerWeapon;
        private Vector3 fallbackStart;
        private Color colour = Color.white;
        private MaterialPropertyBlock block;

        public void OnSpawned(ProjectileMotor motor, ProjectileContext context)
        {
            fallbackStart = transform.position;
            PhotonView thrower = PlayerLookup.GetPhotonViewFor(context.ShooterActorNumber);
            throwerWeapon = thrower != null ? thrower.GetComponent<WeaponFiring>() : null;

            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (theme != null)
                colour = LookColours.ForAbility(theme, context.AbilityId, context.ShooterTeamId, LookFamily.ElectricBlue);
            if (block == null)
                block = new MaterialPropertyBlock();
            if (head != null)
            {
                float glow = look != null ? look.abilityShotGlow : 1f;
                head.GetPropertyBlock(block);
                block.SetColor(BaseColorId, colour);
                block.SetColor(EmissionColorId, new Color(colour.r * glow, colour.g * glow, colour.b * glow, 1f));
                head.SetPropertyBlock(block);
                PlaceHead(context.ProjectileRadius, look);
            }
            if (look != null)
                ZipCableLook.ConfigureCable(chain, look.hookChain, look.hookChainWidth, look.hookLinkLength);
            UpdateChain();
        }

        private void PlaceHead(float hitRadius, ArenaLook look)
        {
            var filter = head.GetComponent<MeshFilter>();
            float modelLength = filter != null && filter.sharedMesh != null ? filter.sharedMesh.bounds.max.z : 0f;
            if (look == null || modelLength <= 0f)
                return;
            float length = ZipCableLook.HarpoonLength(hitRadius, look.hookHeadSize);
            Transform t = head.transform;
            t.localScale = Vector3.one * (length / modelLength);
            t.localPosition = new Vector3(t.localPosition.x, t.localPosition.y, ZipCableLook.HarpoonBack(hitRadius, length));
        }

        private void LateUpdate() => UpdateChain();

        private void UpdateChain()
        {
            if (chain == null)
                return;
            chain.SetPosition(0, throwerWeapon != null ? throwerWeapon.MuzzlePosition : fallbackStart);
            chain.SetPosition(1, head != null ? head.transform.position : transform.position);
            if (block == null)
                block = new MaterialPropertyBlock();
            ZipCableLook.Paint(chain, block, colour, 0f); // links fixed from the thrower's end: the chain pays out
        }

        public ProjectileHitResponse OnHit(ProjectileMotor motor, ProjectileContext context, RaycastHit hit, IDamageable victim) =>
            ProjectileHitResponse.Despawn;

        public void OnExpired(ProjectileMotor motor, ProjectileContext context) { }
    }
}
