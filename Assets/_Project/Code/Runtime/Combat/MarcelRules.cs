using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>
    /// Missile Marcel's guided rocket (card B7): the further it has flown the faster, stronger and wider it is, up to Max Bonus at the end
    /// of its flight; one more press turns it to the cursor and adds the redirect's points at once, never above Max Bonus. While a rocket
    /// waits to be turned the next press turns it, if it is within Redirect Range of him; after the turn (or once it has gone off) the next
    /// press fires again.
    /// </summary>
    public static class GuidedRocketRule
    {
        /// <summary>The charge fraction a redirect travels with in the fire RPC: no weapon charges below 0, so it cannot be a shot.</summary>
        public const float RedirectMarker = -1f;

        // A turn onto a cursor this close still flies this far, so the motor has a step to take. Not a design number.
        private const float ShortestLeg = 0.05f;

        public enum Press { Fire, Redirect, Nothing }

        public static bool IsRedirect(float chargeFraction) => chargeFraction < 0f;

        /// <summary>The bonus as a fraction (0.5 = +50%): grows evenly with the metres flown over the whole flight, the redirect's points on top
        /// once turned, never above <paramref name="maxBonus"/>.</summary>
        public static float Bonus(float flownMetres, float flightMetres, float maxBonus, bool redirected, float redirectBonus)
        {
            if (maxBonus <= 0f)
                return 0f;
            float share = flightMetres > 0f ? Mathf.Clamp01(flownMetres / flightMetres) : 1f;
            float bonus = maxBonus * share + (redirected ? Mathf.Max(0f, redirectBonus) : 0f);
            return Mathf.Min(maxBonus, bonus);
        }

        /// <summary>What speed, damage and blast radius are multiplied by at this bonus.</summary>
        public static float Scale(float bonus) => 1f + Mathf.Max(0f, bonus);

        /// <summary>What the damage is multiplied by at this bonus: the same share of its own top (maxDamageBonus below 0 = the same top).</summary>
        public static float DamageScale(float bonus, float maxBonus, float maxDamageBonus)
        {
            if (maxDamageBonus < 0f || maxBonus <= 0f)
                return Scale(bonus);
            return 1f + Mathf.Clamp01(Mathf.Max(0f, bonus) / maxBonus) * maxDamageBonus;
        }

        /// <summary>A press while his last rocket still waits to be turned turns it if it is within reach, and does nothing if it is not (he
        /// fires again once it has gone off); any other press fires.</summary>
        public static Press OnPress(bool rocketWaiting, bool rocketInReach) =>
            !rocketWaiting ? Press.Fire : rocketInReach ? Press.Redirect : Press.Nothing;

        /// <summary>Whether his rocket is close enough to turn: within <paramref name="range"/> of him on the floor plane; 0 = any distance.</summary>
        public static bool InRedirectReach(Vector3 rocket, Vector3 him, float range) =>
            range <= 0f || new Vector2(rocket.x - him.x, rocket.z - him.z).sqrMagnitude <= range * range;

        /// <summary>Whether his last rocket still waits to be turned, on his own machine: sent and not turned, and either still flying here or,
        /// before its copy has come back from the server, sent less than <paramref name="echoTimeout"/> ago (a lost echo frees the gun).</summary>
        public static bool Waiting(bool sentNotTurned, bool copySeen, bool copyAlive, float secondsSinceSent, float echoTimeout) =>
            sentNotTurned && (copySeen ? copyAlive : secondsSinceSent < echoTimeout);

        /// <summary>The metres a rocket that has just left his turning reach may still fly: what it had left, but at most beyondMetres;
        /// -1 = no limit (no reach or no limit set).</summary>
        public static float MetresLeftOutsideReach(float metresLeft, float reach, float beyondMetres) =>
            reach <= 0f || beyondMetres <= 0f ? -1f : Mathf.Min(Mathf.Max(0f, metresLeft), beyondMetres);

        /// <summary>How far the turned rocket flies: to the cursor, flat, at most a whole flight.</summary>
        public static float LegMetres(Vector3 from, Vector3 cursor, float flightMetres)
        {
            Vector3 flat = cursor - from;
            flat.y = 0f;
            return Mathf.Clamp(flat.magnitude, ShortestLeg, Mathf.Max(ShortestLeg, flightMetres));
        }

        /// <summary>The turned rocket's heading: flat toward the cursor; the old heading when the cursor sits on the rocket.</summary>
        public static Vector3 LegDirection(Vector3 from, Vector3 cursor, Vector3 heading)
        {
            Vector3 flat = cursor - from;
            flat.y = 0f;
            return flat.sqrMagnitude > ShortestLeg * ShortestLeg ? flat.normalized : heading;
        }

        /// <summary>Whether a blast leaves this target unhurt: teammates always; the shooter himself only when his blast does not hurt him.</summary>
        public static bool BlastSpares(int shooterActor, int targetActor, int shooterTeam, int targetTeam, bool hurtsShooter)
        {
            if (targetActor == shooterActor)
                return !hurtsShooter;
            return FriendlyFire.IsSelfOrTeammate(shooterActor, targetActor, shooterTeam, targetTeam);
        }
    }

    /// <summary>
    /// Missile Marcel's Link (card B7): two marker shots; if both land, the two marked things are pulled together and stunned. Two players
    /// meet in the middle; a player and a wall: the player goes to the wall; two walls do nothing. The second shot must come within the
    /// window; the cooldown starts at the second shot or when the window runs out.
    /// </summary>
    public static class LinkRule
    {
        public enum Pair { Nothing, TwoPlayers, PlayerToWall }

        /// <summary>What two marks make: <paramref name="samePlayer"/> is one body marked twice, which links nothing.</summary>
        public static Pair Resolve(bool firstIsPlayer, bool secondIsPlayer, bool samePlayer)
        {
            if (firstIsPlayer && secondIsPlayer)
                return samePlayer ? Pair.Nothing : Pair.TwoPlayers;
            if (firstIsPlayer || secondIsPlayer)
                return Pair.PlayerToWall;
            return Pair.Nothing;
        }

        /// <summary>An ally (or himself) is never marked: the shot flies through. A wall always can be.</summary>
        public static bool CanMark(bool isPlayer, bool selfOrTeammate) => !isPlayer || !selfOrTeammate;

        /// <summary>A player's mark holds while that player lives; a wall's always does.</summary>
        public static bool MarkHolds(bool isPlayer, bool alive) => !isPlayer || alive;

        /// <summary>The two marks are close enough to link (flat distance).</summary>
        public static bool InReach(Vector3 first, Vector3 second, float maxApart)
        {
            Vector3 flat = second - first;
            flat.y = 0f;
            return flat.magnitude <= maxApart;
        }

        /// <summary>The second shot can still be fired.</summary>
        public static bool SecondShotOpen(float secondsSinceFirst, float windowSeconds) => secondsSinceFirst < windowSeconds;

        /// <summary>The cooldown starts: at the second shot, or when the window runs out without one.</summary>
        public static bool CooldownStarts(bool secondShotFired, float secondsSinceFirst, float windowSeconds) =>
            secondShotFired || secondsSinceFirst >= windowSeconds;

        /// <summary>How long the link stuns: the players' stun when two players meet, the wall stun for one pulled to a wall, none otherwise.</summary>
        public static float StunSeconds(Pair pair, float playersStun, float wallStun)
        {
            switch (pair)
            {
                case Pair.TwoPlayers: return playersStun;
                case Pair.PlayerToWall: return wallStun;
                default: return 0f;
            }
        }

        /// <summary>Whole seconds shown on a mark's countdown, from its end on the server clock (wrap-safe).</summary>
        public static int CountdownShown(int endMs, int nowMs)
        {
            int left = unchecked(endMs - nowMs);
            return left <= 0 ? 0 : Mathf.CeilToInt(left / 1000f);
        }
    }
}
