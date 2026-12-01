using Overpower.Match;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Arena
{
    /// <summary>One zone as the floor sees it: its tower's centre on the ground, its live capture radius and its paint.</summary>
    public readonly struct ZoneBand
    {
        public readonly Vector2 Centre;
        public readonly float Radius;
        public readonly OwnerPaint Paint;
        /// <summary>The capture front (FloorTileRule.FrontOf): the team whose colour holds the inner part of the section, -1 for none.</summary>
        public readonly int FrontTeam;
        /// <summary>How much of the section's reach that colour holds, 0..1, from the tower outward.</summary>
        public readonly float Front01;
        /// <summary>Metres from the tower to the section's farthest floor tile; 0 while not measured.</summary>
        public readonly float Reach;

        public ZoneBand(Vector2 centre, float radius, OwnerPaint paint, int frontTeam = TerritoryMap.Neutral, float front01 = 0f, float reach = 0f)
        {
            Centre = centre;
            Radius = radius;
            Paint = paint;
            FrontTeam = frontTeam;
            Front01 = front01;
            Reach = reach;
        }
    }

    /// <summary>A zone's capture front in whole floor-tile steps, so the floor repaints only when a ring of tiles changes hands.</summary>
    public readonly struct SectionFront
    {
        /// <summary>-1: no capture or drain shows, the section is all its owner's.</summary>
        public readonly int Team;
        public readonly int Step;
        public readonly int Steps;

        public SectionFront(int team, int step, int steps)
        {
            Team = team;
            Step = step;
            Steps = steps;
        }

        public float Share => Steps > 0 ? (float)Step / Steps : 0f;
    }

    /// <summary>Plain: the arena's own look. Neutral: unlit lines in the tile's colour. Owned: lines glow in it, plus the fill.</summary>
    public enum TileState : byte { Plain, Neutral, Owned }

    public readonly struct TileLook
    {
        public readonly TileState State;
        public readonly Color Colour;
        /// <summary>0..1, owned tiles only: how much of the owner's colour fills the tile's middle.</summary>
        public readonly float Fill;
        /// <summary>A tile whose centre is past the arena's outline: the boundary wall standing on it shows its owner, the floor there
        /// draws plain, so no colour spills onto the ground outside the arena.</summary>
        public readonly bool WallsOnly;

        public TileLook(TileState state, Color colour, float fill, bool wallsOnly = false)
        {
            State = state;
            Colour = colour;
            Fill = fill;
            WallsOnly = wallsOnly;
        }

        public TileLook OnWallsOnly() => new TileLook(State, Colour, Fill, true);
    }

    /// <summary>Who reads a tile's owner: nobody (far outside the arena), the walls only (just past the outline), or floor and walls.</summary>
    public enum TileReach : byte { None, WallsOnly, FloorAndWalls }

    /// <summary>Which zone a floor tile shows and how: with whole sections every tile takes the zone whose tower is nearest; without, a
    /// tile whose centre lies within a zone's live capture radius plus the band takes that zone (the nearest centre where bands overlap).
    /// Either way it wears exactly the colour the zone's ring and tower would, so the floor never disagrees with them. The floor never pulses or blinks; with Owner Capture Spreads a capture or drain moves a front
    /// across the section a ring of tiles at a time (FrontOf, PaintBehindFront), else tiles change only when the owner flips.</summary>
    public static class FloorTileRule
    {
        public static float TileSize(ArenaLook look) => Mathf.Max(0.5f, look.floorTileSize);

        /// <summary>How far past a zone's live radius its paint reaches, in metres.</summary>
        public static float BandMetres(ArenaLook look) => Mathf.Max(0f, look.ownerBandTiles) * TileSize(look);

        /// <summary>Out of play first (as on the ring and the minimap), then a spawn in its team's colour like its tower, then the owner shown.</summary>
        public static OwnerPaint FloorPaint(int ownerShown, bool spawn, int spawnTeam, bool outOfPlay)
        {
            if (outOfPlay)
                return new OwnerPaint(OwnerPaintBase.OutOfPlay, TerritoryMap.Neutral, false, TerritoryMap.Neutral);
            int team = spawn && spawnTeam >= 0 ? spawnTeam : ownerShown;
            return team >= 0
                ? new OwnerPaint(OwnerPaintBase.Team, team, false, TerritoryMap.Neutral)
                : new OwnerPaint(OwnerPaintBase.Neutral, TerritoryMap.Neutral, false, TerritoryMap.Neutral);
        }

        /// <summary>The index of the zone whose band holds the tile centre, the nearest centre among several; -1 for none.</summary>
        public static int ZoneFor(Vector2 tile, ZoneBand[] zones, float band)
        {
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < zones.Length; i++)
            {
                ref readonly ZoneBand z = ref zones[i];
                float reach = z.Radius + band;
                float sqr = (tile - z.Centre).sqrMagnitude;
                if (sqr > reach * reach || sqr >= bestSqr)
                    continue;
                best = i;
                bestSqr = sqr;
            }
            return best;
        }

        /// <summary>The index of the zone whose tower is nearest the tile, however far: the map split into one section per zone, the
        /// border halfway between two towers whatever their rings' sizes. -1 with no zones.</summary>
        public static int SectionFor(Vector2 tile, ZoneBand[] zones)
        {
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < zones.Length; i++)
            {
                float sqr = (tile - zones[i].Centre).sqrMagnitude;
                if (sqr >= bestSqr)
                    continue;
                best = i;
                bestSqr = sqr;
            }
            return best;
        }

        /// <summary>The ring's band laid over the section: the band's team holds the same share of the section's reach, counted in
        /// whole tile steps (a capture grows it outward, a drain shrinks the owner's toward the tower). None while no band shows.</summary>
        public static SectionFront FrontOf(CaptureRingState shown, float reach, float tileSize)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(reach / Mathf.Max(tileSize, 0.01f)));
            if (shown.OutOfPlay || !shown.ShowsArc || shown.ArcTeam < 0)
                return new SectionFront(TerritoryMap.Neutral, 0, steps);
            return new SectionFront(shown.ArcTeam, Mathf.Clamp(Mathf.RoundToInt(shown.Fill01 * steps), 0, steps), steps);
        }

        /// <summary>A tile's paint with a capture front in its section: the front's team inside it, neutral past it. Without a
        /// front, and on out-of-play ground, the paint as it is.</summary>
        public static OwnerPaint PaintBehindFront(OwnerPaint paint, int frontTeam, float front01, float dist, float reach)
        {
            if (frontTeam < 0 || paint.Base == OwnerPaintBase.OutOfPlay)
                return paint;
            return dist <= front01 * reach
                ? new OwnerPaint(OwnerPaintBase.Team, frontTeam, false, TerritoryMap.Neutral)
                : new OwnerPaint(OwnerPaintBase.Neutral, TerritoryMap.Neutral, false, TerritoryMap.Neutral);
        }

        /// <summary>A tile fills with its colour only on ground its zone's owner holds: ground a team is still capturing shows that
        /// team's lit lines without the fill, so "being taken" never reads as "owned".</summary>
        public static bool FillsAsOwned(OwnerPaint zonePaint, OwnerPaint tilePaint) =>
            zonePaint.Base == OwnerPaintBase.Team && tilePaint.Base == OwnerPaintBase.Team && zonePaint.Team == tilePaint.Team;

        /// <summary>Which zone a tile shows: its section with Owner Whole Sections ticked (ArenaLook), else its band.</summary>
        public static int ZoneOfTile(Vector2 tile, ZoneBand[] zones, float band, bool wholeSections) =>
            wholeSections ? SectionFor(tile, zones) : ZoneFor(tile, zones, band);

        /// <summary>Sections fill the arena's outline; without an outline nothing says where the arena ends, so the texture keeps to the bands' box.</summary>
        public static bool PaintsWholeArena(bool wholeSections, bool hasOutline) => wholeSections && hasOutline;

        /// <summary>From <paramref name="inside"/> at the centre down to <paramref name="edge"/> at the band's outer edge. An edge set
        /// above the inside is held at the inside, so the fill can never grow outward.</summary>
        public static float Fill(float dist, float radius, float band, float inside, float edge)
        {
            float reach = Mathf.Max(radius + band, 1e-4f);
            float from = Mathf.Clamp01(inside);
            return Mathf.Lerp(from, Mathf.Min(from, Mathf.Clamp01(edge)), Mathf.Clamp01(dist / reach));
        }

        /// <summary>The floor shows a tile only when its centre is inside the arena's outline; a tile whose centre lies at most
        /// <paramref name="wallMargin"/> metres outside it is kept for the boundary wall standing on it, so the wall's stripes and top
        /// line keep the colour while the ground beyond stays plain. Without an outline (a scene with no arena) nothing is cut off.</summary>
        public static TileReach ReachOf(ArenaBounds bounds, Vector2 tile, float wallMargin)
        {
            if (bounds == null)
                return TileReach.FloorAndWalls;
            float inside = bounds.SignedDistance(tile);
            return inside >= 0f ? TileReach.FloorAndWalls : inside >= -wallMargin ? TileReach.WallsOnly : TileReach.None;
        }

        /// <summary>LookOf, limited to who may read the tile (ReachOf).</summary>
        public static TileLook LookAt(Vector2 tile, ZoneBand[] zones, float band, ArenaLook look, UiTheme theme, TileReach reach)
        {
            if (reach == TileReach.None)
                return new TileLook(TileState.Plain, Color.black, 0f);
            TileLook tileLook = LookOf(tile, zones, band, look, theme);
            return reach == TileReach.WallsOnly ? tileLook.OnWallsOnly() : tileLook;
        }

        /// <summary>A key of every look number and colour baked into the painted tiles, so an edit to any of them repaints at once.</summary>
        public static int PaintLookKey(ArenaLook look, UiTheme theme)
        {
            int key = 17;
            void Add(float v) => key = key * 31 + v.GetHashCode();
            void AddColour(Color c) { Add(c.r); Add(c.g); Add(c.b); }
            Add(look.floorTileSize);
            Add(look.ownerBandTiles);
            Add(look.ownerFillInside);
            Add(look.ownerFillEdge);
            Add(look.ownerWholeSections ? 1f : 0f);
            Add(look.ownerCaptureSpreads ? 1f : 0f);
            AddColour(theme.arenaNeutralLineColor);
            AddColour(theme.arenaOutOfPlayLineColor);
            if (theme.teamShotColors != null)
                foreach (Color team in theme.teamShotColors)
                    AddColour(team);
            return key;
        }

        /// <summary>Out-of-play ground shows unlit lines like a neutral zone (nobody owns it) in the arena's own out-of-play line colour:
        /// the ring's and minimap's out-of-play shade is so dark it would erase the stripes on the dark walls.</summary>
        public static TileLook LookOf(Vector2 tile, ZoneBand[] zones, float band, ArenaLook look, UiTheme theme)
        {
            int zone = ZoneOfTile(tile, zones, band, look.ownerWholeSections);
            if (zone < 0)
                return new TileLook(TileState.Plain, Color.black, 0f);
            ZoneBand z = zones[zone];
            float dist = Vector2.Distance(tile, z.Centre);
            OwnerPaint paint = z.Paint;
            if (look.ownerWholeSections && look.ownerCaptureSpreads)
                paint = PaintBehindFront(paint, z.FrontTeam, z.Front01, dist, z.Reach > 0f ? z.Reach : z.Radius + band);
            Color colour = paint.Base == OwnerPaintBase.OutOfPlay
                ? theme.arenaOutOfPlayLineColor
                : OwnerPaintColours.For(paint, theme, theme.arenaNeutralLineColor, 0f);
            if (paint.Base != OwnerPaintBase.Team)
                return new TileLook(TileState.Neutral, colour, 0f);
            float fill = 0f;
            if (FillsAsOwned(z.Paint, paint))
                fill = Fill(dist, z.Radius, band, look.ownerFillInside, look.ownerFillEdge);
            return new TileLook(TileState.Owned, colour, fill);
        }
    }
}
