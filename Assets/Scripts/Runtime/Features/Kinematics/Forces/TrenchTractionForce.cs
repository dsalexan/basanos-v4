using System;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Forces {
    #region TrenchTractionForce
    
    /// <summary>
    /// Represents a trench-style force defined by a line segment (great circle arc) on the sphere.
    /// Cells experience traction computed by integrating the effect of the entire trench line,
    /// with each point along the trench contributing weighted by inverse distance squared.
    /// This creates smooth, physically realistic force gradients.
    /// Used for modeling subduction-style slab pull forces along linear features.
    /// </summary>
    [Serializable]
    public class TrenchTractionForce : BaseForce {
        #region Fields
        
        /// <summary>
        /// Start point of the trench line on the sphere surface (normalized).
        /// </summary>
        public Double3 StartPoint;
        
        /// <summary>
        /// End point of the trench line on the sphere surface (normalized).
        /// </summary>
        public Double3 EndPoint;
        
        #endregion
        
        #region Static
        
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
        
        #endregion
        
        #region Constructors
        
        /// <summary>
        /// Creates a new trench force with specified endpoints and default velocity.
        /// </summary>
        /// <param name="startPoint">Start point of the trench (will be normalized).</param>
        /// <param name="endPoint">End point of the trench (will be normalized).</param>
        public TrenchTractionForce(Double3 startPoint, Double3 endPoint) 
            : this(startPoint, endPoint, 1.0, null, true) { }
        
        /// <summary>
        /// Creates a new trench force with specified endpoints and velocity.
        /// </summary>
        /// <param name="startPoint">Start point of the trench (will be normalized).</param>
        /// <param name="endPoint">End point of the trench (will be normalized).</param>
        /// <param name="velocity">Velocity in degrees per million years.</param>
        public TrenchTractionForce(Double3 startPoint, Double3 endPoint, double velocity) 
            : this(startPoint, endPoint, velocity, null, true) { }
        
        /// <summary>
        /// Creates a new trench force with all parameters specified.
        /// </summary>
        /// <param name="startPoint">Start point of the trench (will be normalized).</param>
        /// <param name="endPoint">End point of the trench (will be normalized).</param>
        /// <param name="velocity">Velocity in degrees per million years.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        /// <param name="velocityInputUnit">The unit for velocity input (defaults to deg/My).</param>
        public TrenchTractionForce(Double3 startPoint, Double3 endPoint, double velocity, Color? color, bool isPreviewVisible = true, VelocityUnit velocityInputUnit = VelocityUnit.DegreesPerMy)
            : base(velocity, color ?? DefaultColors[0], isPreviewVisible, velocityInputUnit) {
            StartPoint = startPoint.normalized;
            EndPoint = endPoint.normalized;
        }
        
        #endregion
        
        #region Properties
        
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
        
        #endregion
        
        #region BaseForce Implementation
        
        /// <summary>
        /// Calculates the rotation axis for this force at a specific cell position.
        /// Uses the integrated traction direction to compute the rotation axis.
        /// This is a variable force - the axis differs for each cell based on its position
        /// relative to the trench line.
        /// </summary>
        /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        /// <returns>The rotation axis (normalized).</returns>
        public override Double3 GetRotationAxis(Double3 cellPosition) {
            Double3 cell = cellPosition.normalized;
            
            // Get the integrated traction direction for this specific cell
            Double3 tractionDir = GetTractionDirection(cell);
            
            if (tractionDir.sqrMagnitude < Double3.kEpsilon) {
                // Fallback: use the trench normal as axis
                Double3 axis = Double3.Cross(StartPoint, EndPoint);
                if (axis.sqrMagnitude < Double3.kEpsilon) {
                    axis = System.Math.Abs(cell.x) < 0.9 
                        ? Double3.Cross(cell, Double3.right)
                        : Double3.Cross(cell, Double3.up);
                }
                return axis.normalized;
            }
            
            // Rotation axis is perpendicular to both the cell position (radial) and traction direction
            Double3 rotAxis = Double3.Cross(cell, tractionDir);
            if (rotAxis.sqrMagnitude < Double3.kEpsilon) {
                // Traction is radial (shouldn't happen) - use trench normal
                return Double3.Cross(StartPoint, EndPoint).normalized;
            }
            
            return rotAxis.normalized;
        }
        
        /// <summary>
        /// Gets the angular velocity for rotation calculations at a specific cell position.
        /// Currently returns uniform velocity, but could be extended to vary by distance to trench.
        /// </summary>
        /// <param name="cellPosition">The position of the cell on the sphere (normalized).</param>
        /// <returns>The angular velocity in degrees per million years.</returns>
        public override double GetAngularVelocity(Double3 cellPosition) {
            return Velocity;
        }
        
        #endregion
        
        #region Trench-Specific Methods
        
        /// <summary>
        /// Finds the closest point on the trench great circle arc to a given cell position.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <returns>The closest point on the trench arc (normalized).</returns>
        public Double3 GetClosestPointOnTrench(Double3 cellPosition) {
            Double3 start = StartPoint.normalized;
            Double3 end = EndPoint.normalized;
            Double3 cell = cellPosition.normalized;
            
            // Calculate the great circle normal (perpendicular to the plane containing the arc)
            Double3 arcNormal = Double3.Cross(start, end);
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) {
                // Start and end are nearly identical or antipodal
                return start;
            }
            arcNormal = arcNormal.normalized;
            
            // Project cell onto the great circle plane
            Double3 projected = cell - arcNormal * Double3.Dot(cell, arcNormal);
            if (projected.sqrMagnitude < Double3.kEpsilon) {
                // Cell is at the pole of the great circle
                return start;
            }
            projected = projected.normalized;
            
            // Check if the projected point lies within the arc
            // Use signed angles to determine if point is between start and end
            Double3 startToEnd = Double3.Cross(arcNormal, start); // Tangent at start toward end
            double dotStart = Double3.Dot(projected, start);
            double dotTangent = Double3.Dot(projected, startToEnd);
            
            // Calculate angle from start to projected point
            double angleToProjected = System.Math.Atan2(dotTangent, dotStart);
            double arcAngle = System.Math.Acos(System.Math.Clamp(Double3.Dot(start, end), -1.0, 1.0));
            
            // Clamp to arc endpoints if outside
            if (angleToProjected < 0) {
                return start;
            } else if (angleToProjected > arcAngle) {
                return end;
            }
            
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
            Double3 start = StartPoint.normalized;
            Double3 end = EndPoint.normalized;
            double arcAngle = ArcLengthRadians;
            
            // Calculate the rotation axis for interpolating along the trench
            Double3 arcAxis = Double3.Cross(start, end);
            if (arcAxis.sqrMagnitude < Double3.kEpsilon) {
                // Degenerate case - start and end are the same or antipodal
                return GetTractionDirectionFromPoint(cell, start);
            }
            arcAxis = arcAxis.normalized;
            
            // Integrate contributions from sample points along the trench
            Double3 integratedDirection = Double3.zero;
            double totalWeight = 0.0;
            
            for (int i = 0; i <= numSamples; i++) {
                double t = (double)i / numSamples;
                double sampleAngle = t * arcAngle;
                
                // Sample point on the trench arc
                Double3 samplePoint = SphericalRotation.RotatePoint(start, arcAxis, sampleAngle);
                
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
            if (trenchTangent.sqrMagnitude > Double3.kEpsilon) {
                return trenchTangent.normalized;
            }
            return Double3.zero;
        }
        
        /// <summary>
        /// Gets the traction direction toward a specific point (helper for integration).
        /// </summary>
        Double3 GetTractionDirectionFromPoint(Double3 cellPosition, Double3 targetPoint) {
            Double3 cell = cellPosition.normalized;
            Double3 towardTarget = targetPoint - cell;
            Double3 tangent = towardTarget - cell * Double3.Dot(towardTarget, cell);
            
            if (tangent.sqrMagnitude < Double3.kEpsilon) {
                return Double3.zero;
            }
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
        
        #endregion
    }
    
    #endregion
}
