using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Runtime.Features.Kinematics.Drivers {
    /// <summary>
    /// Represents a trench-style force defined by a polyline (series of great circle arcs) on the sphere.
    /// Cells experience traction computed by integrating the effect of the entire trench polyline,
    /// with each point along the trench contributing weighted by inverse distance squared.
    /// This creates smooth, physically realistic force gradients.
    /// Used for modeling subduction-style slab pull forces along linear features.
    /// </summary>
    [Serializable]
    public class TrenchVelocityDriver : BaseKinematicDriver {
        /// <summary>
        /// Ordered list of points defining the trench polyline on the sphere surface (all normalized).
        /// Must have at least 2 points to define a valid trench.
        /// Points should be cell boundary vertices for precise placement.
        /// </summary>
        public List<Double3> Points = new();
        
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
        /// <param name="points">List of points defining the polyline (will be normalized).</param>
        /// <param name="velocity">Velocity in centimetres per year.</param>
        /// <param name="color">Visualization color, or null to use default.</param>
        /// <param name="isPreviewVisible">Whether the preview visualization is visible.</param>
        public TrenchVelocityDriver(List<Double3> points, double velocity, Color? color, bool isPreviewVisible = true)
            : base(color ?? DefaultColors[0], isPreviewVisible) {
            Points = new List<Double3>();
            foreach (var p in points) {
                Points.Add(p.normalized);
            }
            Velocity = velocity;
        }
        
        /// <summary>
        /// Legacy constructor for backwards compatibility - creates a 2-point trench.
        /// </summary>
        public TrenchVelocityDriver(Double3 startPoint, Double3 endPoint, double velocity, Color? color, bool isPreviewVisible = true)
            : base(color ?? DefaultColors[0], isPreviewVisible) {
            Points = new List<Double3> { startPoint.normalized, endPoint.normalized };
            Velocity = velocity;
        }
        
        /// <summary>
        /// Gets the number of segments in the polyline.
        /// </summary>
        public int SegmentCount => Math.Max(0, Points.Count - 1);
        
        /// <summary>
        /// Gets the first point (start of the polyline).
        /// </summary>
        public Double3 StartPoint => Points.Count > 0 ? Points[0] : Double3.forward;
        
        /// <summary>
        /// Gets the last point (end of the polyline).
        /// </summary>
        public Double3 EndPoint => Points.Count > 0 ? Points[Points.Count - 1] : Double3.forward;
        
        /// <summary>
        /// Gets the midpoint of the trench polyline (for centroid calculations).
        /// Uses the midpoint of the middle segment, or weighted average for odd segment counts.
        /// </summary>
        public Double3 Midpoint {
            get {
                if (Points.Count == 0) return Double3.forward;
                if (Points.Count == 1) return Points[0];
                
                // Find midpoint by arc length
                double totalArc = TotalArcLengthRadians;
                double halfArc = totalArc / 2.0;
                double accumulated = 0.0;
                
                for (int i = 0; i < SegmentCount; i++) {
                    double segmentArc = GetSegmentArcLength(i);
                    if (accumulated + segmentArc >= halfArc) {
                        // Midpoint is in this segment
                        double t = (halfArc - accumulated) / segmentArc;
                        return Double3.Slerp(Points[i], Points[i + 1], t);
                    }
                    accumulated += segmentArc;
                }
                
                return Points[Points.Count - 1];
            }
        }
        
        /// <summary>
        /// Gets the total angular length of the trench polyline in radians.
        /// </summary>
        public double TotalArcLengthRadians {
            get {
                double total = 0.0;
                for (int i = 0; i < SegmentCount; i++) {
                    total += GetSegmentArcLength(i);
                }
                return total;
            }
        }
        
        /// <summary>
        /// Legacy property for backwards compatibility.
        /// </summary>
        public double ArcLengthRadians => TotalArcLengthRadians;
        
        /// <summary>
        /// Gets the arc length of a specific segment in radians.
        /// </summary>
        public double GetSegmentArcLength(int segmentIndex) {
            if (segmentIndex < 0 || segmentIndex >= SegmentCount) return 0.0;
            double dot = Double3.Dot(Points[segmentIndex], Points[segmentIndex + 1]);
            return System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
        }
        
        #region Trench-Specific Methods
        
        /// <summary>
        /// Finds the closest point on the trench polyline to a given cell position.
        /// Checks all segments and returns the globally closest point.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <returns>The closest point on the trench polyline (normalized).</returns>
        public Double3 GetClosestPointOnTrench(Double3 cellPosition) {
            if (Points.Count == 0) return Double3.forward;
            if (Points.Count == 1) return Points[0];
            
            Double3 cell = cellPosition.normalized;
            Double3 closestPoint = Points[0];
            double closestDistSq = Double.MaxValue;
            
            for (int i = 0; i < SegmentCount; i++) {
                Double3 segmentClosest = GetClosestPointOnSegment(cell, Points[i], Points[i + 1]);
                double distSq = (segmentClosest - cell).sqrMagnitude;
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closestPoint = segmentClosest;
                }
            }
            
            return closestPoint;
        }
        
        /// <summary>
        /// Finds the closest point on a single segment (great circle arc).
        /// </summary>
        Double3 GetClosestPointOnSegment(Double3 cell, Double3 segStart, Double3 segEnd) {
            // Calculate the great circle normal (perpendicular to the plane containing the arc)
            Double3 arcNormal = Double3.Cross(segStart, segEnd); 
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) return segStart;
            arcNormal = arcNormal.normalized;
            
            // Project cell onto the great circle plane
            Double3 projected = cell - arcNormal * Double3.Dot(cell, arcNormal); 
            if (projected.sqrMagnitude < Double3.kEpsilon) return segStart;
            projected = projected.normalized;
            
            // Check if the projected point lies within the arc
            Double3 startToEnd = Double3.Cross(arcNormal, segStart);
            double dotStart = Double3.Dot(projected, segStart);
            double dotTangent = Double3.Dot(projected, startToEnd);
            
            double angleToProjected = System.Math.Atan2(dotTangent, dotStart);
            double arcAngle = System.Math.Acos(System.Math.Clamp(Double3.Dot(segStart, segEnd), -1.0, 1.0));
            
            if (angleToProjected < 0) return segStart;
            if (angleToProjected > arcAngle) return segEnd;
            
            return projected;
        }
        
        /// <summary>
        /// Gets the traction direction at a cell position by integrating the effect of the entire trench polyline.
        /// Each point along the trench contributes to the total force, weighted by inverse distance squared.
        /// </summary>
        /// <param name="cellPosition">The cell position on the sphere (normalized).</param>
        /// <param name="samplesPerSegment">Number of sample points per segment (default 8).</param>
        /// <returns>The integrated traction direction (normalized, tangent to sphere at cell position).</returns>
        public Double3 GetTractionDirection(Double3 cellPosition, int samplesPerSegment = 8) {
            if (Points.Count < 2) return Double3.zero;
            
            Double3 cell = cellPosition.normalized;
            Double3 integratedDirection = Double3.zero;
            double totalWeight = 0.0;
            
            // Integrate across all segments
            for (int seg = 0; seg < SegmentCount; seg++) {
                Double3 segStart = Points[seg];
                Double3 segEnd = Points[seg + 1];
                
                double arcAngle = GetSegmentArcLength(seg);
                if (arcAngle < Double3.kEpsilon) continue;
                
                Double3 arcAxis = Double3.Cross(segStart, segEnd);
                if (arcAxis.sqrMagnitude < Double3.kEpsilon) continue;
                arcAxis = arcAxis.normalized;
                
                for (int i = 0; i <= samplesPerSegment; i++) {
                    double t = (double)i / samplesPerSegment;
                    double sampleAngle = t * arcAngle;
                    
                    Double3 samplePoint = Rotation.RotateAroundAxis(segStart, arcAxis, sampleAngle);
                    
                    double dot = Double3.Dot(cell, samplePoint);
                    double distance = System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
                    
                    if (distance < Double3.kEpsilon) continue;
                    
                    double minDistance = 0.01;
                    double effectiveDistance = System.Math.Max(distance, minDistance);
                    double weight = 1.0 / (effectiveDistance * effectiveDistance);
                    
                    Double3 towardSample = samplePoint - cell;
                    Double3 tangentDir = towardSample - cell * Double3.Dot(towardSample, cell);
                    
                    if (tangentDir.sqrMagnitude > Double3.kEpsilon) {
                        integratedDirection += tangentDir.normalized * weight;
                        totalWeight += weight;
                    }
                }
            }
            
            if (totalWeight > Double3.kEpsilon && integratedDirection.sqrMagnitude > Double3.kEpsilon) {
                return integratedDirection.normalized;
            }
            
            // Fallback
            Double3 closest = GetClosestPointOnTrench(cell);
            Double3 toClosest = closest - cell;
            Double3 tangent = toClosest - cell * Double3.Dot(toClosest, cell);
            if (tangent.sqrMagnitude > Double3.kEpsilon) return tangent.normalized;
            
            return Double3.zero;
        }
        
        /// <summary>
        /// Gets the distance (in radians) from a cell to the closest point on the trench.
        /// </summary>
        public double GetDistanceToTrench(Double3 cellPosition) {
            Double3 closest = GetClosestPointOnTrench(cellPosition);
            double dot = Double3.Dot(cellPosition.normalized, closest);
            return System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
        }
        
        /// <summary>
        /// Gets the rotation axis (Euler pole) for this trench at a given cell position.
        /// </summary>
        public Double3 GetRotationAxis(Double3 cellPosition) {
            Double3 tractionDir = GetTractionDirection(cellPosition);
            if (tractionDir.sqrMagnitude < Double3.kEpsilon) return Double3.zero;
            return Double3.Cross(cellPosition.normalized, tractionDir).normalized;
        }
        
        #endregion
    }
}
