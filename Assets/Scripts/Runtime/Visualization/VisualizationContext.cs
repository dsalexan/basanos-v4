using Basanos.Runtime.Planet;
using Basanos.Utilities.Projection;

namespace Basanos.Runtime.Visualization {
    /// <summary>
    /// Readonly resolved visualization state shared by projection-aware consumers.
    /// </summary>
    public readonly struct VisualizationContext {
        public VisualizationContext(
            PlanetSettings planetSettings,
            float sphereRadius,
            int resolution,
            PlanetMeshSettings.DisplayMode displayMode,
            SphereProjectionType projectionType,
            double centralMeridianOffsetDegrees,
            double equatorOffsetDegrees,
            float sphereLayerScaleStep,
            float mapLayerDepthStep,
            int sharedGridEdgeBandCount,
            float sharedGridEdgeBandWidthFraction) {
            PlanetSettings = planetSettings;
            SphereRadius = sphereRadius;
            Resolution = resolution;
            DisplayMode = displayMode;
            ProjectionType = projectionType;
            CentralMeridianOffsetDegrees = centralMeridianOffsetDegrees;
            CentralMeridianOffsetRadians = centralMeridianOffsetDegrees * (System.Math.PI / 180d);
            EquatorOffsetDegrees = equatorOffsetDegrees;
            EquatorOffsetRadians = equatorOffsetDegrees * (System.Math.PI / 180d);
            SphereLayerScaleStep = sphereLayerScaleStep;
            MapLayerDepthStep = mapLayerDepthStep;
            SharedGridEdgeBandCount = sharedGridEdgeBandCount;
            SharedGridEdgeBandWidthFraction = sharedGridEdgeBandWidthFraction;
        }

        public PlanetSettings PlanetSettings { get; }

        public float SphereRadius { get; }

        public int Resolution { get; }

        public PlanetMeshSettings.DisplayMode DisplayMode { get; }

        public SphereProjectionType ProjectionType { get; }

        public double CentralMeridianOffsetDegrees { get; }

        public double CentralMeridianOffsetRadians { get; }

        public double EquatorOffsetDegrees { get; }

        public double EquatorOffsetRadians { get; }

        public float SphereLayerScaleStep { get; }

        public float MapLayerDepthStep { get; }

        public int SharedGridEdgeBandCount { get; }

        public float SharedGridEdgeBandWidthFraction { get; }

        public bool IsMollweide => ProjectionType == SphereProjectionType.Mollweide;

        public bool IsSphere => ProjectionType == SphereProjectionType.Orthographic3D;
    }
}
