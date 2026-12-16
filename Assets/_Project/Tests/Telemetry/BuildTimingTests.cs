using NUnit.Framework;
using Overpower.EditorTools.Telemetry;

namespace Overpower.Tests
{
    /// <summary>Full build = a player's last purchase after going live; in Conquest, each player's last three purchases are timed against the
    /// moment only two teams were left.</summary>
    public class BuildTimingTests
    {
        [Test]
        public void FullBuildIsEachPlayersLastPurchaseAfterGoingLive()
        {
            var r = BuildTiming.From(new[] { (1, 5.0), (1, 110.0), (1, 210.0), (2, 410.0), (2, 8.0) }, 10.0, null);
            Assert.AreEqual(2, r.Players, "player 2's warm-up buy at 8 s does not count, its 410 s one does");
            Assert.AreEqual(300.0, r.AverageFullBuild.Value, 1e-9, "(200 + 400) / 2");
            Assert.AreEqual(300.0, r.MedianFullBuild.Value, 1e-9);
            Assert.IsNull(r.TwoTeamsAt);
            Assert.IsNull(r.LastAfterTwoTeams[0]);
        }

        [Test]
        public void TheLastThreePurchasesAreTimedAgainstTwoTeamsLeft()
        {
            var r = BuildTiming.From(new[] { (1, 100.0), (1, 500.0), (1, 700.0), (1, 900.0), (2, 650.0) }, 0.0, 600.0);
            Assert.AreEqual(600.0, r.TwoTeamsAt.Value, 1e-9);
            Assert.AreEqual(175.0, r.LastAfterTwoTeams[0].Value, 1e-9, "(300 + 50) / 2");
            Assert.AreEqual(100.0, r.LastAfterTwoTeams[1].Value, 1e-9, "only player 1 has a second-last: 700 - 600");
            Assert.AreEqual(-100.0, r.LastAfterTwoTeams[2].Value, 1e-9, "500 came before two teams were left");
        }
    }
}
