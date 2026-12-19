using System.Collections.Generic;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// What a guided missile looks and sounds like on this client: the model, its flame and trail, the engine, a small bar once it has been hit, and
    /// how it goes. The object itself always sits where the maths says it is (bullets hit that); only the model under it eases, so a steer that
    /// corrects another player's missile never makes it jump.
    /// </summary>
    public sealed class GuidedMissileView : MonoBehaviour
    {
        private const float EaseSeconds = 0.1f;
        private const float HitFlashSeconds = 0.08f;
        private const float SputterBelow = 0.4f;    // under this share of its hull the flame coughs
        private const float BarWidth = 1.3f, BarThickness = 0.16f, BarAbove = 1.1f;
        private const float FillNearer = -0.08f; // toward the camera, so the fill is drawn over its back

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private UiTheme theme;
        private ArenaLook look;
        private Color team;
        private Transform model;
        private ParticleSystem flame;
        private TrailRenderer trail;
        private GameObject bar;
        private LineRenderer barFill;
        private readonly List<Renderer> hullParts = new List<Renderer>();
        private readonly List<Renderer> teamParts = new List<Renderer>();
        private MaterialPropertyBlock block;
        private float hitAt = float.NegativeInfinity;
        private bool flashing;
        private float hull01 = 1f;
        private Vector3 offset;
        private float turnOffset;

        /// <summary>Adds the look to a missile. A theme without an Arena Look draws nothing; the missile still flies, sees and sticks.</summary>
        public static GuidedMissileView Create(GameObject missile, UiTheme theme, int abilityId, int ownerTeam, bool launchedNow)
        {
            GuidedMissileView view = missile.AddComponent<GuidedMissileView>();
            view.look = theme != null ? theme.arenaLook : null;
            if (view.look == null || view.look.fxAlpha == null || view.look.missileHull == null || view.look.missileTeamParts == null)
            {
                view.look = null;
                return view;
            }
            view.theme = theme;
            view.team = LookColours.ForAbility(theme, abilityId, ownerTeam, LookFamily.Team);
            view.block = new MaterialPropertyBlock();
            view.BuildModel(ownerTeam);
            view.BuildBar();
            view.StartSounds(launchedNow);
            return view;
        }

        private void BuildModel(int ownerTeam)
        {
            model = new GameObject("Model").transform;
            model.SetParent(transform, false);
            GuidedMissileModel.Build(model, look, team, look.missileLength, hullParts, teamParts);
            float tail = -look.missileLength * 0.5f;
            flame = RocketFlame.Create(model, new Vector3(0f, 0f, tail - 0.1f), theme, look, ownerTeam, look.missileFlameSize);

            var trailObject = new GameObject("Trail");
            trailObject.transform.SetParent(model, false);
            trailObject.transform.localPosition = new Vector3(0f, 0f, tail);
            trail = trailObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = theme.trailMaterial;
            trail.time = look.missileTrailSeconds;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.widthMultiplier = look.missileTrailWidth;
            trail.minVertexDistance = 0.1f;
            trail.startColor = team;
            trail.endColor = VisualTint.WithAlpha(team, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
        }

        // Shown and hidden as an object, never by its renderers' switch: the fog gate remembers that switch from when it was attached.
        private void BuildBar()
        {
            bar = new GameObject("Hull Bar");
            bar.transform.SetParent(transform, false);
            BarLine("Back", BarThickness + 0.08f, new Color(0.05f, 0.06f, 0.08f, 0.85f), 0f, 0.05f);
            barFill = BarLine("Fill", BarThickness, TowerLookRules.GlowKeepingHue(team, 1.3f), FillNearer, 0f);
            bar.SetActive(false);
        }

        private LineRenderer BarLine(string name, float width, Color colour, float nearer, float extra)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bar.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = look.fxAlpha;
            line.alignment = LineAlignment.View;
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.positionCount = 2;
            line.SetPosition(0, new Vector3(-BarWidth * 0.5f - extra, 0f, nearer));
            line.SetPosition(1, new Vector3(BarWidth * 0.5f + extra, 0f, nearer));
            VisualTint.SetLineColor(line, Color.white);
            block.Clear();
            block.SetColor(BaseColorId, colour);
            line.SetPropertyBlock(block);
            return line;
        }

        private void StartSounds(bool launchedNow)
        {
            AudioManager audio = AudioManager.Instance;
            if (audio == null)
                return;
            if (launchedNow && look.missileLaunchSound != null)
                audio.Play3D(look.missileLaunchSound, transform.position);
            if (look.missileFlightSound == null || audio.AudioPrefab == null)
                return;
            AudioSource engine = Instantiate(audio.AudioPrefab, transform).GetComponent<AudioSource>(); // goes with the missile
            engine.transform.localPosition = Vector3.zero;
            engine.clip = look.missileFlightSound;
            engine.pitch = look.missileFlightPitch;
            engine.loop = true;
            engine.Play();
        }

        /// <summary>The missile was just moved by a steer from `from` to where it is now: the model starts from where it was drawn.</summary>
        public void EaseFrom(Vector3 from, float heading)
        {
            offset += from - transform.position;
            turnOffset += Mathf.DeltaAngle(transform.eulerAngles.y, heading);
        }

        public void ShowHit() => hitAt = Time.time;

        public void ShowHull(float share)
        {
            if (Mathf.Approximately(share, hull01))
                return;
            hull01 = share;
            if (bar == null)
                return;
            bar.SetActive(share < 1f);
            barFill.SetPosition(1, new Vector3(BarWidth * (Mathf.Clamp01(share) - 0.5f), 0f, FillNearer));
        }

        private void LateUpdate()
        {
            if (look == null)
                return;
            float keep = Mathf.Exp(-Time.deltaTime / EaseSeconds);
            offset *= keep;
            turnOffset *= keep;
            model.SetPositionAndRotation(transform.position + offset, transform.rotation * Quaternion.Euler(0f, turnOffset, 0f));

            bool flashNow = Time.time - hitAt < HitFlashSeconds;
            if (flashNow != flashing)
            {
                flashing = flashNow;
                block.Clear();
                foreach (Renderer part in teamParts)
                    VisualTint.SetMeshColor(part, block, TowerLookRules.GlowKeepingHue(flashNow ? theme.flashWhiteColor : team, look.missileGlow));
            }

            ParticleSystem.EmissionModule emission = flame.emission;
            bool coughs = hull01 < SputterBelow && Mathf.PerlinNoise(Time.time * 11f, 0.5f) < 0.5f;
            emission.rateOverTime = coughs ? 0f : RocketFlame.PuffsPerSecond;

            if (bar.activeSelf && Camera.main != null)
            {
                // Level with the screen, over the missile from the camera's side.
                Transform view = Camera.main.transform;
                bar.transform.SetPositionAndRotation(model.position + view.up * BarAbove, view.rotation);
            }
        }

        /// <summary>The flight is over here: the ring and sound of how it went. Sticking has its own, on the weak spot.</summary>
        public void End(bool stuck, MissileEnd reason)
        {
            if (look == null)
                return;
            RocketFlame.LeaveBehind(flame);
            trail.transform.SetParent(null, true);
            trail.emitting = false;
            trail.autodestruct = true;
            if (stuck)
                return;
            bool shotDown = reason == MissileEnd.ShotDown;
            FuseFlash.Begin(transform.position - Vector3.up * 0.08f, look, team, look.missileBurstRadius * (shotDown ? 1f : 0.5f));
            if (shotDown)
                FuseFlash.Begin(transform.position, look, theme.flashWhiteColor, look.missileBurstRadius * 0.55f);
            AudioClip clip = shotDown ? look.missileShotDownSound : look.missileEndSound;
            if (clip != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(clip, transform.position);
        }
    }
}
