using System.Collections.Generic;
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
    /// The weak spot on every screen: a wedge on the floor on the side the missile came from, filled in Charlie's team colour with
    /// a lime edge that reads on any floor, and the missile stuck there.
    /// It follows the marked player's place and never their turning, so it is a root object and not a child of the body. Everyone who sees the
    /// player sees it (they must be able to hide that side). It blinks in its last second and flashes when a shot comes in through it.
    /// </summary>
    public sealed class WeakSpotView : MonoBehaviour
    {
        private const int ArcSegments = 14;
        private const float OpenSeconds = 0.18f;
        private const float BlinkFromSeconds = 1.2f, BlinksPerSecond = 5f;
        private const float StuckMetres = 1.05f, StuckHeight = 1.3f; // the stuck missile's middle from the enemy's, above the floor: its nose is in the body
        private const float StuckLengthShare = 0.75f;
        private const float FloorGap = 0.07f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ArenaLook look;
        private Color team, flash;
        private Transform body;
        private float feetBelowRoot, side, endsAt, startedAt;
        private float flashUntil = float.NegativeInfinity;
        private Transform wedge;
        private MeshRenderer fill;
        private LineRenderer edge;
        private Mesh mesh;
        private MaterialPropertyBlock block;

        public static WeakSpotView Begin(UiTheme theme, int abilityId, int openerTeam, Transform marked, PhotonView markedView, float side, float degrees,
                                         float endsAt)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null || marked == null)
                return null;

            var root = new GameObject("Weak Spot");
            WeakSpotView view = root.AddComponent<WeakSpotView>();
            view.look = look;
            view.team = LookColours.ForAbility(theme, abilityId, openerTeam, LookFamily.Team);
            view.flash = theme.weakSpotColor;
            view.body = marked;
            view.side = side;
            view.endsAt = endsAt;
            view.startedAt = Time.time;
            view.block = new MaterialPropertyBlock();
            CapsuleCollider capsule = marked.GetComponent<CapsuleCollider>();
            view.feetBelowRoot = capsule != null ? AbilityVisualGeometry.RootAboveFeet(capsule.center.y, capsule.height, marked.lossyScale.y) : 0f;

            view.BuildWedge(degrees);
            if (look.missileHull != null && look.missileTeamParts != null)
            {
                Transform stuck = new GameObject("Stuck Missile").transform;
                stuck.SetParent(root.transform, false);
                stuck.localPosition = new Vector3(0f, StuckHeight, StuckMetres);
                stuck.localRotation = Quaternion.Euler(14f, 180f, 0f); // nose down into the body
                GuidedMissileModel.Build(stuck, look, view.team, look.missileLength * StuckLengthShare, new List<Renderer>(), new List<Renderer>());
            }
            view.LateUpdate();
            // A wedge round someone in the fog gives nobody away; the marked player always sees his own.
            VisibleWhenSeen.AttachToCaster(root, markedView);

            if (look.missileStickSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.missileStickSound, marked.position);
            return view;
        }

        private void BuildWedge(float degrees)
        {
            wedge = new GameObject("Wedge").transform;
            wedge.SetParent(transform, false);
            float inner = look.weakSpotInnerMetres, outer = Mathf.Max(inner + 0.1f, look.weakSpotOuterMetres);
            var vertices = new Vector3[(ArcSegments + 1) * 2];
            var colours = new Color[vertices.Length];
            var triangles = new int[ArcSegments * 6];
            for (int i = 0; i <= ArcSegments; i++)
            {
                float yaw = Mathf.Lerp(-degrees * 0.5f, degrees * 0.5f, i / (float)ArcSegments);
                vertices[i * 2] = AbilityVisualGeometry.CirclePoint(inner, yaw);
                vertices[i * 2 + 1] = AbilityVisualGeometry.CirclePoint(outer, yaw);
                colours[i * 2] = colours[i * 2 + 1] = Color.white;
                if (i == ArcSegments)
                    break;
                int v = i * 2, t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 3;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }
            mesh = new Mesh { name = "Weak Spot Wedge", hideFlags = HideFlags.DontSave, vertices = vertices, colors = colours, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            wedge.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            fill = wedge.gameObject.AddComponent<MeshRenderer>();
            fill.sharedMaterial = look.fxAlpha;
            fill.shadowCastingMode = ShadowCastingMode.Off;
            fill.receiveShadows = false;

            var edgeObject = new GameObject("Edge");
            edgeObject.transform.SetParent(wedge, false);
            edgeObject.transform.localPosition = Vector3.up * 0.01f;
            edgeObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // its own XY is the floor
            edge = edgeObject.AddComponent<LineRenderer>();
            edge.sharedMaterial = look.fxAlpha;
            edge.alignment = LineAlignment.TransformZ;
            edge.useWorldSpace = false;
            edge.loop = true;
            edge.widthMultiplier = look.linkMarkWidth;
            edge.shadowCastingMode = ShadowCastingMode.Off;
            edge.receiveShadows = false;
            edge.positionCount = vertices.Length;
            for (int i = 0; i <= ArcSegments; i++)
            {
                Vector3 far = vertices[i * 2 + 1], near = vertices[(ArcSegments - i) * 2];
                edge.SetPosition(i, new Vector3(far.x, far.z, 0f));
                edge.SetPosition(ArcSegments + 1 + i, new Vector3(near.x, near.z, 0f));
            }
            VisualTint.SetLineColor(edge, Color.white);
        }

        public void Flash() => flashUntil = Time.time + look.weakSpotFlashSeconds;

        public void End() => Destroy(gameObject);

        private void LateUpdate()
        {
            if (body == null)
            {
                Destroy(gameObject);
                return;
            }
            // His place, never his turning: the side is fixed in the world.
            Vector3 at = body.position;
            transform.SetPositionAndRotation(new Vector3(at.x, at.y - feetBelowRoot + FloorGap, at.z), Quaternion.Euler(0f, side, 0f));

            float opening = Mathf.Clamp01((Time.time - startedAt) / OpenSeconds);
            wedge.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Mathf.SmoothStep(0f, 1f, opening));
            float left = endsAt - Time.time;
            float alpha = opening * (left < BlinkFromSeconds && Mathf.Repeat(left * BlinksPerSecond, 1f) > 0.6f ? 0.25f : 1f);
            bool flashing = Time.time < flashUntil;
            float glow = look.weakSpotGlow * (flashing ? 1.6f : 1f);
            Color colour = TowerLookRules.GlowKeepingHue(flashing ? flash : team, glow);
            block.Clear();
            block.SetColor(BaseColorId, VisualTint.WithAlpha(colour, alpha * (flashing ? 0.9f : look.weakSpotFill)));
            fill.SetPropertyBlock(block);
            block.SetColor(BaseColorId, VisualTint.WithAlpha(TowerLookRules.GlowKeepingHue(flash, glow), alpha));
            edge.SetPropertyBlock(block);
        }

        private void OnDestroy()
        {
            if (mesh != null)
                Destroy(mesh);
        }
    }
}
