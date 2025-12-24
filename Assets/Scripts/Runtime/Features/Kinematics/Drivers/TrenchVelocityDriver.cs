using System;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;
namespace Basanos.Runtime.Features.Kinematics.Drivers {
    /// <summary>
    /// Represents a trench-style force defined by a line segment (great circle arc) on the sphere.
    /// Cells experience traction computed by integrating the effect of the entire trench line,
    /// with each point along the trench contributing weighted by inverse distance squared.
    /// This creates smooth, physically realistic force gradients.
    /// Used for modeling subduction-style slab pull forces along linear features.
    /// </summary>
    [Serializable]
    public class TrenchVelocityDriver : BaseKinematicDriver {
        /// <summary>
        /// Start point of the trench line on the sphere surface (normalized).
        /// </summary>
        public Double3 StartPoint;
        
        /// <summary>
        /// End point of the trench line on the sphere surface (normalized).
        /// </summary>
        public Double3 EndPoint;
        
        /// <summary>
        /// Velocity magnitude in centimetres per year (cm/y).
        /// This is the internal representation - always stored in cm/y regardless of input unit.
        /// Positive values indicate motion toward the trench, negative values indicate motion away.
        /// </summary>
        public double Velocity;
        
        /// <summary>
        /// Default colors palette for auto-assignment when creating new trench forces.
        /// Uses warmer colors to distinguish from point forces.
        /// </summary>
        public static readonly Color[] DefaultColors = new[] {
            new Color(1f, 0.5f, 0f, 1f),     // Orange
            new Color(0.9f, 0.2f, 0.6f, 1f), // Magenta
            new Color(0.6f, 0.4f, 0.2f, 1f), // Brown
            new Color(1f, 0.8f, 0.4f, 1f),   // Light orange
            new Color(0.8f, 0.2f, 0.2f, 1f), // Dark red
        };
        
        /// <summary>
        /// Creates a new trench force with all parameters specified.
        /// </summary>
        /// <param name="startPoint">Start point of the trench (will be normalized).</param>
        /// <param name="endPoint">End point of the trench (will be normalized).</param>
        /// <param name="velocity">Velocity in centimetres per year.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        public TrenchVelocityDriver(Double3 startPoint, Double3 endPoint, double velocity, Color? color, bool isPreviewVisible = true)
            : base(color ?? DefaultColors[0], isPreviewVisible) {
            StartPoint = startPoint.normalized;
            EndPoint = endPoint.normalized;
            Velocity = velocity;
        }
        
        /// <summary>
        /// Gets the midpoint of the trench line (for centroid calculations).
        /// </summary>
        public Double3 Midpoint => ((StartPoint + EndPoint) * 0.5).normalized;
        
        /// <summary>
        /// Gets the angular length of the trench arc in radians.
        /// </summary>
        public double ArcLengthRadians {
            get {
                double dot = Double3.Dot(StartPoint, EndPoint);
                return System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
            }
        }
        
        #region Trench-Specific Methods
        
        /// <summary>
        /// Finds the closest point on the trench great circle arc to a given cell position.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <returns>The closest point on the trench arc (normalized).</returns>
        public Double3 GetClosestPointOnTrench(Double3 cellPosition) {
            Double3 cell = cellPosition.normalized;
            
            // Calculate the great circle normal (perpendicular to the plane containing the arc)
            Double3 arcNormal = Double3.Cross(StartPoint, EndPoint); 
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) return StartPoint; // Start and end are nearly identical or antipodal
            arcNormal = arcNormal.normalized;
            
            // Project cell onto the great circle plane
            Double3 projected = cell - arcNormal * Double3.Dot(cell, arcNormal); 
            if (projected.sqrMagnitude < Double3.kEpsilon) return StartPoint; // Cell is at the pole of the great circle 
            projected = projected.normalized;
            
            // Check if the projected point lies within the arc
            // Use signed angles to determine if point is between start and end
            Double3 startToEnd = Double3.Cross(arcNormal, StartPoint); // Tangent at start toward end
            double dotStart = Double3.Dot(projected, StartPoint);
            double dotTangent = Double3.Dot(projected, startToEnd);
            
            // Calculate angle from start to projected point
            double angleToProjected = System.Math.Atan2(dotTangent, dotStart);
            double arcAngle = System.Math.Acos(System.Math.Clamp(Double3.Dot(StartPoint, EndPoint), -1.0, 1.0));
            
            // Clamp to arc endpoints if outside
            if (angleToProjected < 0) return StartPoint;
            if (angleToProjected > arcAngle) return EndPoint;
            
            return projected;
        }
        
        /// <summary>
        /// Gets the traction direction at a cell position by integrating the effect of the entire trench line.
        /// Each point along the trench contributes to the total force, weighted by inverse distance squared.
        /// This creates smoother, more physically realistic force gradients.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <param name="numSamples">Number of sample points along the trench (default 16).</param>
        /// <returns>The integrated traction direction (normalized, tangent to sphere at cell position).</returns>
        public Double3 GetTractionDirection(Double3 cellPosition, int numSamples = 32) {
            Double3 cell = cellPosition.normalized;
            
            // Get the arc parameters for sampling
            double arcAngle = ArcLengthRadians;
            
            // Calculate the rotation axis for interpolating along the trench
            Double3 arcAxis = Double3.Cross(StartPoint, EndPoint);
            if (arcAxis.sqrMagnitude < Double3.kEpsilon) return GetTractionDirectionFromPoint(cell, StartPoint); // Degenerate case - start and end are the same or antipodal
            arcAxis = arcAxis.normalized;
            
            // Integrate contributions from sample points along the trench
            Double3 integratedDirection = Double3.zero;
            double totalWeight = 0.0;
            
            for (int i = 0; i <= numSamples; i++) {
                double t = (double)i / numSamples;
                double sampleAngle = t * arcAngle;
                
                // Sample point on the trench arc
                Double3 samplePoint = Rotation.RotateAroundAxis(StartPoint, arcAxis, sampleAngle);
                
                // Calculate distance from cell to this sample point
                double dot = Double3.Dot(cell, samplePoint);
                double distance = System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
                
                // Skip if cell is essentially on this sample point
                if (distance < Double3.kEpsilon) continue;
                
                // Weight by inverse distance squared (with a minimum to avoid singularity)
                double minDistance = 0.01; // ~0.57 degrees
                double effectiveDistance = System.Math.Max(distance, minDistance);
                double weight = 1.0 / (effectiveDistance * effectiveDistance);
                
                // Direction from cell toward this sample point
                Double3 towardSample = samplePoint - cell;
                
                // Project onto tangent plane at cell (remove radial component)
                Double3 tangentDir = towardSample - cell * Double3.Dot(towardSample, cell);
                
                if (tangentDir.sqrMagnitude > Double3.kEpsilon) {
                    integratedDirection += tangentDir.normalized * weight;
                    totalWeight += weight;
                }
            }
            
            // If we got valid contributions, normalize the result
            if (totalWeight > Double3.kEpsilon && integratedDirection.sqrMagnitude > Double3.kEpsilon) {
                return integratedDirection.normalized;
            }
            
            // Fallback: cell is on the trench - use trench tangent direction
            Double3 trenchTangent = Double3.Cross(Double3.Cross(StartPoint, EndPoint), cell);
            if (trenchTangent.sqrMagnitude > Double3.kEpsilon) return trenchTangent.normalized;
            
            return Double3.zero;
        }
        
        /// <summary>
        /// Gets the traction direction toward a specific point (helper for integration).
        /// </summary>
        Double3 GetTractionDirectionFromPoint(Double3 cellPosition, Double3 targetPoint) {
            Double3 cell = cellPosition.normalized;
            Double3 towardTarget = targetPoint - cell;
            Double3 tangent = towardTarget - cell * Double3.Dot(towardTarget, cell);
            
            if (tangent.sqrMagnitude < Double3.kEpsilon) return Double3.zero;
            
            return tangent.normalized;
        }
        
        /// <summary>
        /// Gets the distance (in radians) from a cell to the closest point on the trench.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <returns>Angular distance in radians.</returns>
        public double GetDistanceToTrench(Double3 cellPosition) {
            Double3 closest = GetClosestPointOnTrench(cellPosition);
            double dot = Double3.Dot(cellPosition.normalized, closest);
            return System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
        }
        
        /// <summary>
        /// Gets the rotation axis (Euler pole) for this trench at a given cell position.
        /// The axis is perpendicular to the cell position and traction direction.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public Double3 GetRotationAxis(Double3 cellPosition) {
            Double3 tractionDir = GetTractionDirection(cellPosition);
            if (tractionDir.sqrMagnitude < Double3.kEpsilon) return Double3.zero;
            return Double3.Cross(cellPosition.normalized, tractionDir).normalized;
        }
        
        #endregion
    }
}
