using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Overpower.Tests
{
    /// <summary>Stopping a body never writes a velocity to a kinematic one (Unity warns on each such write, and a dead player or a
    /// remote copy is kinematic), and every place that stops a player's body goes through the one rule.</summary>
    public class RigidbodyRestTests
    {
        private GameObject go;
        private Rigidbody body;
        private readonly List<string> warnings = new List<string>();

        private void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Warning)
                warnings.Add(message);
        }

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("RigidbodyRestTests body") { hideFlags = HideFlags.HideAndDontSave };
            body = go.AddComponent<Rigidbody>();
            body.useGravity = false;
            warnings.Clear();
            Application.logMessageReceived += OnLog;
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            Object.DestroyImmediate(go);
        }

        [Test]
        public void AMovingBodyIsBroughtToRest()
        {
            body.linearVelocity = new Vector3(3f, 0f, -2f);
            body.angularVelocity = new Vector3(0f, 4f, 0f);
            RigidbodyRest.Stop(body, turningToo: false);
            Assert.AreEqual(Vector3.zero, body.linearVelocity, "no longer moving");
            Assert.AreEqual(new Vector3(0f, 4f, 0f), body.angularVelocity, "its turning was not asked for");
            RigidbodyRest.Stop(body, turningToo: true);
            Assert.AreEqual(Vector3.zero, body.angularVelocity, "and with turning asked for, that stops too");
        }

        [Test]
        public void AKinematicBodyIsLeftAloneWithoutAWarning()
        {
            body.isKinematic = true;
            body.linearVelocity = Vector3.zero; // the write the game used to make: the warning this rule exists to avoid
            Assert.IsNotEmpty(warnings, "the check can fail: Unity does warn about a velocity written to a kinematic body");
            warnings.Clear();
            RigidbodyRest.Stop(body, turningToo: true);
            Assert.IsEmpty(warnings, string.Join("; ", warnings));
            Assert.DoesNotThrow(() => RigidbodyRest.Stop(null, true), "a player without a body");
        }

        [Test]
        public void EveryPlaceThatStopsAPlayersBodyUsesTheRule()
        {
            var stop = typeof(RigidbodyRest).GetMethod(nameof(RigidbodyRest.Stop));
            var missing = new List<string>();
            void Check(bool ok, string what) { if (!ok) missing.Add(what); }
            Check(IlWiring.Uses(typeof(PlayerDisplacement), "TeleportTo", stop), "a teleport (every respawn teleports a dead, kinematic body)");
            Check(IlWiring.Uses(typeof(PlayerLifecycle), "TeleportToSpawnPoint", stop), "the respawn's fallback");
            Check(IlWiring.Uses(typeof(PlayerLifecycle), "ApplyAliveState", stop), "dying and coming back, on every client's copy");
            Check(IlWiring.Uses(typeof(MatchUi), "FreezeForRestOfMatch", stop), "the freeze at the end of a match");
            var linear = typeof(Rigidbody).GetProperty(nameof(Rigidbody.linearVelocity)).GetSetMethod();
            var angular = typeof(Rigidbody).GetProperty(nameof(Rigidbody.angularVelocity)).GetSetMethod();
            foreach (var (type, method) in new[] { (typeof(PlayerDisplacement), "TeleportTo"), (typeof(PlayerLifecycle), "TeleportToSpawnPoint"),
                                                   (typeof(PlayerLifecycle), "ApplyAliveState"), (typeof(MatchUi), "FreezeForRestOfMatch") })
            {
                Check(!IlWiring.CallsAcrossAssemblies(type, method, linear), $"{type.Name}.{method} still writes a velocity itself");
                Check(!IlWiring.CallsAcrossAssemblies(type, method, angular), $"{type.Name}.{method} still writes a turning speed itself");
            }
            Assert.IsEmpty(missing, string.Join("; ", missing));
        }
    }
}
