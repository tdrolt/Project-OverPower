using NUnit.Framework;
using Overpower.Arena;
using Overpower.Match;
using Overpower.UI;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Which floor tile shows which zone's ownership, and in what colour: a tile whose centre lies within a zone's live capture
    /// radius plus the band takes that zone (the nearest centre where bands overlap), fills more toward the zone, and wears exactly the
    /// colour the capture ring and the tower would (OwnerPaintColours.For), with neutral lines in the theme's neutral line colour.</summary>
    public class FloorTileRuleTests
    {
        private UiTheme theme;
        private ArenaLook look;

        [SetUp]
        public void SetUp()
        {
            theme = ScriptableObject.CreateInstance<UiTheme>();
            theme.arenaNeutralLineColor = new Color(0.61f, 0.62f, 0.63f, 1f);
            theme.arenaOutOfPlayLineColor = new Color(0.41f, 0.43f, 0.44f, 1f);
            look = ScriptableObject.CreateInstance<ArenaLook>();
            look.ownerFillInside = 0.9f;
            look.ownerFillEdge = 0.3f;
            look.ownerWholeSections = false; // the band tests below; the section tests tick it themselves
        }

        [Test]
        public void WithWholeSectionsEveryTileTakesItsNearestTower()
        {
            var zones = new[] { new ZoneBand(new Vector2(10f, 0f), 5f, Neutral), new ZoneBand(new Vector2(40f, 0f), 5f, Team(1)) };
            Assert.AreEqual(1, FloorTileRule.ZoneOfTile(new Vector2(90f, 30f), zones, 3f, true), "far past every ring: still the nearest tower's section");
            Assert.AreEqual(0, FloorTileRule.ZoneOfTile(new Vector2(24.9f, 0f), zones, 3f, true), "just on the first tower's side of the middle");
            Assert.AreEqual(1, FloorTileRule.ZoneOfTile(new Vector2(25.1f, 0f), zones, 3f, true), "just past the middle");
            var bigAndSmall = new[] { new ZoneBand(new Vector2(0f, 0f), 12f, Team(0)), new ZoneBand(new Vector2(20f, 0f), 4f, Team(2)) };
            Assert.AreEqual(1, FloorTileRule.ZoneOfTile(new Vector2(10.5f, 0f), bigAndSmall, 3f, true), "a bigger ring does not move the border: the middle between the towers");
            Assert.AreEqual(-1, FloorTileRule.ZoneOfTile(new Vector2(90f, 30f), zones, 3f, false), "unticked: the band rule, plain past every band");
            Assert.AreEqual(1, FloorTileRule.ZoneOfTile(new Vector2(47.9f, 0f), zones, 3f, false), "unticked: inside the band as before");
            Assert.AreEqual(-1, FloorTileRule.ZoneOfTile(Vector2.zero, new ZoneBand[0], 3f, true), "no zones at all");
        }

        [Test]
        public void ASectionShowsItsOwnerOutToItsBorder()
        {
            look.ownerWholeSections = true;
            var zones = new[] { new ZoneBand(new Vector2(10f, 0f), 5f, Neutral), new ZoneBand(new Vector2(40f, 0f), 5f, Team(1)) };
            TileLook atTower = FloorTileRule.LookOf(new Vector2(40f, 0f), zones, 3f, look, theme);
            TileLook far = FloorTileRule.LookOf(new Vector2(70f, 20f), zones, 3f, look, theme);
            Assert.AreEqual(TileState.Owned, far.State, "ground far from the ring still shows its section's owner");
            Assert.AreEqual(atTower.Colour, far.Colour, "in the same colour as at the tower");
            Assert.AreEqual(0.9f, atTower.Fill, 1e-5f, "strongest at the tower");
            Assert.AreEqual(0.3f, far.Fill, 1e-5f, "the rest of the section keeps the edge strength");
            Assert.AreEqual(TileState.Neutral, FloorTileRule.LookOf(new Vector2(-30f, 5f), zones, 3f, look, theme).State, "a neutral section is neutral all over");
        }

        private static CaptureRingState Ring(CaptureRingPhase phase, float fill, int arcTeam, int owner, bool outOfPlay = false) =>
            new CaptureRingState(phase, fill, arcTeam, owner, -1, false, outOfPlay);

        [Test]
        public void TheCaptureFrontMovesInWholeTileSteps()
        {
            SectionFront none = FloorTileRule.FrontOf(Ring(CaptureRingPhase.Idle, 0f, -1, 1), 30f, 3f);
            Assert.AreEqual(-1, none.Team, "nothing in progress: no front, the section is all its owner's");

            SectionFront half = FloorTileRule.FrontOf(Ring(CaptureRingPhase.Capturing, 0.5f, 2, -1), 30f, 3f);
            Assert.AreEqual(2, half.Team, "the capturing team's colour");
            Assert.AreEqual(10, half.Steps, "one step per floor tile along the section's reach");
            Assert.AreEqual(5, half.Step);
            Assert.AreEqual(0.5f, half.Share, 1e-5f);
            Assert.AreEqual(5, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Capturing, 0.54f, 2, -1), 30f, 3f).Step, "the same ring of tiles: no repaint");
            Assert.AreEqual(6, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Capturing, 0.56f, 2, -1), 30f, 3f).Step, "the next ring");

            SectionFront drained = FloorTileRule.FrontOf(Ring(CaptureRingPhase.Draining, 0.3f, 1, 1), 30f, 3f);
            Assert.AreEqual(1, drained.Team, "a drained zone: the owner's remaining hold");
            Assert.AreEqual(3, drained.Step);
            Assert.AreEqual(1, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Paused, 0.3f, 1, 1), 30f, 3f).Team, "a capture on hold keeps its front");
            Assert.AreEqual(1, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Fading, 0.3f, 1, -1), 30f, 3f).Team, "progress sliding back still shows");

            Assert.AreEqual(-1, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Capturing, 0.5f, 2, -1, outOfPlay: true), 30f, 3f).Team, "out of play: nothing to capture");
            Assert.AreEqual(-1, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Capturing, 0f, 2, -1), 30f, 3f).Team, "no progress yet: no front");
            Assert.AreEqual(1, FloorTileRule.FrontOf(Ring(CaptureRingPhase.Capturing, 0.5f, 2, -1), 0f, 3f).Steps, "a section not measured yet: one step, never a division by zero");
        }

        [Test]
        public void GroundPastTheCaptureFrontIsNeutral()
        {
            OwnerPaint inside = FloorTileRule.PaintBehindFront(Neutral, 2, 0.5f, 14.9f, 30f);
            Assert.AreEqual(OwnerPaintBase.Team, inside.Base, "inside the front: the capturing team's ground");
            Assert.AreEqual(2, inside.Team);
            Assert.AreEqual(OwnerPaintBase.Neutral, FloorTileRule.PaintBehindFront(Neutral, 2, 0.5f, 15.1f, 30f).Base, "past the front: still neutral");
            Assert.AreEqual(OwnerPaintBase.Neutral, FloorTileRule.PaintBehindFront(Team(1), 1, 0.5f, 15.1f, 30f).Base, "a drained zone: the ground its owner lost is neutral");
            Assert.AreEqual(1, FloorTileRule.PaintBehindFront(Team(1), 1, 0.5f, 3f, 30f).Team, "and what it still holds keeps its colour");
            Assert.AreEqual(Team(1), FloorTileRule.PaintBehindFront(Team(1), -1, 0f, 25f, 30f), "no front: the paint as it is");
            OwnerPaint outOfPlay = new OwnerPaint(OwnerPaintBase.OutOfPlay, -1, false, -1);
            Assert.AreEqual(outOfPlay, FloorTileRule.PaintBehindFront(outOfPlay, 2, 0.5f, 3f, 30f), "out-of-play ground never takes a front");
        }

        [Test]
        public void ACaptureSpreadsOverTheSectionFromTheTower()
        {
            look.ownerWholeSections = true;
            look.ownerCaptureSpreads = true;
            var zones = new[] { new ZoneBand(new Vector2(0f, 0f), 5f, Neutral, frontTeam: 2, front01: 0.5f, reach: 30f) };
            TileLook near = FloorTileRule.LookOf(new Vector2(10f, 0f), zones, 3f, look, theme);
            Assert.AreEqual(TileState.Owned, near.State, "inside the front the ground already shows the capturing team");
            Assert.AreEqual(OwnerPaintColours.For(Team(2), theme, theme.arenaNeutralLineColor, 0f), near.Colour);
            Assert.AreEqual(TileState.Neutral, FloorTileRule.LookOf(new Vector2(20f, 0f), zones, 3f, look, theme).State, "past it the section is still neutral");
            Assert.AreEqual(0f, near.Fill, "not owned yet: the capturer's lines only, the fill comes with ownership");
            var drained = new[] { new ZoneBand(new Vector2(0f, 0f), 5f, Team(1), frontTeam: 1, front01: 0.5f, reach: 30f) };
            Assert.Greater(FloorTileRule.LookOf(new Vector2(10f, 0f), drained, 3f, look, theme).Fill, 0.2f, "ground its owner still holds keeps the fill");
            Assert.IsTrue(FloorTileRule.FillsAsOwned(Team(1), Team(1)));
            Assert.IsFalse(FloorTileRule.FillsAsOwned(Neutral, Team(2)), "a neutral zone being captured");
            Assert.IsFalse(FloorTileRule.FillsAsOwned(Team(1), Team(2)), "another team's colour on it");

            look.ownerCaptureSpreads = false;
            Assert.AreEqual(TileState.Neutral, FloorTileRule.LookOf(new Vector2(10f, 0f), zones, 3f, look, theme).State, "unticked: colour changes only when the owner does");
            look.ownerCaptureSpreads = true;
            look.ownerWholeSections = false;
            Assert.AreEqual(TileState.Neutral, FloorTileRule.LookOf(new Vector2(6f, 0f), zones, 3f, look, theme).State, "bands only: no front");
        }

        [Test]
        public void TheWholeArenaIsPaintedOnlyWithSectionsAndAnOutline()
        {
            Assert.IsTrue(FloorTileRule.PaintsWholeArena(true, true));
            Assert.IsFalse(FloorTileRule.PaintsWholeArena(true, false), "no outline known: nothing says where the arena ends");
            Assert.IsFalse(FloorTileRule.PaintsWholeArena(false, true), "unticked: the bands only");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(theme);
            Object.DestroyImmediate(look);
        }

        private static OwnerPaint Team(int team) => new OwnerPaint(OwnerPaintBase.Team, team, false, -1);
        private static OwnerPaint Neutral => new OwnerPaint(OwnerPaintBase.Neutral, -1, false, -1);

        [Test]
        public void TileInsideBandTakesTheZone()
        {
            var zones = new[] { new ZoneBand(new Vector2(10f, 0f), 5f, Neutral), new ZoneBand(new Vector2(40f, 0f), 5f, Team(1)) };
            Assert.AreEqual(1, FloorTileRule.ZoneFor(new Vector2(40f, 0f), zones, 3f), "the zone's own centre");
            Assert.AreEqual(1, FloorTileRule.ZoneFor(new Vector2(47.9f, 0f), zones, 3f), "past the ring but inside the band");
            Assert.AreEqual(0, FloorTileRule.ZoneFor(new Vector2(10f, -7f), zones, 3f));
            Assert.AreEqual(TileState.Owned, FloorTileRule.LookOf(new Vector2(43f, 0f), zones, 3f, look, theme).State);
        }

        [Test]
        public void OutsideEveryBandIsPlain()
        {
            var zones = new[] { new ZoneBand(new Vector2(10f, 0f), 5f, Team(0)) };
            Assert.AreEqual(-1, FloorTileRule.ZoneFor(new Vector2(18.1f, 0f), zones, 3f));
            Assert.AreEqual(TileState.Plain, FloorTileRule.LookOf(new Vector2(18.1f, 0f), zones, 3f, look, theme).State);
            Assert.AreEqual(TileState.Plain, FloorTileRule.LookOf(Vector2.zero, new ZoneBand[0], 3f, look, theme).State, "no zones at all");
        }

        [Test]
        public void PastTheArenaOutlineOnlyTheWallsReadTheTile()
        {
            ArenaBounds square = ArenaBounds.FromPolygon(new[] { new Vector2(0f, 0f), new Vector2(0f, 20f), new Vector2(20f, 20f), new Vector2(20f, 0f) });
            Assert.AreEqual(TileReach.FloorAndWalls, FloorTileRule.ReachOf(square, new Vector2(10f, 10f), 3f));
            Assert.AreEqual(TileReach.FloorAndWalls, FloorTileRule.ReachOf(square, new Vector2(0.1f, 10f), 3f), "a tile whose centre is just inside");
            Assert.AreEqual(TileReach.WallsOnly, FloorTileRule.ReachOf(square, new Vector2(-0.1f, 10f), 3f),
                "a centre past the outline: the boundary wall on it keeps the colour, the ground beyond it stays plain");
            Assert.AreEqual(TileReach.WallsOnly, FloorTileRule.ReachOf(square, new Vector2(-2.9f, 10f), 3f));
            Assert.AreEqual(TileReach.None, FloorTileRule.ReachOf(square, new Vector2(-3.1f, 10f), 3f), "past the wall's tiles nothing reads it");
            Assert.AreEqual(TileReach.FloorAndWalls, FloorTileRule.ReachOf(null, new Vector2(-300f, 10f), 3f), "no arena outline known: nothing is cut off");
        }

        [Test]
        public void WallsOnlyTileKeepsTheZoneForTheWalls()
        {
            var zones = new[] { new ZoneBand(Vector2.zero, 6f, Team(1)) };
            TileLook all = FloorTileRule.LookOf(Vector2.zero, zones, 3f, look, theme);
            Assert.IsFalse(all.WallsOnly);
            Assert.AreEqual(all, FloorTileRule.LookAt(Vector2.zero, zones, 3f, look, theme, TileReach.FloorAndWalls));
            TileLook walls = FloorTileRule.LookAt(Vector2.zero, zones, 3f, look, theme, TileReach.WallsOnly);
            Assert.IsTrue(walls.WallsOnly, "only the walls read it");
            Assert.AreEqual(all.State, walls.State);
            Assert.AreEqual(all.Colour, walls.Colour);
            Assert.AreEqual(TileState.Plain, FloorTileRule.LookAt(Vector2.zero, zones, 3f, look, theme, TileReach.None).State);
        }

        [Test]
        public void EveryPaintInputChangesTheLookKey()
        {
            int last = FloorTileRule.PaintLookKey(look, theme);
            void Changes(string what, System.Action change)
            {
                change();
                int key = FloorTileRule.PaintLookKey(look, theme);
                Assert.AreNotEqual(last, key, what);
                last = key;
            }
            Changes("the tile size", () => look.floorTileSize = 2.5f);
            Changes("the band", () => look.ownerBandTiles = 2f);
            Changes("the fill at the zone", () => look.ownerFillInside = 0.5f);
            Changes("the fill at the band's edge", () => look.ownerFillEdge = 0.1f);
            Changes("whole sections", () => look.ownerWholeSections = !look.ownerWholeSections);
            Changes("the capture spread", () => look.ownerCaptureSpreads = !look.ownerCaptureSpreads);
            Changes("the neutral line colour", () => theme.arenaNeutralLineColor = new Color(0.5f, 0.2f, 0.2f, 1f));
            Changes("the out-of-play line colour", () => theme.arenaOutOfPlayLineColor = new Color(0.2f, 0.5f, 0.2f, 1f));
            Changes("a team's colour", () => theme.teamShotColors[1] = new Color(0.2f, 0.2f, 0.5f, 1f));
            Assert.AreEqual(last, FloorTileRule.PaintLookKey(look, theme), "nothing changed: the same key");
        }

        [Test]
        public void OverlapGoesToNearestCentre()
        {
            // The big zone is listed first and reaches further; the tile is still nearer the small one's centre.
            var zones = new[] { new ZoneBand(new Vector2(0f, 0f), 10f, Team(0)), new ZoneBand(new Vector2(14f, 0f), 5f, Team(2)) };
            Assert.AreEqual(1, FloorTileRule.ZoneFor(new Vector2(7.5f, 0f), zones, 3f));
            Assert.AreEqual(0, FloorTileRule.ZoneFor(new Vector2(6.5f, 0f), zones, 3f));
        }

        [Test]
        public void BandFollowsTheLiveRadius()
        {
            var tile = new Vector2(10f, 0f);
            Assert.AreEqual(-1, FloorTileRule.ZoneFor(tile, new[] { new ZoneBand(Vector2.zero, 5.4f, Team(0)) }, 3f), "the cut centre's smaller circle");
            Assert.AreEqual(0, FloorTileRule.ZoneFor(tile, new[] { new ZoneBand(Vector2.zero, 8f, Team(0)) }, 3f), "its full circle");
            Assert.AreEqual(-1, FloorTileRule.ZoneFor(tile, new[] { new ZoneBand(Vector2.zero, 8f, Team(0)) }, 1.5f), "a narrower band");
        }

        [Test]
        public void FillNeverGrowsOutward()
        {
            foreach ((float inside, float edge) in new[] { (0.9f, 0.3f), (1f, 0f), (0.2f, 0.8f), (0.5f, 0.5f) })
            {
                float last = float.MaxValue;
                for (float d = 0f; d <= 14f; d += 0.25f)
                {
                    float fill = FloorTileRule.Fill(d, 8f, 3f, inside, edge);
                    Assert.LessOrEqual(fill, last + 1e-6f, $"fill rose at {d} m with inside {inside}, edge {edge}");
                    Assert.That(fill, Is.InRange(0f, 1f));
                    last = fill;
                }
            }
            Assert.Greater(FloorTileRule.Fill(0f, 8f, 3f, 0.9f, 0.3f), FloorTileRule.Fill(10f, 8f, 3f, 0.9f, 0.3f), "it fades toward the band's edge");
        }

        [Test]
        public void OutOfPlayUsesOutOfPlayPaint()
        {
            Assert.AreEqual(OwnerPaintBase.OutOfPlay, FloorTileRule.FloorPaint(1, false, -1, true).Base);
            Assert.AreEqual(OwnerPaintBase.OutOfPlay, FloorTileRule.FloorPaint(-1, true, 2, true).Base, "out of play beats the spawn");
            var zones = new[] { new ZoneBand(Vector2.zero, 5f, FloorTileRule.FloorPaint(1, false, -1, true)) };
            TileLook tile = FloorTileRule.LookOf(Vector2.zero, zones, 3f, look, theme);
            Assert.AreEqual(TileState.Neutral, tile.State, "unlit lines, no fill: nobody owns it");
            Assert.AreEqual(theme.arenaOutOfPlayLineColor, tile.Colour,
                "the arena's own out-of-play lines: the minimap's dark shade would erase the stripes on the dark walls");
        }

        [Test]
        public void SpawnZoneTakesItsTeamColour()
        {
            OwnerPaint spawn = FloorTileRule.FloorPaint(-1, true, 2, false);
            Assert.AreEqual(OwnerPaintBase.Team, spawn.Base);
            Assert.AreEqual(2, spawn.Team);
            Assert.AreEqual(1, FloorTileRule.FloorPaint(0, true, 1, false).Team, "the spawn team wins over the owner shown");
            Assert.AreEqual(0, FloorTileRule.FloorPaint(0, false, 1, false).Team, "not a spawn: the owner shown");
            Assert.AreEqual(OwnerPaintBase.Neutral, FloorTileRule.FloorPaint(-1, false, -1, false).Base);
        }

        [Test]
        public void FloorPaintNeverPulses()
        {
            foreach (int owner in new[] { -1, 0, 1, 2 })
                foreach (bool spawn in new[] { false, true })
                    foreach (bool outOfPlay in new[] { false, true })
                    {
                        OwnerPaint paint = FloorTileRule.FloorPaint(owner, spawn, 1, outOfPlay);
                        Assert.IsFalse(paint.PulsesToWarning);
                        Assert.AreEqual(-1, paint.PulseTeam);
                    }
        }

        [Test]
        public void TileColourEqualsOwnerPaintColoursFor()
        {
            foreach (OwnerPaint paint in new[] { Team(0), Team(1), Team(2), Neutral })
            {
                var zones = new[] { new ZoneBand(new Vector2(3f, 4f), 6f, paint) };
                TileLook tile = FloorTileRule.LookOf(new Vector2(4f, 5f), zones, 3f, look, theme);
                Assert.AreEqual(OwnerPaintColours.For(paint, theme, theme.arenaNeutralLineColor, 0f), tile.Colour, $"{paint.Base} {paint.Team}");
            }
            Assert.AreEqual(theme.arenaNeutralLineColor, FloorTileRule.LookOf(Vector2.zero, new[] { new ZoneBand(Vector2.zero, 6f, Neutral) }, 3f, look, theme).Colour);
            TileLook owned = FloorTileRule.LookOf(Vector2.zero, new[] { new ZoneBand(Vector2.zero, 6f, Team(1)) }, 3f, look, theme);
            Assert.AreEqual(FloorTileRule.Fill(0f, 6f, 3f, look.ownerFillInside, look.ownerFillEdge), owned.Fill, "the fill comes from the look's numbers");
            Assert.AreEqual(0f, FloorTileRule.LookOf(Vector2.zero, new[] { new ZoneBand(Vector2.zero, 6f, Neutral) }, 3f, look, theme).Fill, "neutral: lines only");
        }
    }
}
