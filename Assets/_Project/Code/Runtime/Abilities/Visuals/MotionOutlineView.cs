using Overpower.Arena;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Motion Sight's outline round one moving enemy: a capsule of rim-only hologram glass in Larry's team colour hugging the body,
    /// drawn with the depth test off so it shows through walls (and, being transparent, over the fog). Parented to the body so it
    /// follows it; MotionSightAbility sets its strength every frame and destroys it when the window ends. Visual only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotionOutlineView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int RimId = Shader.PropertyToID("_Rim");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int ScanDensityId = Shader.PropertyToID("_ScanDensity");
        private static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        private static Mesh capsuleMesh;

        private MeshRenderer shell;
        private Material glass;
        private Color colour;
        private float intensity;
        private float shownAlpha = -1f;

        /// <summary>Builds a hidden outline round <paramref name="body"/>; null without the Arena Look's hologram material.</summary>
        public static MotionOutlineView Create(PhotonView body, ArenaLook look, Color colour)
        {
            if (body == null || look == null || look.hologram == null)
                return null;

            var go = new GameObject("Motion Sight Outline");
            go.transform.SetParent(body.transform, false);
            CapsuleCollider capsule = body.GetComponent<CapsuleCollider>();
            float height = capsule != null ? capsule.height : 2f;
            float radius = capsule != null ? capsule.radius : 0.5f;
            go.transform.localPosition = capsule != null ? capsule.center : Vector3.up;
            // The built-in capsule is 2 m tall and 1 m across.
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f) * look.motionOutlineScale;

            go.AddComponent<MeshFilter>().sharedMesh = CapsuleMesh();
            MotionOutlineView view = go.AddComponent<MotionOutlineView>();
            view.shell = go.AddComponent<MeshRenderer>();
            view.glass = new Material(look.hologram) { name = "Motion Sight Outline (instance)" };
            RespawnBubbleLook.Dress(view.glass, look, colour, body.OwnerActorNr);
            view.glass.SetFloat(RimId, look.motionOutlineRim);
            view.glass.SetFloat(ScanDensityId, 0f);
            view.glass.SetFloat(ZTestId, (float)CompareFunction.Always);
            view.glass.renderQueue = (int)RenderQueue.Transparent + 10; // after the walls and the other glass, so nothing paints over it
            view.shell.sharedMaterial = view.glass;
            view.shell.shadowCastingMode = ShadowCastingMode.Off;
            view.shell.receiveShadows = false;
            view.shell.enabled = false;
            view.colour = colour;
            view.intensity = look.motionOutlineIntensity;
            return view;
        }

        /// <summary>0 hides it; 1 is the full outline (moving), in between while it fades after a stop.</summary>
        public void SetAlpha(float alpha)
        {
            if (Mathf.Approximately(alpha, shownAlpha))
                return;
            shownAlpha = alpha;
            shell.enabled = alpha > 0f;
            glass.SetColor(BaseColorId, new Color(colour.r, colour.g, colour.b, alpha));
            glass.SetFloat(IntensityId, intensity);
        }

        private void OnDestroy()
        {
            if (glass != null)
                Destroy(glass);
        }

        private static Mesh CapsuleMesh()
        {
            if (capsuleMesh != null)
                return capsuleMesh;
            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsuleMesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(primitive); // at once: its collider must not stand in the arena for a frame
            return capsuleMesh;
        }
    }
}
