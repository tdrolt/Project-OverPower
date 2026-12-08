using UnityEngine;

namespace Overpower.Combat
{
    /// <summary>Firebob's fire trail (card B4): where the pieces drop and where and how long each one burns. Flat on the floor.</summary>
    public static class FireTrailRule
    {
        public static bool DropsPiece(bool droppedAny, Vector3 lastDrop, Vector3 here, float spacing)
        {
            if (!droppedAny)
                return true;
            Vector3 step = here - lastDrop;
            step.y = 0f;
            return step.magnitude >= spacing;
        }

        public static bool PieceBurns(float droppedAt, float now, float pieceSeconds) => now - droppedAt < pieceSeconds;

        /// <summary>A piece burns at <paramref name="radius"/>, then <paramref name="spreadShare"/> wider once it has burnt
        /// <paramref name="spreadAfterSeconds"/>.</summary>
        public static float PieceRadius(float droppedAt, float now, float radius, float spreadAfterSeconds, float spreadShare) =>
            now - droppedAt >= spreadAfterSeconds ? radius * (1f + Mathf.Max(0f, spreadShare)) : radius;

        public static bool StandsIn(Vector3 piece, Vector3 point, float radius)
        {
            Vector3 offset = point - piece;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }
    }
}
