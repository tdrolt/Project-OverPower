using Overpower.Arena;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The Zip Gun's cable, shared by the bolt in flight and the pull: a straight line drawn with the look's cable material, whose texture
    /// is a thin segment then a chevron, repeated every Zip Chevron Spacing metres from the shooter's end. Scrolling that texture runs the
    /// chevrons toward the target. The colour and the scroll go on through a property block, so the material file never changes while
    /// playing; the cable material is a plain Unlit because the particle shader ignores a texture offset.
    /// </summary>
    public static class ZipCableLook
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        /// <summary>How long the harpoon is drawn, in metres: <paramref name="size"/> times the width of the hit sphere.</summary>
        public static float HarpoonLength(float hitRadius, float size) => 2f * hitRadius * size;

        /// <summary>Where the harpoon's back sits along its flight, from the hit sphere's centre: its point stays at the front of the sphere, so a
        /// longer harpoon reaches back, never past what it hooks.</summary>
        public static float HarpoonBack(float hitRadius, float length) => hitRadius - length;

        /// <summary>The texture's shift along the cable at this moment, in tiles, kept in (-1, 0]. A falling value moves each chevron away
        /// from the shooter's end, at <paramref name="speed"/> metres per second.</summary>
        public static float Scroll(float seconds, float speed, float spacing)
        {
            if (spacing <= 0f)
                return 0f;
            float tiles = seconds * speed / spacing;
            float within = tiles - Mathf.Floor(tiles);
            return within > 0f ? -within : 0f;
        }

        /// <summary>Makes <paramref name="line"/> the cable: the look's material, width and pattern size. Positions stay the caller's.</summary>
        public static void Configure(LineRenderer line, ArenaLook look)
        {
            if (line == null || look == null)
                return;
            ConfigureCable(line, look.zipCable, look.zipCableWidth, look.zipChevronSpacing);
        }

        /// <summary>The same line set up with another cable's material, width and pattern length (the Hook's chain).</summary>
        public static void ConfigureCable(LineRenderer line, Material material, float width, float tileMetres)
        {
            if (line == null)
                return;
            if (material != null)
                line.sharedMaterial = material;
            line.widthMultiplier = width;
            line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
            line.textureMode = LineTextureMode.Tile;
            line.textureScale = new Vector2(1f / Mathf.Max(0.05f, tileMetres), 1f);
            line.alignment = LineAlignment.View;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.startColor = Color.white;
            line.endColor = Color.white;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        public static void Paint(LineRenderer line, MaterialPropertyBlock block, Color colour, float scroll)
        {
            if (line == null || block == null)
                return;
            line.GetPropertyBlock(block);
            block.SetColor(BaseColorId, colour);
            block.SetVector(BaseMapStId, new Vector4(1f, 1f, scroll, 0f));
            line.SetPropertyBlock(block);
        }
    }
}
