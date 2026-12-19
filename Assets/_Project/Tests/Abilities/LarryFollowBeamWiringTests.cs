using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Overpower.Bots;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Dominion;
using Overpower.Weapons;
using Photon.Pun;
using UnityEditor;

namespace Overpower.Tests
{
    /// <summary>Lazer Larry's laser follows his aim through its wind-up: the press starts the line, one release message fires the same beam everywhere.</summary>
    public class LarryFollowBeamWiringTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static MethodInfo Of(System.Type type, string name) => type.GetMethod(name, Any);
        private static MethodInfo Getter(System.Type type, string name) => type.GetProperty(name, Any).GetGetMethod(true);
        private static readonly System.Type Gun = typeof(WeaponFiring);

        private static WeaponDefinition Weapon(int id) =>
            AssetDatabase.LoadAssetAtPath<WeaponCatalogue>("Assets/_Project/Design/Weapons/WeaponCatalogue.asset").Resolve(id);

        [Test]
        public void ThePressOnlyStartsTheLine()
        {
            Assert.IsTrue(IlWiring.ResultDecidesABranch(Gun, "RPC_FireWeapon", Getter(typeof(WeaponDefinition), nameof(WeaponDefinition.AimFollowsWindup))));
            Assert.IsTrue(IlWiring.Uses(Gun, "RPC_FireWeapon", Of(Gun, "BeginFollowingLine")));
            Assert.IsTrue(IlWiring.Uses(Gun, "TryFire", Of(Gun, "ReleaseAfterWindup")), "the owner starts the wait at the press");
        }

        [Test]
        public void EveryClientFiresTheBeamTheOwnerSent()
        {
            MethodInfo release = Of(Gun, "RPC_ReleaseBeam");
            Assert.NotNull(release);
            Assert.NotNull(release.GetCustomAttribute<PunRPC>(), "Photon can call it");
            Assert.IsTrue(IlWiring.Uses(Gun, "RPC_ReleaseBeam", Of(Gun, "ShooterOf")), "a bot's beam is the bot's, not the host's");
            Assert.IsTrue(IlWiring.Uses(Gun, "RPC_ReleaseBeam", Of(Gun, "DispatchShots")));
            Assert.IsTrue(IlWiring.Uses(Gun, "RPC_ReleaseBeam", Of(Gun, "EndFollowingLine")));
        }

        [Test]
        public void TheRefundIsJudgedOnTheBeamThatLeaves()
        {
            Assert.IsTrue(IlWiring.Uses(Gun, "ReleaseAfterWindup", Of(Gun, "RefundHeatIfBeamConnects")));
            Assert.IsTrue(IlWiring.Uses(Gun, "ReleaseAfterWindup", Of(Gun, "Track")), "from where he is and aims by then");
        }

        [Test]
        public void TheBeamHitsWhoItStruckOnHisScreen()
        {
            Assert.IsTrue(IlWiring.Uses(Gun, "ReleaseAfterWindup", Of(Gun, "PlayersOnBeam")));
            Assert.IsTrue(IlWiring.Uses(Gun, "PlayersOnBeam", Of(typeof(Hitscan), nameof(Hitscan.PlayersStruck))));
            Assert.IsTrue(IlWiring.Uses(Gun, "RPC_ReleaseBeam", typeof(ProjectileContext).GetProperty(nameof(ProjectileContext.PlayersStruck)).GetSetMethod()));
            Assert.IsTrue(IlWiring.Uses(typeof(Hitscan), nameof(Hitscan.Fire), Of(typeof(Hitscan), "ResolveNamed")));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(Hitscan), "ResolveNamed", Of(typeof(NamedHitRule), nameof(NamedHitRule.Near))),
                "a blink well aside still saves him");
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(Hitscan), "ResolveNamed", Getter(typeof(PlayerHealth), nameof(PlayerHealth.IsAlive))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(typeof(Hitscan), "ResolveNamed", Of(typeof(FriendlyFire), nameof(FriendlyFire.IsSelfOrTeammate))));
        }

        [Test]
        public void TheLineFollowsByTheRulesAndAsksTheFogEveryFrame()
        {
            Assert.IsTrue(IlWiring.Uses(Gun, "Track", Of(typeof(FollowBeamRule), nameof(FollowBeamRule.AimHeld))));
            Assert.IsTrue(IlWiring.Uses(Gun, "Track", Of(typeof(FollowBeamRule), nameof(FollowBeamRule.BodyHeld))));
            Assert.IsTrue(IlWiring.Uses(Gun, "Track", Of(typeof(FollowBeamRule), nameof(FollowBeamRule.Turned))));
            Assert.IsTrue(IlWiring.Uses(Gun, "FollowLine", Of(Gun, "Track")));
            Assert.IsTrue(IlWiring.Uses(Gun, "FollowLine", Of(typeof(StandStillRule), nameof(StandStillRule.LineShown))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(Gun, "FollowLine", Of(typeof(FollowBeamRule), nameof(FollowBeamRule.LineLost))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(Gun, "FollowLine", Of(typeof(FightMoment), nameof(FightMoment.StillOn))),
                "a round start cancels the shot on his client alone: the others drop the line themselves");
        }

        [Test]
        public void AGunWhoseShotFollowsHisAimShowsNoSpread()
        {
            foreach (int id in new[] { 14, 15 })
            {
                WeaponDefinition w = Weapon(id);
                var cone = new AimConeState(w.MinConeAngle, w.MaxConeAngle, w.BloomPerShot, w.RecoveryPerSecond, w.StandingStillMultiplier,
                                            w.MovingSpreadDegrees, w.MovingBloomPerSecond);
                cone.Tick(1f, true);
                cone.RegisterShot();
                Assert.AreEqual(0f, cone.EffectiveAngle, 1e-4f, w.name + ": the beam leaves exactly along his aim, running or not");
            }
        }

        [Test]
        public void AFreshStartCancelsABeamStillWindingUp()
        {
            MethodInfo cancel = Of(Gun, nameof(WeaponFiring.CancelBeamWindup));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), nameof(PlayerLifecycle.ResetForMatchStart), cancel));
            Assert.IsTrue(IlWiring.Uses(typeof(PlayerLifecycle), nameof(PlayerLifecycle.ResetForRoundStart), cancel));
        }

        [Test]
        public void HisBotTracksAndItsPressesWait()
        {
            System.Type brain = typeof(BotBrain);
            Assert.IsTrue(IlWiring.Uses(brain, "AimAndFire", Of(typeof(BotAimRules), nameof(BotAimRules.WindupToLead))));
            Assert.IsTrue(IlWiring.Uses(brain, "AimAndFire", Of(typeof(BotAimRules), nameof(BotAimRules.TrackedPoint))));
            Assert.IsTrue(IlWiring.Uses(brain, "AimAndFire", Of(typeof(BotAimRules), nameof(BotAimRules.ShownMiss))));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(brain, "RunPendingPress", Of(brain, "PressWaitsForBeam")));
            Assert.IsTrue(IlWiring.ResultDecidesABranch(brain, "AimAndFire", Of(brain, "PressWaitsForBeam")));
            Assert.IsTrue(IlWiring.Uses(brain, "PressWaitsForBeam", Of(typeof(BotAimRules), nameof(BotAimRules.PressWaits))));
            Assert.IsTrue(IlWiring.Uses(brain, "NoteShotAndTrip", Getter(Gun, nameof(WeaponFiring.WindingShotNumber))));
        }

        [Test]
        public void BothOfLarrysLasersFollowAndNoOtherWeaponDoes()
        {
            foreach (int id in new[] { 14, 15 })
            {
                WeaponDefinition w = Weapon(id);
                Assert.IsTrue(w.AimFollowsWindup, w.name);
                Assert.NotNull(w.WindupSfx, w.name + ": heard at the press, so the fire sound can wait for the beam");
                Assert.NotNull(w.ProjectilePrefab.GetComponent<Hitscan>(), w.name);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponDefinition"))
            {
                var w = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (w.Id != 14 && w.Id != 15)
                    Assert.IsFalse(w.AimFollowsWindup, w.name);
            }
        }

        [Test]
        public void PhotonsMessageListKnowsTheReleaseAndHasNoDoubles()
        {
            var list = PhotonNetwork.PhotonServerSettings.RpcList;
            Assert.Contains("RPC_ReleaseBeam", list);
            Assert.AreEqual(list.Count, list.Distinct().Count());
        }
    }
}
