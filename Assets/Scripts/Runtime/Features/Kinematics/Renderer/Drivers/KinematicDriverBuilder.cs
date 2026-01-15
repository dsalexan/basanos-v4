using System;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Drivers {
    public class KinematicDriverBuilder : MonoBehaviour {
        public Feature DriverFeature;
        public Feature ParentFeature;
        public int Resolution;
        public float SphereRadius;
        public SphereProjectionType Projection;

        private RotationAxisBuilder _rotationAxisBuilder = null;
        private RotationCircleBuilder _rotationCircleBuilder = null;
        private VelocityArrowsBuilder _velocityArrowsBuilder = null;
        private CircleBuilder _circleBuilder = null;
        private TrenchBuilder _trenchBuilder = null;
            
        public PlanetProjectionDefinition PlanetProjectionDefinition => new() {
            Projection = Projection,
            Radius = SphereRadius
        };
        
        #region Statics

        public static int Segments = 32;
        public static double MotionPreviewTimeMy = 10.0;
        public static VelocityVisualizationMode VelocityVisualizationMode = VelocityVisualizationMode.Centre;
        public static bool FixedVelocityLength = false;
        
        #endregion

        /// <summary>
        /// Renders a driver feature's visualization.
        /// </summary>
        public void Render(Feature driverFeature, Feature parentFeature, int resolution, float sphereRadius, SphereProjectionType projection) {
            DriverFeature = driverFeature;
            ParentFeature = parentFeature;
            Resolution = resolution;
            SphereRadius = sphereRadius;
            Projection = projection;

            // Visibility check
            bool isVisible = DriverFeature != null && DriverFeature.HasDriverData && DriverFeature.DriverData.IsPreviewVisible;
            if (gameObject.activeSelf != isVisible) gameObject.SetActive(isVisible);
            if (!isVisible) return;

            // Clear previous builds
            if (_rotationAxisBuilder) _rotationAxisBuilder.Clear();
            if (_rotationCircleBuilder) _rotationCircleBuilder.Clear();
            if (_velocityArrowsBuilder) _velocityArrowsBuilder.Clear();
            if (_circleBuilder) _circleBuilder.Clear();
            if (_trenchBuilder) _trenchBuilder.Clear();

            RenderRotationAxis();
            RenderRotationCircle();
            RenderVelocityArrows();
            RenderMarker();
            RenderTrench();
            RenderSubductionZone();
        }

        public void RenderRotationAxis() {
            if (DriverFeature.Type is not (FeatureType.RotationalAxisDriver or FeatureType.PointVelocityDriver)) return;
            
            if (!_rotationAxisBuilder) {
                var rotationAxis = GameObjectUtils.CreateChild(transform, "RotationAxis");
                _rotationAxisBuilder = rotationAxis.AddComponent<RotationAxisBuilder>();
            }

            var cellCollection = FeatureDataCache.GetCellCollection(ParentFeature, Resolution);
            var centre = cellCollection.GetCentre();
            
            Double3 normalizedAxis = DriverFeature.DriverData.GetRotationAxis(centre);

            AxisDefinition axisDefinition = new() {
                Axis = normalizedAxis,
                ConeLength = 0.12f,
                ConeRadius = 0.04f,
                ShaftRadius = 0.015f,
                Segments = Segments
            };
            
            float lineWidth = 0.0075f * SphereRadius;
            
            _rotationAxisBuilder.Build(PlanetProjectionDefinition, axisDefinition, lineWidth, DriverFeature.DriverData.Color);
        }

        public void RenderRotationCircle() {
            if (!DriverFeature.IsDriver) return;
            
            if (!_rotationCircleBuilder) {
                var rotationCircle = GameObjectUtils.CreateChild(transform, "RotationCircle");
                _rotationCircleBuilder = rotationCircle.AddComponent<RotationCircleBuilder>();
            }
        
            var cellCollection = FeatureDataCache.GetCellCollection(ParentFeature, Resolution);
            var centre = cellCollection.GetCentre();
            
            Double3 normalizedAxis = DriverFeature.DriverData.GetRotationAxis(centre);
            
            var rotationCircleDefinition = new GreatCircleDefinition() {
                Radius = SphereRadius * 1.01f,
                Axis = normalizedAxis,
                Point = centre,
                LineWidth = 0.003f * SphereRadius,
                Segments = Segments * 2
            };
            _rotationCircleBuilder.Build(PlanetProjectionDefinition, rotationCircleDefinition, DriverFeature.DriverData.Color);
        }

        public void RenderVelocityArrows() {
            if (!DriverFeature.IsDriver) return;
            
            if (!_velocityArrowsBuilder) {
                var velocityArrows = GameObjectUtils.CreateChild(transform, "VelocityArrows");
                _velocityArrowsBuilder = velocityArrows.AddComponent<VelocityArrowsBuilder>();
            }
            
            var cellCollection = FeatureDataCache.GetCellCollection(ParentFeature, Resolution);
            var centre = cellCollection.GetCentre();
            
            double velocity = DriverFeature.DriverData.GetVelocity();
            Double3 normalizedAxis = DriverFeature.DriverData.GetRotationAxis(centre);
            
            var arrowDefinitions = new System.Collections.Generic.List<ArcArrowDefinition>();
            
            if (VelocityVisualizationMode == VelocityVisualizationMode.Centre) {
                var definition = BuildArrowDefinition(centre, normalizedAxis, velocity);
                if (definition.HasValue) arrowDefinitions.Add(definition.Value);
            } else {
                var dual = cellCollection.Dual;
                foreach (int cellIndex in cellCollection.Set) {
                    var cellCentre = dual.GetCell(cellIndex).Centre;
                    
                    // For trench drivers, recompute axis per cell
                    if (DriverFeature.DriverData is TrenchDriverData trenchData) {
                        normalizedAxis = trenchData.GetRotationAxis(cellCentre);
                    }
                    
                    var definition = BuildArrowDefinition(cellCentre, normalizedAxis, velocity);
                    if (definition.HasValue) arrowDefinitions.Add(definition.Value);
                }
            }
            
            _velocityArrowsBuilder.Build(PlanetProjectionDefinition, arrowDefinitions, DriverFeature.DriverData.Color);
        }
        
        private ArcArrowDefinition? BuildArrowDefinition(Double3 anchor, Double3 axis, double velocity) {
            double rotationAngleRad = velocity * Rotation.CmPerYToRadPerMy * MotionPreviewTimeMy;
            
            if (FixedVelocityLength && Math.Abs(velocity) > 0.0001) {
                int frequency = 1 << Resolution;
                double nCells = 10.0 * frequency * frequency + 2.0;
                double cellRadiusRad = Math.Sqrt(4.0 / nCells);
                rotationAngleRad = Math.Sign(velocity) * cellRadiusRad * 2;
            }
            
            if (Math.Abs(rotationAngleRad) < 0.0001) return null;
            
            int numSegments = Math.Max(8, (int)(Math.Abs(rotationAngleRad) * 10));
            
            return new ArcArrowDefinition() {
                Radius = SphereRadius * 1.01f,
                Axis = axis,
                Anchor = anchor,
                Length = rotationAngleRad,
                LineWidth = 0.003f * SphereRadius,
                Segments = numSegments,
            };
        }


        public void RenderMarker() {
            if (DriverFeature.DriverData is not PointDriverData pointData) return;

            if (!_circleBuilder) {
                var marker = GameObjectUtils.CreateChild(transform, "PointAnchorMarker");
                _circleBuilder = marker.AddComponent<CircleBuilder>();
            }

            float markerRadius = 0.030f * SphereRadius;
            _circleBuilder.Build(PlanetProjectionDefinition, pointData.AnchorPoint, markerRadius, DriverFeature.DriverData.Color);
        }

        public void RenderTrench() {
            if (DriverFeature.DriverData is not TrenchDriverData trenchData) return;

            if (!_trenchBuilder) {
                var trench = GameObjectUtils.CreateChild(transform, "TrenchLine");
                _trenchBuilder = trench.AddComponent<TrenchBuilder>();
            }

            TrenchDefinition trenchDefinition = new TrenchDefinition() {
                Radius = SphereRadius * 1.005f,
                Points = trenchData.Points,
                LineWidth = 0.012f * SphereRadius,
                MarkerRadius = 0.024f * SphereRadius,
                Segments = Segments
            };
            
            _trenchBuilder.Build(PlanetProjectionDefinition, trenchDefinition, DriverFeature.DriverData.Color);
        }
        
        public void RenderSubductionZone() {
            if (DriverFeature.DriverData is not SubductionZoneDriverData subductionData) return;

            if (!_trenchBuilder) {
                var trench = GameObjectUtils.CreateChild(transform, "SubductionTrenchLine");
                _trenchBuilder = trench.AddComponent<TrenchBuilder>();
            }

            // Render the trench line with thicker styling to distinguish from regular trenches
            TrenchDefinition trenchDefinition = new TrenchDefinition() {
                Radius = SphereRadius * 1.006f,
                Points = subductionData.TrenchPoints,
                LineWidth = 0.018f * SphereRadius,
                MarkerRadius = 0.030f * SphereRadius,
                Segments = Segments
            };
            
            _trenchBuilder.Build(PlanetProjectionDefinition, trenchDefinition, DriverFeature.DriverData.Color);
        }
    }
}