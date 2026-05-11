using UnityEngine;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Shared metadata conventions for planet-mesh fill and directed edge-band surfaces.
    /// </summary>
    public static class PlanetMeshSurfaceMetadata {
        public const int MaxEdgeSlotsPerCell = 6;
        public const float FillSurfaceKind = 0f;
        public const float BorderSurfaceKind = 1f;

        // Display/readability cap that keeps a visible fill region even when users request many wide bands.
        public const float MaxTotalBorderWidthFraction = 0.72f;
        public const float SphereBorderLiftFraction = 0.00075f;
        public const float MollweideBorderDepthLiftFraction = -0.0008f;

        public static Vector4 CreateFillMetadata() {
            return new Vector4(FillSurfaceKind, 0f, 0f, 0f);
        }

        public static float ResolveBorderBandWidthFraction(int edgeBandCount, float requestedBandWidthFraction) {
            int safeBandCount = Mathf.Max(1, edgeBandCount);
            float safeRequestedWidth = Mathf.Max(0.0001f, requestedBandWidthFraction);
            return Mathf.Min(safeRequestedWidth, MaxTotalBorderWidthFraction / safeBandCount);
        }

        public static Vector4 CreateBorderMetadata(int edgeSlot, int bandIndex, float bandDepth) {
            return new Vector4(
                BorderSurfaceKind,
                Mathf.Clamp01(bandDepth),
                Mathf.Clamp(edgeSlot, 0, MaxEdgeSlotsPerCell - 1),
                Mathf.Max(0, bandIndex));
        }
    }
}
