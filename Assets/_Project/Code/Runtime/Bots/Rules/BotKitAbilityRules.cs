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

        /// <summary>Firebob's Fuse: enough enemies around him, or one held or slowed right on him; never while he is too hurt to see it go off.</summary>
        public static bool Fuse(int enemiesWithin, int needed, bool closeEnemyHeldOrSlowed, float health01, float minHealth) =>
            health01 > minHealth && (enemiesWithin >= needed || closeEnemyHeldOrSlowed);

        /// <summary>Bruno's Portal hop along his way (he must stand on the first pad a moment to travel): backing off with an enemy near but
        /// not closer than safeMetres, or a long walk with nobody around.</summary>
        public static bool PortalHop(bool retreating, float nearestEnemyMetres, float enemyMetres, float safeMetres, bool quiet, bool fighting,
            float goalMetres, float travelMetres) =>
            (retreating && nearestEnemyMetres <= enemyMetres && nearestEnemyMetres > safeMetres) || (!fighting && quiet && goalMetres >= travelMetres);

        /// <summary>Bruno's Motion Sight: an enemy seen near him lately that he has no line to now (it went behind walls).</summary>
        public static bool MotionSight(float secondsSinceEnemyNear, float withinSeconds, bool enemyInLineNow) =>
            secondsSinceEnemyNear <= withinSeconds && !enemyInLineNow;

        /// <summary>Bruno's Cover as a bank wall: a target known but out of his line, between minMetres and reachFraction of his gun's range;
        /// or, hurt in a fight, to block a chaser no closer than hurtMinMetres.</summary>
        public static bool CoverUse(bool targetKnown, bool lineOpen, float distance, float gunRange, float minMetres, float reachFraction,
            bool inFight, float health01, float coverHealth, float hurtMinMetres) =>
            targetKnown && ((!lineOpen && distance >= minMetres && distance <= gunRange * reachFraction)
                            || (inFight && health01 < coverHealth && distance >= hurtMinMetres));

        /// <summary>Charlie's Scout drone over the zone he goes for: far enough, and nobody seen there lately.</summary>
        public static bool ScoutDrone(bool hasObjective, bool hasTarget, float objectiveMetres, float minMetres, float secondsSinceEnemyThere, float quietSeconds) =>
            hasObjective && !hasTarget && objectiveMetres >= minMetres && secondsSinceEnemyThere >= quietSeconds;

        /// <summary>Charlie's Sonic Pulse: an enemy right on him.</summary>
        public static bool Pulse(float nearestEnemyMetres, float pulseMetres) => nearestEnemyMetres <= pulseMetres;

        /// <summary>Charlie's Sky beam: a fresh beam on a target in reach (meter full); a burning one steered back onto it every so often.</summary>
        public static bool SkyBeam(bool hasTarget, float distance, float maxMetres, bool meterFull, bool burning, float secondsSinceSteer, float steerSeconds) =>
            hasTarget && distance <= maxMetres && (meterFull || (burning && secondsSinceSteer >= steerSeconds));

        /// <summary>Charlie's guided missile: at a seen target with an open way for it, not so close that it would hit before the bot steers it.</summary>
        public static bool Missile(bool targetSeen, float distance, float minMetres, float maxMetres, bool openWay) =>
            targetSeen && openWay && distance >= minMetres && distance <= maxMetres;

        /// <summary>How far a bot turns its fighting spot round a marked enemy, in degrees, toward the side its team's shots do more through: straight
        /// there when it is near, at most maxDegrees at a time when it is not. awayBearing is the enemy-to-bot side.</summary>
        public static float WeakSideTurn(float awayBearing, float weakSide, float maxDegrees) =>
            Mathf.Clamp(Mathf.DeltaAngle(awayBearing, weakSide), -maxDegrees, maxDegrees);

        /// <summary>An enemy missile worth a bot's shots: seen, in its open line, near, and flying its way (offDegrees is how far off it the missile
        /// points).</summary>
        public static bool ShootsMissile(bool seen, bool openLine, float distance, float maxMetres, float offDegrees, float withinDegrees) =>
            seen && openLine && distance <= maxMetres && offDegrees <= withinDegrees;

        /// <summary>Marcel's Link: a seen target in reach that his marker can reach in a clear line.</summary>
        public static bool Link(bool targetSeen, float distance, float maxMetres, bool clearLine) => targetSeen && clearLine && distance <= maxMetres;

        /// <summary>The wall spot for Marcel's second Link marker when there is no second enemy: of the wall hits found around the target, the
        /// nearest to the target that he has a clear line to, within reach of him, and more than minDegrees off his line to the target (so the
        /// marker misses the target's body). False with none: no Link.</summary>
        public static bool SecondLinkWall(Vector3 self, Vector3 target, System.Collections.Generic.IReadOnlyList<(Vector3 point, bool clear)> hits,
            float minDegrees, float reach, out Vector3 at)
        {
            at = default;
            Vector3 toTarget = target - self; toTarget.y = 0f;
            float best = float.MaxValue;
            for (int i = 0; i < hits.Count; i++)
            {
                var (point, clear) = hits[i];
                Vector3 toPoint = point - self; toPoint.y = 0f;
                if (!clear || toPoint.magnitude > reach || Vector3.Angle(toTarget, toPoint) <= minDegrees) continue;
                Vector3 fromTarget = point - target; fromTarget.y = 0f;
                float d = fromTarget.magnitude;
                if (d < best) { best = d; at = point; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Marcel's Second Chance, armed while he is healthy and under real threat right now: hit in the last moment, and two or more
        /// enemies in his fight range, or one close, or a fast loss of health. Out in the open with plenty of health he first steps out of
        /// the shooter's line (exposed), so he comes back somewhere safe, unless two enemies are on him.</summary>
        public static bool SecondChance(float health01, float minHealth, bool hitJustNow, int enemiesInFightRange, float nearestMetres,
            float closeMetres, float healthLostLately, float fastLoss, bool exposed, float waitHealth)
        {
            if (health01 < minHealth || !hitJustNow) return false;
            bool threat = enemiesInFightRange >= 2 || nearestMetres <= closeMetres || healthLostLately >= fastLoss;
            if (!threat) return false;
            // Two enemies on him take him below the cast line too fast to wait for a step out of line.
            return !exposed || health01 < waitHealth || healthLostLately >= fastLoss || enemiesInFightRange >= 2;
        }

        /// <summary>Marcel's Blink as a long-range kit's escape: hurt and either shot by someone who has a line to him or with an enemy close.</summary>
        public static bool BlinkEscape(float health01, float blinkHealth, bool hitByOneWithLine, float nearestMetres, float closeMetres) =>
            health01 < blinkHealth && (hitByOneWithLine || nearestMetres <= closeMetres);

        /// <summary>Which Blink landing to take: of the candidates that are standable and out of the attacker's line, the one nearest the spot
        /// he wants to be (his team or zone); -1 with none (no Blink).</summary>
        public static int BlinkPick(System.Collections.Generic.IReadOnlyList<(Vector3 at, bool standable, bool hidden)> candidates, Vector3 prefer)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                var (at, standable, hidden) = candidates[i];
                if (!standable || !hidden) continue;
                Vector3 off = at - prefer; off.y = 0f;
                if (off.magnitude < bestDistance) { bestDistance = off.magnitude; best = i; }
            }
            return best;
        }

        /// <summary>Silviu's Fence: right after his Hook pulled someone in, or an enemy in his line close by and below half health.</summary>
        public static bool SilviuFence(bool hookLandedJustNow, int enemiesInLineWithinFence, bool closeEnemyHurt) =>
            hookLandedJustNow || (enemiesInLineWithinFence >= 1 && closeEnemyHurt);

        /// <summary>Marcel's Shield: hurt in a fight.</summary>
        public static bool Shield(bool inFight, float health01, float shieldHealth) => inFight && health01 <= shieldHealth;

        /// <summary>Tommy's Air totem: a target near enough to shoot with him.</summary>
        public static bool AirTotem(bool hasTarget, float distance, float maxMetres) => hasTarget && distance <= maxMetres;

        /// <summary>Tommy's element (Tudor): Earth when he is pushed or defends a zone, Fire for close quarters, Water when he helps from the
        /// back line (a teammate nearer the target than he is) or trades with a ranged kit; None out of a fight or with no line to the target.</summary>
        public static BotTotemChoice Totem(bool pushedOrDefending, bool hasTarget, float targetDistance, float closeMetres, float maxMetres,
            bool lineOpen, bool backLine, bool rangedTarget)
        {
            if (!hasTarget || !lineOpen || targetDistance > maxMetres) return BotTotemChoice.None;
            if (pushedOrDefending) return BotTotemChoice.Earth;
            if (targetDistance <= closeMetres) return BotTotemChoice.Fire;
            return backLine || rangedTarget ? BotTotemChoice.Water : BotTotemChoice.None;
        }

        /// <summary>Tommy's burst, judged where it goes off (his totem): Fire and Earth with the target within reach of the totem, Water with
        /// a teammate within reach of it in a fight.</summary>
        public static bool TotemBurst(bool hasTotem, BotTotemChoice element, float targetToTotemMetres, bool inFight, int teammatesNearTotem, float reachMetres)
        {
            if (!hasTotem || !inFight) return false;
            if (element == BotTotemChoice.Water) return teammatesNearTotem >= 1;
            return targetToTotemMetres <= reachMetres;
        }
    }
}
