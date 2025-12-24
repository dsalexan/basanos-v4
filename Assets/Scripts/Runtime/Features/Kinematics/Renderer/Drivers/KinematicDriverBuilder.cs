using System;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Drivers;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Spherical;
using Basanos.Utilities.Unity;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Drivers {
    public class KinematicDriverBuilder : MonoBehaviour {
        public BaseKinematicDriver Driver;
        public Feature Feature;
        public int Resolution;
        public float SphereRadius;
        public SphereProjectionType Projection;

        private RotationAxisBuilder _rotationAxisBuilder = null;
        private RotationCircleBuilder _rotationCircleBuilder = null;
        private VelocityArrowsBuilder _velocityArrowsBuilder = null;
        private CircleBuilder _circleBuilder = null;
        private TrenchBuilder _trenchBuilder = null;
            
        //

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

        public void Render(BaseKinematicDriver driver, Feature feature, int resolution, float sphereRadius, SphereProjectionType projection) {
            Driver = driver;
            Feature = feature;
            Resolution = resolution;
            SphereRadius = sphereRadius;
            Projection = projection;

            // Visibility check
            bool isVisible = Driver != null && Driver.IsPreviewVisible;
            if (gameObject.activeSelf != isVisible) gameObject.SetActive(isVisible);
            if (!isVisible) return;

            // Clear previous builds to prevent mesh/material leaks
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
        }

        public void RenderRotationAxis() {
            if (Driver is not (RotationalAxisVelocityDriver or PointVelocityDriver)) return;
            
            // 1. Make game object and renderer
            if (!_rotationAxisBuilder) {
                var rotationAxis = GameObjectUtils.CreateChild(transform, "RotationAxis");
                _rotationAxisBuilder = rotationAxis.AddComponent<RotationAxisBuilder>();
            }

            // 2. Get normalized rotation axis using polymorphic call
            var cellCollection = Feature.BuildCellCollection(Resolution);
            var centre = cellCollection.GetCentre();
            
            Double3 normalizedAxis = Driver switch {
                RotationalAxisVelocityDriver r => r.GetRotationAxis(centre),
                PointVelocityDriver p => p.GetRotationAxis(centre),
                _ => Double3.zero
            };

            AxisDefinition axisDefinition = new() {
                Axis = normalizedAxis,
                ConeLength = 0.12f,
                ConeRadius = 0.04f,
                ShaftRadius = 0.015f,
                Segments = Segments
            };
            
            float lineWidth = 0.0075f * SphereRadius;
            
            _rotationAxisBuilder.Build(PlanetProjectionDefinition, axisDefinition, lineWidth, Driver.Color);
        }

        public void RenderRotationCircle() {
            if (Driver is not (RotationalAxisVelocityDriver or PointVelocityDriver or TrenchVelocityDriver)) return;
            
            // 1. Make game object and renderer
            if (!_rotationCircleBuilder) {
                var rotationCircle = GameObjectUtils.CreateChild(transform, "RotationCircle");
                _rotationCircleBuilder = rotationCircle.AddComponent<RotationCircleBuilder>();
            }
        
            // 2. Build rotation circle (full 360 trajectory)
            var cellCollection = Feature.BuildCellCollection(Resolution);
            var centre = cellCollection.GetCentre();
            
            Double3 normalizedAxis = Driver switch {
                RotationalAxisVelocityDriver r => r.GetRotationAxis(centre),
                PointVelocityDriver p => p.GetRotationAxis(centre),
                TrenchVelocityDriver t => t.GetRotationAxis(centre),
                _ => Double3.zero
            };
            
            var rotationCircleDefinition = new GreatCircleDefinition() {
                Radius = SphereRadius * 1.01f,
                Axis = normalizedAxis,
                Point = centre,
                LineWidth = 0.003f * SphereRadius,
                Segments = Segments * 2 // More segments for a full circle
            };
            _rotationCircleBuilder.Build(PlanetProjectionDefinition, rotationCircleDefinition, Driver.Color);
        }

        public void RenderVelocityArrows() {
            if (Driver is not (RotationalAxisVelocityDriver or PointVelocityDriver or TrenchVelocityDriver)) return;
            
            // 1. Make game object and renderer
            if (!_velocityArrowsBuilder) {
                var velocityArrows = GameObjectUtils.CreateChild(transform, "VelocityArrows");
                _velocityArrowsBuilder = velocityArrows.AddComponent<VelocityArrowsBuilder>();
            }
            
            // 2. Build cell collection and get feature centroid
            var cellCollection = Feature.BuildCellCollection(Resolution);
            var centre = cellCollection.GetCentre();
            
            // 3. Get velocity (all drivers have a Velocity field)
            double velocity = Driver switch {
                RotationalAxisVelocityDriver r => r.Velocity,
                PointVelocityDriver p => p.Velocity,
                TrenchVelocityDriver t => t.Velocity,
                _ => 0.0
            };
            
            // 4. Compute rotation axis once (for Rotational/Point, axis is constant for feature)
            Double3 normalizedAxis = Driver switch {
                RotationalAxisVelocityDriver r => r.GetRotationAxis(centre),
                PointVelocityDriver p => p.GetRotationAxis(centre),
                TrenchVelocityDriver t => t.GetRotationAxis(centre), // Used for Centre mode
                _ => Double3.zero
            };
            
            // 5. Build arrow definitions based on visualization mode
            var arrowDefinitions = new System.Collections.Generic.List<ArcArrowDefinition>();
            
            if (VelocityVisualizationMode == VelocityVisualizationMode.Centre) {
                // Single arrow from centroid
                var definition = BuildArrowDefinition(centre, normalizedAxis, velocity);
                if (definition.HasValue) arrowDefinitions.Add(definition.Value);
            } else {
                // One arrow per cell
                var dual = cellCollection.Dual;
                foreach (int cellIndex in cellCollection.Set) {
                    var cellCentre = dual.GetCell(cellIndex).Centre;
                    
                    // For TrenchVelocityDriver, recompute axis per cell
                    if (Driver is TrenchVelocityDriver trenchVelocity) {
                        normalizedAxis = trenchVelocity.GetRotationAxis(cellCentre);
                    }
                    
                    var definition = BuildArrowDefinition(cellCentre, normalizedAxis, velocity);
                    if (definition.HasValue) arrowDefinitions.Add(definition.Value);
                }
            }
            
            _velocityArrowsBuilder.Build(PlanetProjectionDefinition, arrowDefinitions, Driver.Color);
        }
        
        private ArcArrowDefinition? BuildArrowDefinition(Double3 anchor, Double3 axis, double velocity) {
            double rotationAngleRad = velocity * Rotation.CmPerYToRadPerMy * MotionPreviewTimeMy;
            
            if (FixedVelocityLength && Math.Abs(velocity) > 0.0001) {
                // Fixed length equivalent to a cell radius in current resolution
                int frequency = 1 << Resolution;
                double nCells = 10.0 * frequency * frequency + 2.0;
                double cellRadiusRad = Math.Sqrt(4.0 / nCells);
                rotationAngleRad = Math.Sign(velocity) * cellRadiusRad * 2;
            }
            
            if (Math.Abs(rotationAngleRad) < 0.0001) return null; // Skip near-zero velocity
            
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
            if (Driver is not PointVelocityDriver pointDriver) return;

            // 1. Make game object and renderer
            if (!_circleBuilder) {
                var marker = GameObjectUtils.CreateChild(transform, "PointAnchorMarker");
                _circleBuilder = marker.AddComponent<CircleBuilder>();
            }

            float markerRadius = 0.030f * SphereRadius;
            _circleBuilder.Build(PlanetProjectionDefinition, pointDriver.AnchorPoint, markerRadius, Driver.Color);
        }

        public void RenderTrench() {
            if (Driver is not TrenchVelocityDriver trenchDriver) return;

            // 1. Make game object and renderer
            if (!_trenchBuilder) {
                var trench = GameObjectUtils.CreateChild(transform, "TrenchLine");
                _trenchBuilder = trench.AddComponent<TrenchBuilder>();
            }

            TrenchDefinition trenchDefinition = new TrenchDefinition() {
                Radius = SphereRadius * 1.005f,
                Start = trenchDriver.StartPoint,
                End = trenchDriver.EndPoint,
                LineWidth = 0.012f * SphereRadius,
                MarkerRadius = 0.024f * SphereRadius,
                Segments = Segments
            };
            
            _trenchBuilder.Build(PlanetProjectionDefinition, trenchDefinition, Driver.Color);
        }
    }
}