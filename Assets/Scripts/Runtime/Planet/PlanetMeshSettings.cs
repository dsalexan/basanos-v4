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
        /// Grid mode for mesh generation.
        /// </summary>
        public enum GridMode {
            /// <summary>Triangular grid (subdivided icosahedron).</summary>
            Triangular,
            /// <summary>Hexagonal grid (dual subdivided icosahedron).</summary>
            Hexagonal,
            /// <summary>Mollweide projection (2D equal-area map).</summary>
            Mollweide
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
        /// Mode for determining cell colors.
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
            NormalStiffness,
            TangentialStiffness,
            LithosphereThickness,
            /// <summary>Color based on rigid upper mantle thickness.</summary>
            RigidUpperMantleThickness,
            /// <summary>Color based on geothermal gradient (°C/km). Blue=cold/low, Red=hot/high.</summary>
            GeothermalGradient,
            /// <summary>Color based on pore pressure ratio λ. Green=dry, Purple=overpressured.</summary>
            PorePressureRatio,
            /// <summary>Debug mode: passes through the Color field from MaterialData directly.</summary>
            Debug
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
        [Tooltip("Grid topology for mesh generation.")]
        public GridMode Mode = GridMode.Triangular;

        [FormerlySerializedAs("Subdivisions")]
        [Tooltip("Grid resolution level (0-15). Higher values produce more detailed geometry.")]
        [Range(0, 15)]
        public int Resolution = 3;

        [Header("Options")]
        [Tooltip("Automatically regenerate mesh when settings change.")]
        public bool AutoRegenerateMesh = false;

        [Tooltip("Central meridian offset in degrees for Mollweide projection. Positive values rotate eastward.")]
        [Range(-180f, 180f)]
        public float CentralMeridianOffset = 0f;

        [Header("Material")]
        [Tooltip("Material applied to the planet mesh. Uses URP/Lit default if null.")]
        public Material PlanetMaterial;

        [Header("Display")]
        [Tooltip("Visualization mode for the planet.")]
        public DisplayMode Display = DisplayMode.MeshOnly;

        [Header("Cell Coloring")]
        [Tooltip("Method for determining cell colors.")]
        public CellColorMode ColorMode = CellColorMode.CellIndex;
        #endregion
    }
}
