using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region Force Rendering Storage
    
    /// <summary>
    /// Storage container for all rendering objects created by ForceRenderingCore.
    /// Consolidates the various lists needed for cleanup.
    /// </summary>
    public class ForceRenderingStorage {
        public List<GameObject> AxisArrowObjects = new List<GameObject>();
        public List<Mesh> AxisArrowMeshes = new List<Mesh>();
        public List<Material> AxisMaterials = new List<Material>();
        
        public List<GameObject> RotationCircleObjects = new List<GameObject>();
        public List<Material> LineMaterials = new List<Material>();
        
        public List<GameObject> MarkerObjects = new List<GameObject>();
        public List<Mesh> MarkerMeshes = new List<Mesh>();
        
        public List<GameObject> MotionArcObjects = new List<GameObject>();
        public List<Material> MotionArcMaterials = new List<Material>();
        
        public List<GameObject> CentroidMarkerObjects = new List<GameObject>();
        
        /// <summary>
        /// Clears and destroys all stored objects.
        /// </summary>
        public void Clear() {
            BaseForceRenderer.DestroyGameObjectsAndClear(AxisArrowObjects);
            BaseForceRenderer.DestroyAndClear(AxisArrowMeshes);
            BaseForceRenderer.DestroyAndClear(AxisMaterials);
            
            BaseForceRenderer.DestroyGameObjectsAndClear(RotationCircleObjects);
            BaseForceRenderer.DestroyAndClear(LineMaterials);
            
            BaseForceRenderer.DestroyGameObjectsAndClear(MarkerObjects);
            BaseForceRenderer.DestroyAndClear(MarkerMeshes);
            
            BaseForceRenderer.DestroyGameObjectsAndClear(MotionArcObjects);
            BaseForceRenderer.DestroyAndClear(MotionArcMaterials);
            
            BaseForceRenderer.DestroyGameObjectsAndClear(CentroidMarkerObjects);
        }
    }
    
    #endregion
    
    #region ForceRenderingCore
    
    /// <summary>
    /// Core rendering orchestration for force visualizations.
    /// Provides high-level methods that combine axis arrows, rotation circles, and motion arcs.
    /// Uses ForceVisualizationBuilder for actual object creation.
    /// </summary>
    public class ForceRenderingCore {
        #region Fields
        
        private readonly ForceVisualizationBuilder _builder;
        private readonly ForceRenderingStorage _storage;
        private readonly ForceRendererSettings _settings;
        private readonly ForceRendererScaledValues _scaledValues;
        private readonly bool _isMollweide;
        private readonly int _resolution;
        private readonly List<Double3> _featurePolygon;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Creates a new ForceRenderingCore.
        /// </summary>
        /// <param name="builder">The visualization builder for creating primitives.</param>
        /// <param name="storage">Storage for created objects.</param>
        /// <param name="settings">Renderer settings.</param>
        /// <param name="scaledValues">Pre-computed scaled values.</param>
        /// <param name="isMollweide">Whether Mollweide projection is active.</param>
        /// <param name="resolution">Mesh resolution for cell-based calculations.</param>
        /// <param name="featurePolygon">Optional feature polygon for cell-based motion arcs.</param>
        public ForceRenderingCore(
            ForceVisualizationBuilder builder,
            ForceRenderingStorage storage,
            ForceRendererSettings settings,
            ForceRendererScaledValues scaledValues,
            bool isMollweide,
            int resolution = 0,
            List<Double3> featurePolygon = null) {
            
            _builder = builder;
            _storage = storage;
            _settings = settings;
            _scaledValues = scaledValues;
            _isMollweide = isMollweide;
            _resolution = resolution;
            _featurePolygon = featurePolygon;
        }
        
        #endregion
        
        #region Public API
        
        /// <summary>
        /// Renders a complete force visualization: axis arrow, rotation circle, and optional marker.
        /// Does NOT render motion arcs (use RenderMotionArcs separately for more control).
        /// </summary>
        /// <param name="data">Force render data.</param>
        /// <param name="featureCentroid">Feature centroid for rotation circle positioning.</param>
        public void RenderForceBase(ForceRenderData data, Double3? featureCentroid) {
            if (!data.IsVisible) return;
            
            // Axis arrow
            _builder.CreateAxisArrow(data.Axis, data.Index, data.Color, data.OpacityMultiplier,
                _storage.AxisArrowObjects, _storage.AxisArrowMeshes, _storage.AxisMaterials);
            
            // Pole markers for 2D mode
            if (_isMollweide) {
                RenderPoleMarkers2D(data);
            }
            
            // Rotation circle
            _builder.CreateRotationCircle(data.Axis, featureCentroid, data.Index, data.Color, data.OpacityMultiplier,
                _storage.RotationCircleObjects, _storage.LineMaterials);
            
            // Force-specific marker
            RenderMarker(data);
        }
        
        /// <summary>
        /// Renders a complete force visualization including motion arcs.
        /// </summary>
        /// <param name="data">Force render data.</param>
        /// <param name="featureCentroid">Feature centroid for positioning.</param>
        /// <param name="motionMode">Motion arc display mode.</param>
        /// <param name="useFixedArcLength">Whether to use fixed arc length.</param>
        /// <param name="showCentroidMarker">Whether to show centroid marker in Single mode.</param>
        public void RenderForce(ForceRenderData data, Double3? featureCentroid, 
                               MotionArcMode motionMode, bool useFixedArcLength,
                               bool showCentroidMarker = true) {
            if (!data.IsVisible) return;
            
            RenderForceBase(data, featureCentroid);
            
            // Motion arcs
            if (featureCentroid.HasValue && Math.Abs(data.AngularVelocity) > 0.001) {
                RenderMotionArcs(data.Axis, data.AngularVelocity, featureCentroid.Value, 
                                data.Index, data.Color, motionMode, useFixedArcLength, showCentroidMarker);
            }
        }
        
        /// <summary>
        /// Renders motion arcs based on the specified mode.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angularVelocity">Angular velocity.</param>
        /// <param name="featureCentroid">Feature centroid.</param>
        /// <param name="index">Index for naming.</param>
        /// <param name="color">Arc color.</param>
        /// <param name="mode">Motion arc display mode.</param>
        /// <param name="useFixedArcLength">Whether to use fixed arc length.</param>
        /// <param name="showCentroidMarker">Whether to show centroid marker in Single mode.</param>
        public void RenderMotionArcs(Double3 axis, double angularVelocity, Double3 featureCentroid,
                                    int index, Color color, MotionArcMode mode, 
                                    bool useFixedArcLength, bool showCentroidMarker = true) {
            bool hasPolygon = _featurePolygon != null && _featurePolygon.Count >= 3 && _resolution > 0;
            
            switch (mode) {
                case MotionArcMode.Single:
                    _builder.CreateMotionArc(axis, angularVelocity, featureCentroid, index, color,
                        useFixedArcLength, _storage.MotionArcObjects, _storage.MotionArcMaterials);
                    if (showCentroidMarker) {
                        _builder.CreateCentroidMarker(featureCentroid, color, _storage.CentroidMarkerObjects);
                    }
                    break;
                    
                case MotionArcMode.Boundary:
                    if (hasPolygon) {
                        _builder.CreateBoundaryCellMotionArcs(axis, angularVelocity, _resolution,
                            _featurePolygon, color, useFixedArcLength, _storage.MotionArcObjects);
                    } else {
                        // Fallback to single mode
                        _builder.CreateMotionArc(axis, angularVelocity, featureCentroid, index, color,
                            useFixedArcLength, _storage.MotionArcObjects, _storage.MotionArcMaterials);
                    }
                    break;
                    
                case MotionArcMode.Cell:
                    if (hasPolygon) {
                        _builder.CreateAllCellMotionArcs(axis, angularVelocity, _resolution,
                            _featurePolygon, color, useFixedArcLength, _storage.MotionArcObjects);
                    } else {
                        // Fallback to single mode
                        _builder.CreateMotionArc(axis, angularVelocity, featureCentroid, index, color,
                            useFixedArcLength, _storage.MotionArcObjects, _storage.MotionArcMaterials);
                    }
                    break;
                    
                case MotionArcMode.Components:
                    if (hasPolygon) {
                        _builder.CreateComponentMotionArcs(axis, angularVelocity, _resolution,
                            _featurePolygon, color, useFixedArcLength, _storage.MotionArcObjects);
                    } else {
                        // Fallback to single mode
                        _builder.CreateMotionArc(axis, angularVelocity, featureCentroid, index, color,
                            useFixedArcLength, _storage.MotionArcObjects, _storage.MotionArcMaterials);
                    }
                    break;
            }
        }
        
        /// <summary>
        /// Renders only axis arrow and rotation circle (no motion arcs or markers).
        /// Useful for trench forces that have custom motion arc logic.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="index">Index for naming.</param>
        /// <param name="color">Color.</param>
        /// <param name="opacityMultiplier">Opacity multiplier.</param>
        /// <param name="featureCentroid">Feature centroid for rotation circle.</param>
        public void RenderAxisAndCircle(Double3 axis, int index, Color color, 
                                       float opacityMultiplier, Double3? featureCentroid) {
            _builder.CreateAxisArrow(axis, index, color, opacityMultiplier,
                _storage.AxisArrowObjects, _storage.AxisArrowMeshes, _storage.AxisMaterials, "TrenchAxisArrow");
            
            if (_isMollweide) {
                Color poleColor = new Color(color.r, color.g, color.b, color.a * opacityMultiplier);
                _builder.CreatePoleMarker2D(axis.normalized, poleColor, "NorthPole", _storage.AxisArrowObjects);
                _builder.CreatePoleMarker2D(-axis.normalized, poleColor * 0.6f, "SouthPole", _storage.AxisArrowObjects);
            }
        }
        
        #endregion
        
        #region Private Methods
        
        void RenderMarker(ForceRenderData data) {
            switch (data.MarkerType) {
                case MarkerType.Diamond:
                    if (data.MarkerPosition.HasValue) {
                        _builder.CreateDiamondMarker(data.MarkerPosition.Value, data.Color, data.OpacityMultiplier,
                            _storage.MarkerObjects, _storage.MarkerMeshes);
                    }
                    break;
                    
                case MarkerType.Circle:
                    Color circleColor = new Color(data.Color.r, data.Color.g, data.Color.b, 
                                                  data.Color.a * data.OpacityMultiplier);
                    _builder.CreateCircleMarker(data.Axis, circleColor, _storage.MarkerObjects, 
                        _storage.MarkerMeshes, null, 1.2f);
                    break;
                    
                case MarkerType.CirclePair:
                    Color northColor = new Color(data.Color.r, data.Color.g, data.Color.b, 
                                                 data.Color.a * data.OpacityMultiplier);
                    Color southColor = new Color(data.Color.r, data.Color.g, data.Color.b, 
                                                 data.Color.a * data.OpacityMultiplier * 0.5f);
                    _builder.CreateCircleMarker(data.Axis, northColor, _storage.MarkerObjects, 
                        _storage.MarkerMeshes, null, 1.2f);
                    _builder.CreateCircleMarker(-data.Axis, southColor, _storage.MarkerObjects, 
                        _storage.MarkerMeshes, null, 1.2f);
                    break;
                    
                case MarkerType.None:
                default:
                    break;
            }
        }
        
        void RenderPoleMarkers2D(ForceRenderData data) {
            Color northColor = new Color(data.Color.r, data.Color.g, data.Color.b, 
                                         data.Color.a * data.OpacityMultiplier);
            Color southColor = northColor * 0.6f;
            
            _builder.CreatePoleMarker2D(data.Axis.normalized, northColor, "NorthPole", _storage.AxisArrowObjects);
            _builder.CreatePoleMarker2D(-data.Axis.normalized, southColor, "SouthPole", _storage.AxisArrowObjects);
        }
        
        #endregion
    }
    
    #endregion
}




