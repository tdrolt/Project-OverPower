using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Tobias's element totem on every screen: a dark pole with his team's band at its foot and the element's shape glowing on top
    /// (Fire triangle, Earth square, Ice diamond, TotemLook), the aura's real reach as a ring on the floor with small copies of the shape
    /// circling it, and a short arc round the foot that empties as its time runs out. Tossed beyond Toss Beyond it flies there in an arc;
    /// the Ice totem sends a ring racing out to its edge each time it gives a barrier. Shown like a placed field: my team's always, an
    /// enemy's while any of it is seen or it reaches my team.
    /// </summary>
    public sealed class ElementTotemView : MonoBehaviour
    {
        private const int RingSegments = 64;   // reads round at the game camera's distance; not a look number
        private const int LifeSegments = 24;
        private const float LifeRadius = 0.42f;
        private const float EmblemBobMetres = 0.08f;
        private const float EmblemBobPerSecond = 2.2f;
        private static readonly Color PoleColour = new Color(0.1f, 0.11f, 0.14f, 1f);

        private ElementTotem totem;
        private ArenaLook look;
        private Color colour;
        private Color team;
        private MaterialPropertyBlock block;
        private Transform visual;
        private Transform emblem;
        private Transform ringShapes;
        private LineRenderer lifeArc;
        private LineRenderer pulse;
        private VisibleWhenSeen gate;
        private float radius;
        private float placedAt;
        private float flamesUntil;
        private FirePatch flames;
        private UiTheme theme;
        private float lifeSeconds;
        private float pulseAt = float.NegativeInfinity;
        private Vector3 tossFrom;
        private bool tossing;
        private bool landed;

        public static ElementTotemView Build(ElementTotem totem, UiTheme theme, Vector3 thrownFrom, bool tossed)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (totem == null || look == null || look.fxAlpha == null)
                return null;

            ElementTotemView view = totem.gameObject.AddComponent<ElementTotemView>();
            view.totem = totem;
            view.look = look;
            view.colour = TotemLook.ColourOf(look, totem.Element);
            view.team = LookColours.Accent(totem.OwnerTeam, theme, view.colour);
            view.block = new MaterialPropertyBlock();
            view.radius = totem.Aura.RadiusOf(totem.Element);
            view.placedAt = Time.time;
            view.lifeSeconds = Mathf.Max(0.01f, totem.SecondsLeft);
            view.theme = theme;
            view.BuildParts();

            view.tossing = tossed && look.totemTossSeconds > 0f;
            view.tossFrom = thrownFrom;
            if (view.tossing)
                view.visual.position = thrownFrom;
            else
                view.Land();

            view.gate = VisibleWhenSeen.Attach(totem.gameObject, totem.OwnerTeam);
            if (view.gate != null)
            {
                view.gate.SetSeenRadius(view.radius, totem.Element != TotemElement.Ice);
                view.gate.RefreshRenderers();
                view.gate.Apply();
            }
            totem.Pulsed += view.HandlePulse;
            view.LateUpdate();
            return view;
        }

        private void OnDestroy()
        {
            if (totem != null)
                totem.Pulsed -= HandlePulse;
            if (flames != null && Time.time < flamesUntil)
                flames.Douse();
        }

        private void BuildParts()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);

            LineRenderer pole = TotemLook.Line("Pole", visual, look, look.totemLineWidth * 2.2f, LineAlignment.View);
            pole.positionCount = 2;
            pole.SetPositions(new[] { Vector3.zero, Vector3.up * look.totemHeight });
            TotemLook.Tint(pole, block, PoleColour, 1f);

            LineRenderer bandLine = Flat("Team Band", visual, look.totemLineWidth);
            VisualTint.FillFlatCircle(bandLine, LifeRadius * 0.6f, LifeSegments);
            TotemLook.Tint(bandLine, block, team, look.totemGlow);

            emblem = new GameObject("Emblem").transform;
            emblem.SetParent(visual, false);
            emblem.localPosition = Vector3.up * (look.totemHeight + look.totemEmblemSize * 0.5f);
            LineRenderer halo = TotemLook.Line("Halo", emblem, look, look.totemLineWidth * 3f, LineAlignment.TransformZ);
            TotemLook.Shape(halo, totem.Element, look.totemEmblemSize);
            TotemLook.Tint(halo, block, VisualTint.WithAlpha(colour, 0.3f), look.totemGlow);
            LineRenderer shape = TotemLook.Line("Shape", emblem, look, look.totemLineWidth, LineAlignment.TransformZ);
            TotemLook.Shape(shape, totem.Element, look.totemEmblemSize);
            TotemLook.Tint(shape, block, colour, look.totemGlow);

            LineRenderer ring = Flat("Aura Ring", transform, look.totemRingWidth);
            ring.transform.localPosition = Vector3.up * 0.06f;
            VisualTint.FillFlatCircle(ring, radius, RingSegments);
            TotemLook.Tint(ring, block, VisualTint.WithAlpha(colour, look.totemRingAlpha), look.totemGlow);

            ringShapes = new GameObject("Ring Shapes").transform;
            ringShapes.SetParent(transform, false);
            ringShapes.localPosition = Vector3.up * 0.07f;
            for (int i = 0; i < look.totemRingShapes; i++)
            {
                LineRenderer piece = Flat("Shape " + i, ringShapes, look.totemRingWidth);
                float degrees = i * 360f / look.totemRingShapes;
                Vector3 at = AbilityVisualGeometry.CirclePoint(radius, degrees);
                piece.transform.localPosition = at;
                piece.transform.localRotation = Quaternion.Euler(90f, -degrees, 0f);
                TotemLook.Shape(piece, totem.Element, Mathf.Min(0.5f, radius * 0.18f));
                TotemLook.Tint(piece, block, VisualTint.WithAlpha(colour, Mathf.Min(1f, look.totemRingAlpha + 0.3f)), look.totemGlow);
            }

            lifeArc = Flat("Time Left", visual, look.totemLineWidth);
            lifeArc.transform.localPosition = Vector3.up * 0.08f;
            lifeArc.loop = false;
            TotemLook.Tint(lifeArc, block, colour, look.totemGlow);

            pulse = Flat("Pulse", transform, look.totemRingWidth * 1.6f);
            pulse.transform.localPosition = Vector3.up * 0.09f;
            pulse.enabled = false;
        }

        private LineRenderer Flat(string name, Transform parent, float width)
        {
            LineRenderer line = TotemLook.Line(name, parent, look, width, LineAlignment.TransformZ);
            line.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return line;
        }

        private void HandlePulse()
        {
            pulseAt = Time.time;
            if (look.barrierPulseSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.barrierPulseSound, transform.position);
        }

        private void Land()
        {
            landed = true;
            visual.localPosition = Vector3.zero;
            if (look.totemPlaceSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.totemPlaceSound, transform.position);
            KeepFlames();
        }

        /// <summary>The Fire totem's floor burns (Firebob's flames, thin, in fire's colour with his team's hue) for as long as the totem
        /// stands, lit again if something holds the totem for longer.</summary>
        private void KeepFlames()
        {
            if (totem.Element != TotemElement.Fire || !landed)
                return;
            float left = totem.SecondsLeft;
            if (Time.time + left <= flamesUntil + 0.05f)
                return;
            // -1: no ability row, so the flames keep fire's own colour (FlameLook.Edge).
            flames = FirePatch.Take(theme, -1, totem.OwnerTeam, transform.position, Vector3.forward, radius * 0.9f, 0f, look.totemFireDensity, left);
            flamesUntil = Time.time + left;
        }

        private void LateUpdate()
        {
            float now = Time.time;
            if (tossing && !landed)
            {
                float t = Mathf.Clamp01((now - placedAt) / look.totemTossSeconds);
                Vector3 at = Vector3.Lerp(tossFrom, transform.position, t) + Vector3.up * (look.totemTossArc * 4f * t * (1f - t));
                visual.position = at;
                if (t >= 1f)
                    Land();
            }

            // The shape faces the camera so it reads the same from every side; it bobs a little to look alive.
            Camera cam = Camera.main;
            if (cam != null)
                emblem.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
            emblem.localPosition = Vector3.up * (look.totemHeight + look.totemEmblemSize * 0.5f
                                                 + Mathf.Sin((now - placedAt) * EmblemBobPerSecond * Mathf.PI) * EmblemBobMetres);
            ringShapes.localRotation = Quaternion.Euler(0f, (now - placedAt) * look.totemRingSpin, 0f);

            KeepFlames();
            DrawLifeArc(Mathf.Clamp01(totem.SecondsLeft / lifeSeconds));
            DrawPulse(now);
        }

        private void DrawLifeArc(float share)
        {
            int points = Mathf.Max(2, Mathf.CeilToInt(LifeSegments * share) + 1);
            lifeArc.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                Vector3 p = AbilityVisualGeometry.CirclePoint(LifeRadius, 360f * share * i / (points - 1));
                lifeArc.SetPosition(i, new Vector3(p.x, p.z, 0f));
            }
        }

        private void DrawPulse(float now)
        {
            float t = (now - pulseAt) / look.totemPulseSeconds;
            if (t < 0f || t >= 1f)
            {
                pulse.enabled = false;
                return;
            }
            pulse.enabled = gate == null || gate.Shown;
            VisualTint.FillFlatCircle(pulse, Mathf.Lerp(0.3f, radius, t), RingSegments);
            TotemLook.Tint(pulse, block, VisualTint.WithAlpha(colour, 1f - t), look.totemGlow * 1.3f);
        }
    }
}
