using System;
using System.Collections.Generic;
using Basanos.Topology.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    /// <summary>
    /// Builder class that creates shared rendering objects for force visualizations.
    /// Consolidates common rendering code used across PointTraction, RotationalAxis, and TrenchTraction renderers.
    /// </summary>
    public class ForceVisualizationBuilder {
        #region Constants
        
        /// <summary>
        /// Line width multiplier for 2D Mollweide projection.
        /// Lines appear thinner in 2D so we scale them up.
        /// </summary>
        private const float MollweideLineWidthMultiplier = 1.5f;
        
        #endregion
        
        #region Fields
        
        private readonly Transform _parent;
        private readonly ForceRendererScaledValues _scaledValues;
        private readonly ForceRendererSettings _settings;
        private readonly bool _isMollweide;
        private readonly float _sphereRadius;
        
        #endregion
        
        #region Constructor
        
        /// <summary>
        /// Creates a new ForceVisualizationBuilder.
        /// </summary>
        /// <param name="parent">Parent transform for created objects.</param>
        /// <param name="scaledValues">Pre-computed scaled rendering values.</param>
        /// <param name="settings">Renderer settings.</param>
        /// <param name="isMollweide">Whether Mollweide 2D projection is active.</param>
        /// <param name="sphereRadius">Radius of the planet sphere.</param>
        public ForceVisualizationBuilder(
            Transform parent,
            ForceRendererScaledValues scaledValues,
            ForceRendererSettings settings,
            bool isMollweide,
            float sphereRadius) {
            
            _parent = parent;
            _scaledValues = scaledValues;
            _settings = settings;
            _isMollweide = isMollweide;
            _sphereRadius = sphereRadius;
        }
        
        #endregion
        
        #region Line Width Helpers
        
        /// <summary>
        /// Returns the line width adjusted for the current projection mode.
        /// In Mollweide (2D) mode, lines are scaled up for better visibility.
        /// </summary>
        float GetLineWidth(float baseWidth) {
            return _isMollweide ? baseWidth * MollweideLineWidthMultiplier : baseWidth;
        }
        
        #endregion
        
        #region Axis Arrows
        
        /// <summary>
        /// Creates an axis arrow visualization (3D mesh or 2D line depending on projection mode).
        /// </summary>
        /// <param name="axis">Rotation axis direction.</param>
        /// <param name="index">Index for naming.</param>
        /// <param name="color">Arrow color.</param>
        /// <param name="opacityMultiplier">Opacity multiplier (0-1).</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <param name="meshes">List to store created meshes (3D mode only).</param>
        /// <param name="materials">List to store created materials.</param>
        /// <param name="namePrefix">Optional name prefix for the object.</param>
        /// <returns>The created axis arrow GameObject.</returns>
        public GameObject CreateAxisArrow(
            Double3 axis, 
            int index, 
            Color color, 
            float opacityMultiplier,
            List<GameObject> objects, 
            List<Mesh> meshes, 
            List<Material> materials,
            string namePrefix = "AxisArrow") {
            
            Double3 normalizedAxis = axis.normalized;
            Color arrowColor = new Color(color.r, color.g, color.b, color.a * opacityMultiplier);
            
            var axisArrowObject = BaseForceRenderer.CreateChildObject(_parent, $"{namePrefix}_{index}");
            objects.Add(axisArrowObject);
            
            if (_isMollweide) {
                CreateAxisArrow2D(axisArrowObject, normalizedAxis, arrowColor);
            } else {
                CreateAxisArrow3D(axisArrowObject, normalizedAxis, arrowColor, meshes, materials, index);
            }
            
            return axisArrowObject;
        }
        
        void CreateAxisArrow2D(GameObject obj, Double3 normalizedAxis, Color color) {
            // In Mollweide projection, render the axis as 2 concentric circles at the projected position
            // since a line between poles isn't very useful in 2D
            Vector3 center = BaseForceRenderer.ProjectPosition(normalizedAxis, _sphereRadius);
            
            float outerRadius = _scaledValues.ConeRadius * 1.2f;
            float innerRadius = _scaledValues.ConeRadius * 0.6f;
            int segments = 24;
            
            // Create outer circle
            var outerCircle = new GameObject("OuterCircle");
            outerCircle.transform.SetParent(obj.transform, worldPositionStays: false);
            var outerRenderer = outerCircle.AddComponent<LineRenderer>();
            ConfigureAxisCircleRenderer(outerRenderer, center, outerRadius, segments, color);
            
            // Create inner circle
            var innerCircle = new GameObject("InnerCircle");
            innerCircle.transform.SetParent(obj.transform, worldPositionStays: false);
            var innerRenderer = innerCircle.AddComponent<LineRenderer>();
            ConfigureAxisCircleRenderer(innerRenderer, center, innerRadius, segments, color);
        }
        
        void ConfigureAxisCircleRenderer(LineRenderer renderer, Vector3 center, float radius, int segments, Color color) {
            renderer.material = BaseForceRenderer.GetMotionArcMaterial();
            renderer.useWorldSpace = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.alignment = LineAlignment.TransformZ;
            renderer.loop = true;
            
            renderer.positionCount = segments;
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius;
                renderer.SetPosition(i, center + offset);
            }
            
            renderer.startColor = color;
            renderer.endColor = color;
            float axisLineWidth = GetLineWidth(_scaledValues.ArcLineWidth);
            renderer.startWidth = axisLineWidth;
            renderer.endWidth = axisLineWidth;
        }
        
        void CreateAxisArrow3D(GameObject obj, Double3 normalizedAxis, Color color, 
                              List<Mesh> meshes, List<Material> materials, int index) {
            var meshFilter = obj.AddComponent<MeshFilter>();
            var meshRenderer = obj.AddComponent<MeshRenderer>();
            
            var material = BaseForceRenderer.CreateAxisMaterial(color);
            materials.Add(material);
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            
            float extension = _sphereRadius * 1.15f;
            Vector3 northPole = (normalizedAxis * extension).ToVector3();
            Vector3 southPole = (-normalizedAxis * extension).ToVector3();
            
            var mesh = new Mesh { name = $"AxisArrowMesh_{index}" };
            meshes.Add(mesh);
            meshFilter.mesh = mesh;
            
            BaseForceRenderer.BuildArrowMesh(mesh, southPole, northPole,
                _scaledValues.ShaftRadius, _scaledValues.ConeRadius, _scaledValues.ConeLength,
                _settings.ArrowSegments);
        }
        
        #endregion
        
        #region Pole/Circle Markers
        
        /// <summary>
        /// Creates a 2D pole marker (circle outline at projected position).
        /// </summary>
        /// <param name="position">Position on sphere.</param>
        /// <param name="color">Marker color.</param>
        /// <param name="name">Object name.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <param name="sizeMultiplier">Size multiplier for marker (default 0.8).</param>
        /// <returns>The created marker GameObject.</returns>
        public GameObject CreatePoleMarker2D(
            Double3 position, 
            Color color, 
            string name,
            List<GameObject> objects,
            float sizeMultiplier = 0.8f) {
            
            var markerObj = BaseForceRenderer.CreateChildObject(_parent, name);
            objects.Add(markerObj);
            
            var lineRenderer = markerObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            lineRenderer.alignment = LineAlignment.TransformZ;
            
            Vector3 center = BaseForceRenderer.ProjectPosition(position, _sphereRadius);
            float markerSize = _scaledValues.ConeRadius * sizeMultiplier;
            
            int segments = 16;
            lineRenderer.positionCount = segments;
            for (int i = 0; i < segments; i++) {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * markerSize;
                lineRenderer.SetPosition(i, center + offset);
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            float poleMarkerWidth = GetLineWidth(_scaledValues.ArcLineWidth * 0.5f);
            lineRenderer.startWidth = poleMarkerWidth;
            lineRenderer.endWidth = poleMarkerWidth;
            
            return markerObj;
        }
        
        /// <summary>
        /// Creates a circle marker (2D or 3D depending on projection mode).
        /// </summary>
        /// <param name="position">Position on sphere.</param>
        /// <param name="color">Marker color.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <param name="meshes">List to store created meshes (3D mode only).</param>
        /// <param name="materials">List to store created materials (3D mode only).</param>
        /// <param name="sizeMultiplier">Size multiplier (default 0.8).</param>
        /// <param name="segments">Number of segments for circle (default 12).</param>
        /// <returns>The created marker GameObject.</returns>
        public GameObject CreateCircleMarker(
            Double3 position,
            Color color,
            List<GameObject> objects,
            List<Mesh> meshes = null,
            List<Material> materials = null,
            float sizeMultiplier = 0.8f,
            int segments = 12) {
            
            var markerObj = BaseForceRenderer.CreateChildObject(_parent, "CircleMarker");
            objects.Add(markerObj);
            
            float markerSize = _scaledValues.ConeRadius * sizeMultiplier;
            
            if (_isMollweide) {
                var lineRenderer = markerObj.AddComponent<LineRenderer>();
                lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
                lineRenderer.useWorldSpace = false;
                lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lineRenderer.receiveShadows = false;
                lineRenderer.loop = true;
                lineRenderer.alignment = LineAlignment.TransformZ;
                
                Vector3 center = BaseForceRenderer.ProjectPosition(position, _sphereRadius);
                
                lineRenderer.positionCount = segments;
                for (int i = 0; i < segments; i++) {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * markerSize;
                    lineRenderer.SetPosition(i, center + offset);
                }
                
                lineRenderer.startColor = color;
                lineRenderer.endColor = color;
                float circleMarkerWidth = GetLineWidth(_scaledValues.ArcLineWidth * 0.5f);
                lineRenderer.startWidth = circleMarkerWidth;
                lineRenderer.endWidth = circleMarkerWidth;
            } else {
                var meshFilter = markerObj.AddComponent<MeshFilter>();
                var meshRenderer = markerObj.AddComponent<MeshRenderer>();
                
                var mesh = new Mesh();
                meshes?.Add(mesh);
                meshFilter.mesh = mesh;
                
                Vector3 pos = (position.normalized * (_sphereRadius + _scaledValues.ArcHeight)).ToVector3();
                BaseForceRenderer.BuildMarkerMesh(mesh, pos, position.normalized.ToVector3(), markerSize);
                
                var material = BaseForceRenderer.CreateAxisMaterial(color);
                materials?.Add(material);
                meshRenderer.material = material;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }
            
            return markerObj;
        }
        
        /// <summary>
        /// Creates a centroid marker circle.
        /// </summary>
        /// <param name="centroid">Centroid position on sphere.</param>
        /// <param name="color">Marker color.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <returns>The created marker GameObject.</returns>
        public GameObject CreateCentroidMarker(
            Double3 centroid,
            Color color,
            List<GameObject> objects) {
            
            Double3 normalizedCentroid = centroid.normalized;
            float markerRadius = _scaledValues.CentroidMarkerRadius;
            
            var markerObj = BaseForceRenderer.CreateChildObject(_parent, "CentroidMarker");
            objects.Add(markerObj);
            
            var lineRenderer = markerObj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            int numPoints = _settings.CentroidMarkerSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            if (_isMollweide) {
                Vector3 center = BaseForceRenderer.ProjectPosition(normalizedCentroid, _sphereRadius);
                float radius2D = markerRadius * 0.5f;
                
                for (int i = 0; i < numPoints; i++) {
                    float t = (float)i / _settings.CentroidMarkerSegments;
                    float angle = t * Mathf.PI * 2f;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius2D;
                    lineRenderer.SetPosition(i, center + offset);
                }
            } else {
                float markerHeight = _sphereRadius + _scaledValues.ArcHeight * 1.5f;
                Vector3 markerCenter = (normalizedCentroid * markerHeight).ToVector3();
                
                BaseForceRenderer.GetPerpendicularVectors(normalizedCentroid.ToVector3(), 
                    out Vector3 perp1, out Vector3 perp2);
                
                for (int i = 0; i < numPoints; i++) {
                    float t = (float)i / _settings.CentroidMarkerSegments;
                    float angle = t * Mathf.PI * 2f;
                    Vector3 offset = (perp1 * Mathf.Cos(angle) + perp2 * Mathf.Sin(angle)) * markerRadius;
                    lineRenderer.SetPosition(i, markerCenter + offset);
                }
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            float centroidMarkerWidth = GetLineWidth(_scaledValues.MotionArcLineWidth * 0.5f);
            lineRenderer.startWidth = centroidMarkerWidth;
            lineRenderer.endWidth = centroidMarkerWidth;
            
            return markerObj;
        }
        
        #endregion
        
        #region Diamond Markers (Anchor Points)
        
        /// <summary>
        /// Creates a diamond-shaped marker for anchor points.
        /// </summary>
        /// <param name="position">Position on sphere.</param>
        /// <param name="color">Marker color.</param>
        /// <param name="opacityMultiplier">Opacity multiplier.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <param name="meshes">List to store created meshes (3D mode only).</param>
        /// <returns>The created marker GameObject.</returns>
        public GameObject CreateDiamondMarker(
            Double3 position,
            Color color,
            float opacityMultiplier,
            List<GameObject> objects,
            List<Mesh> meshes) {
            
            var markerObj = BaseForceRenderer.CreateChildObject(_parent, "DiamondMarker");
            objects.Add(markerObj);
            
            float markerSize = _scaledValues.ConeRadius * 1.5f;
            Color markerColor = new Color(color.r, color.g, color.b, color.a * opacityMultiplier);
            
            if (_isMollweide) {
                CreateDiamondMarker2D(markerObj, position, markerColor, markerSize);
            } else {
                CreateDiamondMarker3D(markerObj, position, markerColor, markerSize, meshes);
            }
            
            return markerObj;
        }
        
        void CreateDiamondMarker2D(GameObject obj, Double3 position, Color color, float markerSize) {
            var lineRenderer = obj.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            lineRenderer.alignment = LineAlignment.TransformZ;
            
            Vector3 center = BaseForceRenderer.ProjectPosition(position, _sphereRadius);
            float size2D = markerSize * 0.5f;
            
            // Diamond shape (4 points)
            lineRenderer.positionCount = 4;
            lineRenderer.SetPosition(0, center + new Vector3(0, size2D, 0));
            lineRenderer.SetPosition(1, center + new Vector3(size2D, 0, 0));
            lineRenderer.SetPosition(2, center + new Vector3(0, -size2D, 0));
            lineRenderer.SetPosition(3, center + new Vector3(-size2D, 0, 0));
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            float diamondMarkerWidth = GetLineWidth(_scaledValues.ArcLineWidth * 0.5f);
            lineRenderer.startWidth = diamondMarkerWidth;
            lineRenderer.endWidth = diamondMarkerWidth;
        }
        
        void CreateDiamondMarker3D(GameObject obj, Double3 position, Color color, float markerSize, List<Mesh> meshes) {
            var meshFilter = obj.AddComponent<MeshFilter>();
            var meshRenderer = obj.AddComponent<MeshRenderer>();
            
            var mesh = new Mesh();
            meshes.Add(mesh);
            meshFilter.mesh = mesh;
            
            Vector3 anchorPos = (position.normalized * (_sphereRadius + _scaledValues.ArcHeight)).ToVector3();
            Vector3 innerPos = (position.normalized * (_sphereRadius - markerSize * 0.5f)).ToVector3();
            Vector3 outerPos = (position.normalized * (_sphereRadius + _scaledValues.ArcHeight + markerSize)).ToVector3();
            
            Double3 up = position.normalized;
            Double3 perp1 = Math.Abs(up.y) < 0.9 
                ? Double3.Cross(up, Double3.up).normalized 
                : Double3.Cross(up, Double3.right).normalized;
            Double3 perp2 = Double3.Cross(up, perp1).normalized;
            
            float baseRadius = markerSize * 0.4f;
            Vector3 base1 = anchorPos + (perp1 * baseRadius).ToVector3();
            Vector3 base2 = anchorPos + (perp2 * baseRadius).ToVector3();
            Vector3 base3 = anchorPos - (perp1 * baseRadius).ToVector3();
            Vector3 base4 = anchorPos - (perp2 * baseRadius).ToVector3();
            
            mesh.vertices = new Vector3[] { innerPos, base1, base2, base3, base4, outerPos };
            mesh.triangles = new int[] {
                0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1,
                5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4
            };
            mesh.RecalculateNormals();
            
            var material = BaseForceRenderer.CreateAxisMaterial(color);
            meshRenderer.material = material;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }
        
        #endregion
        
        #region Rotation Circles
        
        /// <summary>
        /// Creates a rotation circle visualization around an axis.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="centroid">Optional feature centroid for colatitude calculation.</param>
        /// <param name="index">Index for naming.</param>
        /// <param name="color">Circle color.</param>
        /// <param name="opacityMultiplier">Opacity multiplier.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <param name="materials">List to store created materials.</param>
        /// <returns>The created rotation circle GameObject.</returns>
        public GameObject CreateRotationCircle(
            Double3 axis,
            Double3? centroid,
            int index,
            Color color,
            float opacityMultiplier,
            List<GameObject> objects,
            List<Material> materials) {
            
            Double3 normalizedAxis = axis.normalized;
            
            double colatitude = SphericalRenderingUtils.CalculateColatitude(centroid, normalizedAxis);
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            
            float circleSurfaceRadius = (float)(_sphereRadius * sinColat * (1.0 + _scaledValues.ArcHeight / _sphereRadius));
            float circleSurfaceHeight = (float)(_sphereRadius * cosColat * (1.0 + _scaledValues.ArcHeight / _sphereRadius));
            
            SphericalRenderingUtils.GetAxisTangents(normalizedAxis, out Double3 tangent, out Double3 bitangent);
            
            var circleObject = BaseForceRenderer.CreateChildObject(_parent, $"RotationCircle_{index}");
            objects.Add(circleObject);
            
            var material = new Material(BaseForceRenderer.GetLineMaterial());
            materials.Add(material);
            
            var lineRenderer = circleObject.AddComponent<LineRenderer>();
            lineRenderer.material = material;
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.loop = true;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            int numPoints = _settings.ArcSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / _settings.ArcSegments;
                float angle = t * Mathf.PI * 2f;
                
                Double3 pointOnCircle = tangent * Math.Cos(angle) + bitangent * Math.Sin(angle);
                Double3 point3D = pointOnCircle * circleSurfaceRadius + normalizedAxis * circleSurfaceHeight;
                
                if (_isMollweide) {
                    Double3 unitPoint = (pointOnCircle * sinColat + normalizedAxis * cosColat).normalized;
                    lineRenderer.SetPosition(i, BaseForceRenderer.ProjectPosition(unitPoint, _sphereRadius));
                } else {
                    lineRenderer.SetPosition(i, point3D.ToVector3());
                }
            }
            
            Color transparentColor = new Color(color.r, color.g, color.b, _settings.ArcAlpha * opacityMultiplier);
            lineRenderer.startColor = transparentColor;
            lineRenderer.endColor = transparentColor;
            float arcLineWidth = GetLineWidth(_scaledValues.ArcLineWidth);
            lineRenderer.startWidth = arcLineWidth;
            lineRenderer.endWidth = arcLineWidth;
            
            return circleObject;
        }
        
        #endregion
        
        #region Motion Arcs
        
        /// <summary>
        /// Creates a single motion arc visualization.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angularVelocity">Angular velocity in degrees per million years.</param>
        /// <param name="startPosition">Start position (typically feature centroid).</param>
        /// <param name="index">Index for naming.</param>
        /// <param name="color">Arc color.</param>
        /// <param name="useFixedArcLength">Whether to use fixed arc length.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <param name="materials">List to store created materials.</param>
        /// <returns>The created motion arc GameObject, or null if arc is too small.</returns>
        public GameObject CreateMotionArc(
            Double3 axis,
            double angularVelocity,
            Double3 startPosition,
            int index,
            Color color,
            bool useFixedArcLength,
            List<GameObject> objects,
            List<Material> materials) {
            
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedPosition = startPosition.normalized;
            
            double rotationAngleDegrees = angularVelocity * _settings.MotionPreviewTimeMy;
            double rotationAngleRad = useFixedArcLength 
                ? (_scaledValues.FixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            if (Math.Abs(rotationAngleRad) < 0.001) return null;
            
            var material = new Material(BaseForceRenderer.GetMotionArcMaterial());
            material.color = color;
            materials.Add(material);
            
            var arcObject = BaseForceRenderer.CreateChildObject(_parent, $"MotionArc_{index}");
            objects.Add(arcObject);
            
            var lineRenderer = arcObject.AddComponent<LineRenderer>();
            lineRenderer.material = material;
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            float motionHeight = _scaledValues.ArcHeight * 1.5f;
            var circleParams = SphericalRenderingUtils.CalculateSmallCircleParams(
                normalizedPosition, normalizedAxis, _sphereRadius, motionHeight, 0, 180);
            
            int numSegments = Math.Max(8, (int)(Math.Abs(rotationAngleDegrees) / 3));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            Double3 lastPoint = Double3.zero;
            Double3 lastUnitPoint = Double3.zero;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                Double3 point = SphericalRenderingUtils.GetPointOnSmallCircle(
                    circleParams.StartDirection, circleParams.Bitangent, normalizedAxis,
                    angle, circleParams.SurfaceRadius, circleParams.SurfaceHeight);
                    
                Double3 unitPoint = SphericalRenderingUtils.GetUnitPointOnSmallCircle(
                    circleParams.StartDirection, circleParams.Bitangent, normalizedAxis,
                    angle, circleParams.SinColat, circleParams.CosColat);
                
                if (_isMollweide) {
                    lineRenderer.SetPosition(i, BaseForceRenderer.ProjectPosition(unitPoint, _sphereRadius));
                } else {
                    lineRenderer.SetPosition(i, point.ToVector3());
                }
                
                if (i == numPoints - 1) {
                    lastPoint = point;
                    lastUnitPoint = unitPoint;
                }
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            float motionLineWidth = GetLineWidth(_scaledValues.MotionArcLineWidth);
            lineRenderer.startWidth = motionLineWidth;
            lineRenderer.endWidth = motionLineWidth;
            
            // Add arrow head
            CreateMotionArrowHead(lastPoint, lastUnitPoint, rotationAngleRad, normalizedAxis,
                circleParams, color, motionLineWidth, _scaledValues.MotionArrowHeadLength,
                $"MotionArrowHead_{index}", objects);
            
            return arcObject;
        }
        
        /// <summary>
        /// Creates a motion arc for a single cell position.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angularVelocity">Angular velocity.</param>
        /// <param name="cellPosition">Cell position on sphere.</param>
        /// <param name="color">Arc color.</param>
        /// <param name="lineWidth">Line width.</param>
        /// <param name="arrowHeadLength">Arrow head length.</param>
        /// <param name="useFixedArcLength">Whether to use fixed arc length.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        /// <returns>The created cell motion arc GameObject, or null if skipped.</returns>
        public GameObject CreateCellMotionArc(
            Double3 axis,
            double angularVelocity,
            Double3 cellPosition,
            Color color,
            float lineWidth,
            float arrowHeadLength,
            bool useFixedArcLength,
            List<GameObject> objects) {
            
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedPosition = cellPosition.normalized;
            
            double rotationAngleDegrees = angularVelocity * _settings.MotionPreviewTimeMy;
            double rotationAngleRad = useFixedArcLength 
                ? (_scaledValues.FixedArcAngleRad * Math.Sign(angularVelocity))
                : (rotationAngleDegrees * Double3.Deg2Rad);
            
            if (Math.Abs(rotationAngleRad) < 0.001) return null;
            
            float motionHeight = _scaledValues.ArcHeight * 1.5f;
            var circleParams = SphericalRenderingUtils.CalculateSmallCircleParams(
                normalizedPosition, normalizedAxis, _sphereRadius, motionHeight);
            
            // Skip cells too close to the poles
            if (!circleParams.IsValid) return null;
            
            var arcObject = BaseForceRenderer.CreateChildObject(_parent, "CellMotionArc");
            objects.Add(arcObject);
            
            var lineRenderer = arcObject.AddComponent<LineRenderer>();
            lineRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            lineRenderer.useWorldSpace = false;
            lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lineRenderer.receiveShadows = false;
            lineRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            
            int numSegments = Math.Max(5, (int)(Math.Abs(rotationAngleDegrees) / 5));
            int numPoints = numSegments + 1;
            lineRenderer.positionCount = numPoints;
            
            Double3 lastPoint = Double3.zero;
            Double3 lastUnitPoint = Double3.zero;
            
            for (int i = 0; i < numPoints; i++) {
                float t = (float)i / numSegments;
                double angle = t * rotationAngleRad;
                
                Double3 point = SphericalRenderingUtils.GetPointOnSmallCircle(
                    circleParams.StartDirection, circleParams.Bitangent, normalizedAxis,
                    angle, circleParams.SurfaceRadius, circleParams.SurfaceHeight);
                    
                Double3 unitPoint = SphericalRenderingUtils.GetUnitPointOnSmallCircle(
                    circleParams.StartDirection, circleParams.Bitangent, normalizedAxis,
                    angle, circleParams.SinColat, circleParams.CosColat);
                
                if (_isMollweide) {
                    lineRenderer.SetPosition(i, BaseForceRenderer.ProjectPosition(unitPoint, _sphereRadius));
                } else {
                    lineRenderer.SetPosition(i, point.ToVector3());
                }
                
                if (i == numPoints - 1) {
                    lastPoint = point;
                    lastUnitPoint = unitPoint;
                }
            }
            
            lineRenderer.startColor = color;
            lineRenderer.endColor = color;
            float cellLineWidth = GetLineWidth(lineWidth);
            lineRenderer.startWidth = cellLineWidth;
            lineRenderer.endWidth = cellLineWidth;
            
            // Add arrow head
            CreateMotionArrowHead(lastPoint, lastUnitPoint, rotationAngleRad, normalizedAxis,
                circleParams, color, cellLineWidth, arrowHeadLength, "CellMotionArrowHead", objects);
            
            return arcObject;
        }
        
        /// <summary>
        /// Creates a motion arrow head at the end of a motion arc.
        /// </summary>
        void CreateMotionArrowHead(
            Double3 tipPoint,
            Double3 tipUnitPoint,
            double rotationAngleRad,
            Double3 axis,
            SmallCircleParams circleParams,
            Color color,
            float lineWidth,
            float arrowHeadLength,
            string name,
            List<GameObject> objects) {
            
            var arrowObj = BaseForceRenderer.CreateChildObject(_parent, name);
            objects.Add(arrowObj);
            
            var arrowRenderer = arrowObj.AddComponent<LineRenderer>();
            arrowRenderer.material = BaseForceRenderer.GetMotionArcMaterial();
            arrowRenderer.useWorldSpace = false;
            arrowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            arrowRenderer.receiveShadows = false;
            arrowRenderer.alignment = _isMollweide ? LineAlignment.TransformZ : LineAlignment.View;
            arrowRenderer.positionCount = 3;
            
            if (_isMollweide) {
                CreateMotionArrowHead2D(arrowRenderer, tipUnitPoint, rotationAngleRad, axis,
                    circleParams, arrowHeadLength);
            } else {
                CreateMotionArrowHead3D(arrowRenderer, tipPoint, rotationAngleRad, axis,
                    circleParams, arrowHeadLength);
            }
            
            arrowRenderer.startColor = color;
            arrowRenderer.endColor = color;
            arrowRenderer.startWidth = lineWidth;
            arrowRenderer.endWidth = lineWidth;
        }
        
        void CreateMotionArrowHead2D(
            LineRenderer renderer,
            Double3 tipUnitPoint,
            double rotationAngleRad,
            Double3 axis,
            SmallCircleParams circleParams,
            float arrowHeadLength) {
            
            Vector3 tipPos2D = BaseForceRenderer.ProjectPosition(tipUnitPoint, _sphereRadius);
            
            // Calculate 2D direction from a small backward step
            double smallAngle = 0.01 * Math.Sign(rotationAngleRad);
            Double3 prevUnitPoint = SphericalRenderingUtils.GetUnitPointOnSmallCircle(
                circleParams.StartDirection, circleParams.Bitangent, axis,
                rotationAngleRad - smallAngle, circleParams.SinColat, circleParams.CosColat);
            Vector3 prevPos2D = BaseForceRenderer.ProjectPosition(prevUnitPoint, _sphereRadius);
            
            Vector3 dir2D = BaseForceRenderer.SafeDirection2D(prevPos2D, tipPos2D, Vector3.up);
            Vector3 perp2D = new Vector3(-dir2D.y, dir2D.x, 0);
            
            float headLen2D = arrowHeadLength * 0.5f;
            Vector3 leftEnd2D = tipPos2D - dir2D * headLen2D + perp2D * headLen2D * 0.5f;
            Vector3 rightEnd2D = tipPos2D - dir2D * headLen2D - perp2D * headLen2D * 0.5f;
            
            renderer.SetPosition(0, leftEnd2D);
            renderer.SetPosition(1, tipPos2D);
            renderer.SetPosition(2, rightEnd2D);
        }
        
        void CreateMotionArrowHead3D(
            LineRenderer renderer,
            Double3 tipPoint,
            double rotationAngleRad,
            Double3 axis,
            SmallCircleParams circleParams,
            float arrowHeadLength) {
            
            Double3 tangent = SphericalRenderingUtils.CalculateArcTangent(
                circleParams.StartDirection, circleParams.Bitangent, rotationAngleRad);
            
            Double3 radial = (tipPoint - axis * circleParams.SurfaceHeight).normalized;
            
            float headAngleRad = _settings.MotionArrowHeadAngle * Mathf.Deg2Rad;
            SphericalRenderingUtils.CalculateArrowWings(tangent, radial, headAngleRad, 
                out Double3 leftWing, out Double3 rightWing);
            
            Double3 leftEnd = tipPoint + leftWing * arrowHeadLength;
            Double3 rightEnd = tipPoint + rightWing * arrowHeadLength;
            
            renderer.SetPosition(0, leftEnd.ToVector3());
            renderer.SetPosition(1, tipPoint.ToVector3());
            renderer.SetPosition(2, rightEnd.ToVector3());
        }
        
        #endregion
        
        #region Cell-Based Motion Arcs
        
        /// <summary>
        /// Creates motion arcs for all boundary cells of a feature polygon.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angularVelocity">Angular velocity.</param>
        /// <param name="resolution">Mesh resolution.</param>
        /// <param name="polygon">Feature polygon vertices.</param>
        /// <param name="color">Arc color.</param>
        /// <param name="useFixedArcLength">Whether to use fixed arc length.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        public void CreateBoundaryCellMotionArcs(
            Double3 axis,
            double angularVelocity,
            int resolution,
            List<Double3> polygon,
            Color color,
            bool useFixedArcLength,
            List<GameObject> objects) {
            
            var collection = CellCollection.FromPolygon(resolution, polygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            var boundaryCells = collection.TraceBoundary();
            if (boundaryCells == null || boundaryCells.Count == 0) return;
            
            var dual = collection.Dual;
            
            foreach (var cellIndex in boundaryCells) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                CreateCellMotionArc(axis, angularVelocity, cellCenter, color,
                    _scaledValues.BoundaryArcLineWidth, _scaledValues.BoundaryArrowHeadLength,
                    useFixedArcLength, objects);
            }
        }
        
        /// <summary>
        /// Creates motion arcs for all cells in a feature polygon.
        /// </summary>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angularVelocity">Angular velocity.</param>
        /// <param name="resolution">Mesh resolution.</param>
        /// <param name="polygon">Feature polygon vertices.</param>
        /// <param name="color">Arc color.</param>
        /// <param name="useFixedArcLength">Whether to use fixed arc length.</param>
        /// <param name="objects">List to store created GameObjects.</param>
        public void CreateAllCellMotionArcs(
            Double3 axis,
            double angularVelocity,
            int resolution,
            List<Double3> polygon,
            Color color,
            bool useFixedArcLength,
            List<GameObject> objects) {
            
            var collection = CellCollection.FromPolygon(resolution, polygon);
            if (collection == null || collection.Set.Count == 0) return;
            
            var dual = collection.Dual;
            
            foreach (var cellIndex in collection.Set) {
                var cell = dual.GetCell(cellIndex);
                if (cell == null) continue;
                
                Double3 cellCenter = cell.Centre.normalized;
                CreateCellMotionArc(axis, angularVelocity, cellCenter, color,
                    _scaledValues.CellArcLineWidth, _scaledValues.CellArrowHeadLength,
                    useFixedArcLength, objects);
            }
        }
        
        #endregion
    }
}
