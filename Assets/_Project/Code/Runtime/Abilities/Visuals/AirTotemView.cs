using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// Tobias's air totem on every screen: a pale ring spinning on edge round a small core, edged in his team's colour, floating where
    /// its shots leave (AirTotemAbility.CurrentPoint) and bobbing a little, with a faint thread back to him and an arc under it that
    /// empties as its time runs out. It swells in when cast and shrinks away when it ends or he dies. Shown while he is shown.
    /// </summary>
    public sealed class AirTotemView : MonoBehaviour
    {
        private const int Segments = 32;
        private const float GrowSeconds = 0.18f;
        private const float BobPerSecond = 1.6f;
        private const float CoreShare = 0.32f;
        private const float ThreadAlpha = 0.28f;
        private const float RingTiltDegrees = 65f;

        private AirTotemAbility source;
        private Transform body;
        private WeaponFiring weapon;
        private ArenaLook look;
        private MaterialPropertyBlock block;
        private Transform ringPivot;
        private LineRenderer ring;
        private LineRenderer rim;
        private LineRenderer core;
        private LineRenderer lifeArc;
        private LineRenderer thread;
        private VisibleWhenSeen gate;
        private Color colour;
        private Color team;
        private float bornAt;
        private float lifeSeconds;
        private float endedAt = float.NegativeInfinity;

        public static AirTotemView Begin(AirTotemAbility source, Transform body, WeaponFiring weapon, PhotonView caster, UiTheme theme, int team)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (source == null || body == null || look == null || look.fxAlpha == null)
                return null;

            var go = new GameObject("Air Totem");
            AirTotemView view = go.AddComponent<AirTotemView>();
            view.source = source;
            view.body = body;
            view.weapon = weapon;
            view.look = look;
            view.block = new MaterialPropertyBlock();
            view.colour = look.airTotemColor;
            view.team = LookColours.Accent(team, theme, look.airTotemColor);
            view.bornAt = Time.time;
            view.lifeSeconds = Mathf.Max(0.01f, source.SecondsLeft);
            view.Build();
            view.gate = VisibleWhenSeen.AttachToCaster(go, caster);
            view.LateUpdate();
            if (look.airTotemSound != null && AudioManager.Instance != null && (view.gate == null || view.gate.Shown))
                AudioManager.Instance.Play3D(look.airTotemSound, go.transform.position);
            return view;
        }

        private void Build()
        {
            float r = look.airTotemSize * 0.5f;
            ringPivot = new GameObject("Spin").transform;
            ringPivot.SetParent(transform, false);
            ring = TotemLook.Line("Ring", ringPivot, look, look.totemLineWidth, LineAlignment.View);
            VisualTint.FillStandingCircle(ring, r, Segments);
            rim = TotemLook.Line("Team Rim", ringPivot, look, look.totemLineWidth * 0.45f, LineAlignment.View);
            VisualTint.FillStandingCircle(rim, r * 1.22f, Segments);
            // Tilted on its spin axis, so the turning ring reads as a gyroscope from the top-down camera.
            ring.transform.localRotation = Quaternion.Euler(RingTiltDegrees, 0f, 0f);
            rim.transform.localRotation = Quaternion.Euler(RingTiltDegrees, 0f, 0f);
            core = TotemLook.Line("Core", transform, look, look.totemLineWidth * 1.4f, LineAlignment.View);
            VisualTint.FillStandingCircle(core, r * CoreShare, Segments / 2);
            lifeArc = TotemLook.Line("Time Left", transform, look, look.totemLineWidth * 0.6f, LineAlignment.View);
            lifeArc.loop = false;
            thread = TotemLook.Line("Thread", transform, look, look.totemLineWidth * 0.35f, LineAlignment.View);
            thread.useWorldSpace = true;
            thread.positionCount = 2;
        }

        /// <summary>The totem is over (its time, his death, a new one): it shrinks away, then goes.</summary>
        public void End()
        {
            if (endedAt < 0f)
                endedAt = Time.time;
        }

        private void LateUpdate()
        {
            float now = Time.time;
            bool ending = endedAt >= 0f;
            if (source == null || body == null || (ending && now - endedAt >= GrowSeconds))
            {
                Destroy(gameObject);
                return;
            }

            float height = weapon != null ? weapon.MuzzlePosition.y : body.position.y + 1f;
            Vector3 at = source.CurrentPoint(height);
            transform.position = at + Vector3.up * (Mathf.Sin((now - bornAt) * BobPerSecond * Mathf.PI) * look.airTotemBob);
            ringPivot.localRotation = Quaternion.Euler(0f, (now - bornAt) * look.airTotemSpin, 0f);

            float grow = ending ? 1f - Mathf.Clamp01((now - endedAt) / GrowSeconds) : Mathf.Clamp01((now - bornAt) / GrowSeconds);
            transform.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, grow);

            TotemLook.Tint(ring, block, colour, look.totemGlow);
            TotemLook.Tint(rim, block, team, look.totemGlow);
            TotemLook.Tint(core, block, colour, look.totemGlow * 1.4f);
            TotemLook.Tint(thread, block, VisualTint.WithAlpha(colour, ThreadAlpha * grow), 1f);
            TotemLook.Tint(lifeArc, block, team, look.totemGlow);

            Vector3 hip = new Vector3(body.position.x, height, body.position.z);
            thread.SetPosition(0, hip);
            thread.SetPosition(1, transform.position);
            DrawLifeArc(ending ? 0f : Mathf.Clamp01(source.SecondsLeft / lifeSeconds));
        }

        private void DrawLifeArc(float share)
        {
            float r = look.airTotemSize * 0.5f * 1.45f;
            int points = Mathf.Max(2, Mathf.CeilToInt(Segments * share) + 1);
            lifeArc.positionCount = points;
            for (int i = 0; i < points; i++)
            {
                float a = Mathf.Deg2Rad * (90f - 360f * share * i / (points - 1));
                lifeArc.SetPosition(i, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
        }
    }
}
