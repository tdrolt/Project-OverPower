using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using Overpower.Weapons;
using Photon.Pun;
using UnityEngine;
using UnityEngine.Rendering;

namespace Overpower.Abilities
{
    /// <summary>
    /// The element over Tobias's gun, on every screen: while he shuffles it steps through the shapes with a tick (everyone near hears
    /// it), stops with a click on the element he keeps, and while his element totem is out and he stands within its range it shows the
    /// element his shot has. Nothing shows otherwise. Shown while he is shown (VisibleWhenSeen follows him).
    /// </summary>
    public sealed class ElementGlyphView : MonoBehaviour
    {
        private const float PopSeconds = 0.18f;
        private const float PopScale = 1.45f;

        private ElementTotemAbility source;
        private WeaponFiring weapon;
        private ArenaLook look;
        private MaterialPropertyBlock block;
        private LineRenderer halo;
        private LineRenderer shape;
        private VisibleWhenSeen gate;
        private PhotonView body;
        private TotemElement shown = TotemElement.None;
        private ShufflePhase lastPhase = ShufflePhase.Idle;
        private float changedAt = float.NegativeInfinity;
        private float rootAboveFeet;

        public static ElementGlyphView Create(ElementTotemAbility source, WeaponFiring weapon, PhotonView body, UiTheme theme)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (source == null || weapon == null || look == null || look.fxAlpha == null)
                return null;

            var go = new GameObject("Element Glyph");
            go.transform.SetParent(weapon.transform, false);
            ElementGlyphView view = go.AddComponent<ElementGlyphView>();
            view.source = source;
            view.weapon = weapon;
            view.body = body;
            view.look = look;
            view.block = new MaterialPropertyBlock();
            view.halo = TotemLook.Line("Halo", go.transform, look, look.totemLineWidth * 2.4f, LineAlignment.TransformZ);
            view.shape = TotemLook.Line("Shape", go.transform, look, look.totemLineWidth * 0.8f, LineAlignment.TransformZ);
            view.halo.enabled = false;
            view.shape.enabled = false;
            view.gate = VisibleWhenSeen.AttachToCaster(go, body);
            CapsuleCollider capsule = weapon.GetComponent<CapsuleCollider>();
            view.rootAboveFeet = capsule != null
                ? AbilityVisualGeometry.RootAboveFeet(capsule.center.y, capsule.height, weapon.transform.lossyScale.y)
                : 0f;
            return view;
        }

        private void LateUpdate()
        {
            if (source == null || weapon == null)
            {
                Destroy(gameObject);
                return;
            }

            ShufflePhase phase = source.Phase;
            TotemElement element = phase != ShufflePhase.Idle ? source.ShowingElement : weapon.ShotElement;
            bool alive = weapon.isActiveAndEnabled;
            if (!alive)
                element = TotemElement.None;
            if (element != shown)
            {
                if (element != TotemElement.None)
                {
                    changedAt = Time.time;
                    TotemLook.Shape(halo, element, look.elementGlyphSize);
                    TotemLook.Shape(shape, element, look.elementGlyphSize);
                    Color colour = TotemLook.ColourOf(look, element);
                    TotemLook.Tint(halo, block, VisualTint.WithAlpha(colour, 0.35f), look.totemGlow);
                    TotemLook.Tint(shape, block, colour, look.totemGlow);
                    if (phase == ShufflePhase.Shuffling && lastPhase == ShufflePhase.Shuffling)
                        Play(look.shuffleTickSound);
                }
                shown = element;
            }
            if (phase == ShufflePhase.Chosen && lastPhase == ShufflePhase.Shuffling)
            {
                changedAt = Time.time;
                Play(look.shuffleStopSound);
            }
            lastPhase = phase;

            if (gate == null)
                gate = VisibleWhenSeen.AttachToCaster(gameObject, body);
            bool on = shown != TotemElement.None && (gate == null || gate.Shown);
            halo.enabled = on;
            shape.enabled = on;
            if (!on)
                return;

            // Flat on the floor just ahead of his gun, its top toward the top of the screen: from the top-down camera it never sits under
            // the nameplate over his head.
            Vector3 ahead = weapon.transform.forward;
            ahead.y = 0f;
            Vector3 feet = weapon.transform.position + Vector3.up * (look.elementGlyphHeight - rootAboveFeet);
            transform.position = feet + ahead.normalized * look.elementGlyphForward;
            Camera cam = Camera.main;
            Vector3 screenUp = cam != null ? Vector3.ProjectOnPlane(cam.transform.up, Vector3.up) : Vector3.forward;
            transform.rotation = Quaternion.LookRotation(Vector3.down, screenUp.sqrMagnitude > 0.0001f ? screenUp : Vector3.forward);
            float pop = Mathf.Clamp01((Time.time - changedAt) / PopSeconds);
            transform.localScale = Vector3.one * Mathf.Lerp(PopScale, 1f, pop);
        }

        private void Play(AudioClip clip)
        {
            if (clip != null && AudioManager.Instance != null && (gate == null || gate.Shown))
                AudioManager.Instance.Play3D(clip, transform.position);
        }
    }
}
