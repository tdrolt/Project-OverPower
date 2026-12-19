using UnityEngine;

namespace Overpower.Arena
{
    /// <summary>
    /// One home for every fact about the Barrier layer: its name, its bit, and the two combined masks callers need.
    /// Lazily cached, like GroundSnap.GroundMask: LayerMask.NameToLayer must never run from a MonoBehaviour's static
    /// initialiser (it throws TypeInitializationException the first time the type is touched - see PlayerDisplacement's
    /// blockMask comment), only from Awake, Start or a lazy static like this. Logs once and falls back to 0 (no bit at
    /// all) if the layer is missing, rather than throwing and taking the whole match down with it.
    /// </summary>
    public static class ArenaLayers
    {
        public const string BarrierLayerName = "Barrier";

        /// <summary>Heal Herbert's Dome wall: stops a walking body, a dash, a zip, a knockback and a pull, never a shot or a blink.</summary>
        public const string DomeLayerName = "Dome";

        /// <summary>Charge Charlie's guided missile: nothing but a gun's shot ever asks for this layer, so it blocks no body, ability or sight.</summary>
        public const string MissileLayerName = "Missile";

        private static int barrierBit = -1; // -1 = not yet resolved
        private static int domeBit = -1;
        private static int missileBit = -1;
        private static int wallsAndBarriers = -1;
        private static int bodiesWallsAndBarriers = -1;
        private static bool loggedMissing;

        /// <summary>The Barrier layer's own bit (1 &lt;&lt; its layer index), or 0 if the layer doesn't exist.</summary>
        public static int Barrier
        {
            get
            {
                if (barrierBit < 0)
                    barrierBit = Resolve(BarrierLayerName);
                return barrierBit;
            }
        }

        /// <summary>The Dome layer's own bit, or 0 if the layer doesn't exist.</summary>
        public static int Dome
        {
            get
            {
                if (domeBit < 0)
                    domeBit = Resolve(DomeLayerName);
                return domeBit;
            }
        }

        /// <summary>The Missile layer's own bit, or 0 if the layer doesn't exist.</summary>
        public static int Missile
        {
            get
            {
                if (missileBit < 0)
                    missileBit = Resolve(MissileLayerName);
                return missileBit;
            }
        }

        /// <summary>Building + Barrier + Dome: what a Forced shove (a knockback, a pull) stops at, like a wall. Being shoved isn't
        /// the player's own move, so a shoved player stops against a barrier rather than being carried over it (Q10).</summary>
        public static int WallsAndBarriers
        {
            get
            {
                if (wallsAndBarriers < 0)
                    wallsAndBarriers = LayerMask.GetMask("Building") | Barrier | Dome;
                return wallsAndBarriers;
            }
        }

        /// <summary>Default + Building + Barrier + Dome: every layer a player's own body can be blocked by at once - a
        /// blink or portal's fit check, a dummy's knockback sweep.</summary>
        public static int BodiesWallsAndBarriers
        {
            get
            {
                if (bodiesWallsAndBarriers < 0)
                    bodiesWallsAndBarriers = LayerMask.GetMask("Default", "Building") | Barrier | Dome;
                return bodiesWallsAndBarriers;
            }
        }

        private static int Resolve(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0)
                return 1 << layer;

            if (!loggedMissing)
            {
                Debug.LogError($"[ArenaLayers] The '{layerName}' layer does not exist (ProjectSettings/TagManager.asset: Barrier is " +
                                "layer 8, Dome layer 9, Missile layer 10) - every check on it falls back to no bit at all.");
                loggedMissing = true;
            }
            return 0;
        }
    }
}
