using UnityEngine;

namespace Overpower.Weapons
{
    /// <summary>
    /// Makes a beam pass through buildings - the "Through Walls" leaf of the laser path. With Max Walls below 0 it passes any number: Hitscan
    /// takes the Building layer out of its query (RemoveWallsFrom), so BeamResolver never sees a wall. With Max Walls 0 or more the walls stay in
    /// the query and BeamResolver lets that many through before one stops the beam. Only Building counts as a wall; anything else that stops a
    /// beam, and players (on the Default layer), still counts.
    /// Like every other laser leaf it gets a wind-up warning line - an instant beam gave nobody a way to react, so this leaf could not be balanced
    /// fairly by playing it. See WeaponDefinition.WindupSeconds, LaserWarningLine and Hitscan's beam-colour fields.
    /// </summary>
    [DisallowMultipleComponent]
    public class IgnoreWalls : MonoBehaviour
    {
        // The layer name, not a tuning value - the same way ProjectileMotor names Bullet and
        // DeadPlayer. Every building in the arena sits on this layer.
        private const string WallLayerName = "Building";

        [SerializeField, Tooltip("How many walls the beam goes through before the next one stops it (Lazer Larry: 1). Below 0 = any number.")]
        private int maxWalls = -1;
        public int MaxWalls => maxWalls;

        /// <summary>The same mask with the Building layer taken out of it.</summary>
        public int RemoveWallsFrom(int mask)
        {
            int layer = LayerMask.NameToLayer(WallLayerName);
            return layer >= 0 ? mask & ~(1 << layer) : mask;
        }
    }
}
