using System;
using System.Runtime.CompilerServices;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.Utilities.Mathematics {
    /// <summary>
    /// A barycentric coordinate system is based around weights (u, v, w) on a triangle ABC.
    /// Since this is mostly a vector anyway, here we struct the quantized version of a coordinate.
    /// A tuple (i, j, k) + frequency can be used to reconstruct the original continuous coordinate.
    /// </summary>
    public struct Barycentric {
        #region Fields

        // NOTE: It lacks FACE because it is not relevant for a barycentric system
        //       It always tells the position INSIDE a triangular face, so knowing which one doesnt really matter
        public readonly int i, j, k;
        public readonly int Frequency;

        #endregion

        #region Constructors

        public Barycentric(int i, int j, int frequency) {
            this.i = i;
            this.j = j;
            k = frequency - i - j;
            Frequency = frequency;
        }

        #endregion

        #region Instance Methods

        public int Sum() => i + j + k;
        
        public int2 ToInt2() => new int2(i, j);
        
        public Double3 ToDouble3() {
            double u = i / (double)Frequency;
            double v = j / (double)Frequency;
            double w = k / (double)Frequency;
            
            return new Double3(u, v, w);
        }

        #endregion

        #region Static Methods

        /// <summary>
        /// Calculates the barycentric coordinates (u, v, w) of a point P in triangle ABC.
        /// </summary>
        public static Double3 ComputeContinuous(in Double3 P, in Double3 A, in Double3 B, in Double3 C) {
            Double3 v0 = B - A, v1 = C - A, v2 = P - A;
            
            double d00 = Double3.Dot(v0, v0);
            double d01 = Double3.Dot(v0, v1);
            double d11 = Double3.Dot(v1, v1);
            double d20 = Double3.Dot(v2, v0);
            double d21 = Double3.Dot(v2, v1);
            
            double denom = d00 * d11 - d01 * d01;
            double v = (d11 * d20 - d01 * d21) / denom;
            double w = (d00 * d21 - d01 * d20) / denom;
            double u = 1d - v - w;
            
            return new Double3(u, v, w);
        }

        public static Barycentric FromContinuous(Double3 point, int frequency) {
            int i = (int)(point.x * frequency);
            int j = (int)(point.y * frequency);
            int k = (int)(point.z * frequency);
            
            int sum = i + j + k;
            Debug.Assert(sum == frequency, $"Barycentric sum \"{sum}\" should be \"{frequency}\"");
            
            return new Barycentric(i, j, frequency);
        }

        public static Double3 ToDouble3(int2 coords, int frequency) {
            int k = frequency - coords.x - coords.y;
            return new Double3(coords.x / (double)frequency, coords.y / (double)frequency, k / (double)frequency);
        }
        
        /// <summary>
        /// Quantizes continuous barycentric (u,v,w) to lattice (i,j) using
        /// Largest-Remainder (Hamilton) method for stable rounding.
        /// Guarantees i+j+k = F and non-negative coordinates.
        /// </summary>
        public static Barycentric QuantizeSimplex(Double3 p, int frequency) {
            var (u, v, w) = p;
            
            // 1. Scale to frequency
            double uf = u * frequency;
            double vf = v * frequency;
            double wf = w * frequency;

            // 2. Floor each component
            int iFloor = (int)System.Math.Floor(uf);
            int jFloor = (int)System.Math.Floor(vf);
            int kFloor = (int)System.Math.Floor(wf);

            // 3. Compute fractional parts
            double fracU = uf - iFloor;
            double fracV = vf - jFloor;
            double fracW = wf - kFloor;

            // 4. Remainder to distribute
            int floorSum = iFloor + jFloor + kFloor;
            int remainder = frequency - floorSum;

            // 5. Distribute remainder to largest fractions (top-left tie-break: 0,1,2)
            int i = iFloor;
            int j = jFloor;
            int k = kFloor;

            // 6. Collect fractions with indices for tie-breaking
            var fracs = new[] {
                (frac: fracU, idx: 0),
                (frac: fracV, idx: 1),
                (frac: fracW, idx: 2)
            };

            // 7. Sort by fraction descending, then by index ascending (stable)
            Array.Sort(fracs, (a, b) => {
                int cmp = b.frac.CompareTo(a.frac);
                if (cmp != 0) return cmp;
                return a.idx.CompareTo(b.idx); // tie-break by lower index
            });

            // 8. Distribute remainder
            for (int r = 0; r < remainder; r++) {
                int idx = fracs[r].idx;
                if (idx == 0) i++;
                else if (idx == 1) j++;
                else k++;
            }

            // Output (k is implicit)
            // Final check: verify computed k matches derived k, and all coords are non-negative
            int derivedK = frequency - i - j;
            Debug.Assert(k == derivedK, $"Quantize failed: computed k={k}, but derived k={derivedK} (i={i}, j={j}, frequency={frequency})");
            if (!(i >= 0 && j >= 0 && k >= 0)) {
                var a = 1;
            }
            Debug.Assert(i >= 0 && j >= 0 && k >= 0, $"Quantize failed: negative coordinates i={i}, j={j}, k={k}");
            Debug.Assert(i + j + k == frequency, $"Quantize failed: sum mismatch i+j+k={i + j + k}, expected {frequency}");
            
            return new Barycentric(i, j, frequency);
        }

        #endregion
    }
}

