using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.Match;
using Overpower.Net;
using Overpower.Vision;

namespace Overpower.Abilities
{
    /// <summary>What one Motion Sight watch uses: the circle round its caster, the fade after a stop, what counts as moving, who sees it.</summary>
    public readonly struct MotionSightSettings
    {
        public readonly float Radius, FadeSeconds, MovingSpeed;
        public readonly bool SharedWithTeam;

        public MotionSightSettings(float radius, float fadeSeconds, float movingSpeed, bool sharedWithTeam)
        {
            Radius = radius;
            FadeSeconds = fadeSeconds;
            MovingSpeed = movingSpeed;
            SharedWithTeam = sharedWithTeam;
        }
    }

    /// <summary>
    /// Motion Sight's watch, for Larry's Motion Sight and while Bruno's Bounce Ray runs: every enemy within the radius of the caster (the
    /// circle moves with him) is outlined through walls and fog while it moves, for him and his team, fading after it stops; an outlined
    /// enemy reads a "seen" warning on their own screen. Runs on every client from the cast and measures movement from the positions that
    /// client sees (MotionSightRule), so nothing is sent beyond the cast. The owning ability starts it, ticks it every frame and stops it.
    /// </summary>
    public sealed class MotionSightTracker
    {
        private sealed class Tracked
        {
            public Vector3 lastPosition;
            public float lastMoved = float.NegativeInfinity;
            public MotionOutlineView outline;
        }

        private MotionSightSettings settings;
        private int casterTeam = -1;
        private bool viewerIsCaster;
        private bool localWasSeen;
        private Color colour = Color.white;
        private ArenaLook look;
        private LineRenderer reachRing;
        private readonly Dictionary<int, Tracked> tracked = new Dictionary<int, Tracked>();
        private readonly List<int> stale = new List<int>();

        // The local human's "seen" strength this frame (0..1), the strongest of every watch running on this client.
        private static float seenAlpha;
        private static int seenFrame = -1;

        /// <summary>0..1: how strongly an enemy's Motion Sight outlines the local human right now (their HUD warning). 0 when none does.</summary>
        public static float LocalSeenAlpha => seenFrame == Time.frameCount ? seenAlpha : 0f;

        public bool Running { get; private set; }

        /// <summary>Starts a watch for a caster of <paramref name="team"/>, outlining in <paramref name="outlineColour"/>.</summary>
        public void Begin(in MotionSightSettings watch, int team, bool viewerIsTheCaster, Color outlineColour, ArenaLook arenaLook)
        {
            Stop();
            settings = watch;
            casterTeam = team;
            viewerIsCaster = viewerIsTheCaster;
            colour = outlineColour;
            look = arenaLook;
            Running = true;
        }

        /// <summary>Larry himself always; his team when Shared With Team is on (the team being watched while spectating counts).</summary>
        public bool ViewerSharesSight()
        {
            if (viewerIsCaster)
                return true;
            if (!settings.SharedWithTeam)
                return false;
            if (TeamSight.Local != null)
                return TeamSight.Local.IsFriendlyTeam(casterTeam);
            return PhotonNetwork.LocalPlayer != null && Teams.TryGetTeam(PhotonNetwork.LocalPlayer, out int team) && team == casterTeam;
        }

        /// <summary>One frame of the watch round <paramref name="caster"/>.</summary>
        public void Tick(Vector3 caster, float now, float deltaTime)
        {
            if (!Running)
                return;
            bool viewerSees = ViewerSharesSight();
            UpdateReachRing(viewerSees, caster);
            foreach (int actor in tracked.Keys)
                stale.Add(actor);

            Photon.Realtime.Room room = PhotonNetwork.CurrentRoom;
            if (room != null)
            {
                foreach (KeyValuePair<int, Photon.Realtime.Player> pair in room.Players)
                {
                    PhotonView body = PlayerLookup.GetPhotonViewFor(pair.Key);
                    if (body == null || !Teams.TryGetPlayingTeam(pair.Value, out int team) || team == casterTeam)
                        continue;
                    stale.Remove(pair.Key);
                    TrackBody(pair.Key, body, caster, now, deltaTime, viewerSees);
                }
            }

            foreach (int actor in stale)
                Forget(actor);
            stale.Clear();
        }

        /// <summary>One enemy body this frame: is it moving inside the circle, how strong is its outline, who sees it.</summary>
        private void TrackBody(int actor, PhotonView body, Vector3 caster, float now, float deltaTime, bool viewerSees)
        {
            Vector3 position = body.transform.position;
            if (!tracked.TryGetValue(actor, out Tracked t))
            {
                t = new Tracked { lastPosition = position };
                tracked.Add(actor, t);
            }

            PlayerLifecycle life = body.GetComponent<PlayerLifecycle>();
            bool alive = life == null || life.IsAlive;
            bool inRange = alive && MotionSightRule.InRange(caster, position, settings.Radius);
            Vector3 step = position - t.lastPosition;
            float moved = new Vector2(step.x, step.z).magnitude;
            t.lastPosition = position;
            if (MotionSightRule.IsMoving(moved, deltaTime, settings.MovingSpeed))
            {
                if (inRange)
                    t.lastMoved = now;
            }

            float alpha = inRange ? MotionSightRule.OutlineAlpha(float.IsNegativeInfinity(t.lastMoved) ? -1f : now - t.lastMoved, settings.FadeSeconds) : 0f;

            if (viewerSees)
            {
                if (alpha > 0f)
                {
                    TeamSight.Local?.Reveal(body, deltaTime + 0.05f);
                    t.outline ??= MotionOutlineView.Create(body, look, colour);
                }
                t.outline?.SetAlpha(alpha);
            }

            if (BodyRole.IsLocalHuman(body))
                MarkLocalSeen(alpha, position);
        }

        /// <summary>The enemy's own screen: the strongest outline on them this frame, and one sound when it starts.</summary>
        private void MarkLocalSeen(float alpha, Vector3 at)
        {
            if (seenFrame != Time.frameCount)
            {
                seenFrame = Time.frameCount;
                seenAlpha = 0f;
            }
            seenAlpha = Mathf.Max(seenAlpha, alpha);

            bool seen = alpha >= 1f;
            if (seen && !localWasSeen && look != null && look.motionSeenSound != null && AudioManager.Instance != null)
                AudioManager.Instance.Play3D(look.motionSeenSound, at);
            localWasSeen = seen;
        }

        private void UpdateReachRing(bool viewerSees, Vector3 caster)
        {
            if (!viewerSees || look == null || look.fxAlpha == null)
                return;
            if (reachRing == null)
            {
                var go = new GameObject("Motion Sight Reach");
                reachRing = go.AddComponent<LineRenderer>();
                reachRing.useWorldSpace = false;
                reachRing.sharedMaterial = look.fxAlpha;
                reachRing.widthMultiplier = look.motionReachRingWidth;
                reachRing.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                reachRing.receiveShadows = false;
                VisualTint.FillFlatCircle(reachRing, settings.Radius, 96);
                VisualTint.LayFlat(reachRing);
                VisualTint.SetLineColor(reachRing, VisualTint.WithAlpha(colour, look.motionReachRingAlpha));
            }
            GroundSnap.TryFindGroundY(caster, out float groundY);
            reachRing.transform.position = new Vector3(caster.x, groundY + 0.05f, caster.z);
        }

        private void Forget(int actor)
        {
            if (tracked.TryGetValue(actor, out Tracked t) && t.outline != null)
                Object.Destroy(t.outline.gameObject);
            tracked.Remove(actor);
        }

        /// <summary>Ends the watch: every outline and the reach ring go.</summary>
        public void Stop()
        {
            Running = false;
            localWasSeen = false;
            foreach (Tracked t in tracked.Values)
                if (t.outline != null)
                    Object.Destroy(t.outline.gameObject);
            tracked.Clear();
            if (reachRing != null)
                Object.Destroy(reachRing.gameObject);
            reachRing = null;
        }
    }
}
