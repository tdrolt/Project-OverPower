using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Bruno's Full Auto on every screen: a glowing ring at his feet in his team colour that empties clockwise as the time runs out (a
    /// faint full ring under it shows the whole), and the start sound everyone hears. Shown while he is shown; it ends by itself or when
    /// End is called (he died).
    /// </summary>
    public sealed class FullAutoView : MonoBehaviour
    {
        private const int Segments = 48; // reads round at the game camera's distance; not a look number
        private const float FaintAlpha = 0.25f;
        private const float FeetLift = 0.07f; // above the floor; not a look number
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color colour;
        private float seconds;
        private float startedAt;
        private LineRenderer arc;
        private MaterialPropertyBlock block;

        public static FullAutoView Begin(Transform caster, PhotonView casterView, UiTheme theme, int team, float seconds, float secondsLate)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;

            var root = new GameObject("Full Auto Ring");
            root.transform.SetParent(caster, false);
            root.transform.localPosition = new Vector3(0f, -StandingBody.RootAboveFeet() + FeetLift, 0f);
            FullAutoView view = root.AddComponent<FullAutoView>();
            view.look = look;
            view.colour = LookColours.For(LookFamily.Team, team, theme);
            view.seconds = seconds;
            view.startedAt = Time.time - secondsLate;
            view.block = new MaterialPropertyBlock();

            LineRenderer faint = view.Line("Whole", look.fullAutoRingWidth * 0.6f);
            VisualTint.FillFlatCircle(faint, look.fullAutoRingRadius, Segments);
            VisualTint.SetLineColor(faint, VisualTint.WithAlpha(view.colour, FaintAlpha));
            view.arc = view.Line("Left", look.fullAutoRingWidth);
            VisualTint.SetLineColor(view.arc, Color.white);
            VisibleWhenSeen.AttachToCaster(root, casterView);

            if (look.fullAutoSound != null && AudioManager.Instance != null && secondsLate < 0.5f)
                AudioManager.Instance.Play3D(look.fullAutoSound, caster.position);
            view.LateUpdate();
            return view;
        }

        private LineRenderer Line(string name, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = LineAlignment.TransformZ;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void LateUpdate()
        {
            // Flat on the floor whichever way he faces.
            transform.rotation = Quaternion.identity;
            float elapsed = Time.time - startedAt;
            if (!FullAutoRule.Running(elapsed, seconds))
            {
                End();
                return;
            }

            float left = seconds > 0f ? 1f - Mathf.Clamp01(elapsed / seconds) : 0f;
            int points = Mathf.Max(2, Mathf.CeilToInt(Segments * left) + 1);
            arc.useWorldSpace = false;
            arc.loop = false;
            arc.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                // Clockwise from the top as seen from above, so the gap opens from 12 o'clock like a clock running down.
                Vector3 p = AbilityVisualGeometry.CirclePoint(look.fullAutoRingRadius, 90f - 360f * left * i / (points - 1));
                arc.SetPosition(i, new Vector3(p.x, p.z, 0f));
            }
            block.SetColor(BaseColorId, TowerLookRules.GlowKeepingHue(colour, look.fullAutoRingGlow));
            arc.SetPropertyBlock(block);
        }

        public void End()
        {
            if (this != null)
                Destroy(gameObject);
        }
    }
}
