using System;
using Basanos.Utilities.Mathematics;

namespace Basanos.Runtime.Features.Kinematics.Renderer.Forces {
    #region SmallCircleParams
    
    /// <summary>
    /// Parameters for rendering on a small circle (latitude circle) on a sphere.
    /// Pre-computed values for efficient arc and motion rendering.
    /// </summary>
    public struct SmallCircleParams {
        /// <summary>Colatitude angle in radians (0 = north pole, PI = south pole).</summary>
        public double Colatitude;
        /// <summary>Sine of colatitude.</summary>
        public double SinColat;
        /// <summary>Cosine of colatitude.</summary>
        public double CosColat;
        /// <summary>Radius of the small circle at the rendering height.</summary>
        public float SurfaceRadius;
        /// <summary>Height along the axis at the rendering position.</summary>
        public float SurfaceHeight;
        /// <summary>Starting direction vector on the small circle plane.</summary>
        public Double3 StartDirection;
        /// <summary>Bitangent vector perpendicular to axis and start direction.</summary>
        public Double3 Bitangent;
        /// <summary>Whether the parameters are valid (not at a pole).</summary>
        public bool IsValid;
    }
    
    #endregion
    
    #region SphericalRenderingUtils
    
    /// <summary>
    /// Static utility class providing spherical geometry calculations for force rendering.
    /// </summary>
    public static class SphericalRenderingUtils {
        #region Projection
        
        /// <summary>
        /// Projects a point onto the small circle plane perpendicular to the given axis.
        /// Returns the normalized direction from the axis to the point on the small circle.
        /// </summary>
        /// <param name="point">Point to project (should be normalized).</param>
        /// <param name="axis">Rotation axis (should be normalized).</param>
        /// <returns>Normalized direction on the small circle plane, or Double3.right if at pole.</returns>
        public static Double3 ProjectOntoSmallCircle(Double3 point, Double3 axis) {
            Double3 projected = point - axis * Double3.Dot(point, axis);
            return projected.sqrMagnitude > Double3.kEpsilon ? projected.normalized : Double3.right;
        }
        
        #endregion
        
        #region Rotation
        
        /// <summary>
        /// Rotates a vector around an axis using Rodrigues' rotation formula.
        /// </summary>
        /// <param name="vector">Vector to rotate.</param>
        /// <param name="axis">Rotation axis (should be normalized).</param>
        /// <param name="angleRad">Rotation angle in radians.</param>
        /// <returns>Rotated vector.</returns>
        public static Double3 RotateAroundAxis(Double3 vector, Double3 axis, double angleRad) {
            double cos = Math.Cos(angleRad);
            double sin = Math.Sin(angleRad);
            
            return vector * cos + 
                   Double3.Cross(axis, vector) * sin + 
                   axis * Double3.Dot(axis, vector) * (1 - cos);
        }
        
        #endregion
        
        #region Small Circle Calculations
        
        /// <summary>
        /// Calculates all parameters needed to render on a small circle at a given position.
        /// </summary>
        /// <param name="position">Position on the sphere (will be normalized).</param>
        /// <param name="axis">Rotation axis (will be normalized).</param>
        /// <param name="sphereRadius">Radius of the sphere.</param>
        /// <param name="heightOffset">Height above sphere surface for rendering.</param>
        /// <param name="minColatitudeDeg">Minimum colatitude in degrees (default 5).</param>
        /// <param name="maxColatitudeDeg">Maximum colatitude in degrees (default 175).</param>
        /// <returns>Small circle parameters, with IsValid = false if position is too close to poles.</returns>
        public static SmallCircleParams CalculateSmallCircleParams(
            Double3 position, 
            Double3 axis, 
            float sphereRadius, 
            float heightOffset,
            double minColatitudeDeg = 5.0,
            double maxColatitudeDeg = 175.0) {
            
            Double3 normalizedAxis = axis.normalized;
            Double3 normalizedPosition = position.normalized;
            
            double dot = Double3.Dot(normalizedPosition, normalizedAxis);
            double colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            
            // Check if position is too close to poles
            double minColat = minColatitudeDeg * Double3.Deg2Rad;
            double maxColat = maxColatitudeDeg * Double3.Deg2Rad;
            
            if (colatitude < minColat || colatitude > maxColat) {
                return new SmallCircleParams { IsValid = false };
            }
            
            double sinColat = Math.Sin(colatitude);
            double cosColat = Math.Cos(colatitude);
            
            float heightFactor = 1.0f + heightOffset / sphereRadius;
            float surfaceRadius = (float)(sphereRadius * sinColat * heightFactor);
            float surfaceHeight = (float)(sphereRadius * cosColat * heightFactor);
            
            Double3 startDirection = ProjectOntoSmallCircle(normalizedPosition, normalizedAxis);
            Double3 bitangent = Double3.Cross(normalizedAxis, startDirection).normalized;
            
            return new SmallCircleParams {
                Colatitude = colatitude,
                SinColat = sinColat,
                CosColat = cosColat,
                SurfaceRadius = surfaceRadius,
                SurfaceHeight = surfaceHeight,
                StartDirection = startDirection,
                Bitangent = bitangent,
                IsValid = true
            };
        }
        
        /// <summary>
        /// Calculates colatitude for a feature centroid relative to an axis.
        /// Clamps to safe rendering range.
        /// </summary>
        /// <param name="centroid">Optional centroid position.</param>
        /// <param name="axis">Rotation axis (normalized).</param>
        /// <param name="defaultColatitudeDeg">Default colatitude if centroid is null (default 45 degrees).</param>
        /// <returns>Colatitude in radians, clamped to [10, 170] degrees.</returns>
        public static double CalculateColatitude(Double3? centroid, Double3 axis, double defaultColatitudeDeg = 45.0) {
            double colatitude;
            
            if (centroid.HasValue && centroid.Value.sqrMagnitude > Double3.kEpsilon) {
                double dot = Double3.Dot(centroid.Value.normalized, axis.normalized);
                colatitude = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
            } else {
                colatitude = defaultColatitudeDeg * Double3.Deg2Rad;
            }
            
            // Clamp to safe rendering range
            return Math.Clamp(colatitude, 10.0 * Double3.Deg2Rad, 170.0 * Double3.Deg2Rad);
        }
        
        /// <summary>
        /// Gets perpendicular tangent and bitangent vectors for a rotation axis.
        /// </summary>
        /// <param name="axis">Rotation axis (normalized).</param>
        /// <param name="tangent">Output tangent vector.</param>
        /// <param name="bitangent">Output bitangent vector.</param>
        public static void GetAxisTangents(Double3 axis, out Double3 tangent, out Double3 bitangent) {
            Double3 reference = Math.Abs(axis.y) < 0.9 ? Double3.up : Double3.forward;
            tangent = Double3.Cross(reference, axis).normalized;
            bitangent = Double3.Cross(axis, tangent).normalized;
        }
        
        /// <summary>
        /// Computes a point on a small circle given angle parameters.
        /// </summary>
        /// <param name="startDirection">Starting direction on the circle.</param>
        /// <param name="bitangent">Bitangent direction.</param>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angle">Angle in radians from start direction.</param>
        /// <param name="surfaceRadius">Radius of the small circle.</param>
        /// <param name="surfaceHeight">Height along axis.</param>
        /// <returns>3D point on the small circle.</returns>
        public static Double3 GetPointOnSmallCircle(
            Double3 startDirection, 
            Double3 bitangent, 
            Double3 axis,
            double angle, 
            float surfaceRadius, 
            float surfaceHeight) {
            
            Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
            return pointOnCircle * surfaceRadius + axis * surfaceHeight;
        }
        
        /// <summary>
        /// Computes a unit point on the sphere for a given angle on a small circle.
        /// Useful for Mollweide projection.
        /// </summary>
        /// <param name="startDirection">Starting direction on the circle.</param>
        /// <param name="bitangent">Bitangent direction.</param>
        /// <param name="axis">Rotation axis.</param>
        /// <param name="angle">Angle in radians from start direction.</param>
        /// <param name="sinColat">Sine of colatitude.</param>
        /// <param name="cosColat">Cosine of colatitude.</param>
        /// <returns>Normalized point on the unit sphere.</returns>
        public static Double3 GetUnitPointOnSmallCircle(
            Double3 startDirection, 
            Double3 bitangent, 
            Double3 axis,
            double angle, 
            double sinColat, 
            double cosColat) {
            
            Double3 pointOnCircle = startDirection * Math.Cos(angle) + bitangent * Math.Sin(angle);
            return (pointOnCircle * sinColat + axis * cosColat).normalized;
        }
        
        #endregion
        
        #region Motion Arc Calculations
        
        /// <summary>
        /// Calculates the tangent direction at a point on a motion arc.
        /// </summary>
        /// <param name="startDirection">Starting direction on the circle.</param>
        /// <param name="bitangent">Bitangent direction.</param>
        /// <param name="rotationAngleRad">Current rotation angle in radians.</param>
        /// <returns>Normalized tangent direction.</returns>
        public static Double3 CalculateArcTangent(Double3 startDirection, Double3 bitangent, double rotationAngleRad) {
            Double3 tangent = (-startDirection * Math.Sin(rotationAngleRad) + 
                              bitangent * Math.Cos(rotationAngleRad)).normalized;
            
            // Flip if rotating in negative direction
            if (rotationAngleRad < 0) tangent = -tangent;
            
            return tangent;
        }
        
        /// <summary>
        /// Calculates arrow head wing directions for 3D motion arcs.
        /// </summary>
        /// <param name="tangent">Tangent direction at arrow tip.</param>
        /// <param name="radial">Radial direction from axis to tip.</param>
        /// <param name="headAngleRad">Arrow head angle in radians.</param>
        /// <param name="leftWing">Output left wing direction.</param>
        /// <param name="rightWing">Output right wing direction.</param>
        public static void CalculateArrowWings(
            Double3 tangent, 
            Double3 radial, 
            float headAngleRad,
            out Double3 leftWing, 
            out Double3 rightWing) {
            
            Double3 arrowPerp = Double3.Cross(radial, tangent).normalized;
            
            double cosAngle = Math.Cos(headAngleRad);
            double sinAngle = Math.Sin(headAngleRad);
            
            leftWing = (-tangent * cosAngle + arrowPerp * sinAngle).normalized;
            rightWing = (-tangent * cosAngle - arrowPerp * sinAngle).normalized;
        }
        
        #endregion
    }
    
    #endregion
}



