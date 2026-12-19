using System.Collections.Generic;
using Overpower.Arena;
using Overpower.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>The guided missile's shape, nose along +Z: a dark six-sided body with its nose, a band and four fins in Charlie's team colour. The
    /// flying missile and the one stuck in an enemy are the same model. The meshes are built once and shared.</summary>
    public static class GuidedMissileModel
    {
        private const int Sides = 6;
        // The model's proportions, as shares of its length.
        private const float Radius = 0.12f, NoseShare = 0.3f, FinShare = 0.28f, FinReach = 0.17f;

        private static Mesh prism, nose, fins;

        /// <summary>Builds the model under parent, centred on it. Returns the parts in the hull's dark metal and the parts in team colour.</summary>
        public static void Build(Transform parent, ArenaLook look, Color team, float length, List<Renderer> hullParts, List<Renderer> teamParts)
        {
            if (prism == null)
                prism = PrismMesh.Create(Sides, "Guided Missile Body");
            if (nose == null)
                nose = NoseMesh();
            if (fins == null)
                fins = FinMesh();

            float body = length * (1f - NoseShare);
            float back = -length * 0.5f;
            Quaternion lying = Quaternion.Euler(90f, 0f, 0f); // the prism stands along Y
            hullParts.Add(Part(parent, "Body", prism, look.missileHull, new Vector3(0f, 0f, back + body * 0.5f), lying,
                               new Vector3(length * Radius, body * 0.5f, length * Radius)));
            teamParts.Add(Part(parent, "Band", prism, look.missileTeamParts, new Vector3(0f, 0f, back + body * 0.72f), lying,
                               new Vector3(length * Radius * 1.12f, length * 0.045f, length * Radius * 1.12f)));
            teamParts.Add(Part(parent, "Nose", nose, look.missileTeamParts, new Vector3(0f, 0f, back + body), Quaternion.identity,
                               new Vector3(length * Radius, length * Radius, length * NoseShare)));
            teamParts.Add(Part(parent, "Fins", fins, look.missileTeamParts, new Vector3(0f, 0f, back), Quaternion.identity,
                               new Vector3(length * (Radius + FinReach), length * (Radius + FinReach), length * FinShare)));

            var block = new MaterialPropertyBlock();
            foreach (Renderer part in hullParts)
                VisualTint.SetMeshColor(part, block, HullColour);
            foreach (Renderer part in teamParts)
                VisualTint.SetMeshColor(part, block, TowerLookRules.GlowKeepingHue(team, look.missileGlow));
        }

        /// <summary>The hull's own grey: light enough to read over the dark floor.</summary>
        public static readonly Color HullColour = new Color(0.62f, 0.65f, 0.7f, 1f);

        private static Renderer Part(Transform parent, string name, Mesh mesh, Material material, Vector3 at, Quaternion turned, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turned;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // A six-sided cone of radius 1 from z = 0 to its tip at z = 1.
        private static Mesh NoseMesh()
        {
            var vertices = new Vector3[Sides * 3];
            var triangles = new int[Sides * 3];
            for (int i = 0; i < Sides; i++)
            {
                vertices[i * 3] = Rim(i);
                vertices[i * 3 + 1] = Vector3.forward;
                vertices[i * 3 + 2] = Rim(i + 1);
                for (int k = 0; k < 3; k++)
                    triangles[i * 3 + k] = i * 3 + k;
            }
            return Finish("Guided Missile Nose", vertices, triangles);
        }

        private static Vector3 Rim(int corner)
        {
            float radians = corner * 2f * Mathf.PI / Sides;
            return new Vector3(Mathf.Sin(radians), Mathf.Cos(radians), 0f);
        }

        // Four swept fins, reaching 1 out at z = 0 and running out on the body at z = 1; both faces, as they have no thickness.
        private static Mesh FinMesh()
        {
            const float Root = Radius / (Radius + FinReach);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Vector3 outward in new[] { Vector3.right, Vector3.up, Vector3.left, Vector3.down })
            {
                Vector3 a = outward * Root * 0.9f, b = outward + Vector3.back * 0.35f, c = outward + Vector3.forward * 0.1f,
                        d = outward * Root * 0.9f + Vector3.forward;
                foreach (bool front in new[] { true, false })
                {
                    int at = vertices.Count;
                    vertices.AddRange(new[] { a, b, c, d });
                    triangles.AddRange(front ? new[] { at, at + 1, at + 2, at, at + 2, at + 3 } : new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
                }
            }
            return Finish("Guided Missile Fins", vertices.ToArray(), triangles.ToArray());
        }

        private static Mesh Finish(string name, Vector3[] vertices, int[] triangles)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
