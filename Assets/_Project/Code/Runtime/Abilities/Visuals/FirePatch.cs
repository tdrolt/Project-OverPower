using System.Collections.Generic;
using Overpower.Arena;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// One patch of fire on the floor - a piece of Firebob's trail, his whole flame wall, his Fuse's fire, Tobias' totem fire or one of
    /// his Fire pillars - built from the Arena Look's Firebob Flames (the Rocket's burning ground) with the soft light it throws round
    /// itself (FireGlow), and pooled by kind: lit on Take, it stops catching so its last flames have burnt out by the end of its time,
    /// then goes back to the pool. Visual only; what the fire does lives on the ability that lit it.
    /// Shown like the Rocket's burning ground: my team's always, an enemy's while any of it is seen or it reaches my team.
    /// </summary>
    public sealed class FirePatch : MonoBehaviour
    {
        /// <summary>A round patch of the burning ground's flames, a piece of Firebob's low trail fire, or (any strip) pillars of flame.</summary>
        public enum Kind { Ground, Trail, Pillars }

        private static readonly Dictionary<Kind, Stack<FirePatch>> Free = new Dictionary<Kind, Stack<FirePatch>>();

        private ParticleSystem flames;
        private ParticleSystem[] systems;
        private float[] rates;
        private ParticleSystem.MinMaxCurve baseSize;
        private FireGlow glow;
        private Kind kind;
        private float douseAt;
        private float returnAt;
        private bool burning;
        private float litRadius;
        private float shownRadius;
        private float spreadTo;
        private float spreadSeconds;
        private Vector2 glowSize;

        /// <summary>A lit patch for <paramref name="seconds"/> at <paramref name="position"/>, its local X along <paramref name="along"/>;
        /// null without the Arena Look's Firebob Flames. <paramref name="length"/> 0 = a round patch of <paramref name="radius"/> (the
        /// trail's low fire for <paramref name="kind"/> Trail), else pillars of flame standing along a strip that long.</summary>
        public static FirePatch Take(UiTheme theme, int abilityId, int team, Vector3 position, Vector3 along, float radius, float length,
                                     float density, float seconds, Kind kind = Kind.Ground)
        {
            ArenaLook look = theme != null ? theme.arenaLook : null;
            if (look == null || look.firebobFlames == null)
                return null;
            if (length > 0f)
                kind = Kind.Pillars;

            FirePatch patch = null;
            if (Free.TryGetValue(kind, out Stack<FirePatch> free))
                while (free.Count > 0 && patch == null)
                    patch = free.Pop(); // a scene change destroys pooled patches: skip them
            if (patch == null)
            {
                ParticleSystem copy = Instantiate(look.firebobFlames);
                copy.name = "Firebob Fire";
                patch = copy.gameObject.AddComponent<FirePatch>();
                patch.flames = copy;
                patch.kind = kind;
                patch.systems = copy.GetComponentsInChildren<ParticleSystem>(true);
                patch.rates = new float[patch.systems.Length];
                patch.baseSize = copy.main.startSize;
                patch.glow = FireGlow.Attach(copy.transform, look);
            }

            along.y = 0f;
            Quaternion facing = along.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(Vector3.Cross(along.normalized, Vector3.up), Vector3.up) : Quaternion.identity;
            patch.transform.SetPositionAndRotation(position, facing);
            patch.gameObject.SetActive(true);

            FlameLook.FireColours colours = FlameLook.Colours(theme, FlameLook.Edge(theme, abilityId), team);
            ParticleSystem.MainModule main = patch.flames.main;
            main.startSize = kind == Kind.Trail ? Scaled(patch.baseSize, look.fireTrailFlameScale) : patch.baseSize;
            if (kind == Kind.Pillars)
                FlameLook.ApplyPillars(patch.flames, length, colours, look, density);
            else
                FlameLook.ApplyPatch(patch.flames, radius, colours, look, density);
            for (int i = 0; i < patch.systems.Length; i++)
            {
                patch.rates[i] = patch.systems[i].emission.rateOverTime.constant;
                ParticleSystem.ShapeModule shape = patch.systems[i].shape;
                shape.scale = Vector3.one;
            }
            patch.flames.Clear(true);
            patch.flames.Play(true);

            float burnsOut = FlameLook.FloorBurnsOutAt(seconds, patch.flames);
            patch.douseAt = Time.time + burnsOut;
            patch.returnAt = Time.time + seconds;
            patch.burning = true;
            patch.litRadius = patch.shownRadius = patch.spreadTo = radius;
            patch.spreadSeconds = look.fireTrailSpreadSeconds;
            float reach = look.fireGlowReach;
            patch.glowSize = kind == Kind.Pillars ? new Vector2(length + 2f * radius * reach, 2f * radius * reach) : Vector2.one * (2f * radius * reach);
            if (patch.glow != null)
                patch.glow.Light(patch.glowSize, colours.Body.Evaluate(0.25f), look, Time.time + burnsOut, seconds - burnsOut);

            float seen = length > 0f ? Mathf.Max(radius, length * 0.5f) : radius;
            if (TeamSight.Local != null)
            {
                if (!patch.TryGetComponent(out VisibleWhenSeen gate))
                    gate = patch.gameObject.AddComponent<VisibleWhenSeen>();
                gate.ForceVisible = TeamSight.Local.IsFriendlyTeam(team);
                gate.SetSeenRadius(seen, true);
                gate.RefreshRenderers();
                gate.Apply();
            }
            return patch;
        }

        private static ParticleSystem.MinMaxCurve Scaled(ParticleSystem.MinMaxCurve size, float scale) =>
            size.mode == ParticleSystemCurveMode.TwoConstants
                ? new ParticleSystem.MinMaxCurve(size.constantMin * scale, size.constantMax * scale)
                : new ParticleSystem.MinMaxCurve(size.constant * scale);

        /// <summary>Puts the fire out now (the thing that lit it went early): its flames stop catching and it goes back soon after.</summary>
        public void Douse()
        {
            if (!gameObject.activeSelf)
                return;
            douseAt = Mathf.Min(douseAt, Time.time);
            returnAt = Mathf.Min(returnAt, Time.time + DouseFadeSeconds);
            if (glow != null)
                glow.Douse(DouseFadeSeconds);
        }

        /// <summary>A round patch creeps out to <paramref name="radius"/> over the Arena Look's Fire Trail Spread Seconds: its flames, the
        /// ground they rise from and its light, with as many flames for each square metre as before.</summary>
        public void Spread(float radius)
        {
            if (!gameObject.activeSelf || kind == Kind.Pillars)
                return;
            spreadTo = Mathf.Max(spreadTo, radius);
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
            if (shownRadius < spreadTo)
                Grow();
            if (Time.time >= returnAt)
                Release();
        }

        private void Grow()
        {
            float step = spreadSeconds > 0f ? (spreadTo - litRadius) * Time.deltaTime / spreadSeconds : spreadTo;
            shownRadius = Mathf.Min(spreadTo, shownRadius + step);
            float k = shownRadius / Mathf.Max(0.01f, litRadius);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem.ShapeModule shape = systems[i].shape;
                shape.scale = new Vector3(k, k, 1f);
                ParticleSystem.EmissionModule emission = systems[i].emission;
                emission.rateOverTime = rates[i] * k * k;
            }
            if (glow != null)
                glow.Resize(glowSize * k);
        }

        private void Release()
        {
            burning = false;
            flames.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            gameObject.SetActive(false);
            if (!Free.TryGetValue(kind, out Stack<FirePatch> free))
                Free[kind] = free = new Stack<FirePatch>();
            free.Push(this);
        }
    }
}
