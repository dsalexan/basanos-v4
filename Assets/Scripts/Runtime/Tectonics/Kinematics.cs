using System;
using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using Unity.VisualScripting.YamlDotNet.Core.Tokens;

namespace Basanos.Runtime.Tectonics {
    public class Kinematics {
        // Velocity is linear, its magnitude is in cm/yr. Its normalised form implies direction.
        // We are also using m/yr to avoid floating point errors. 
        
        /// <summary>
        /// Fit rigid-plate angular velocity ω (rad/yr) from (position, velocity) samples.
        /// position: any vector toward the surface point (we normalize).
        /// velocity: linear *meters/year*, tangent at position (non-tangent components are projected out).
        /// radius: planet radius in meters (e.g., 6_371_000 for Earth).
        /// </summary>
        public static Double3 FitOmega(IList<(Double3 position, Double3 velocity)> samples, double radius)
        {
            if (samples == null || samples.Count == 0) return new Double3(0, 0, 0);

            // Accumulate A = Σ (I - r*r^T), b = Σ (r × v_ang)
            // We keep only the unique entries of the symmetric 3x3.
            double a00 = 0, a01 = 0, a02 = 0, a11 = 0, a12 = 0, a22 = 0;
            double b0 = 0, b1 = 0, b2 = 0;

            foreach (var (position, linearVelocity) in samples)
            {
                var r = position.normalized;
                // Project velocity to tangent plane at r (safeguards if caller passed small normal component)
                var tangencialVelocity = linearVelocity - Double3.Dot(linearVelocity, r) * r;

                // Convert linear (m/yr) to angular (rad/yr): v_ang = v_lin / R
                var angularVelocity = (1.0 / radius) * tangencialVelocity;

                double rx = r.x, ry = r.y, rz = r.z;

                // A += (I - r r^T)
                a00 += 1.0 - rx * rx;
                a01 += -rx * ry;
                a02 += -rx * rz;
                a11 += 1.0 - ry * ry;
                a12 += -ry * rz;
                a22 += 1.0 - rz * rz;

                // b += r × v_ang
                var c = Double3.Cross(r, angularVelocity);
                b0 += c.x; b1 += c.y; b2 += c.z;
            }

            // Tiny Tikhonov regularization for numerical safety (handles underconstrained cases gracefully)
            double trace = a00 + a11 + a22;
            double lambda = Math.Max(1e-18, 1e-16 * (trace + 1.0));
            a00 += lambda; a11 += lambda; a22 += lambda;

            // Solve A ω = b (A is symmetric: [a00 a01 a02; a01 a11 a12; a02 a12 a22])
            if (!SolveSymmetric3x3(a00, a01, a02, a11, a12, a22, b0, b1, b2, out var omega)) return new Double3(0, 0, 0);

            return omega;
        }

        /// <summary>
        /// Solve symmetric 3x3 system with adjugate (cofactor) inverse.
        /// A = [a00 a01 a02; a01 a11 a12; a02 a12 a22], b = (b0,b1,b2).
        /// </summary>
        static bool SolveSymmetric3x3(
            double a00, double a01, double a02,
            double a11, double a12,
            double a22,
            double b0, double b1, double b2,
            out Double3 x)
        {
            // Determinant of symmetric 3x3
            double det =
                a00 * (a11 * a22 - a12 * a12)
              - a01 * (a01 * a22 - a12 * a02)
              + a02 * (a01 * a12 - a11 * a02);

            if (Math.Abs(det) < 1e-24) {
                x = new Double3(0, 0, 0);
                return false;
            }

            // Inverse via cofactors (only unique entries)
            double i00 =  (a11 * a22 - a12 * a12) / det;
            double i01 =  (a02 * a12 - a01 * a22) / det;
            double i02 =  (a01 * a12 - a02 * a11) / det;
            double i11 =  (a00 * a22 - a02 * a02) / det;
            double i12 =  (a02 * a01 - a00 * a12) / det;
            double i22 =  (a00 * a11 - a01 * a01) / det;

            // x = inv(A) * b  (symmetric inv -> reuse entries)
            double x0 = i00 * b0 + i01 * b1 + i02 * b2;
            double x1 = i01 * b0 + i11 * b1 + i12 * b2;
            double x2 = i02 * b0 + i12 * b1 + i22 * b2;

            x = new Double3(x0, x1, x2);
            
            return true;
        }
    }
}
