using System.Collections.Generic;
using System.Globalization;
using Overpower.Match;
using UnityEngine;

namespace Overpower.UI
{
    /// <summary>
    /// The minimap's maths, kept pure so it's tested: where a world point lands on the map, how the map turns with
    /// the camera, and the shapes of links.
    ///
    /// MAP SPACE is canvas units with (0, 0) at the map's centre, +x = world +X (east) and +y = world +Z (north): the
    /// baked image's own orientation. MinimapView turns the whole map by the camera's team yaw, so "up" on the map is
    /// "up" on screen, and turns labels and markers back so they stay upright.
    ///
    /// Why +yaw: Unity yaw turns clockwise seen from above, and a UI rotation turns counter-clockwise, so turning
    /// the image by the same number brings world direction "yaw" to the top.
    /// </summary>
    public static class MinimapLayout
    {
        /// <summary>Whether the bubbles drawn for one mode must be redrawn: the mode can arrive after the first recolour, and the spawn answer follows it.</summary>
        public static bool SpawnDrawingIsStale(bool drawnForDominion, bool dominionNow) => drawnForDominion != dominionNow;

        /// <summary>Whether the lines joining the zones are drawn: Conquest only; in Dominion they would mislead players who know Conquest's ways in.</summary>
        public static bool ShowsZoneLinks(bool dominion) => !dominion;

        /// <summary>A world point's map-space position. The baked image covers a square of worldSizeMetres centred on
        /// worldCentreXZ (world x, z), drawn mapSize canvas units across.</summary>
        public static Vector2 WorldToMap(Vector3 world, Vector2 worldCentreXZ, float worldSizeMetres, float mapSize)
        {
            if (worldSizeMetres <= 0f)
                return Vector2.zero;
            float scale = mapSize / worldSizeMetres;
            return new Vector2((world.x - worldCentreXZ.x) * scale, (world.z - worldCentreXZ.y) * scale);
        }

        /// <summary>WorldToMap backwards: the world point (at height y) under a map-space point - where a click on the map lands.</summary>
        public static Vector3 MapToWorld(Vector2 mapPoint, Vector2 worldCentreXZ, float worldSizeMetres, float mapSize, float y)
        {
            if (mapSize <= 0f)
                return new Vector3(worldCentreXZ.x, y, worldCentreXZ.y);
            float metresPerUnit = worldSizeMetres / mapSize;
            return new Vector3(worldCentreXZ.x + mapPoint.x * metresPerUnit, y, worldCentreXZ.y + mapPoint.y * metresPerUnit);
        }

        /// <summary>The picture's size in canvas units. The triangle arena's frame is a square of <paramref name="cornerSize"/>; a rectangular frame (a map
        /// that is much longer than it is wide) is the map's own shape with its LONGER side at cornerSize, so the map fills the frame and the scale is the same on
        /// both axes. The picture shows worldWidthMetres along X and worldDepthMetres along Z.</summary>
        public static Vector2 FrameSize(bool rectangular, float worldWidthMetres, float worldDepthMetres, float cornerSize)
        {
            if (!rectangular || worldWidthMetres <= 0f || worldDepthMetres <= 0f)
                return new Vector2(cornerSize, cornerSize);
            float longer = Mathf.Max(worldWidthMetres, worldDepthMetres);
            return new Vector2(cornerSize * worldWidthMetres / longer, cornerSize * worldDepthMetres / longer);
        }

        public static bool IsInsideBakedArea(Vector3 world, Vector2 worldCentreXZ, float worldSizeMetres)
        {
            float half = worldSizeMetres / 2f;
            return Mathf.Abs(world.x - worldCentreXZ.x) <= half && Mathf.Abs(world.z - worldCentreXZ.y) <= half;
        }

        /// <summary>The map's UI rotation (z degrees) for the camera's yaw.</summary>
        public static float MapRotationDegrees(float cameraYawDegrees) => cameraYawDegrees;

        /// <summary>The UI rotation that turns a label or progress ring inside the turned map back to upright.</summary>
        public static float UprightRotationDegrees(float cameraYawDegrees) => -cameraYawDegrees;

        /// <summary>Your marker's UI rotation inside the (turned) map for the way you face (Unity yaw). A marker drawn
        /// pointing up then points where you face on screen.</summary>
        public static float FacingRotationDegrees(float facingYawDegrees) => -facingYawDegrees;

        /// <summary>Where a map-space point ends up once the map is turned by the camera's yaw: what the player sees.</summary>
        public static Vector2 TurnWithCamera(Vector2 mapPoint, float cameraYawDegrees)
        {
            float radians = cameraYawDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(mapPoint.x * cos - mapPoint.y * sin, mapPoint.x * sin + mapPoint.y * cos);
        }

        /// <summary>A straight line drawn as a stretched image: its middle, length and UI rotation.</summary>
        public static (Vector2 Centre, float Length, float AngleDegrees) Segment(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            return ((from + to) / 2f, delta.magnitude, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        /// <summary>The point <paramref name="distanceFromEnd"/> back from <paramref name="to"/> toward
        /// <paramref name="from"/>: where an arrowhead sits so it touches the edge of the zone it points at.</summary>
        public static Vector2 PointBeforeEnd(Vector2 from, Vector2 to, float distanceFromEnd)
        {
            Vector2 delta = to - from;
            float length = delta.magnitude;
            if (length <= 0.0001f)
                return to;
            return to - delta / length * Mathf.Min(distanceFromEnd, length);
        }

        /// <summary>The triangular mask's circumradius (one vertex toward each capital): the smallest R such that every
        /// given point is inside the triangle, plus a margin. A point is inside when p . (-d_i) &lt;= R/2 for every
        /// vertex direction d_i: the edge OPPOSITE vertex i has OUTWARD normal -d_i (equilateral, guaranteed by
        /// ArenaSymmetry's 3-fold layout) and sits at the inradius R/2. Use -d_i, not +d_i (the normal of an ADJACENT
        /// edge, which roughly doubles R). R = 2 x (worst reach + margin): the margin goes onto the INRADIUS before
        /// doubling, so every side gets the full margin (not margin/2); 2 is the circumradius/inradius ratio.</summary>
        public static float TriangleCircumradius(IReadOnlyList<Vector2> points, IReadOnlyList<Vector2> vertexDirections, float marginMetres)
        {
            float worstReach = 0f;
            foreach (Vector2 rawDirection in vertexDirections)
            {
                Vector2 outwardNormal = -rawDirection.normalized;
                float reach = 0f;
                foreach (Vector2 p in points)
                {
                    float along = Vector2.Dot(p, outwardNormal);
                    if (along > reach) reach = along;
                }
                if (reach > worstReach) worstReach = reach;
            }
            return 2f * (worstReach + Mathf.Max(0f, marginMetres));
        }

        /// <summary>The bubble label for a tier, as in the GDD (I = capital ... IV = centre).</summary>
        public static string TierLabel(int tier) => tier switch
        {
            1 => "I",
            2 => "II",
            3 => "III",
            4 => "IV",
            _ => tier.ToString(CultureInfo.InvariantCulture),
        };

        /// <summary>Every adjacent pair of the given zones once, lowest id first, sorted: the lines the map draws.</summary>
        public static List<(int A, int B)> LinkPairs(TerritoryMap map, IEnumerable<int> zones)
        {
            var known = new HashSet<int>(zones);
            var sorted = new List<int>(known);
            sorted.Sort();
            var pairs = new List<(int A, int B)>();
            foreach (int a in sorted)
                foreach (int b in map.AdjacentTo(a))
                    if (b > a && known.Contains(b))
                        pairs.Add((a, b));
            return pairs;
        }
    }
}
