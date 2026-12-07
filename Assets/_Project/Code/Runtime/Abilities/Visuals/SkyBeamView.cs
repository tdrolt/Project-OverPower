using Overpower.Arena;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The Sky beam on every screen, enemies' included and through the fog (it is a warning): the circle on the floor with a second ring
    /// closing in over the warning, then a column of light from the sky over the circle that flares on every burn and dims between
    /// them, and fades after the last. It follows the circle when steered (SkyBeam moves this object).
    /// </summary>
    public sealed class SkyBeamView : MonoBehaviour
    {
        private const int Segments = 64; // reads round at the game camera's distance; not a look number
        private const float RestAlpha = 0.4f;
        private const float FlashAlpha = 0.85f;
        private const float TopWidthShare = 0.35f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color danger;
        private float radius, warnSeconds, lastTickAt = float.NegativeInfinity;
        private LineRenderer circle, closing, column, scorch;
        private MaterialPropertyBlock block;

        public static SkyBeamView Build(GameObject root, UiTheme theme, int abilityId, int casterTeam, float radius, float warnSeconds)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null || look.fxAdditive == null)
                return null;

            SkyBeamView view = root.AddComponent<SkyBeamView>();
            view.look = look;
            view.danger = LookColours.ForAbility(theme, abilityId, casterTeam, LookFamily.Danger);
            view.radius = radius;
            view.warnSeconds = warnSeconds;
            view.block = new MaterialPropertyBlock();
            view.circle = view.Flat("Circle", look.skyBeamRingWidth, look.fxAlpha);
            view.closing = view.Flat("Closing", look.skyBeamRingWidth * 0.7f, look.fxAlpha);
            view.scorch = view.Flat("Scorch", radius * 0.5f, look.fxAdditive);
            VisualTint.FillFlatCircle(view.circle, radius, Segments);
            VisualTint.FillFlatCircle(view.scorch, radius * 0.75f, Segments);
            view.column = view.Column();

            if (look.skyBeamWarnSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.skyBeamWarnSound, root.transform.position);
            return view;
        }

        private LineRenderer Flat(string name, float width, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.alignment = LineAlignment.TransformZ;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        // Upright, always facing the camera: a straight column of light from high above down to the floor.
        private LineRenderer Column()
        {
            var go = new GameObject("Column");
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAdditive;
            line.alignment = LineAlignment.View;
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(0f, look.skyBeamHeight, 0f));
            line.SetPosition(1, Vector3.zero);
            line.widthCurve = AnimationCurve.Linear(0f, TopWidthShare, 1f, 1f);
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        private void Tint(LineRenderer line, Color colour)
        {
            VisualTint.SetLineColor(line, Color.white);
            block.SetColor(BaseColorId, colour);
            line.SetPropertyBlock(block);
        }

        /// <summary>A burn: the column flares and the burn sound plays where it lands.</summary>
        public void Tick(Vector3 at)
        {
            lastTickAt = Time.time;
            if (look.skyBeamTickSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.skyBeamTickSound, at);
        }

        /// <summary>Every frame from SkyBeam: where in its life the beam is.</summary>
        public void Show(float elapsed, int ticksDone, int tickCount, float tickSeconds, float lingerSeconds)
        {
            float lastTickTime = warnSeconds + Mathf.Max(0, tickCount - 1) * tickSeconds;
            float fade = ticksDone >= tickCount && lingerSeconds > 0f ? 1f - Mathf.Clamp01((elapsed - lastTickTime) / lingerSeconds) : 1f;
            float flash = look.skyBeamFlashSeconds > 0f ? 1f - Mathf.Clamp01((Time.time - lastTickAt) / look.skyBeamFlashSeconds) : 0f;

            Tint(circle, VisualTint.WithAlpha(TowerLookRules.GlowKeepingHue(danger, 1f + flash * look.skyBeamGlow), fade));

            bool warning = ticksDone == 0;
            closing.enabled = warning;
            if (warning)
            {
                float share = warnSeconds > 0f ? Mathf.Clamp01(elapsed / warnSeconds) : 1f;
                VisualTint.FillFlatCircle(closing, Mathf.Max(0.1f, radius * (1f - share)), Segments);
                Tint(closing, VisualTint.WithAlpha(danger, 0.5f + 0.5f * share));
            }

            column.enabled = !warning;
            scorch.enabled = !warning;
            if (warning)
                return;
            float core = radius * 2f * look.skyBeamCoreShare;
            column.widthMultiplier = core * (1f + 0.8f * flash) * Mathf.Lerp(0.3f, 1f, fade);
            Color glow = TowerLookRules.GlowKeepingHue(Color.Lerp(danger, Color.white, 0.35f), 1f + flash * look.skyBeamGlow);
            Tint(column, VisualTint.WithAlpha(glow, Mathf.Lerp(RestAlpha, FlashAlpha, flash) * fade));
            Tint(scorch, VisualTint.WithAlpha(TowerLookRules.GlowKeepingHue(danger, 1f + flash * look.skyBeamGlow), (0.25f + 0.5f * flash) * fade));
        }
    }
}
