using UnityEngine;

namespace SuryaP4
{
    /// <summary>Validates Puzzle 4 surface requirements against the player's Up axis.</summary>
    public static class P4GravityValidator
    {
        private const float MinimumUpDot = .995f;

        public static float UpAlignment(FirstPersonController player, Vector3 expectedUp)
        {
            if (player == null || expectedUp.sqrMagnitude < 1e-6f) return -1f;
            return Vector3.Dot(player.Up.normalized, expectedUp.normalized);
        }

        public static bool HasExpectedUp(FirstPersonController player, Vector3 expectedUp)
        {
            return UpAlignment(player, expectedUp) > MinimumUpDot;
        }

        public static string SurfaceName(Vector3 expectedUp)
        {
            Vector3 up = expectedUp.sqrMagnitude > 1e-6f ? expectedUp.normalized : Vector3.up;
            if (Vector3.Dot(up, Vector3.up) > .8f) return "FLOOR";
            if (Vector3.Dot(up, Vector3.down) > .8f) return "CEILING";
            return up.x > 0f ? "LEFT WALL" : "RIGHT WALL";
        }
    }
}
