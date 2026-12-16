using UnityEngine;

namespace Overpower.Bots
{
    /// <summary>The element Totem Tommy's bot places from his picker.</summary>
    public enum BotTotemChoice { None, Fire, Earth, Water }

    /// <summary>
    /// When a kit bot uses each kit ability that the three old builds did not have (theirs stay in BotAbilityRules: Zip, Cover,
    /// Sprint, Heal Zone, Scope, Blink, Fence). One rule per ability; the brain gathers the inputs and presses the key.
    /// </summary>
    public static class BotKitAbilityRules
    {
        /// <summary>Silviu's Hook: a target in a clear line between min and max, while healthy enough to want the fight.</summary>
        public static bool Hook(bool hasTarget, float distance, float minMetres, float maxMetres, bool clearLine, float health01, float minHealth) =>
            hasTarget && clearLine && distance >= minMetres && distance <= maxMetres && health01 >= minHealth;

        /// <summary>Herbert's Dome on himself: hurt in a fight, or an enemy right on him.</summary>
        public static bool Dome(bool inFight, float health01, float domeHealth, float nearestEnemyMetres, float enemyMetres) =>
            (inFight && health01 <= domeHealth) || nearestEnemyMetres <= enemyMetres;

        /// <summary>Larry's Trap: an enemy closing in on him.</summary>
        public static bool Trap(float nearestEnemyMetres, float trapMetres) => nearestEnemyMetres <= trapMetres;

        /// <summary>Larry's Lance (he cannot move while it charges): a target in reach that his team has watched a while.</summary>
        public static bool Lance(bool hasTarget, float distance, float maxMetres, float secondsInSight, float minSeen) =>
            hasTarget && distance <= maxMetres && secondsInSight >= minSeen;

        /// <summary>Firebob's Flame wall: thrown at a target close enough to cross it.</summary>
        public static bool FlameWall(bool hasTarget, float distance, float maxMetres) => hasTarget && distance <= maxMetres;

        /// <summary>Firebob's Fire trail: to catch a target just out of his range, to back off from an enemy near, or for a long walk
        /// with nobody around.</summary>
        public static bool FireTrail(bool hasTarget, float targetDistance, float fightMax, float trailMetres, bool retreating, float nearestEnemyMetres,
            bool quiet, float goalMetres) =>
            (hasTarget && targetDistance > fightMax && targetDistance <= trailMetres)
            || (retreating && nearestEnemyMetres <= trailMetres)
            || (!hasTarget && quiet && goalMetres >= trailMetres);

        /// <summary>Firebob's Fuse: enough enemies around him.</summary>
        public static bool Fuse(int enemiesWithin, int needed) => enemiesWithin >= needed;

        /// <summary>Bruno's Portal hop along his way: backing off with an enemy near, or a long walk with nobody around.</summary>
        public static bool PortalHop(bool retreating, float nearestEnemyMetres, float enemyMetres, bool quiet, bool fighting, float goalMetres, float travelMetres) =>
            (retreating && nearestEnemyMetres <= enemyMetres) || (!fighting && quiet && goalMetres >= travelMetres);

        /// <summary>Bruno's Motion Sight: an enemy seen near him lately.</summary>
        public static bool MotionSight(float secondsSinceEnemyNear, float withinSeconds) => secondsSinceEnemyNear <= withinSeconds;

        /// <summary>Charlie's Scout drone over the zone he goes for: far enough, and nobody seen there lately.</summary>
        public static bool ScoutDrone(bool hasObjective, bool hasTarget, float objectiveMetres, float minMetres, float secondsSinceEnemyThere, float quietSeconds) =>
            hasObjective && !hasTarget && objectiveMetres >= minMetres && secondsSinceEnemyThere >= quietSeconds;

        /// <summary>Charlie's Sonic Pulse: an enemy right on him.</summary>
        public static bool Pulse(float nearestEnemyMetres, float pulseMetres) => nearestEnemyMetres <= pulseMetres;

        /// <summary>Charlie's Sky beam: a fresh beam on a target in reach (meter full); a burning one steered back onto it every so often.</summary>
        public static bool SkyBeam(bool hasTarget, float distance, float maxMetres, bool meterFull, bool burning, float secondsSinceSteer, float steerSeconds) =>
            hasTarget && distance <= maxMetres && (meterFull || (burning && secondsSinceSteer >= steerSeconds));

        /// <summary>Marcel's Link: a seen target in reach.</summary>
        public static bool Link(bool targetSeen, float distance, float maxMetres) => targetSeen && distance <= maxMetres;

        /// <summary>Where Marcel's second Link marker goes: at a second enemy he sees, else just past the first along the same line (toward
        /// whatever wall is behind it).</summary>
        public static Vector3 SecondLinkPoint(Vector3 self, Vector3 first, bool hasSecond, Vector3 second, float pastMetres)
        {
            if (hasSecond) return second;
            Vector3 along = first - self;
            along.y = 0f;
            if (along.sqrMagnitude < 0.0001f) return first;
            return first + along.normalized * pastMetres;
        }

        /// <summary>Marcel's Second Chance: armed as a fight starts while he is healthy, so a death in it brings him back strong.</summary>
        public static bool SecondChance(bool inFight, float health01, float minHealth) => inFight && health01 >= minHealth;

        /// <summary>Marcel's Shield: hurt in a fight.</summary>
        public static bool Shield(bool inFight, float health01, float shieldHealth) => inFight && health01 <= shieldHealth;

        /// <summary>Tommy's Air totem: a target near enough to shoot with him.</summary>
        public static bool AirTotem(bool hasTarget, float distance, float maxMetres) => hasTarget && distance <= maxMetres;

        /// <summary>Tommy's element (Tudor): Earth when he is pushed or defends a zone, Fire for close quarters, Water when he helps from the
        /// back line or trades with a ranged kit; None out of a fight.</summary>
        public static BotTotemChoice Totem(bool pushedOrDefending, bool hasTarget, float targetDistance, float closeMetres, float maxMetres)
        {
            if (!hasTarget || targetDistance > maxMetres) return BotTotemChoice.None;
            if (pushedOrDefending) return BotTotemChoice.Earth;
            return targetDistance <= closeMetres ? BotTotemChoice.Fire : BotTotemChoice.Water;
        }

        /// <summary>Tommy's burst: in a fight near his totem's reach.</summary>
        public static bool TotemBurst(bool hasTarget, float distance, float maxMetres) => hasTarget && distance <= maxMetres;
    }
}
