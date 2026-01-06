using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using UnityEngine; // for interop only; remove if you don't want implicit/explicit conversions

namespace Basanos.Utilities.Mathematics {
    /// <summary>
    /// Double-precision equivalent of UnityEngine.Vector3, following the same API shape.
    /// Notes:
    ///  - operator== is approximate (like Vector3); Equals() is exact.
    ///  - Method/field names match Vector3 to ease porting.
    /// </summary>
    [Serializable]
    public struct Double3 : IEquatable<Double3>, IFormattable {
        #region Fields and Constants

        // Components
        public double x;
        public double y;
        public double z;

        // --- Constants (picked to roughly mirror Vector3 semantics but for double)
        // Vector3 uses ~1e-5f for kEpsilon; here we tighten for double but keep it practical.
        public const double kEpsilon = 1e-12;
        public const double kEpsilonNormalSqrt = 1e-24;

        // --- Static shorthand vectors (mirror Vector3.*)
        public static readonly Double3 zero = new Double3(0d, 0d, 0d);
        public static readonly Double3 one = new Double3(1d, 1d, 1d);
        public static readonly Double3 up = new Double3(0d, 1d, 0d);
        public static readonly Double3 down = new Double3(0d, -1d, 0d);
        public static readonly Double3 left = new Double3(-1d, 0d, 0d);
        public static readonly Double3 right = new Double3(1d, 0d, 0d);
        public static readonly Double3 forward = new Double3(0d, 0d, 1d);
        public static readonly Double3 back = new Double3(0d, 0d, -1d);
        public static readonly Double3 positiveInfinity = new Double3(double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity);
        public static readonly Double3 negativeInfinity = new Double3(double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity);

        public const double Deg2Rad = System.Math.PI / 180.0;
        public const double Rad2Deg = 180.0 / System.Math.PI;

        #endregion

        #region Constructors

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Double3(double x, double y, double z) {
            this.x = x;
            this.y = y;
            this.z = z;
        }
        

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Double3(Vector3 vector3) {
            this.x = vector3.x;
            this.y = vector3.y;
            this.z = vector3.z;
        }

        #endregion

        #region Indexer

        public double this[int index] {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => index switch { 0 => x, 1 => y, 2 => z, _ => throw new IndexOutOfRangeException("Invalid Double3 index!") };
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set {
                switch (index) {
                    case 0: x = value; break;
                    case 1: y = value; break;
                    case 2: z = value; break;
                    default: throw new IndexOutOfRangeException("Invalid Double3 index!");
                }
            }
        }

        #endregion

        #region Properties

        public double magnitude {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => System.Math.Sqrt(x * x + y * y + z * z);
        }

        public double sqrMagnitude {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => x * x + y * y + z * z;
        }

        public Double3 normalized {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get {
                var mag = magnitude;
                if (mag > kEpsilon) return this / mag;
                return zero;
            }
        }

        public Double3 absolute {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => new Double3(Math.Abs(x), Math.Abs(y), Math.Abs(z));
        }

        #endregion

        #region Instance Methods

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Normalize() {
            var mag = magnitude;
            if (mag > kEpsilon) {
                x /= mag;
                y /= mag;
                z /= mag;
            }
            else {
                x = 0d;
                y = 0d;
                z = 0d;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(double newX, double newY, double newZ) {
            x = newX;
            y = newY;
            z = newZ;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector3 ToVector3() => new Vector3((float)x, (float)y, (float)z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public (int i, int j, int k) ToBarycentric(int Frequency) {
            int i = (int)System.Math.Round(x * Frequency);
            int j = (int)System.Math.Round(y * Frequency);
            int k = (int)System.Math.Round(z * Frequency);

            return (i, j, k);
        }

        #endregion

        #region Static Math Helpers

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Normalize(Double3 value) => value.normalized;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Dot(Double3 lhs, Double3 rhs) => lhs.x * rhs.x + lhs.y * rhs.y + lhs.z * rhs.z;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Cross(Double3 lhs, Double3 rhs)
            => new Double3(lhs.y * rhs.z - lhs.z * rhs.y,
                lhs.z * rhs.x - lhs.x * rhs.z,
                lhs.x * rhs.y - lhs.y * rhs.x);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Distance(Double3 a, Double3 b) => (a - b).magnitude;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Lerp(Double3 a, Double3 b, double t) {
            t = Clamp01(t);
            return new Double3(a.x + (b.x - a.x) * t,
                a.y + (b.y - a.y) * t,
                a.z + (b.z - a.z) * t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 LerpUnclamped(Double3 a, Double3 b, double t)
            => new Double3(a.x + (b.x - a.x) * t,
                a.y + (b.y - a.y) * t,
                a.z + (b.z - a.z) * t);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 MoveTowards(Double3 current, Double3 target, double maxDistanceDelta) {
            var to = target - current;
            var dist = to.magnitude;
            if (dist <= maxDistanceDelta || dist < kEpsilon) return target;
            return current + to / dist * maxDistanceDelta;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Scale(Double3 a, Double3 b) => new Double3(a.x * b.x, a.y * b.y, a.z * b.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Project(Double3 vector, Double3 onNormal) {
            var denom = Dot(onNormal, onNormal);
            if (denom < kEpsilon) return zero;
            var scalar = Dot(vector, onNormal) / denom;
            return onNormal * scalar;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 ProjectOnPlane(Double3 vector, Double3 planeNormal)
            => vector - Project(vector, planeNormal);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Reflect(Double3 inDirection, Double3 inNormal) {
            // (Assumes inNormal is normalized for a precise reflection; mirrors Vector3 behavior)
            var dot = Dot(inDirection, inNormal);
            return inDirection - 2.0 * dot * inNormal;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 ClampMagnitude(Double3 vector, double maxLength) {
            var sqrMag = vector.sqrMagnitude;
            if (sqrMag > maxLength * maxLength && sqrMag > kEpsilon) {
                var mag = System.Math.Sqrt(sqrMag);
                var scale = maxLength / mag;
                return new Double3(vector.x * scale, vector.y * scale, vector.z * scale);
            }
            return vector;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double Angle(Double3 from, Double3 to) {
            var denom = System.Math.Sqrt(from.sqrMagnitude * to.sqrMagnitude);
            if (denom < kEpsilon) return 0d;
            var dot = Clamp(Dot(from, to) / denom, -1d, 1d);
            return System.Math.Acos(dot) * Rad2Deg;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static double SignedAngle(Double3 from, Double3 to, Double3 axis) {
            var unsigned = Angle(from, to);
            var sign = System.Math.Sign(Dot(axis, Cross(from, to)));
            return unsigned * sign;
        }

        /// <summary>
        /// Spherical interpolation (direction slerp + linear magnitude interpolation), mirroring Vector3.Slerp.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Slerp(Double3 a, Double3 b, double t) {
            t = Clamp01(t);
            return SlerpUnclamped(a, b, t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 SlerpUnclamped(Double3 a, Double3 b, double t) {
            var magA = a.magnitude;
            var magB = b.magnitude;

            // Handle zero-magnitude edge cases
            if (magA < kEpsilon && magB < kEpsilon) return zero;
            if (magA < kEpsilon) return b * t;
            if (magB < kEpsilon) return a * (1.0 - t);

            var na = a / magA;
            var nb = b / magB;

            var dot = Clamp(Dot(na, nb), -1d, 1d);
            var theta = System.Math.Acos(dot) * t;

            var rel = (nb - na * dot);
            var relMag = rel.magnitude;

            // directions are (anti)parallel
            if (relMag < kEpsilon) {
                // Fall back to linear direction interpolation
                var dir = Normalize(LerpUnclamped(na, nb, t));
                var fallbackMagnitude = (1 - t) * magA + t * magB;
                return dir * fallbackMagnitude;
            }
            rel /= relMag;

            var dirSlerp = na * System.Math.Cos(theta) + rel * System.Math.Sin(theta);
            var mag = (1 - t) * magA + t * magB;
            return dirSlerp * mag;
        }

        /// <summary>
        /// Gradually changes a vector towards a desired goal over time.
        /// Follows the critically-damped spring model similar to Vector3.SmoothDamp.
        /// </summary>
        public static Double3 SmoothDamp(
            Double3 current,
            Double3 target,
            ref Double3 currentVelocity,
            double smoothTime,
            double maxSpeed = double.PositiveInfinity,
            double deltaTime = -1.0) {
            if (deltaTime < 0) deltaTime = Time.deltaTime; // keep Unity-friendly default
            smoothTime = System.Math.Max(0.0001, smoothTime);

            // Based on standard critically damped spring (like Mathf.SmoothDamp)
            var omega = 2.0 / smoothTime;

            var x = omega * deltaTime;
            var exp = 1.0 / (1.0 + x + 0.48 * x * x + 0.235 * x * x * x);

            var change = current - target;
            var maxChange = maxSpeed * smoothTime;
            change = ClampMagnitude(change, maxChange);
            var targetTemp = current - change;

            var temp = (currentVelocity + change * omega) * deltaTime;
            currentVelocity = (currentVelocity - temp * omega) * exp;
            var output = targetTemp + (change + temp) * exp;

            // Clamp to target if overshoot
            var origToTarget = target - current;
            var outToTarget = target - output;
            if (Dot(origToTarget, outToTarget) < 0.0) {
                output = target;
                currentVelocity = (output - target) / deltaTime;
            }

            return output;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void OrthoNormalize(ref Double3 normal, ref Double3 tangent) {
            normal.Normalize();
            tangent -= Project(tangent, normal);
            tangent.Normalize();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void OrthoNormalize(ref Double3 normal, ref Double3 tangent, ref Double3 binormal) {
            OrthoNormalize(ref normal, ref tangent);
            binormal -= Project(binormal, normal);
            binormal -= Project(binormal, tangent);
            binormal.Normalize();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Min(Double3 a, Double3 b)
            => new Double3(System.Math.Min(a.x, b.x), System.Math.Min(a.y, b.y), System.Math.Min(a.z, b.z));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 Max(Double3 a, Double3 b)
            => new Double3(System.Math.Max(a.x, b.x), System.Math.Max(a.y, b.y), System.Math.Max(a.z, b.z));

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 RotateTowards(Double3 current, Double3 target, double maxRadiansDelta, double maxMagnitudeDelta) {
            var curMag = current.magnitude;
            var tarMag = target.magnitude;

            // Direction rotate
            var curDir = curMag > kEpsilon ? current / curMag : zero;
            var tarDir = tarMag > kEpsilon ? target / tarMag : zero;

            var angle = Angle(curDir, tarDir) * Deg2Rad;
            var t = angle < kEpsilon ? 1.0 : System.Math.Min(1.0, maxRadiansDelta / angle);
            var newDir = SlerpUnclamped(curDir, tarDir, t);

            // Magnitude step
            var newMag = MoveTowards(new Double3(curMag, 0, 0), new Double3(tarMag, 0, 0), maxMagnitudeDelta).x;
            return newDir * newMag;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 FromBarycentric(int i, int j, int Frequency) {
            int k = Frequency - i - j;
            Double3 p = new Double3(i, j, k);
            return p / Frequency;
        }

        public static Double3 Sum<T>(List<T> list, Func<T, Double3> getPosition) {
            Double3 sum = new Double3(0, 0, 0);
            foreach(var item in list) { sum += getPosition(item); }
            return sum;
        }

        #endregion

        #region Ray Intersection

        /// <summary>
        /// Calculates the intersection point between a ray and a sphere.
        /// </summary>
        public static bool RaySphereIntersection(Ray ray, Double3 centre, double radius, out Double3 hit) {
            hit = Double3.zero;
            
            Double3 oc = ray.origin - centre;
            double a = Double3.Dot(ray.direction, ray.direction);
            double b = 2.0f * Double3.Dot(oc, ray.direction);
            double c = Double3.Dot(oc, oc) - radius * radius;
            double discriminant = b * b - 4 * a * c;
            
            if (discriminant < 0) return false;
            
            double t = (-b - System.Math.Sqrt(discriminant)) / (2.0f * a);
            if (t < 0) t = (-b + System.Math.Sqrt(discriminant)) / (2.0f * a);
            if (t < 0) return false;
            
            hit = ray.origin + (Double3)(ray.direction) * t;
            return true;
        }

        /// <summary>
        /// Calculates the intersection point between a ray and a plane.
        /// </summary>
        public static bool RayPlaneIntersection(Ray ray, Double3 planePoint, Double3 planeNormal, out Double3 hit) {
            hit = Double3.zero;
            
            double denom = Double3.Dot(planeNormal, ray.direction);
            if (System.Math.Abs(denom) < 0.0001f) return false; // Ray is parallel to plane
            
            double t = Double3.Dot(planePoint - ray.origin, planeNormal) / denom;
            if (t < 0) return false; // Plane is behind ray
            
            hit = ray.origin + (Double3)(ray.direction) * t;
            return true;
        }

        /// <summary>
        /// Checks if a point on a sphere is inside a spherical polygon defined by ordered vertices.
        /// Uses the winding number method via signed solid angles.
        /// All points should be normalized (on unit sphere).
        /// </summary>
        /// <param name="point">The point to test (normalized).</param>
        /// <param name="polygon">Ordered vertices of the polygon (normalized).</param>
        /// <returns>True if point is inside the polygon.</returns>
        public static bool IsInsideSphericalPolygon(Double3 point, List<Double3> polygon) {
            if (polygon == null || polygon.Count < 3) return false;

            // First, determine polygon orientation by computing signed spherical area
            // Positive area = counter-clockwise when viewed from outside sphere
            double signedArea = 0;
            int n = polygon.Count;
            
            for (int i = 0; i < n; i++) {
                Double3 a = polygon[i];
                Double3 b = polygon[(i + 1) % n];
                // Spherical excess contribution: triple product gives signed area
                signedArea += Dot(Cross(a, b), polygon[0]);
            }
            
            // signedArea > 0 means CCW polygon (normal points outward)
            // We want points on the "inside" which is the smaller region
            double expectedSign = signedArea >= 0 ? 1.0 : -1.0;

            // Sum the signed solid angles subtended by each edge
            double totalAngle = 0;

            for (int i = 0; i < n; i++) {
                Double3 a = polygon[i];
                Double3 b = polygon[(i + 1) % n];

                // Compute signed angle contribution from this edge
                Double3 edgeNormal = Cross(a, b).normalized;
                double sign = System.Math.Sign(Dot(point, edgeNormal));
                
                // Compute the angle using projection onto tangent plane at point
                Double3 toA = (a - point * Dot(a, point)).normalized;
                Double3 toB = (b - point * Dot(b, point)).normalized;
                
                if (toA.sqrMagnitude < kEpsilon || toB.sqrMagnitude < kEpsilon) continue;
                
                double cosAngle = Clamp(Dot(toA, toB), -1, 1);
                double angle = System.Math.Acos(cosAngle);
                
                totalAngle += sign * angle;
            }

            // Inside if winding has the correct sign and magnitude > π
            // totalAngle ≈ +2π for one side, ≈ -2π for the other
            // We want the side matching the polygon's orientation
            return totalAngle * expectedSign > System.Math.PI;
        }

        #endregion

        #region Operators

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator +(Double3 a, Double3 b) => new Double3(a.x + b.x, a.y + b.y, a.z + b.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator -(Double3 a, Double3 b) => new Double3(a.x - b.x, a.y - b.y, a.z - b.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator -(Double3 v) => new Double3(-v.x, -v.y, -v.z);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator *(Double3 v, double d) => new Double3(v.x * d, v.y * d, v.z * d);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator *(double d, Double3 v) => new Double3(v.x * d, v.y * d, v.z * d);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Double3 operator /(Double3 v, double d) => new Double3(v.x / d, v.y / d, v.z / d);

        /// <summary>
        /// Approximate equality (like Vector3.operator==).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(Double3 lhs, Double3 rhs) => (lhs - rhs).sqrMagnitude < 1e-20; // (~1e-10)^2

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(Double3 lhs, Double3 rhs) => !(lhs == rhs);

        #endregion

        #region Equality and Formatting

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(Double3 other) => x.Equals(other.x) && y.Equals(other.y) && z.Equals(other.z);

        public override bool Equals(object obj) => obj is Double3 other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(x, y, z);

        public override string ToString() => ToString("F3", CultureInfo.InvariantCulture);
        public string ToString(string format) => ToString(format, CultureInfo.InvariantCulture);
        public string ToString(string format, IFormatProvider formatProvider)
            => string.Format(formatProvider, "({0}, {1}, {2})",
                x.ToString(format, formatProvider),
                y.ToString(format, formatProvider),
                z.ToString(format, formatProvider));

        public void Deconstruct(out double dx, out double dy, out double dz) {
            dx = x;
            dy = y;
            dz = z;
        }

        #endregion

        #region Interop

        public static implicit operator Double3(Vector3 v) => new Double3(v.x, v.y, v.z);
        public static explicit operator Vector3(Double3 v) => new Vector3((float)v.x, (float)v.y, (float)v.z);

        #endregion

        #region Private Helpers

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double Clamp(double value, double min, double max)
            => value < min ? min : (value > max ? max : value);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double Clamp01(double t) => t < 0d ? 0d : (t > 1d ? 1d : t);

        #endregion
    }
}

