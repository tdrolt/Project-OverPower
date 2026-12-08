using System.Collections.Generic;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Missile Marcel's after-image where he blinked from: a see-through copy of his mech frozen in the pose he left in, glowing in his team
    /// colour, with a flat ring at its feet that empties as its time runs out; it flickers through its last second. Built on every client
    /// that sees the spot (the caller's sight check) from the body's own skinned meshes, before the blink moves him. End removes it at once
    /// (he went back to it, or died).
    /// </summary>
    public sealed class AfterImageView : MonoBehaviour
    {
        private const int RingSegments = 40; // reads round at the game camera's distance; not a look number
        private const float FeetLift = 0.05f; // above the floor; not a look number
        private const float RingRadius = 0.85f; // round a mech's feet; not a look number
        private const float RingWidth = 0.08f;
        private const float FlickerSeconds = 1f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly List<Renderer> parts = new List<Renderer>();
        private readonly List<Mesh> baked = new List<Mesh>();
        private ArenaLook look;
        private Color colour;
        private float startedAt;
        private float seconds;
        private LineRenderer ring;
        private MaterialPropertyBlock block;
        private float tintedAlpha = -1f;
        private Color[] vertexColours = new Color[0];

        /// <summary>Builds the after-image of <paramref name="body"/> standing at <paramref name="at"/> for <paramref name="seconds"/>; null without
        /// the look.</summary>
        public static AfterImageView Create(Transform body, Vector3 at, UiTheme theme, int abilityId, int team, float seconds)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null || body == null || seconds <= 0f)
                return null;

            var root = new GameObject("Blink After-image");
            root.transform.SetPositionAndRotation(at, body.rotation);
            AfterImageView view = root.AddComponent<AfterImageView>();
            view.look = look;
            view.colour = LookColours.ForAbility(theme, abilityId, team, LookFamily.Movement);
            view.colour = Color.Lerp(view.colour, LookColours.For(LookFamily.Team, team, theme), 0.6f);
            view.startedAt = Time.time;
            view.seconds = seconds;
            view.block = new MaterialPropertyBlock();
            view.Snapshot(body, at);
            view.BuildRing(at);
            view.LateUpdate();
            return view;
        }

        /// <summary>Each skinned part of the mech baked in its pose now, placed where it sits on the body but moved to <paramref name="at"/>.</summary>
        private void Snapshot(Transform body, Vector3 at)
        {
            Vector3 shift = at - body.position;
            foreach (SkinnedMeshRenderer part in body.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!part.enabled || part.sharedMesh == null)
                    continue;
                var mesh = new Mesh { name = "After-image " + part.name };
                part.BakeMesh(mesh, false); // the mech's parts carry a 0.01 import scale its bones undo: baked unscaled, placed unscaled
                baked.Add(mesh);
                var piece = new GameObject(part.name);
                piece.transform.SetParent(transform, true);
                piece.transform.SetPositionAndRotation(part.transform.position + shift, part.transform.rotation);
                piece.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer drawn = piece.AddComponent<MeshRenderer>();
                Material[] materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = look.fxAlpha;
                drawn.sharedMaterials = materials;
                drawn.shadowCastingMode = ShadowCastingMode.Off;
                drawn.receiveShadows = false;
                parts.Add(drawn);
            }
        }

        private void BuildRing(Vector3 at)
        {
            var go = new GameObject("Ring");
            go.transform.SetParent(transform, false);
            float floor = GroundSnap.TryFindGroundY(at + Vector3.up, out float y) ? y : at.y;
            go.transform.SetPositionAndRotation(new Vector3(at.x, floor + FeetLift, at.z), Quaternion.Euler(90f, 0f, 0f));
            ring = go.AddComponent<LineRenderer>();
            ring.sharedMaterial = look.fxAlpha;
            ring.alignment = LineAlignment.TransformZ;
            ring.widthMultiplier = RingWidth;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.useWorldSpace = false;
        }

        private void LateUpdate()
        {
            float elapsed = Time.time - startedAt;
            if (!BlinkAfterImageRule.Stands(elapsed, seconds))
            {
                End();
                return;
            }

            float left = 1f - Mathf.Clamp01(elapsed / seconds);
            float flicker = seconds - elapsed < FlickerSeconds
                ? 0.55f + 0.45f * Mathf.Cos((seconds - elapsed) * look.afterImageFlicker * Mathf.PI * 2f)
                : 1f;
            Tint(look.afterImageAlpha * flicker);

            int points = Mathf.Max(2, Mathf.CeilToInt(RingSegments * left) + 1);
            ring.loop = false;
            ring.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                Vector3 p = AbilityVisualGeometry.CirclePoint(RingRadius, 90f - 360f * left * i / (points - 1));
                ring.SetPosition(i, new Vector3(p.x, p.z, 0f));
            }
            VisualTint.SetLineColor(ring, VisualTint.WithAlpha(Color.white, Mathf.Clamp01(look.afterImageAlpha * 2f) * flicker));
            ring.GetPropertyBlock(block);
            block.SetColor(BaseColorId, TowerLookRules.GlowKeepingHue(colour, look.afterImageGlow));
            ring.SetPropertyBlock(block);
        }

        /// <summary>The fx material draws vertex colour times its base colour (the glow), as for the lines: the baked meshes carry the colour.</summary>
        private void Tint(float alpha)
        {
            if (Mathf.Abs(alpha - tintedAlpha) < 0.01f)
                return;
            tintedAlpha = alpha;
            Color vertex = VisualTint.VertexColour(VisualTint.WithAlpha(colour, alpha));
            foreach (Mesh mesh in baked)
            {
                if (vertexColours.Length < mesh.vertexCount)
                    vertexColours = new Color[mesh.vertexCount];
                for (int i = 0; i < mesh.vertexCount; i++)
                    vertexColours[i] = vertex;
                mesh.SetColors(vertexColours, 0, mesh.vertexCount);
            }
            float glow = look.afterImageGlow;
            foreach (Renderer part in parts)
                VisualTint.SetMeshColor(part, block, new Color(glow, glow, glow, 1f));
        }

        public void End()
        {
            if (this != null)
                Destroy(gameObject);
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in baked)
                if (mesh != null)
                    Destroy(mesh);
            baked.Clear();
        }
    }
}
