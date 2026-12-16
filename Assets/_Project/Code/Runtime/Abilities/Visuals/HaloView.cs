using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The glowing halo over Missile Marcel while his Second Chance is armed: a ring floating over his head in his team's colour, pulsing,
    /// fading out over its last second. Every client draws its own from the cast; enemies see it where they see him (an enemy shot's rule,
    /// TeamSight.ShotShownAt), so it never gives him away through the fog. It follows the body and goes when its time is up or the ability
    /// takes it away.
    /// </summary>
    public sealed class HaloView : MonoBehaviour
    {
        private const int Segments = 36; // reads round at the game camera's distance; not a look number
        private const float PulseHz = 1.5f;
        private const float FadeSeconds = 1f;

        private Transform body;
        private LineRenderer ring;
        private Color colour;
        private float height;
        private float startedAt;
        private float seconds;
        private int team;

        public static HaloView Create(Transform body, UiTheme theme, int abilityId, int team, float seconds, float diameter, float height, float width)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.fxAlpha == null || body == null || seconds <= 0f)
                return null;
            var go = new GameObject("Second Chance Halo");
            HaloView view = go.AddComponent<HaloView>();
            view.body = body;
            view.height = height;
            view.seconds = seconds;
            view.startedAt = Time.time;
            view.team = team;
            view.colour = Color.Lerp(LookColours.ForAbility(theme, abilityId, team, LookFamily.Team), Color.white, 0.25f);
            view.ring = go.AddComponent<LineRenderer>();
            view.ring.sharedMaterial = look.fxAlpha;
            view.ring.useWorldSpace = false;
            view.ring.loop = true;
            view.ring.positionCount = Segments;
            view.ring.widthMultiplier = width;
            view.ring.shadowCastingMode = ShadowCastingMode.Off;
            view.ring.receiveShadows = false;
            for (int i = 0; i < Segments; i++)
            {
                float a = i * Mathf.PI * 2f / Segments;
                view.ring.SetPosition(i, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (diameter * 0.5f));
            }
            view.LateUpdate();
            return view;
        }

        private void LateUpdate()
        {
            float age = Time.time - startedAt;
            if (body == null || age >= seconds)
            {
                Destroy(gameObject);
                return;
            }
            transform.SetPositionAndRotation(body.position + Vector3.up * height, Quaternion.identity);
            float pulse = 0.75f + 0.25f * Mathf.Sin(age * PulseHz * Mathf.PI * 2f);
            float fade = Mathf.Clamp01((seconds - age) / FadeSeconds);
            Color c = new Color(colour.r * (1f + pulse), colour.g * (1f + pulse), colour.b * (1f + pulse), colour.a * fade);
            ring.startColor = ring.endColor = c;
            ring.enabled = TeamSight.ShotShownAt(team, body.position);
        }
    }
}
