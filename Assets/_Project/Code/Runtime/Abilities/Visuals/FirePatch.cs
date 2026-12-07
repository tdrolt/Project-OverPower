using System.Collections.Generic;
using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// One patch of Firebob's fire on the floor - a piece of his trail or his whole flame wall - built from the Arena Look's Firebob
    /// Flames (the Rocket's burning ground) and pooled: lit on Take, it stops catching so its last flames have burnt out by the end of
    /// its time, then goes back to the pool. Visual only; what the fire does lives on FireTrailAbility and FlameWall.
    /// Shown like the Rocket's burning ground: my team's always, an enemy's while any of it is seen or it reaches my team.
    /// </summary>
    public sealed class FirePatch : MonoBehaviour
    {
        private static readonly Stack<FirePatch> Free = new Stack<FirePatch>();

        private ParticleSystem flames;
        private float douseAt;
        private float returnAt;
        private bool burning;

        /// <summary>A lit patch for <paramref name="seconds"/> at <paramref name="position"/>, its local X along <paramref name="along"/>;
        /// null without the Arena Look's Firebob Flames. <paramref name="length"/> 0 = a round patch of <paramref name="radius"/>, else a strip
        /// that long and <paramref name="radius"/> * 2 wide.</summary>
        public static FirePatch Take(UiTheme theme, int abilityId, int team, Vector3 position, Vector3 along, float radius, float length,
                                     float density, float seconds)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.firebobFlames == null)
                return null;

            FirePatch patch = null;
            while (Free.Count > 0 && patch == null)
                patch = Free.Pop(); // a scene change destroys pooled patches: skip them
            if (patch == null)
            {
                ParticleSystem copy = Instantiate(look.firebobFlames);
                copy.name = "Firebob Fire";
                patch = copy.gameObject.AddComponent<FirePatch>();
                patch.flames = copy;
            }

            along.y = 0f;
            Quaternion facing = along.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(Vector3.Cross(along.normalized, Vector3.up), Vector3.up) : Quaternion.identity;
            patch.transform.SetPositionAndRotation(position, facing);
            patch.gameObject.SetActive(true);

            FlameLook.FireColours colours = FlameLook.Colours(theme, FlameLook.Edge(theme, abilityId), team);
            if (length > 0f)
                FlameLook.ApplyStrip(patch.flames, length, radius * 2f, colours, look, density);
            else
                FlameLook.ApplyPatch(patch.flames, radius, colours, look, density);
            patch.flames.Clear(true);
            patch.flames.Play(true);

            float reach = length > 0f ? Mathf.Max(radius, length * 0.5f) : radius;
            if (TeamSight.Local != null)
            {
                if (!patch.TryGetComponent(out VisibleWhenSeen gate))
                    gate = patch.gameObject.AddComponent<VisibleWhenSeen>();
                gate.ForceVisible = TeamSight.Local.IsFriendlyTeam(team);
                gate.SetSeenRadius(reach, true);
                gate.RefreshRenderers();
                gate.Apply();
            }

            patch.douseAt = Time.time + FlameLook.FloorBurnsOutAt(seconds, patch.flames);
            patch.returnAt = Time.time + seconds;
            patch.burning = true;
            return patch;
        }

        /// <summary>Puts the fire out now (the thing that lit it went early): its flames stop catching and it goes back soon after.</summary>
        public void Douse()
        {
            if (!gameObject.activeSelf)
                return;
            douseAt = Mathf.Min(douseAt, Time.time);
            returnAt = Mathf.Min(returnAt, Time.time + DouseFadeSeconds);
        }

        // Not a look number: how long the flames already alight take to burn out once doused.
        private const float DouseFadeSeconds = 0.6f;

        private void Update()
        {
            if (burning && Time.time >= douseAt)
            {
                burning = false;
                flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            if (Time.time >= returnAt)
                Release();
        }

        private void Release()
        {
            burning = false;
            flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
            Free.Push(this);
        }
    }
}
