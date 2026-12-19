using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>One thing a beam's ray passed through: a player, a dummy, or a piece of level
    /// geometry. Built from a RaycastHit by the Hitscan component, so the rules below can be tested
    /// without a scene.</summary>
    public readonly struct BeamContact
    {
        /// <summary>Metres from the muzzle to where the ray touched this.</summary>
        public readonly float Distance;

        /// <summary>What has health here, or null when the ray touched level geometry.</summary>
        public readonly IDamageable Target;

        /// <summary>Where the ray touched it in the world - the hit point damage and impact
        /// effects are reported at.</summary>
        public readonly Vector3 Point;

        /// <summary>True when Target is a structure (IStructure, CoverWall today) rather than a
        /// combatant: it blocks a beam like a plain wall once it has taken the hit, regardless of
        /// Pierce's Max Targets (see BeamResolver.Resolve). Always false for a null Target. Set by
        /// Hitscan, the one place that knows whether Target implements IStructure.</summary>
        public readonly bool IsStructure;

        public BeamContact(float distance, IDamageable target, Vector3 point, bool isStructure = false)
        {
            Distance = distance;
            Target = target;
            Point = point;
            IsStructure = isStructure;
        }
    }

    /// <summary>What one beam did: who it struck, in order, and where it visibly ended.</summary>
    public sealed class BeamResult
    {
        /// <summary>Every target the beam deals damage to, nearest first, each exactly once.</summary>
        public IReadOnlyList<BeamContact> Struck { get; }

        /// <summary>How far the beam reaches, in metres - to the wall that stopped it, to the last
        /// target it was allowed to strike, or its full range. The beam effect is drawn this long.</summary>
        public float Length { get; }

        /// <summary>True when a wall ended the beam rather than range or the pierce limit.</summary>
        public bool StoppedOnGeometry { get; }

        /// <summary>True when the beam struck at least one target - what the laser's heat refund
        /// asks. Touching a wall does not count as connecting.</summary>
        public bool Connected => Struck.Count > 0;

        public BeamResult(IReadOnlyList<BeamContact> struck, float length, bool stoppedOnGeometry)
        {
            Struck = struck;
            Length = length;
            StoppedOnGeometry = stoppedOnGeometry;
        }
    }

    /// <summary>
    /// The rules of an instant beam in one place: given everything a ray passed through, which things
    /// take damage and where the beam ends. A beam learns this all at once from one physics query that
    /// reports hits in no particular order, so the ordering, the "each target once" rule and the
    /// stopping rules are applied explicitly here; getting one wrong is invisible in play (a beam that
    /// skips the nearer player, or double-damages a player with two hitboxes).
    ///
    /// Walls are not special-cased for the through-walls laser: that leaf never asks Physics about
    /// the Building layer (see IgnoreWalls), so no wall ever arrives. A STRUCTURE
    /// (BeamContact.IsStructure, CoverWall) IS special-cased: it is an IDamageable, so without the
    /// check below Pierce with Max Targets -1 would carry the beam through it to whoever stands
    /// behind, contradicting Pierce's "never lets a beam through a WALL".
    /// </summary>
    public static class BeamResolver
    {
        /// <summary>Max Targets value meaning "pierce everything in range". Any negative number
        /// reads the same way.</summary>
        public const int Unlimited = -1;

        /// <param name="contacts">Everything the ray passed through, in any order. Not modified.</param>
        /// <param name="maxRange">How far the beam reaches when nothing stops it.</param>
        /// <param name="maxTargets">How many targets it may strike before stopping. Negative is
        /// unlimited; 0 is read as 1, so a typo cannot make a weapon that can never hit anyone.</param>
        /// <param name="shooterActorNumber">Who fired, so the beam passes through its own shooter.</param>
        /// <param name="shooterTeamId">The shooter's team, so it passes through teammates. -1 means
        /// unknown, and then nobody counts as a teammate.</param>
        /// <param name="wallsToPass">How many walls the beam goes through before one stops it (Larry's through-walls shot: 1).</param>
        public static BeamResult Resolve(IReadOnlyList<BeamContact> contacts, float maxRange,
                                         int maxTargets, int shooterActorNumber, int shooterTeamId, int wallsToPass = 0)
        {
            var struck = new List<BeamContact>();
            float length = Walk(contacts, maxRange, maxTargets, shooterActorNumber, shooterTeamId, wallsToPass, struck, out bool stoppedOnGeometry);
            return new BeamResult(struck, length, stoppedOnGeometry);
        }

        /// <summary>Only how far that beam reaches (Resolve's Length), allocating nothing: a warning line asks every frame.</summary>
        public static float Reach(IReadOnlyList<BeamContact> contacts, float maxRange,
                                  int maxTargets, int shooterActorNumber, int shooterTeamId, int wallsToPass = 0) =>
            Walk(contacts, maxRange, maxTargets, shooterActorNumber, shooterTeamId, wallsToPass, null, out _);

        private static readonly List<BeamContact> Ordered = new List<BeamContact>();
        private static readonly HashSet<IDamageable> AlreadyStruck = new HashSet<IDamageable>();

        /// <param name="struck">Filled with what takes damage; null when only the length is wanted.</param>
        private static float Walk(IReadOnlyList<BeamContact> contacts, float maxRange, int maxTargets, int shooterActorNumber, int shooterTeamId,
                                  int wallsToPass, List<BeamContact> struck, out bool stoppedOnGeometry)
        {
            Ordered.Clear();
            AlreadyStruck.Clear();
            for (int i = 0; i < contacts.Count; i++)
            {
                int at = Ordered.Count;
                while (at > 0 && Ordered[at - 1].Distance > contacts[i].Distance)
                    at--;
                Ordered.Insert(at, contacts[i]);
            }

            stoppedOnGeometry = false;
            int cap = maxTargets < 0 ? int.MaxValue : Mathf.Max(1, maxTargets);

            for (int i = 0; i < Ordered.Count; i++)
            {
                BeamContact contact = Ordered[i];
                if (contact.Distance > maxRange)
                    break; // Sorted, so everything after this is out of range too.

                if (contact.Target == null)
                {
                    if (wallsToPass > 0)
                    {
                        wallsToPass--;
                        continue;
                    }
                    stoppedOnGeometry = true;
                    return contact.Distance;
                }

                if (PassesThrough(contact.Target, shooterActorNumber, shooterTeamId))
                    continue;

                // A second collider of someone already struck: skipped, and it costs no pierce.
                if (!AlreadyStruck.Add(contact.Target))
                    continue;

                struck?.Add(contact);

                // A structure takes its hit, then stops the beam right there - it does not spend a
                // pierce and does not care what Max Targets says, the same way hitting a wall
                // (Target == null, above) is never subject to either. StoppedOnGeometry is false
                // here (not true, like the wall case) only to avoid Hitscan.Fire drawing a second,
                // redundant impact VFX on top of the one the Struck loop already plays for this hit.
                if (contact.IsStructure || AlreadyStruck.Count >= cap)
                    return contact.Distance;
            }

            return Mathf.Max(0f, maxRange);
        }

        /// <summary>
        /// The shooter, a teammate, or a corpse: the beam carries on as if they were not there,
        /// neither damaged nor a shield, and without using up a pierce. Self and teammate is
        /// FriendlyFire.IsSelfOrTeammate, shared with ProjectileMotor.FliesThrough and
        /// ExplodeOnImpact.IsFriendly, so a laser cannot do what a bullet is forbidden to. The corpse
        /// check is this class's own: a dead player is already off the hit layers, but a dead practice
        /// dummy keeps its collider while it waits to reset, and a beam that could not pierce past it
        /// would cost something where a projectile stopping on it costs nothing.
        /// </summary>
        private static bool PassesThrough(IDamageable target, int shooterActorNumber, int shooterTeamId)
        {
            if (!target.IsAlive)
                return true;

            return FriendlyFire.IsSelfOrTeammate(shooterActorNumber, target.ActorNumber,
                                                  shooterTeamId, target.TeamId);
        }
    }
}
