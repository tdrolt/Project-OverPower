using Overpower.Abilities;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Weapons
{
    /// <summary>
    /// Tobias's element shots: the core glows in the element's colour and its shape (Fire triangle, Earth square, Ice diamond, TotemLook)
    /// spins round it facing the camera, while the trail keeps the shooter's team colour (ShotTeamVisuals), so a shot still says whose it
    /// is. Sits after ShotTeamVisuals on the prefab: its core tint is set over the team's. Size and spin: Arena Look, Totem Tobias.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ElementShotLook : MonoBehaviour, IProjectileBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField, Tooltip("Which element this shot shows: its colour and shape.")]
        private TotemElement element = TotemElement.Fire;

        [SerializeField, Tooltip("Assets/_Project/Design/Settings/UiTheme.asset: the element colours and the shape's size and spin are in its Arena Look.")]
        private UiTheme theme;

        [SerializeField, Tooltip("How fast the core tumbles as it flies, in degrees a second (the boulder rolls; 0 keeps it still).")]
        private float tumbleDegreesPerSecond;

        private Renderer core;
        private Transform shape;
        private LineRenderer shapeLine;
        private MaterialPropertyBlock block;
        private float spin;
        private float age;

        public TotemElement Element => element;

        public void OnSpawned(ProjectileMotor motor, ProjectileContext context)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return;
            Color colour = TotemLook.ColourOf(look, element);
            block ??= new MaterialPropertyBlock();
            core = GetComponent<Renderer>();
            if (core != null)
            {
                core.GetPropertyBlock(block);
                block.SetColor(BaseColorId, colour);
                Color glow = TowerLookRules.GlowKeepingHue(colour, look.totemGlow);
                glow.a = 1f;
                block.SetColor(EmissionColorId, glow);
                core.SetPropertyBlock(block);
            }

            // Not a child: the root is scaled (unevenly for the shard) to the core's size, which would skew a turning shape. It follows in LateUpdate.
            shape = new GameObject("Element Shape").transform;
            LineRenderer line = TotemLook.Line("Line", shape, look, look.elementShotLineWidth, LineAlignment.TransformZ);
            shapeLine = line;
            TotemLook.Shape(line, element, look.elementShotShapeSize);
            var lineBlock = new MaterialPropertyBlock();
            TotemLook.Tint(line, lineBlock, colour, look.totemGlow);
            spin = look.elementShotSpin;
            age = 0f;
            Face();
        }

        private void LateUpdate()
        {
            age += Time.deltaTime;
            if (core != null && tumbleDegreesPerSecond != 0f)
                core.transform.Rotate(Vector3.right, tumbleDegreesPerSecond * Time.deltaTime, Space.Self);
            Face();
        }

        /// <summary>The shape faces the camera, turning about the view axis.</summary>
        private void Face()
        {
            if (shape == null)
                return;
            Camera cam = Camera.main;
            Vector3 forward = cam != null ? cam.transform.forward : Vector3.down;
            shape.SetPositionAndRotation(transform.position, Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, age * spin));
            // The fog hides a shot by its renderers (VisibleWhenSeen); the shape, not a child, follows the core's.
            if (core != null && shapeLine != null)
                shapeLine.enabled = core.enabled;
        }

        public ProjectileHitResponse OnHit(ProjectileMotor motor, ProjectileContext context, RaycastHit hit, IDamageable victim) =>
            ProjectileHitResponse.Despawn;

        public void OnExpired(ProjectileMotor motor, ProjectileContext context) => DropShape();

        private void OnDestroy() => DropShape();

        private void DropShape()
        {
            if (shape != null)
                Destroy(shape.gameObject);
            shape = null;
        }
    }
}
