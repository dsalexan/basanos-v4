using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Basanos.Runtime.Planet {
    /// <summary>
    /// Configuration for planet mesh generation and visualization.
    /// </summary>
    [CreateAssetMenu(fileName = "PlanetMeshSettings", menuName = "Basanos/Planet Mesh Settings")]
    public class PlanetMeshSettings : ScriptableObject {
        #region Enums
        /// <summary>
        /// Spherical mesh topology used to lay out cells on the planet.
        /// </summary>
        public enum TopologyMode {
            /// <summary>Triangular grid (subdivided icosahedron).</summary>
            Triangular,
            /// <summary>Hexagonal / pentagonal dual grid (dual subdivided icosahedron).</summary>
            Hexagonal
        }

        /// <summary>
        /// Display mode for planet visualization.
        /// </summary>
        public enum DisplayMode {
            /// <summary>Render only the mesh geometry.</summary>
            MeshOnly,
            /// <summary>Render mesh with H3 grid overlay.</summary>
            H3Overlay
        }

        /// <summary>
        /// Authored base mode for determining planet cell colors. Runtime analysis visuals paint
        /// through grid color overlay providers instead of adding analysis-specific enum values here.
        /// </summary>
        public enum CellColorMode {
            /// <summary>Color based on cell index (rainbow distribution). Selected cells show as blue gradient.</summary>
            CellIndex,
            /// <summary>Color based on stiffness value from planet data.</summary>
            Stiffness,
            /// <summary>Color based on thickness value from planet data.</summary>
            Thickness,
            /// <summary>Color based on feature membership. Uses feature's visual color or light grey if not part of any feature.</summary>
            Features,
            /// <summary>Color based on basement type (Oceanic/Continental).</summary>
            Basement,
            /// <summary>Color based on continental kind (Generic/Craton/Orogen).</summary>
            ContinentalKind,
            /// <summary>Color based on sediment thickness (0-1).</summary>
            SedimentThickness,
            /// <summary>Color based on oceanic age (0-1).</summary>
            OceanicAge,
            /// <summary>Color based on tensile strength value.</summary>
            TensileStrength,
            /// <summary>Color based on cohesion value.</summary>
            Cohesion,
            /// <summary>Color based on friction coefficient.</summary>
            FrictionCoeff,
            /// <summary>Color based on compressive yield threshold.</summary>
            CompressYield,
            /// <summary>Color based on temperature (°C). Blue=cold, Red=hot.</summary>
            Temperature,
            /// <summary>Color based on hydration (ppm H2O). Tan=dry, Blue=wet.</summary>
            Hydration,
            /// <summary>Color based on density proxy value.</summary>
            DensityProxy,
            /// <summary>Color based on cell clustering from edge failure analysis.</summary>
            Clustering,
            /// <summary>Color based on tectonic plate index.</summary>
            Plate,
            /// <summary>Color based on crust type (Continental/Oceanic/Craton).</summary>
            CrustType,
            NormalStiffness = 19,
            TangentialStiffness = 20,
            LithosphereThickness = 21,
            /// <summary>Color based on rigid upper mantle thickness.</summary>
            RigidUpperMantleThickness = 22,
            /// <summary>Color based on geothermal gradient (°C/km). Blue=cold/low, Red=hot/high.</summary>
            GeothermalGradient = 23,
            /// <summary>Color based on pore pressure ratio λ. Green=dry, Purple=overpressured.</summary>
            PorePressureRatio = 24,
            /// <summary>Debug mode: passes through the Color field from MaterialData directly.</summary>
            Debug = 25
        }
        
        /// <summary>
        /// Mode for determining edge colors between cells.
        /// </summary>
        public enum EdgeColorMode {
            /// <summary>Use _EdgeColor from material (flat color for all edges).</summary>
            FlatColor,
            /// <summary>Edge color matches the cell's face color.</summary>
            SameAsCell,
            /// <summary>Edge is a darker shade of the cell color.</summary>
            DarkerShade,
            /// <summary>Rainbow color based on neighbour index (R, G, B, C, M, Y).</summary>
            NeighbourIndex,
            /// <summary>Custom per-edge colors from dictionary lookup.</summary>
            Custom,
            /// <summary>Color based on tectonic failure mode (Rift, Thrust, Transform, etc.).</summary>
            TectonicFailure
        }
        
        /// <summary>
        /// Mode for generating feature meshes.
        /// </summary>
        public enum FeatureMeshMode {
            /// <summary>Generate mesh from cell grid (detailed, with edges).</summary>
            Cells,
            /// <summary>Generate mesh from raw polygon vertices (simple triangulation).</summary>
            RawPolygons
        }
        #endregion

        #region Fields

        [Tooltip("Reference to global planet settings.")]
        public PlanetSettings PlanetSettings;
        
        [Header("Mesh Generation")]
        [FormerlySerializedAs("Mode")]
        [Tooltip("Spherical mesh topology for planet generation. This changes the cell layout on the sphere, not the active map projection.")]
        public TopologyMode Topology = TopologyMode.Hexagonal;

        [FormerlySerializedAs("Subdivisions")]
        [HideInInspector]
        [Tooltip("Grid resolution level (0-15). Higher values produce more detailed geometry.")]
        [Range(0, 15)]
        public int Resolution = 3;

        [Header("Options")]
        [Tooltip("Automatically regenerate mesh when settings change.")]
        public bool AutoRegenerateMesh = false;

        [Header("Material")]
        [Tooltip("Material applied to the planet mesh. Uses URP/Lit default if null.")]
        public Material PlanetMaterial;

        [Header("Display")]
        [Tooltip("Visualization mode for the planet.")]
        public DisplayMode Display = DisplayMode.MeshOnly;

        [Header("Cell Coloring")]
        [HideInInspector]
        [Tooltip("Method for determining cell colors.")]
        public CellColorMode ColorMode = CellColorMode.CellIndex;
        #endregion

        private void OnValidate() {
            Topology = NormalizeTopologyMode(Topology);
        }

        public static TopologyMode NormalizeTopologyMode(TopologyMode topology) {
            return (int)topology == (int)TopologyMode.Triangular
                ? TopologyMode.Triangular
                : TopologyMode.Hexagonal;
        }

    }
}
