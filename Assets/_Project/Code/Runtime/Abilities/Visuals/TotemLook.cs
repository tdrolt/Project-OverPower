using Overpower.Arena;
using Overpower.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Totem Tobias's one colour and one shape per element, shared by the totem, the glyph over his gun and the barrier shell: Fire an
    /// orange triangle, Earth an ochre square, Ice a pale-blue diamond (colours in the Arena Look). The HUD icons draw the same shapes.
    /// </summary>
    public static class TotemLook
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static Color ColourOf(ArenaLook look, TotemElement element)
        {
            if (look == null)
                return Color.white;
            switch (element)
            {
                case TotemElement.Fire: return look.totemFireColor;
                case TotemElement.Earth: return look.totemEarthColor;
                case TotemElement.Ice: return look.totemIceColor;
                default: return look.airTotemColor;
            }
        }

        /// <summary>The element's outline in the XY plane, centred, <paramref name="size"/> across, for a looped line. Fire points up,
        /// Earth stands square, Ice is a tall diamond.</summary>
        public static Vector3[] Outline(TotemElement element, float size)
        {
            float h = size * 0.5f;
            switch (element)
            {
                case TotemElement.Fire:
                    return new[] { new Vector3(0f, h, 0f), new Vector3(h * 0.95f, -h * 0.7f, 0f), new Vector3(-h * 0.95f, -h * 0.7f, 0f) };
                case TotemElement.Earth:
                    return new[] { new Vector3(-h * 0.8f, h * 0.8f, 0f), new Vector3(h * 0.8f, h * 0.8f, 0f), new Vector3(h * 0.8f, -h * 0.8f, 0f), new Vector3(-h * 0.8f, -h * 0.8f, 0f) };
                case TotemElement.Ice:
                    return new[] { new Vector3(0f, h * 1.1f, 0f), new Vector3(h * 0.62f, 0f, 0f), new Vector3(0f, -h * 1.1f, 0f), new Vector3(-h * 0.62f, 0f, 0f) };
                default:
                    return new Vector3[0];
            }
        }

        /// <summary>A line on the shared see-through FX material, coloured through its property block, never casting shadows.</summary>
        public static LineRenderer Line(string name, Transform parent, ArenaLook look, float width, LineAlignment alignment)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = look.fxAlpha;
            line.alignment = alignment;
            line.widthMultiplier = width;
            line.numCornerVertices = 2;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            VisualTint.SetLineColor(line, Color.white);
            return line;
        }

        /// <summary>Sets the line's colour, glowing by <paramref name="glow"/> (1 = the plain colour) and see-through by its alpha.</summary>
        public static void Tint(LineRenderer line, MaterialPropertyBlock block, Color colour, float glow)
        {
            if (line == null)
                return;
            Color glowing = TowerLookRules.GlowKeepingHue(colour, glow);
            glowing.a = colour.a;
            block.SetColor(BaseColorId, glowing);
            line.SetPropertyBlock(block);
        }

        /// <summary>Draws the element's shape as a closed line standing in the line's local XY plane.</summary>
        public static void Shape(LineRenderer line, TotemElement element, float size)
        {
            Vector3[] points = Outline(element, size);
            line.loop = true;
            line.positionCount = points.Length;
            line.SetPositions(points);
        }
    }
}
