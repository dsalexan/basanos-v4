using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Kinematics.Forces;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region PointTractionForceRenderer
    
    /// <summary>
    /// Renders visualization for PointTractionForce objects.
    /// Displays anchor markers, rotation axis arrows, rotation circles, and motion arcs.
    /// </summary>
    public class PointTractionForceRenderer : MonoBehaviour {
        #region Configuration
        
        [Header("Force Renderer Settings")]
        public ForceRendererSettings Settings = new ForceRendererSettings();
        
        [Header("Motion Preview Settings")]
        [Tooltip("Display mode for motion arrows")]
        public MotionArcMode MotionMode = MotionArcMode.Single;
        
        [Header("Motion Arc Length Mode")]
        [Tooltip("When true, all motion arcs have fixed length based on cell size")]
        public bool UseFixedArcLength = false;
        
        [Header("Composite Rotation")]
        [Tooltip("When true, shows a single composite rotation combining all forces")]
        public bool ShowCompositeRotation = false;
        public Color CompositeRotationColor = Color.white;
        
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
        /// Sets up the visualization for point traction forces.
        /// </summary>
        public void Setup(List<PointTractionForce> forces, float sphereRadius, 
                         Double3? featureCentroid = null, int resolution = 0,
                         List<Double3> featurePolygon = null) {
            Clear();
            
            if (forces == null || forces.Count == 0) return;
            
            var scaledValues = BaseForceRenderer.ComputeScaledValues(sphereRadius, Settings, resolution);
            bool isMollweide = BaseForceRenderer.IsMollweideProjection();
            Double3 centroid = featureCentroid ?? Double3.up;
            
            var builder = new ForceVisualizationBuilder(transform, scaledValues, Settings, isMollweide, sphereRadius);
            var core = new ForceRenderingCore(builder, _storage, Settings, scaledValues, isMollweide, resolution, featurePolygon);
            
            if (ShowCompositeRotation) {
                SetupCompositeRotation(core, forces, centroid, featureCentroid);
            } else {
                SetupIndividualForces(core, forces, centroid, featureCentroid);
            }
        }
        
        /// <summary>
        /// Clears all visualization objects.
        /// </summary>
        public void Clear() {
            _storage.Clear();
        }
        
        #endregion
        
        #region Setup Methods
        
        void SetupIndividualForces(ForceRenderingCore core, List<PointTractionForce> forces, 
                                   Double3 centroid, Double3? featureCentroid) {
            for (int i = 0; i < forces.Count; i++) {
                var force = forces[i];
                if (!force.IsPreviewVisible) continue;
                
                // Extract data: axis and velocity depend on feature centroid
                var data = new ForceRenderData {
                    Axis = force.GetRotationAxis(centroid),
                    AngularVelocity = force.GetAngularVelocity(centroid),
                    Color = force.Color,
                    OpacityMultiplier = i == 0 ? 1f : 0.85f,
                    Index = i,
                    MarkerPosition = force.AnchorPoint,
                    MarkerType = MarkerType.Diamond,  // Anchor point marker
                    IsVisible = true
                };
                
                core.RenderForce(data, featureCentroid, MotionMode, UseFixedArcLength, 
                                showCentroidMarker: MotionMode == MotionArcMode.Single);
            }
        }
        
        void SetupCompositeRotation(ForceRenderingCore core, List<PointTractionForce> forces, 
                                    Double3 centroid, Double3? featureCentroid) {
            var (compositeAxis, compositeVelocity) = CalculateCompositeRotation(forces, centroid);
            
            if (Math.Abs(compositeVelocity) > 0.001) {
                var data = new ForceRenderData {
                    Axis = compositeAxis,
                    AngularVelocity = compositeVelocity,
                    Color = CompositeRotationColor,
                    OpacityMultiplier = 1f,
                    Index = 0,
                    MarkerType = MarkerType.None,
                    IsVisible = true
                };
                
                core.RenderForce(data, featureCentroid, MotionArcMode.Single, UseFixedArcLength, 
                                showCentroidMarker: false);
            }
        }
        
        #endregion
        
        #region Composite Rotation
        
        /// <summary>
        /// Calculates the composite rotation from all visible forces.
        /// </summary>
        (Double3 axis, double angularVelocity) CalculateCompositeRotation(List<PointTractionForce> forces, Double3 featureCentroid) {
            if (forces == null || forces.Count == 0)
                return (Double3.up, 0.0);
            
            Double3 compositeAngularVelocityVector = Double3.zero;
            
            foreach (var force in forces) {
                if (!force.IsPreviewVisible) continue;
                
                Double3 axis = force.GetRotationAxis(featureCentroid);
                double velocity = force.GetAngularVelocity(featureCentroid);
                
                compositeAngularVelocityVector += axis * velocity;
            }
            
            double magnitude = compositeAngularVelocityVector.magnitude;
            if (magnitude < Double3.kEpsilon)
                return (Double3.up, 0.0);
            
            return (compositeAngularVelocityVector.normalized, magnitude);
        }
        
        #endregion
    }
    
    #endregion
}
