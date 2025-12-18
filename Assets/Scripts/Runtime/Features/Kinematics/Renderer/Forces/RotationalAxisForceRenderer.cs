using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region RotationalAxisForceRenderer
    
    /// <summary>
    /// Renders visualization for RotationalAxisForce objects.
    /// Displays rotation axis arrows, rotation circles, and motion arcs.
    /// Unlike PointTractionForce, the axis is fixed (Euler pole) and does not depend on feature centroid.
    /// </summary>
    public class RotationalAxisForceRenderer : MonoBehaviour {
        #region Configuration
        
        [Header("Force Renderer Settings")]
        public ForceRendererSettings Settings = new ForceRendererSettings();
        
        [Header("Motion Preview Settings")]
        [Tooltip("Display mode for motion arrows")]
        public MotionArcMode MotionMode = MotionArcMode.Single;
        
        [Header("Motion Arc Length Mode")]
        [Tooltip("When true, all motion arcs have fixed length based on cell size")]
        public bool UseFixedArcLength = false;
        
        #endregion
        
        #region Fields
        
        private ForceRenderingStorage _storage = new ForceRenderingStorage();
        
        #endregion
        
        #region Unity Lifecycle
        
        void OnDestroy() {
            Clear();
        }
        
        #endregion
        
        #region Public API
        
        /// <summary>
        /// Sets up the visualization for rotational axis forces.
        /// </summary>
        public void Setup(List<RotationalAxisForce> forces, float sphereRadius,
                         Double3? featureCentroid = null, int resolution = 0,
                         List<Double3> featurePolygon = null) {
            Clear();
            
            if (forces == null || forces.Count == 0) return;
            
            var scaledValues = BaseForceRenderer.ComputeScaledValues(sphereRadius, Settings, resolution);
            bool isMollweide = BaseForceRenderer.IsMollweideProjection();
            
            var builder = new ForceVisualizationBuilder(transform, scaledValues, Settings, isMollweide, sphereRadius);
            var core = new ForceRenderingCore(builder, _storage, Settings, scaledValues, isMollweide, resolution, featurePolygon);
            
            for (int i = 0; i < forces.Count; i++) {
                var force = forces[i];
                if (!force.IsPreviewVisible) continue;
                
                // Extract data: axis is fixed (Euler pole), velocity is uniform
                var data = new ForceRenderData {
                    Axis = force.Axis,
                    AngularVelocity = force.GetAngularVelocity(featureCentroid ?? force.Axis),
                    Color = force.Color,
                    OpacityMultiplier = i == 0 ? 1f : 0.85f,
                    Index = i,
                    MarkerType = MarkerType.CirclePair,  // Both poles
                    IsVisible = true
                };
                
                core.RenderForce(data, featureCentroid, MotionMode, UseFixedArcLength, showCentroidMarker: false);
            }
        }
        
        /// <summary>
        /// Clears all visualization objects.
        /// </summary>
        public void Clear() {
            _storage.Clear();
        }
        
        #endregion
    }
    
    #endregion
}
