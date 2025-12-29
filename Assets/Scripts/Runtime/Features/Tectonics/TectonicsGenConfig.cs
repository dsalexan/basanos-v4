using System;
using UnityEngine;

namespace Basanos.Runtime.Features.Tectonics {
    /// <summary>
    /// Configuration parameters for tectonics generation.
    /// Adjust these to control the procedural generation of cratons, plates, and boundaries.
    /// </summary>
    [CreateAssetMenu(fileName = "TectonicsGenConfig", menuName = "Basanos/Tectonics Generation Config")]
    public class TectonicsGenConfig : ScriptableObject {
        
        #region General
        
        [Header("General")]
        [Tooltip("Random seed for deterministic generation.")]
        public int Seed = 42;
        
        [Tooltip("Grid resolution to use for generation.")]
        public int Resolution = 6;
        
        #endregion
        
        #region Cratons
        
        [Header("Cratons")]
        [Tooltip("Number of cratons to generate.")]
        [Range(1, 20)]
        public int CratonCount = 7;
        
        [Tooltip("Minimum size of each craton in cells.")]
        [Range(1, 500)]
        public int CratonSizeMin = 20;
        
        [Tooltip("Maximum size of each craton in cells.")]
        [Range(10, 1000)]
        public int CratonSizeMax = 80;
        
        [Tooltip("Randomness in craton shape (0 = circular, 1 = very irregular).")]
        [Range(0f, 1f)]
        public float CratonShapeRandomness = 0.4f;
        
        #endregion
        
        #region Continents
        
        [Header("Continents")]
        [Tooltip("Target fraction of surface covered by continental crust.")]
        [Range(0.1f, 0.6f)]
        public float TargetLandFraction = 0.29f;
        
        [Tooltip("Minimum halo size around cratons (in growth radius units).")]
        [Range(1, 50)]
        public int ContinentHaloMin = 5;
        
        [Tooltip("Maximum halo size around cratons (in growth radius units).")]
        [Range(5, 100)]
        public int ContinentHaloMax = 20;
        
        [Tooltip("Randomness in continent shape (0 = uniform, 1 = very irregular).")]
        [Range(0f, 1f)]
        public float ContinentShapeRandomness = 0.5f;
        
        #endregion
        
        #region Plates
        
        [Header("Plates")]
        [Tooltip("Number of tectonic plates to generate.")]
        [Range(3, 30)]
        public int PlateCount = 12;
        
        [Tooltip("Cost multiplier for plate boundaries crossing cratonic crust.")]
        [Range(1f, 100f)]
        public float CratonCrossingCost = 50f;
        
        [Tooltip("Cost multiplier for plate boundaries in continental interiors.")]
        [Range(1f, 20f)]
        public float ContinentalInteriorCost = 5f;
        
        #endregion
        
        #region Plate Kinematics
        
        [Header("Plate Kinematics")]
        [Tooltip("Minimum angular velocity magnitude (radians per time unit).")]
        [Range(0.001f, 0.1f)]
        public float AngularSpeedMin = 0.01f;
        
        [Tooltip("Maximum angular velocity magnitude (radians per time unit).")]
        [Range(0.01f, 0.5f)]
        public float AngularSpeedMax = 0.1f;
        
        #endregion
        
        #region Boundary Classification
        
        [Header("Boundary Classification")]
        [Tooltip("Approach velocity threshold for convergent classification.")]
        [Range(0.001f, 0.1f)]
        public float ConvergenceThreshold = 0.01f;
        
        [Tooltip("Approach velocity threshold for divergent classification.")]
        [Range(0.001f, 0.1f)]
        public float DivergenceThreshold = 0.01f;
        
        #endregion
        
        #region Crustal Properties
        
        [Header("Crustal Properties")]
        [Tooltip("Craton crustal thickness in km.")]
        public float CratonThickness = 45f;
        
        [Tooltip("Continental crustal thickness in km.")]
        public float ContinentalThickness = 35f;
        
        [Tooltip("Oceanic crustal thickness in km.")]
        public float OceanicThickness = 7f;
        
        [Tooltip("Craton lithosphere thickness in km.")]
        public float CratonLithosphereThickness = 200f;
        
        [Tooltip("Continental lithosphere thickness in km.")]
        public float ContinentalLithosphereThickness = 100f;
        
        [Tooltip("Oceanic lithosphere thickness in km.")]
        public float OceanicLithosphereThickness = 80f;
        
        #endregion
    }
}
