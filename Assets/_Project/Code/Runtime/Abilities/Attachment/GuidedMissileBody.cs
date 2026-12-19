using System.Collections.Generic;
using Overpower.Arena;
using Overpower.Combat;
using Overpower.UI;
using Overpower.Vision;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// One guided missile on this client: what guns hit, where its team's extra sight looks from, and the object its look hangs on. Local to each
    /// client like a bullet (no PhotonView): GuidedMissileAbility moves every copy with the same maths. Its hull is judged on Charlie's machine
    /// alone; the others only flash and hear what is left with the next steer.
    /// </summary>
    public sealed class GuidedMissileBody : MonoBehaviour, IDamageable, IGunTarget
    {
        private static readonly List<GuidedMissileBody> live = new List<GuidedMissileBody>();

        private GuidedMissileAbility ability;
        private GuidedMissileView view;
        private SphereCollider shell;

        /// <summary>Every missile in the air on this client (the bots look for one coming at them).</summary>
        public static IReadOnlyList<GuidedMissileBody> Live => live;

        public int ActorNumber { get; private set; }
        public int TeamId { get; private set; }
        public bool IsAlive { get; private set; }
        public bool HasLocalAuthority => ability != null && ability.Driving;
        public float Heading => transform.eulerAngles.y;

        public static GuidedMissileBody Begin(GuidedMissileAbility ability, UiTheme theme, int abilityId, int ownerActor, int ownerTeam,
                                              MissileState at, float targetRadius, float sightShare, bool launchedNow)
        {
            GuidedMissileBody body = CreateShell(at, targetRadius, ownerActor, ownerTeam);
            body.ability = ability;
            body.view = GuidedMissileView.Create(body.gameObject, theme, abilityId, ownerTeam, launchedNow);
            VisibleWhenSeen.Attach(body.gameObject, ownerTeam); // after the look: it only gates the renderers it finds
            MissileSight.Track(body.transform, ownerTeam, sightShare);
            live.Add(body);
            return body;
        }

        /// <summary>The bare target: a sphere only weapon shots ask for. It collides with nothing, so it never pushes a player.</summary>
        internal static GuidedMissileBody CreateShell(MissileState at, float targetRadius, int ownerActor, int ownerTeam)
        {
            var go = new GameObject("Guided Missile");
            int layer = LayerMask.NameToLayer(ArenaLayers.MissileLayerName);
            if (layer >= 0)
                go.layer = layer;
            GuidedMissileBody body = go.AddComponent<GuidedMissileBody>();
            body.shell = go.AddComponent<SphereCollider>();
            body.shell.radius = targetRadius;
            body.shell.excludeLayers = ~0;
            body.ActorNumber = ownerActor;
            body.TeamId = ownerTeam;
            body.IsAlive = true;
            body.Place(at);
            return body;
        }

        public void Place(MissileState at) => transform.SetPositionAndRotation(at.Position, Quaternion.Euler(0f, at.Heading, 0f));

        /// <summary>Placed by a steer from its owner: the model eases over instead of jumping.</summary>
        public void Correct(MissileState to)
        {
            Vector3 from = transform.position;
            float heading = Heading;
            Place(to);
            if (view != null)
                view.EaseFrom(from, heading);
        }

        public void ShowHull(float share)
        {
            if (view != null)
                view.ShowHull(share);
        }

        public DamageResult ApplyDamage(in DamageInfo info)
        {
            if (!IsAlive || !ItemRules.IsWeaponHit(info.WeaponId, info.AbilityId, info.Source)
                || FriendlyFire.IsSelfOrTeammate(ActorNumber, info.SourceActorNumber, TeamId, info.SourceTeamId))
                return default;
            if (view != null)
                view.ShowHit();
            if (HasLocalAuthority)
                ability.TakeHullHit(info);
            return default;
        }

        /// <summary>Gone at once for guns and sight; the object itself goes at the end of the frame, because the shot that ended it still reads it.</summary>
        public void Finish(bool stuck, MissileEnd reason, bool quiet)
        {
            if (!IsAlive)
                return;
            IsAlive = false;
            if (shell != null)
                shell.enabled = false;
            MissileSight.Stop(transform);
            if (view != null && !quiet)
                view.End(stuck, reason);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            IsAlive = false;
            live.Remove(this);
            MissileSight.Stop(transform);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearOnPlay() => live.Clear();
    }
}
