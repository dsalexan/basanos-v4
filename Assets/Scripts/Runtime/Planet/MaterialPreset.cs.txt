using System;
using UnityEngine;

namespace Basanos.Runtime.Planet {
    #region MaterialPreset
    
    /// <summary>
    /// ScriptableObject defining a material preset for tectonic analysis.
    /// Used to apply consistent material properties to groups of cells.
    /// </summary>
    [CreateAssetMenu(fileName = "MaterialPreset", menuName = "Basanos/Material Preset")]
    public class MaterialPreset : ScriptableObject {
        #region Material Classification
        
        [Header("Material Classification")]
        
        [Tooltip("Basement type: Oceanic or Continental")]
        public CrustalBasementType crustalBasement = CrustalBasementType.Oceanic;
        
        [Tooltip("Continental sub-type (only used if Basement is Continental)")]
        public ContinentalKind ContinentalKind = ContinentalKind.Generic;
        
        #endregion
        
        #region Mechanical Properties
        
        [Header("Mechanical Properties")]
        
        [Tooltip("Stiffness (Young's modulus proxy). Higher = stiffer.")]
        [Range(0.1f, 20f)]
        public float Stiffness = 1.0f;
        
        [Tooltip("Layer thickness for spring constant calculation.")]
        [Range(0.1f, 5f)]
        public float Thickness = 1.0f;
        
        #endregion
        
        #region Strength Parameters
        
        [Header("Strength Parameters")]
        
        [Tooltip("Tensile strength (T0). Higher = harder to rift.")]
        [Range(0.1f, 5f)]
        public float TensileStrength = 1.0f;
        
        [Tooltip("Cohesion (c). Higher = harder to shear without normal stress.")]
        [Range(0.1f, 3f)]
        public float Cohesion = 1.0f;
        
        [Tooltip("Friction coefficient (mu = tan(phi)). Affects shear strength under compression.")]
        [Range(0.1f, 1.2f)]
        public float FrictionCoeff = 0.6f;
        
        [Tooltip("Compressive yield threshold (C0). Higher = harder to thrust/pile up.")]
        [Range(0.5f, 5f)]
        public float CompressYield = 2.0f;
        
        #endregion
        
        #region Kinematic Parameters
        
        [Header("Kinematic Parameters")]
        
        [Tooltip("Mobility multiplier from force to velocity. Low = sluggish, high = responsive.")]
        [Range(0.1f, 3f)]
        public float Mobility = 1.0f;
        
        [Tooltip("Density proxy for subduction preference. Higher = heavier (more likely to subduct).")]
        [Range(0.5f, 1.5f)]
        public float DensityProxy = 1.0f;
        
        #endregion
        
        #region Sediment Modifier
        
        [Header("Sediment Modifier (optional)")]
        
        [Tooltip("If true, this preset represents a sediment modifier that multiplies strength values.")]
        public bool IsSedimentModifier = false;
        
        [Tooltip("Multiplier applied to tensile strength when sediment is present.")]
        [Range(0.3f, 1f)]
        public float SedimentTensileMultiplier = 0.7f;
        
        [Tooltip("Multiplier applied to cohesion when sediment is present.")]
        [Range(0.3f, 1f)]
        public float SedimentCohesionMultiplier = 0.7f;
        
        [Tooltip("Multiplier applied to friction coefficient when sediment is present.")]
        [Range(0.7f, 1f)]
        public float SedimentFrictionMultiplier = 0.9f;
        
        #endregion
        
        #region Methods
        
        /// <summary>
        /// Applies this preset to a PlanetCellData, optionally with sediment.
        /// </summary>
        /// <param name="sedimentThickness">Sediment thickness (0-1). If > 0, applies sediment modifiers.</param>
        /// <returns>A new PlanetCellData with this preset's values.</returns>
        public PlanetCellData ToCellData(float sedimentThickness = 0f) {
            float sedimentMod = Math.Clamp(sedimentThickness, 0f, 1f);
            
            // Apply sediment modifiers based on thickness
            float tensile = TensileStrength;
            float cohesion = Cohesion;
            float friction = FrictionCoeff;
            
            if (sedimentMod > 0 && !IsSedimentModifier) {
                // Lerp toward weakened values based on sediment thickness
                tensile *= Mathf.Lerp(1f, SedimentTensileMultiplier, sedimentMod);
                cohesion *= Mathf.Lerp(1f, SedimentCohesionMultiplier, sedimentMod);
                friction *= Mathf.Lerp(1f, SedimentFrictionMultiplier, sedimentMod);
            }
            
            return new PlanetCellData(
                Stiffness, Thickness,
                crustalBasement, ContinentalKind,
                sedimentThickness, 0.5f, // oceanicAge defaults to middle
                tensile, cohesion, friction, CompressYield,
                Mobility, DensityProxy);
        }
        
        /// <summary>
        /// Applies this preset's values to an existing PlanetCellData, preserving some fields.
        /// </summary>
        /// <param name="existing">The existing cell data.</param>
        /// <param name="preserveSediment">If true, preserves the existing sediment thickness.</param>
        /// <param name="preserveAge">If true, preserves the existing oceanic age.</param>
        /// <returns>A new PlanetCellData with updated values.</returns>
        public PlanetCellData ApplyTo(PlanetCellData existing, bool preserveSediment = true, bool preserveAge = true) {
            float sediment = preserveSediment ? existing.SedimentThickness : 0f;
            float age = preserveAge ? existing.OceanicAge : 0.5f;
            
            var result = ToCellData(sediment);
            result.OceanicAge = age;
            return result;
        }
        
        #endregion
        
        #region Static Preset Factories
        
        /// <summary>
        /// Creates a preset with craton defaults.
        /// </summary>
        public static MaterialPreset CreateCratonPreset() {
            var preset = CreateInstance<MaterialPreset>();
            preset.name = "CratonPreset";
            preset.crustalBasement = CrustalBasementType.Continental;
            preset.ContinentalKind = ContinentalKind.Craton;
            preset.Stiffness = (float)PlanetCellData.DefaultCratonStiffness;
            preset.TensileStrength = PlanetCellData.DefaultCratonTensileStrength;
            preset.Cohesion = PlanetCellData.DefaultCratonCohesion;
            preset.FrictionCoeff = 0.8f;
            preset.Mobility = PlanetCellData.DefaultCratonMobility;
            preset.DensityProxy = PlanetCellData.DefaultContinentalDensity;
            return preset;
        }
        
        /// <summary>
        /// Creates a preset with orogen defaults.
        /// </summary>
        public static MaterialPreset CreateOrogenPreset() {
            var preset = CreateInstance<MaterialPreset>();
            preset.name = "OrogenPreset";
            preset.crustalBasement = CrustalBasementType.Continental;
            preset.ContinentalKind = ContinentalKind.Orogen;
            preset.Stiffness = (float)PlanetCellData.DefaultContinentalStiffness * 0.5f;
            preset.TensileStrength = PlanetCellData.DefaultContinentalTensileStrength * 0.6f;
            preset.Cohesion = PlanetCellData.DefaultContinentalCohesion * 0.5f;
            preset.FrictionCoeff = 0.5f;
            preset.Mobility = PlanetCellData.DefaultOrogenMobility;
            preset.DensityProxy = PlanetCellData.DefaultContinentalDensity;
            return preset;
        }
        
        /// <summary>
        /// Creates a preset with generic continental defaults.
        /// </summary>
        public static MaterialPreset CreateContinentalPreset() {
            var preset = CreateInstance<MaterialPreset>();
            preset.name = "ContinentalPreset";
            preset.crustalBasement = CrustalBasementType.Continental;
            preset.ContinentalKind = ContinentalKind.Generic;
            preset.Stiffness = (float)PlanetCellData.DefaultContinentalStiffness;
            preset.TensileStrength = PlanetCellData.DefaultContinentalTensileStrength;
            preset.Cohesion = PlanetCellData.DefaultContinentalCohesion;
            preset.FrictionCoeff = PlanetCellData.DefaultFrictionCoeff;
            preset.Mobility = PlanetCellData.DefaultContinentalMobility;
            preset.DensityProxy = PlanetCellData.DefaultContinentalDensity;
            return preset;
        }
        
        /// <summary>
        /// Creates a preset with young oceanic crust defaults.
        /// </summary>
        public static MaterialPreset CreateOceanicYoungPreset() {
            var preset = CreateInstance<MaterialPreset>();
            preset.name = "OceanicYoungPreset";
            preset.crustalBasement = CrustalBasementType.Oceanic;
            preset.Stiffness = (float)PlanetCellData.DefaultOceanicStiffness * 0.5f;
            preset.TensileStrength = 0.3f;
            preset.Cohesion = 0.3f;
            preset.FrictionCoeff = 0.4f;
            preset.Mobility = 1.5f;
            preset.DensityProxy = PlanetCellData.DefaultOceanicDensity;
            return preset;
        }
        
        /// <summary>
        /// Creates a preset with old oceanic crust defaults.
        /// </summary>
        public static MaterialPreset CreateOceanicOldPreset() {
            var preset = CreateInstance<MaterialPreset>();
            preset.name = "OceanicOldPreset";
            preset.crustalBasement = CrustalBasementType.Oceanic;
            preset.Stiffness = (float)PlanetCellData.DefaultOceanicStiffness;
            preset.TensileStrength = 0.8f;
            preset.Cohesion = 0.7f;
            preset.FrictionCoeff = 0.5f;
            preset.Mobility = 0.8f;
            preset.DensityProxy = PlanetCellData.DefaultOceanicDensity * 1.1f;
            return preset;
        }
        
        #endregion
    }
    
    #endregion
}
