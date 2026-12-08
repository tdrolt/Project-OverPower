using Overpower.Arena;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The Lazer Lance's warning on every client, through the fog too: a faint red strip on the floor along the beam's whole path, as wide
    /// as the beam, a brighter strip running along it from Larry over the cast (the beam fires as it reaches the end) and a thin outline in his
    /// team colour. All three lie flat (TransformZ under a view turned 90 degrees on X, as the Raybeam's lines do). Visual only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LanceWarningView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f);
        private static MaterialPropertyBlock block;

        private ArenaLook look;
        private LineRenderer band, fill, edge;
        private Vector3 start, along;
        private float length, width, castSeconds, startedAt;

        public bool Running { get; private set; }

        /// <summary>Builds the hidden warning, or null without the theme's Arena Look and its FX Alpha material.</summary>
        public static LanceWarningView TryCreate(UiTheme theme)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null)
                return null;
            var root = new GameObject("Lazer Lance Warning");
            LanceWarningView view = root.AddComponent<LanceWarningView>();
            view.look = look;
            view.band = NewLine(root.transform, "Band", look);
            view.fill = NewLine(root.transform, "Fill", look);
            view.edge = NewLine(root.transform, "Edge", look);
            view.edge.loop = true;
            root.SetActive(false);
            return view;
        }

        /// <summary>Shows the path from <paramref name="origin"/> along <paramref name="direction"/>; <paramref name="castStartedAt"/> is this
        /// client's clock, already moved back by the message's lag.</summary>
        public void Begin(Vector3 origin, Vector3 direction, float beamLength, float beamWidth, float castTime, float castStartedAt,
                          Color danger, Color accent)
        {
            along = LazerLanceRule.FlatDirection(direction);
            GroundSnap.TryFindGroundY(origin, out float groundY);
            start = new Vector3(origin.x, groundY + 0.06f, origin.z);
            length = beamLength;
            width = beamWidth;
            castSeconds = castTime;
            startedAt = castStartedAt;

            Vector3 end = start + along * length;
            Paint(band, start, end, width, VisualTint.WithAlpha(danger, look.lanceWarningAlpha), 1f);
            Paint(fill, start, start, width, VisualTint.WithAlpha(danger, look.lanceFillAlpha), 1f);
            fill.sortingOrder = band.sortingOrder + 1; // two see-through strips on one spot: sorting by distance alone flips them
            edge.sortingOrder = fill.sortingOrder + 1;

            Vector3 side = Vector3.Cross(Vector3.up, along) * (width * 0.5f + look.lanceEdgeWidth * 0.5f);
            edge.positionCount = 4;
            edge.SetPosition(0, start - side);
            edge.SetPosition(1, end - side);
            edge.SetPosition(2, end + side);
            edge.SetPosition(3, start + side);
            edge.widthMultiplier = 1f;
            edge.startWidth = edge.endWidth = look.lanceEdgeWidth;
            Tint(edge, VisualTint.WithAlpha(accent, look.raybeamEdgeAlpha), look.lanceEdgeGlow);

            Running = true;
            gameObject.SetActive(true);
            LateUpdate();
        }

        public void End()
        {
            Running = false;
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!Running)
                return;
            float elapsed = Time.time - startedAt;
            if (!LazerLanceRule.WarningShown(elapsed, castSeconds))
            {
                End();
                return;
            }
            fill.SetPosition(1, start + along * (length * LazerLanceRule.FillFraction(elapsed, castSeconds)));
        }

        private static void Paint(LineRenderer line, Vector3 from, Vector3 to, float lineWidth, Color colour, float glow)
        {
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.widthMultiplier = 1f;
            line.startWidth = line.endWidth = lineWidth;
            Tint(line, colour, glow);
        }

        private static void Tint(LineRenderer line, Color colour, float glow)
        {
            VisualTint.SetLineColor(line, colour);
            if (block == null)
                block = new MaterialPropertyBlock();
            line.GetPropertyBlock(block);
            block.SetColor(BaseColorId, new Color(glow, glow, glow, 1f));
            line.SetPropertyBlock(block);
        }

        private static LineRenderer NewLine(Transform parent, string name, ArenaLook look)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.TransformZ;
            line.transform.rotation = Flat;
            line.numCornerVertices = 0;
            line.numCapVertices = 0;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }
    }
}
