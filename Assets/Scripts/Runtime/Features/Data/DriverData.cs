using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Spherical;
using UnityEngine;

namespace Basanos.Runtime.Features.Data {
    #region ForcePropagationDirection
    
    /// <summary>
    /// Flags enum defining which features in the hierarchy a driver can affect.
    /// </summary>
    [Flags]
    public enum ForcePropagationDirection {
        /// <summary>No propagation - driver affects nothing.</summary>
        None = 0,
        /// <summary>Affects ancestors (parent, grandparent, etc.).</summary>
        Upwards = 1 << 0,
        /// <summary>Affects descendants (children, grandchildren, etc.).</summary>
        Downwards = 1 << 1,
        /// <summary>Affects siblings (other children of the same parent).</summary>
        Sideways = 1 << 2,
        
        // Common combinations
        /// <summary>Affects all reachable features in the hierarchy.</summary>
        All = Upwards | Downwards | Sideways,
        /// <summary>Affects siblings and their descendants.</summary>
        SiblingsAndDescendants = Sideways | Downwards,
        /// <summary>Affects siblings and ancestors.</summary>
        SiblingsAndAncestors = Sideways | Upwards
    }
    
    #endregion
    
    #region DriverData Base
    
    /// <summary>
    /// Abstract base class for driver-specific data stored in driver Features.
    /// Contains shared properties for visualization and force propagation direction.
    /// </summary>
    [Serializable]
    public abstract class DriverData {
        /// <summary>
        /// Color for visualization (anchor markers, motion arcs, traction arrows, etc.).
        /// </summary>
        public Color Color;
        
        /// <summary>
        /// Whether this driver's preview visualization is visible in the editor.
        /// </summary>
        public bool IsPreviewVisible;
        
        /// <summary>
        /// Which features in the hierarchy this driver affects.
        /// </summary>
        public ForcePropagationDirection PropagationDirection = ForcePropagationDirection.Sideways;
        
        protected DriverData(Color color, bool isPreviewVisible = true, ForcePropagationDirection propagation = ForcePropagationDirection.Sideways) {
            Color = color;
            IsPreviewVisible = isPreviewVisible;
            PropagationDirection = propagation;
        }
        
        /// <summary>
        /// Gets the rotation axis for this driver at a given reference point.
        /// </summary>
        public abstract Double3 GetRotationAxis(Double3 referencePoint);
        
        /// <summary>
        /// Gets the velocity magnitude in cm/y.
        /// </summary>
        public abstract double GetVelocity();
    }
    
    #endregion
    
    #region RotationalAxisDriverData
    
    /// <summary>
    /// Driver data for Euler pole rotation defined by an axis and angular velocity.
    /// The feature rotates around the specified axis at a constant angular velocity.
    /// </summary>
    [Serializable]
    public class RotationalAxisDriverData : DriverData {
        /// <summary>
        /// The rotation axis (Euler pole) on the sphere surface (normalized).
        /// The feature rotates around this axis according to the right-hand rule.
        /// </summary>
        public Double3 Axis;
        
        /// <summary>
        /// Velocity magnitude in centimetres per year (cm/y).
        /// Positive values indicate rotation according to right-hand rule around axis.
        /// </summary>
        public double Velocity;
        
        /// <summary>
        /// Default colors palette for auto-assignment.
        /// </summary>
        public static readonly Color[] DefaultColors = {
            new Color(0.2f, 0.6f, 1f, 1f),   // Blue
            new Color(0.4f, 0.8f, 0.8f, 1f), // Teal
            new Color(0.6f, 0.6f, 0.9f, 1f), // Lavender
            new Color(0.3f, 0.7f, 0.5f, 1f), // Sea green
            new Color(0.5f, 0.5f, 0.8f, 1f), // Periwinkle
        };
        
        public RotationalAxisDriverData(Double3 axis, double velocity, Color? color = null, bool isPreviewVisible = true, ForcePropagationDirection propagation = ForcePropagationDirection.Sideways)
            : base(color ?? DefaultColors[0], isPreviewVisible, propagation) {
            Axis = axis.normalized;
            Velocity = velocity;
        }
        
        public override Double3 GetRotationAxis(Double3 referencePoint) => Axis;
        
        public override double GetVelocity() => Velocity;
    }
    
    #endregion
    
    #region PointDriverData
    
    /// <summary>
    /// Driver data for point-based traction defined by an anchor point on the sphere.
    /// The feature experiences force toward or away from the anchor point.
    /// </summary>
    [Serializable]
    public class PointDriverData : DriverData {
        /// <summary>
        /// Anchor point on the sphere surface (normalized).
        /// The feature experiences force toward or away from this point.
        /// </summary>
        public Double3 AnchorPoint;
        
        /// <summary>
        /// Velocity magnitude in centimetres per year (cm/y).
        /// Positive values indicate motion toward the anchor, negative away.
        /// </summary>
        public double Velocity;
        
        /// <summary>
        /// Default colors palette for auto-assignment.
        /// </summary>
        public static readonly Color[] DefaultColors = {
            new Color(0f, 0.8f, 1f, 1f),    // Cyan
            new Color(1f, 0.4f, 0.4f, 1f),  // Red
            new Color(0.4f, 1f, 0.4f, 1f),  // Green
            new Color(0.8f, 0.4f, 1f, 1f),  // Purple
            new Color(1f, 0.85f, 0f, 1f),   // Gold
        };
        
        public PointDriverData(Double3 anchorPoint, double velocity, Color? color = null, bool isPreviewVisible = true, ForcePropagationDirection propagation = ForcePropagationDirection.Sideways)
            : base(color ?? DefaultColors[0], isPreviewVisible, propagation) {
            AnchorPoint = anchorPoint.normalized;
            Velocity = velocity;
        }
        
        public override Double3 GetRotationAxis(Double3 referencePoint) {
            Double3 axis = Double3.Cross(referencePoint, AnchorPoint);
            
            if (axis.sqrMagnitude < Double3.kEpsilon) {
                axis = System.Math.Abs(referencePoint.x) < 0.9 
                    ? Double3.Cross(referencePoint, Double3.right)
                    : Double3.Cross(referencePoint, Double3.up);
            }
            
            return axis.normalized;
        }
        
        public override double GetVelocity() => Velocity;
    }
    
    #endregion
    
    #region TrenchDriverData
    
    /// <summary>
    /// Driver data for trench-style force defined by a polyline on the sphere.
    /// Cells experience traction computed by integrating the effect of the entire polyline,
    /// with each point contributing weighted by inverse distance squared.
    /// </summary>
    [Serializable]
    public class TrenchDriverData : DriverData {
        /// <summary>
        /// Ordered list of points defining the trench polyline (all normalized).
        /// Must have at least 2 points to define a valid trench.
        /// </summary>
        public List<Double3> Points = new();
        
        /// <summary>
        /// Velocity magnitude in centimetres per year (cm/y).
        /// Positive values indicate motion toward the trench, negative away.
        /// </summary>
        public double Velocity;
        
        /// <summary>
        /// Default colors palette for auto-assignment.
        /// </summary>
        public static readonly Color[] DefaultColors = {
            new Color(1f, 0.5f, 0f, 1f),     // Orange
            new Color(0.9f, 0.2f, 0.6f, 1f), // Magenta
            new Color(0.6f, 0.4f, 0.2f, 1f), // Brown
            new Color(1f, 0.8f, 0.4f, 1f),   // Light orange
            new Color(0.8f, 0.2f, 0.2f, 1f), // Dark red
        };
        
        public TrenchDriverData(List<Double3> points, double velocity, Color? color = null, bool isPreviewVisible = true, ForcePropagationDirection propagation = ForcePropagationDirection.Sideways)
            : base(color ?? DefaultColors[0], isPreviewVisible, propagation) {
            Points = new List<Double3>();
            foreach (var p in points) Points.Add(p.normalized);
            Velocity = velocity;
        }
        
        public override double GetVelocity() => Velocity;
        
        #region Geometry Properties
        
        public int SegmentCount => Math.Max(0, Points.Count - 1);
        public Double3 StartPoint => Points.Count > 0 ? Points[0] : Double3.forward;
        public Double3 EndPoint => Points.Count > 0 ? Points[Points.Count - 1] : Double3.forward;
        
        public double TotalArcLengthRadians {
            get {
                double total = 0.0;
                for (int i = 0; i < SegmentCount; i++) total += GetSegmentArcLength(i);
                return total;
            }
        }
        
        public Double3 Midpoint {
            get {
                if (Points.Count == 0) return Double3.forward;
                if (Points.Count == 1) return Points[0];
                
                double totalArc = TotalArcLengthRadians;
                double halfArc = totalArc / 2.0;
                double accumulated = 0.0;
                
                for (int i = 0; i < SegmentCount; i++) {
                    double segmentArc = GetSegmentArcLength(i);
                    if (accumulated + segmentArc >= halfArc) {
                        double t = (halfArc - accumulated) / segmentArc;
                        return Double3.Slerp(Points[i], Points[i + 1], t);
                    }
                    accumulated += segmentArc;
                }
                
                return Points[Points.Count - 1];
            }
        }
        
        public double GetSegmentArcLength(int segmentIndex) {
            if (segmentIndex < 0 || segmentIndex >= SegmentCount) return 0.0;
            double dot = Double3.Dot(Points[segmentIndex], Points[segmentIndex + 1]);
            return System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
        }
        
        #endregion
        
        #region Traction Calculation
        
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
        
        Double3 GetClosestPointOnSegment(Double3 cell, Double3 segStart, Double3 segEnd) {
            Double3 arcNormal = Double3.Cross(segStart, segEnd); 
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) return segStart;
            arcNormal = arcNormal.normalized;
            
            Double3 projected = cell - arcNormal * Double3.Dot(cell, arcNormal); 
            if (projected.sqrMagnitude < Double3.kEpsilon) return segStart;
            projected = projected.normalized;
            
            Double3 startToEnd = Double3.Cross(arcNormal, segStart);
            double dotStart = Double3.Dot(projected, segStart);
            double dotTangent = Double3.Dot(projected, startToEnd);
            
            double angleToProjected = System.Math.Atan2(dotTangent, dotStart);
            double arcAngle = System.Math.Acos(System.Math.Clamp(Double3.Dot(segStart, segEnd), -1.0, 1.0));
            
            if (angleToProjected < 0) return segStart;
            if (angleToProjected > arcAngle) return segEnd;
            
            return projected;
        }
        
        public Double3 GetTractionDirection(Double3 cellPosition, int samplesPerSegment = 8) {
            if (Points.Count < 2) return Double3.zero;
            
            Double3 cell = cellPosition.normalized;
            Double3 integratedDirection = Double3.zero;
            double totalWeight = 0.0;
            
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
        
        public double GetDistanceToTrench(Double3 cellPosition) {
            Double3 closest = GetClosestPointOnTrench(cellPosition);
            double dot = Double3.Dot(cellPosition.normalized, closest);
            return System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
        }
        
        public override Double3 GetRotationAxis(Double3 cellPosition) {
            Double3 tractionDir = GetTractionDirection(cellPosition);
            if (tractionDir.sqrMagnitude < Double3.kEpsilon) return Double3.zero;
            return Double3.Cross(cellPosition.normalized, tractionDir).normalized;
        }
        
        #endregion
    }
    
    #endregion
    
    #region SubductionZoneDriverData
    
    /// <summary>
    /// Driver data for subduction zone velocity fields.
    /// Models two-sided convergence with slab-pull/suction partitioning,
    /// rollback/back-arc extension, and oblique shear components.
    /// </summary>
    [Serializable]
    public class SubductionZoneDriverData : DriverData {
        /// <summary>
        /// Ordered list of points defining the trench polyline (all normalized).
        /// </summary>
        public List<Double3> TrenchPoints = new();
        
        /// <summary>
        /// If true, connects last point to first point forming a closed loop.
        /// </summary>
        public bool Closed;
        
        /// <summary>
        /// If true, the left side (relative to trench direction) is the subducting plate.
        /// If false, the right side subducts.
        /// </summary>
        public bool IsLeftSideSubducting;
        
        /// <summary>
        /// Total trench-normal closure rate in cm/yr.
        /// </summary>
        public double ConvergenceRate;
        
        /// <summary>
        /// Back-arc extension rate in cm/yr. Positive values push overriding plate away from trench.
        /// </summary>
        public double RollbackRate;
        
        /// <summary>
        /// Trench-parallel shear velocity in cm/yr.
        /// </summary>
        public double TrenchParallelRate;
        
        /// <summary>
        /// Fraction of downgoing slab-pull closure that is transmitted into
        /// overriding-side trenchward compression (0..1).
        /// 0.0 = no overriding-side trenchward compression from coupling.
        /// 1.0 = overriding-side compression matches the downgoing closure rate.
        /// </summary>
        public double OverridingCompressionCoupling;
        
        /// <summary>
        /// Gaussian falloff width in radians from trench.
        /// </summary>
        public double InfluenceWidth;
        
        /// <summary>
        /// Hard cutoff distance in radians. Cells beyond this are unaffected.
        /// </summary>
        public double MaxInfluence;

        /// <summary>
        /// ID of the geometry feature representing the overriding plate (optional reference).
        /// Used for visualization and analysis purposes.
        /// </summary>
        public string OverridingPlateID;

        /// <summary>
        /// Default colors palette for visualization.
        /// </summary>
        public static readonly Color[] DefaultColors = {
            new Color(0.8f, 0.2f, 0.4f, 1f),   // Deep red/magenta
            new Color(0.6f, 0.1f, 0.5f, 1f),   // Purple
            new Color(0.9f, 0.3f, 0.2f, 1f),   // Coral red
            new Color(0.7f, 0.2f, 0.3f, 1f),   // Dark rose
            new Color(0.5f, 0.1f, 0.4f, 1f),   // Plum
        };
        
        public SubductionZoneDriverData(
            List<Double3> trenchPoints,
            bool isLeftSideSubducting = true,
            double convergenceRate = 5.0,
            double rollbackRate = 0.0,
            double trenchParallelRate = 0.0,
            double overridingCompressionCoupling = 0.3,
            double influenceWidth = 0.15,
            double maxInfluence = 0.5,
            bool closed = false,
            Color? color = null,
            bool isPreviewVisible = true,
            ForcePropagationDirection propagation = ForcePropagationDirection.Sideways)
            : base(color ?? DefaultColors[0], isPreviewVisible, propagation) {
            TrenchPoints = new List<Double3>();
            foreach (var p in trenchPoints) TrenchPoints.Add(p.normalized);
            Closed = closed;
            IsLeftSideSubducting = isLeftSideSubducting;
            ConvergenceRate = convergenceRate;
            RollbackRate = rollbackRate;
            TrenchParallelRate = trenchParallelRate;
            OverridingCompressionCoupling = System.Math.Clamp(overridingCompressionCoupling, 0.0, 1.0);
            InfluenceWidth = influenceWidth;
            MaxInfluence = maxInfluence;
        }
        
        public override double GetVelocity() => ConvergenceRate;
        
        #region Geometry
        
        public int SegmentCount => Closed ? TrenchPoints.Count : System.Math.Max(0, TrenchPoints.Count - 1);
        
        /// <summary>
        /// Gets closest point on trench polyline to a given position.
        /// </summary>
        public Double3 GetClosestPointOnTrench(Double3 position) {
            if (TrenchPoints.Count == 0) return Double3.forward;
            if (TrenchPoints.Count == 1) return TrenchPoints[0];
            
            Double3 pos = position.normalized;
            Double3 closestPoint = TrenchPoints[0];
            double closestDistSq = double.MaxValue;
            
            int segCount = SegmentCount;
            for (int i = 0; i < segCount; i++) {
                Double3 segStart = TrenchPoints[i];
                Double3 segEnd = TrenchPoints[(i + 1) % TrenchPoints.Count];
                Double3 segmentClosest = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distSq = (segmentClosest - pos).sqrMagnitude;
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closestPoint = segmentClosest;
                }
            }
            
            return closestPoint;
        }
        
        Double3 GetClosestPointOnSegment(Double3 pos, Double3 segStart, Double3 segEnd) {
            Double3 arcNormal = Double3.Cross(segStart, segEnd);
            if (arcNormal.sqrMagnitude < Double3.kEpsilon) return segStart;
            arcNormal = arcNormal.normalized;
            
            Double3 projected = pos - arcNormal * Double3.Dot(pos, arcNormal);
            if (projected.sqrMagnitude < Double3.kEpsilon) return segStart;
            projected = projected.normalized;
            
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
        /// Gets the local trench frame at the closest point to the given position.
        /// Returns (closestPoint, tangent, normal) where normal points "left" of the trench direction.
        /// </summary>
        public (Double3 point, Double3 tangent, Double3 normal) GetTrenchFrame(Double3 position) {
            if (TrenchPoints.Count < 2) return (Double3.forward, Double3.right, Double3.up);
            
            Double3 pos = position.normalized;
            Double3 closestPoint = Double3.forward;
            int closestSegment = 0;
            double closestDistSq = double.MaxValue;
            
            int segCount = SegmentCount;
            for (int i = 0; i < segCount; i++) {
                Double3 segStart = TrenchPoints[i];
                Double3 segEnd = TrenchPoints[(i + 1) % TrenchPoints.Count];
                Double3 segmentClosest = GetClosestPointOnSegment(pos, segStart, segEnd);
                double distSq = (segmentClosest - pos).sqrMagnitude;
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closestPoint = segmentClosest;
                    closestSegment = i;
                }
            }
            
            Double3 segA = TrenchPoints[closestSegment];
            Double3 segB = TrenchPoints[(closestSegment + 1) % TrenchPoints.Count];
            
            // Tangent along the trench (direction from A to B in tangent plane at closestPoint)
            Double3 toB = segB - closestPoint * Double3.Dot(segB, closestPoint);
            Double3 tangent = toB.sqrMagnitude > Double3.kEpsilon ? toB.normalized : Double3.Cross(closestPoint, Double3.up).normalized;
            
            // Normal in tangent plane at closestPoint, pointing "left" of the trench direction
            Double3 normal = Double3.Cross(closestPoint, tangent).normalized;
            
            return (closestPoint, tangent, normal);
        }
        
        /// <summary>
        /// Determines if a position is on the subducting side of the trench.
        /// </summary>
        public bool IsSubductingSide(Double3 position) {
            var (point, _, normal) = GetTrenchFrame(position);
            
            // Project position into tangent plane at closest point
            Double3 pos = position.normalized;
            Double3 v = pos - point * Double3.Dot(pos, point);
            double sideSign = Double3.Dot(v, normal);
            
            bool isLeft = sideSign > 0;
            return IsLeftSideSubducting ? isLeft : !isLeft;
        }
        
        /// <summary>
        /// Computes the falloff weight for a given position.
        /// </summary>
        public double GetFalloffWeight(Double3 position) {
            Double3 closest = GetClosestPointOnTrench(position);
            double dot = Double3.Dot(position.normalized, closest);
            double dist = System.Math.Acos(System.Math.Clamp(dot, -1.0, 1.0));
            
            if (dist > MaxInfluence) return 0.0;
            
            double sigma = InfluenceWidth + Double3.kEpsilon;
            return System.Math.Exp(-(dist * dist) / (sigma * sigma));
        }
        
        /// <summary>
        /// Computes the velocity at a point, combining downgoing slab-pull closure,
        /// overriding-side coupled compression, rollback, and trench-parallel shear.
        /// </summary>
        public Double3 GetVelocityAtPoint(Double3 position) {
            Double3 pos = position.normalized;
            double w = GetFalloffWeight(pos);
            if (w < Double3.kEpsilon) return Double3.zero;
            
            var (closestPoint, trenchTangent, _) = GetTrenchFrame(pos);
            bool isSubducting = IsSubductingSide(pos);
            
            // Direction toward trench in tangent plane at position
            Double3 toTrench = closestPoint - pos * Double3.Dot(closestPoint, pos);
            Double3 dirToTrench = toTrench.sqrMagnitude > Double3.kEpsilon ? toTrench.normalized : Double3.zero;
            
            // 1) Downgoing slab-pull closure or overriding-side coupled compression
            double convMag = isSubducting
                ? ConvergenceRate
                : ConvergenceRate * System.Math.Clamp(OverridingCompressionCoupling, 0.0, 1.0);
            Double3 vConv = dirToTrench * convMag * w;
            
            // 2) Rollback component (overriding side only, pushes away from trench)
            Double3 vRollback = Double3.zero;
            if (!isSubducting && System.Math.Abs(RollbackRate) > Double3.kEpsilon) {
                vRollback = -dirToTrench * RollbackRate * w;
            }
            
            // 3) Shear component (trench-parallel)
            Double3 tangentAtPos = trenchTangent - pos * Double3.Dot(trenchTangent, pos);
            tangentAtPos = tangentAtPos.sqrMagnitude > Double3.kEpsilon ? tangentAtPos.normalized : Double3.zero;
            Double3 vShear = tangentAtPos * TrenchParallelRate * w;
            
            return vConv + vRollback + vShear;
        }
        
        #endregion
        
        public override Double3 GetRotationAxis(Double3 referencePoint) {
            Double3 velocity = GetVelocityAtPoint(referencePoint);
            if (velocity.sqrMagnitude < Double3.kEpsilon) return Double3.zero;
            return Double3.Cross(referencePoint.normalized, velocity).normalized;
        }
    }
    
    #endregion
}
