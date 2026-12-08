using NUnit.Framework;
using Overpower.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Overpower.Tests
{
    /// <summary>
    /// A match starts with the camera at its farthest and the wheel zooms in down to the old start; the view starts with your own
    /// base at the bottom of the screen; holding Q and moving the mouse turns it around the player and letting go keeps the angle; the
    /// mouse near a screen edge slides the view that way; the minimap stays fixed on the starting angle and your own marker is an
    /// arrowhead that turns with your aim.
    /// </summary>
    public class CameraViewRulesTests
    {
        [Test]
        public void AMatchStartsAtTheFarthestZoom() =>
            Assert.AreEqual(2f, CameraViewRules.StartZoom(0.5f, 2f));

        // ---- Tudor, 1 Dec (after the open days): hold Q and move the mouse to turn the view; letting go keeps the angle.

        [Test]
        public void TheMouseTurnsTheViewByHowFarItMoved()
        {
            Assert.AreEqual(60f, CameraViewRules.TurnedByMouse(0f, 480f, 1920f, 240f), 1e-4f, "a quarter of the screen: a quarter of the set turn");
            Assert.AreEqual(120f, CameraViewRules.TurnedByMouse(0f, 960f, 1920f, 240f), 1e-4f, "twice as far in the same frame (a faster mouse): twice the turn");
            Assert.AreEqual(-30f, CameraViewRules.TurnedByMouse(0f, -240f, 1920f, 240f), 1e-4f, "the other way");
            Assert.AreEqual(60f, CameraViewRules.TurnedByMouse(0f, 320f, 1280f, 240f), 1e-4f, "the same share of a smaller screen turns the same");
            Assert.AreEqual(42f, CameraViewRules.TurnedByMouse(42f, 0f, 1920f, 240f), 1e-4f, "a still mouse keeps the turn");
            Assert.AreEqual(-170f, CameraViewRules.TurnedByMouse(170f, 160f, 1920f, 240f), 1e-3f, "wraps round a full circle");
            Assert.AreEqual(10f, CameraViewRules.TurnedByMouse(10f, 500f, 0f, 240f), 1e-4f, "no screen width known: no turn, never a division by zero");
        }

        [TestCase(true, false, false, true, TestName = "Q held while playing: the mouse turns the view")]
        [TestCase(false, false, false, false, TestName = "Q let go: the angle stays")]
        [TestCase(true, true, false, false, TestName = "spectator seat: Q picks the player instead")]
        [TestCase(true, false, true, false, TestName = "typing or a panel open: no turn")]
        public void TheMouseTurnsOnlyWhileQIsHeldAndFree(bool turnHeld, bool spectatorSeat, bool keysBlocked, bool expected) =>
            Assert.AreEqual(expected, CameraViewRules.TurnsWithMouse(turnHeld, spectatorSeat, keysBlocked));

        // ---- edge pan: the mouse near a screen edge slides the view that way

        [Test]
        public void TheViewSlidesTowardTheEdgeTheMouseIsNear()
        {
            Assert.AreEqual(Vector2.zero, CameraViewRules.EdgePan(new Vector2(0.5f, 0.5f), 0.1f, 4f), "the middle of the screen: no slide");
            Assert.AreEqual(Vector2.zero, CameraViewRules.EdgePan(new Vector2(0.11f, 0.89f), 0.1f, 4f), "just outside the edge zone");
            Vector2 right = CameraViewRules.EdgePan(new Vector2(1f, 0.5f), 0.1f, 4f);
            Assert.AreEqual(4f, right.x, 1e-4f, "at the very edge: the whole slide");
            Assert.AreEqual(0f, right.y, 1e-4f);
            Assert.AreEqual(-4f, CameraViewRules.EdgePan(new Vector2(0f, 0.5f), 0.1f, 4f).x, 1e-4f, "left");
            Assert.AreEqual(4f, CameraViewRules.EdgePan(new Vector2(0.5f, 1f), 0.1f, 4f).y, 1e-4f, "top: further ahead");
            Assert.AreEqual(-4f, CameraViewRules.EdgePan(new Vector2(0.5f, 0f), 0.1f, 4f).y, 1e-4f, "bottom");
            float half = CameraViewRules.EdgePan(new Vector2(0.95f, 0.5f), 0.1f, 4f).x;
            Assert.Greater(half, 0.5f, "halfway into the zone: part of the slide");
            Assert.Less(half, 3.5f);
            Vector2 corner = CameraViewRules.EdgePan(new Vector2(1f, 1f), 0.1f, 4f);
            Assert.AreEqual(4f, corner.x, 1e-4f, "a corner slides both ways");
            Assert.AreEqual(4f, corner.y, 1e-4f);
            Assert.AreEqual(4f, CameraViewRules.EdgePan(new Vector2(1.3f, 0.5f), 0.1f, 4f).x, 1e-4f, "never more than the whole slide");
            Assert.AreEqual(Vector2.zero, CameraViewRules.EdgePan(new Vector2(1f, 1f), 0f, 4f), "no edge zone set: off");
        }

        [TestCase(true, true, false, false, true, TestName = "playing, the mouse over the game: slides")]
        [TestCase(false, true, false, false, false, TestName = "the game is not the focused window: rests")]
        [TestCase(true, false, false, false, false, TestName = "the mouse is outside the game: rests")]
        [TestCase(true, true, true, false, false, TestName = "spectator seat: rests")]
        [TestCase(true, true, false, true, false, TestName = "turning with Q: the mouse is busy, the view rests")]
        public void TheViewSlidesOnlyWhileTheMouseIsPlaying(bool focused, bool pointerInside, bool spectatorSeat, bool turning, bool expected) =>
            Assert.AreEqual(expected, CameraViewRules.PansAtEdges(focused, pointerInside, spectatorSeat, turning));

        [Test]
        public void TheSlideEasesInAndOut()
        {
            var target = new Vector2(4f, 0f);
            Vector2 step = CameraViewRules.PanStep(Vector2.zero, target, 4f, 0.2f, 0.05f);
            Assert.AreEqual(1f, step.x, 1e-4f, "the whole slide takes the set time: a quarter of it after a quarter of the time");
            Assert.AreEqual(target, CameraViewRules.PanStep(new Vector2(3.9f, 0f), target, 4f, 0.2f, 0.05f), "never past where it is going");
            Assert.AreEqual(3f, CameraViewRules.PanStep(target, Vector2.zero, 4f, 0.2f, 0.05f).x, 1e-4f, "and back at the same pace");
            Assert.AreEqual(target, CameraViewRules.PanStep(Vector2.zero, target, 4f, 0f, 0.05f), "no time set: at once");
        }

        [Test]
        public void TheSlideFollowsTheScreenNotTheWorld()
        {
            Vector3 up = CameraViewRules.PanWorld(new Vector2(0f, 2f), 0f, 1f);
            Assert.AreEqual(new Vector3(0f, 0f, 2f), up, "unturned: up the screen is +Z");
            Vector3 right = CameraViewRules.PanWorld(new Vector2(2f, 0f), 0f, 1f);
            Assert.AreEqual(2f, right.x, 1e-4f, "right of the screen is +X");
            Vector3 turned = CameraViewRules.PanWorld(new Vector2(0f, 2f), 90f, 1f);
            Assert.AreEqual(2f, turned.x, 1e-4f, "turned a quarter clockwise: up the screen is +X");
            Assert.AreEqual(0f, turned.z, 1e-4f);
            Assert.AreEqual(0f, turned.y, 1e-4f, "never up or down");
            Assert.AreEqual(4.8f, CameraViewRules.PanWorld(new Vector2(0f, 2f), 0f, 2.4f).z, 1e-4f,
                "zoomed out (the wheel, Scope): the slide grows with the view, so it covers the same share of the screen");
        }

        // ---- your own base at the bottom of the screen

        [Test]
        public void YourOwnBaseStartsAtTheBottomOfTheScreen()
        {
            // The top of the screen is world direction (sin yaw, cos yaw): it must point away from the own spawn.
            foreach (var toSpawn in new[] { new Vector2(0f, 60f), new Vector2(-50f, -30f), new Vector2(50f, -30f), new Vector2(-31f, 0f), new Vector2(31f, 0f) })
            {
                float yaw = Overpower.Data.CameraYawRules.OwnSpawnBottomYaw(toSpawn.x, toSpawn.y) * Mathf.Deg2Rad;
                var top = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
                Assert.AreEqual(-1f, Vector2.Dot(top, toSpawn.normalized), 1e-4f, $"spawn {toSpawn}: the top of the screen points straight away from it");
            }
            Assert.AreEqual(Overpower.Data.CameraYawRules.OwnSpawnBottomYaw(10f, 20f), Overpower.Data.CameraYawRules.StartYaw(true, true, 10f, 20f, 120f), 1e-4f,
                "ticked: the base at the bottom on every map, whatever the map's own rule");
            Assert.AreEqual(Overpower.Data.CameraYawRules.TeamYaw(true, 10f, 20f, 120f), Overpower.Data.CameraYawRules.StartYaw(false, true, 10f, 20f, 120f), 1e-4f,
                "unticked: the map's own view, as before (the lane's)");
            Assert.AreEqual(Overpower.Data.CameraYawRules.TeamYaw(false, 10f, 20f, 120f), Overpower.Data.CameraYawRules.StartYaw(false, false, 10f, 20f, 120f), 1e-4f,
                "unticked: the arena's angled view");
        }

        [Test]
        public void TheScreenLooksAlongTheTeamAngleTurnedByThePlayer() =>
            Assert.AreEqual(150f, CameraViewRules.ScreenYaw(120f, 30f), 1e-4f);

        // ---- the arrowhead: one point in front, two at the back with a notch between them

        private const int Size = 128;

        [Test]
        public void TheArrowheadIsSolidNearItsPointAndInItsMiddle()
        {
            Assert.Greater(GeneratedSprites.ArrowheadAlpha(Size / 2f, Size - 8f, Size), 0.99f, "just below the point");
            Assert.Greater(GeneratedSprites.ArrowheadAlpha(Size / 2f, Size * 0.6f, Size), 0.99f, "the middle");
        }

        [Test]
        public void TheArrowheadIsSolidAtBothBackCorners()
        {
            Assert.Greater(GeneratedSprites.ArrowheadAlpha(12f, 12f, Size), 0.99f, "left back corner");
            Assert.Greater(GeneratedSprites.ArrowheadAlpha(Size - 12f, 12f, Size), 0.99f, "right back corner");
        }

        [Test]
        public void TheNotchBetweenTheBackCornersIsEmpty() =>
            Assert.Less(GeneratedSprites.ArrowheadAlpha(Size / 2f, 8f, Size), 0.01f);

        [Test]
        public void BesideThePointIsEmpty()
        {
            Assert.Less(GeneratedSprites.ArrowheadAlpha(4f, Size - 4f, Size), 0.01f);
            Assert.Less(GeneratedSprites.ArrowheadAlpha(Size - 4f, Size - 4f, Size), 0.01f);
        }

        // ---- Q in the controls; E is free

        private const string ControlsPath = "Assets/_Project/Shared/Input/OverpowerControls.inputactions";

        [Test]
        public void TheGameplayMapBindsQToTurningAndLeavesEFree()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath);
            InputActionMap map = asset.FindActionMap("Gameplay", throwIfNotFound: true);
            InputAction turn = map.FindAction("TurnCamera");
            Assert.IsNotNull(turn, "TurnCamera");
            Assert.AreEqual("<Keyboard>/q", turn.bindings[0].path);
            foreach (InputBinding binding in map.bindings)
                Assert.AreNotEqual("<Keyboard>/e", binding.path, $"E is free until Tudor gives it a job, but '{binding.action}' is bound to it");
        }

        // ---- the game asks the rules

        private static System.Reflection.MethodInfo Rule(string name) => typeof(CameraViewRules).GetMethod(name);

        [Test]
        public void TheCameraStartsFromTheRule() =>
            Assert.IsTrue(IlWiring.Uses(typeof(CameraTracking), "Start", Rule(nameof(CameraViewRules.StartZoom))));

        [Test]
        public void TheCameraTurnsWithTheRule() =>
            Assert.IsTrue(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", Rule(nameof(CameraViewRules.TurnedByMouse))));

        [Test]
        public void TheCameraAsksWhetherTheMouseTurns() =>
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(CameraTracking), "LateUpdate", Rule(nameof(CameraViewRules.TurnsWithMouse))));

        [Test]
        public void TheScreenAngleComesFromTheRule() =>
            Assert.IsTrue(IlWiring.Uses(typeof(CameraTracking), "get_Yaw", Rule(nameof(CameraViewRules.ScreenYaw))));

        [Test]
        public void TheCameraSlidesThroughTheRules()
        {
            var missing = new System.Collections.Generic.List<string>();
            void Check(bool ok, string what) { if (!ok) missing.Add(what); }
            Check(IlWiring.ResultDecidesABranch(typeof(CameraTracking), "LateUpdate", Rule(nameof(CameraViewRules.PansAtEdges))), "whether the view slides at all");
            Check(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", Rule(nameof(CameraViewRules.EdgePan))), "how far, from where the mouse is");
            Check(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", Rule(nameof(CameraViewRules.PanStep))), "eased");
            Check(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", Rule(nameof(CameraViewRules.PanWorld))), "along the screen's own directions, grown with the zoom");
            Check(IlWiring.Uses(typeof(CameraTracking), "ResolveTeamYaw", typeof(Overpower.Data.CameraYawRules).GetMethod(nameof(Overpower.Data.CameraYawRules.StartYaw))),
                "the starting angle comes from CameraYawRules.StartYaw");
            Check(IlWiring.Uses(typeof(CameraTracking), "LateUpdate", typeof(PlayerInputRouter).GetProperty(nameof(PlayerInputRouter.CameraTurnHeld)).GetGetMethod()),
                "Q is read from the player's own keys");
            Assert.IsEmpty(missing, string.Join("; ", missing));
        }

        [Test]
        public void TheMinimapTurnsOnlyWithTheTeamAngle()
        {
            Assert.IsTrue(IlWiring.Uses(typeof(MinimapView), "ApplyYawIfChanged", typeof(CameraTracking).GetProperty(nameof(CameraTracking.MapYaw)).GetGetMethod()));
            Assert.IsFalse(IlWiring.Uses(typeof(MinimapView), "ApplyYawIfChanged", typeof(CameraTracking).GetProperty(nameof(CameraTracking.Yaw)).GetGetMethod()));
        }

        [Test]
        public void YourMarkerIsTheArrowhead() =>
            Assert.IsTrue(IlWiring.Uses(typeof(MinimapView), "TryBuild", typeof(GeneratedSprites).GetProperty(nameof(GeneratedSprites.Arrowhead)).GetGetMethod()));

        [Test]
        public void TheViewEasesToAFocusPointWithoutOvershootingAndZeroSecondsSnaps()
        {
            Vector3 goal = new Vector3(10f, 0f, 0f);
            Vector3 one = CameraViewRules.FocusStep(Vector3.zero, goal, 0.35f, 0.016f);
            Assert.Greater(one.x, 0f);
            Assert.Less(one.x, 10f);
            Vector3 at = Vector3.zero;
            for (int i = 0; i < 60; i++)
                at = CameraViewRules.FocusStep(at, goal, 0.35f, 0.016f);
            Assert.AreEqual(10f, at.x, 0.1f, "about there within a second");
            Assert.LessOrEqual(at.x, 10f);
            Assert.AreEqual(goal, CameraViewRules.FocusStep(Vector3.zero, goal, 0f, 0.016f));
        }
    }
}
