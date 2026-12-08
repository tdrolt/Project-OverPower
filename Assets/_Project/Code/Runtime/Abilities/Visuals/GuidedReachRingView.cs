using Overpower.Arena;
using Overpower.UI;
using Overpower.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Missile Marcel's own screen only: a thin circle on the floor round him, Guided Redirect Range wide, while a rocket of his flies, so he
    /// can see how far out it can still be turned. Hidden when no rocket flies; built the first time he fires one.
    /// </summary>
    public sealed class GuidedReachRingView : MonoBehaviour
    {
        private const int Segments = 96; // reads round at 16 m from the game camera; not a look number
        private const float FeetLift = 0.06f; // above the floor; not a look number

        private WeaponFiring firing;
        private LineRenderer line;
        private float drawnRadius = -1f;

        public static GuidedReachRingView Ensure(WeaponFiring firing, UiTheme theme, int team)
        {
            GuidedReachRingView view = firing.GetComponentInChildren<GuidedReachRingView>(true);
            if (view != null)
                return view;
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;

            var root = new GameObject("Guided Reach Ring");
            root.transform.SetParent(firing.transform, false);
            root.transform.localPosition = new Vector3(0f, -StandingBody.RootAboveFeet() + FeetLift, 0f);
            view = root.AddComponent<GuidedReachRingView>();
            view.firing = firing;
            view.line = root.AddComponent<LineRenderer>();
            view.line.sharedMaterial = look.fxAlpha;
            view.line.alignment = LineAlignment.TransformZ;
            view.line.widthMultiplier = look.guidedReachRingWidth;
            view.line.shadowCastingMode = ShadowCastingMode.Off;
            view.line.receiveShadows = false;
            VisualTint.SetLineColor(view.line, VisualTint.WithAlpha(LookColours.For(LookFamily.Team, team, theme), look.guidedReachRingAlpha));
            return view;
        }

        private void LateUpdate()
        {
            float radius = firing != null && firing.Weapon != null ? firing.Weapon.GuidedRedirectRange : 0f;
            bool shown = radius > 0f && firing.GuidedRocketInFlight;
            if (line.enabled != shown)
                line.enabled = shown;
            if (!shown)
                return;
            // Flat on the floor whichever way he faces.
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            if (!Mathf.Approximately(radius, drawnRadius))
            {
                drawnRadius = radius;
                VisualTint.FillFlatCircle(line, radius, Segments);
            }
        }
    }
}
