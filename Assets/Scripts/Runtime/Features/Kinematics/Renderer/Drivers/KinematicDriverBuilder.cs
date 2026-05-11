using System;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Drivers {
    public class KinematicDriverBuilder : MonoBehaviour {
        public Feature DriverFeature;
        public Feature ParentFeature;
        public VisualizationContext VisualizationContext;

        private RotationAxisBuilder _rotationAxisBuilder;
        private RotationCircleBuilder _rotationCircleBuilder;
        private VelocityArrowsBuilder _velocityArrowsBuilder;
        private CircleBuilder _circleBuilder;
        private TrenchBuilder _trenchBuilder;

        #region Statics

        public static int Segments = 32;
        public static double MotionPreviewTimeMy = 10.0;
        public static VelocityVisualizationMode VelocityVisualizationMode = VelocityVisualizationMode.Centre;
        public static bool FixedVelocityLength = false;

        #endregion

        /// <summary>
        /// Renders a driver feature's visualization.
        /// </summary>
        public void Render(Feature driverFeature, Feature parentFeature, VisualizationContext visualizationContext) {
            DriverFeature = driverFeature;
            ParentFeature = parentFeature;
            VisualizationContext = visualizationContext;

            bool isVisible = DriverFeature != null && DriverFeature.HasDriverData && DriverFeature.DriverData.IsPreviewVisible;
            if (gameObject.activeSelf != isVisible) {
                gameObject.SetActive(isVisible);
            }

            if (!isVisible) {
                return;
            }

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
            if (DriverFeature.Type is not (FeatureType.RotationalAxisDriver or FeatureType.PointVelocityDriver)) {
                return;
            }

            if (!_rotationAxisBuilder) {
                var rotationAxis = GameObjectUtils.CreateChild(transform, "RotationAxis");
                _rotationAxisBuilder = rotationAxis.AddComponent<RotationAxisBuilder>();
            }

            var cellCollection = FeatureDataCache.GetCellCollection(ParentFeature, VisualizationContext.Resolution);
            var centre = cellCollection.GetCentre();

            Double3 normalizedAxis = DriverFeature.DriverData.GetRotationAxis(centre);

            AxisDefinition axisDefinition = new() {
                Axis = normalizedAxis,
                ConeLength = 0.12f,
                ConeRadius = 0.04f,
                ShaftRadius = 0.015f,
                Segments = Segments
            };

            float lineWidth = 0.0075f * VisualizationContext.SphereRadius;

            _rotationAxisBuilder.Build(VisualizationContext, axisDefinition, lineWidth, DriverFeature.DriverData.Color);
        }

        public void RenderRotationCircle() {
            if (!DriverFeature.IsDriver) {
                return;
            }

            if (!_rotationCircleBuilder) {
                var rotationCircle = GameObjectUtils.CreateChild(transform, "RotationCircle");
                _rotationCircleBuilder = rotationCircle.AddComponent<RotationCircleBuilder>();
            }

            var cellCollection = FeatureDataCache.GetCellCollection(ParentFeature, VisualizationContext.Resolution);
            var centre = cellCollection.GetCentre();

            Double3 normalizedAxis = DriverFeature.DriverData.GetRotationAxis(centre);
            float previewRadius = VisualizationService.GetLayerSphereRadius(VisualizationContext, VisualizationLayer.Analysis);

            var rotationCircleDefinition = new GreatCircleDefinition {
                Radius = previewRadius * 1.01f,
                Axis = normalizedAxis,
                Point = centre,
                LineWidth = 0.003f * VisualizationContext.SphereRadius,
                Segments = Segments * 2
            };

            _rotationCircleBuilder.Build(VisualizationContext, rotationCircleDefinition, DriverFeature.DriverData.Color);
        }

        public void RenderVelocityArrows() {
            if (!DriverFeature.IsDriver) {
                return;
            }

            if (!_velocityArrowsBuilder) {
                var velocityArrows = GameObjectUtils.CreateChild(transform, "VelocityArrows");
                _velocityArrowsBuilder = velocityArrows.AddComponent<VelocityArrowsBuilder>();
            }

            var cellCollection = FeatureDataCache.GetCellCollection(ParentFeature, VisualizationContext.Resolution);
            var centre = cellCollection.GetCentre();

            double velocity = DriverFeature.DriverData.GetVelocity();
            Double3 normalizedAxis = DriverFeature.DriverData.GetRotationAxis(centre);

            var arrowDefinitions = new System.Collections.Generic.List<ArcArrowDefinition>();

            if (VelocityVisualizationMode == VelocityVisualizationMode.Centre) {
                ArcArrowDefinition? definition = BuildArrowDefinition(centre, normalizedAxis, velocity);
                if (definition.HasValue) {
                    arrowDefinitions.Add(definition.Value);
                }
            } else {
                var dual = cellCollection.Dual;
                foreach (int cellIndex in cellCollection.Set) {
                    var cellCentre = dual.GetCell(cellIndex).Centre;

                    if (DriverFeature.DriverData is TrenchDriverData trenchData) {
                        normalizedAxis = trenchData.GetRotationAxis(cellCentre);
                    }

                    ArcArrowDefinition? definition = BuildArrowDefinition(cellCentre, normalizedAxis, velocity);
                    if (definition.HasValue) {
                        arrowDefinitions.Add(definition.Value);
                    }
                }
            }

            _velocityArrowsBuilder.Build(VisualizationContext, arrowDefinitions, DriverFeature.DriverData.Color);
        }

        private ArcArrowDefinition? BuildArrowDefinition(Double3 anchor, Double3 axis, double velocity) {
            double rotationAngleRad = velocity * Rotation.CmPerYToRadPerMy * MotionPreviewTimeMy;

            if (FixedVelocityLength && Math.Abs(velocity) > 0.0001) {
                int frequency = 1 << VisualizationContext.Resolution;
                double nCells = 10.0 * frequency * frequency + 2.0;
                double cellRadiusRad = Math.Sqrt(4.0 / nCells);
                rotationAngleRad = Math.Sign(velocity) * cellRadiusRad * 2;
            }

            if (Math.Abs(rotationAngleRad) < 0.0001) {
                return null;
            }

            int numSegments = Math.Max(8, (int)(Math.Abs(rotationAngleRad) * 10));
            float previewRadius = VisualizationService.GetLayerSphereRadius(VisualizationContext, VisualizationLayer.Analysis);

            return new ArcArrowDefinition {
                Radius = previewRadius * 1.01f,
                Axis = axis,
                Anchor = anchor,
                Length = rotationAngleRad,
                LineWidth = 0.003f * VisualizationContext.SphereRadius,
                Segments = numSegments
            };
        }

        public void RenderMarker() {
            if (DriverFeature.DriverData is not PointDriverData pointData) {
                return;
            }

            if (!_circleBuilder) {
                var marker = GameObjectUtils.CreateChild(transform, "PointAnchorMarker");
                _circleBuilder = marker.AddComponent<CircleBuilder>();
            }

            float markerRadius = 0.030f * VisualizationContext.SphereRadius;
            _circleBuilder.Build(VisualizationContext, pointData.AnchorPoint, markerRadius, DriverFeature.DriverData.Color);
        }

        public void RenderTrench() {
            if (DriverFeature.DriverData is not TrenchDriverData trenchData) {
                return;
            }

            if (!_trenchBuilder) {
                var trench = GameObjectUtils.CreateChild(transform, "TrenchLine");
                _trenchBuilder = trench.AddComponent<TrenchBuilder>();
            }

            float previewRadius = VisualizationService.GetLayerSphereRadius(VisualizationContext, VisualizationLayer.Analysis);
            TrenchDefinition trenchDefinition = new() {
                Radius = previewRadius * 1.005f,
                Points = trenchData.Points,
                LineWidth = 0.012f * VisualizationContext.SphereRadius,
                MarkerRadius = 0.024f * VisualizationContext.SphereRadius,
                Segments = Segments
            };

            _trenchBuilder.Build(VisualizationContext, trenchDefinition, DriverFeature.DriverData.Color);
        }

        public void RenderSubductionZone() {
            if (DriverFeature.DriverData is not SubductionZoneDriverData subductionData) {
                return;
            }

            if (!_trenchBuilder) {
                var trench = GameObjectUtils.CreateChild(transform, "SubductionTrenchLine");
                _trenchBuilder = trench.AddComponent<TrenchBuilder>();
            }

            float previewRadius = VisualizationService.GetLayerSphereRadius(VisualizationContext, VisualizationLayer.Analysis);
            TrenchDefinition trenchDefinition = new() {
                Radius = previewRadius * 1.006f,
                Points = subductionData.TrenchPoints,
                LineWidth = 0.018f * VisualizationContext.SphereRadius,
                MarkerRadius = 0.030f * VisualizationContext.SphereRadius,
                Segments = Segments
            };

            _trenchBuilder.Build(VisualizationContext, trenchDefinition, DriverFeature.DriverData.Color);
        }
    }
}
