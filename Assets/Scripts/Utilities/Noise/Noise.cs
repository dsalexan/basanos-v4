using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Noise;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.noise;

namespace Basanos.Utilities {
    /// <summary>
    /// Utility class for various noise functions.
    /// </summary>
    public class Noise {
        #region Hash Functions

        /// <summary>
        /// Stable hash-based random in [0,1). We use this for "coin flips"
        /// after we compute keepChance from wave & noise.
        /// </summary>
        public static double Hash(int value) {
            unchecked {
                uint x = (uint)value;
                x ^= x >> 17;
                x *= 0xED5AD4BBU;
                x ^= x >> 11;
                x *= 0xAC4C1B51U;
                x ^= x >> 15;
                x *= 0x31848BABU;
                x ^= x >> 14;
                return (x & 0xFFFFFF) / (double)0x1000000;
            }
        }

        #endregion

        #region Spatial Noise

        /// <summary>
        /// Simple 3D Perlin-like noise for spatial coherence
        /// </summary>
        public static double SpatialNoise(Double3 pos, int? seed) {
            int effectiveSeed = seed ?? (int)(UnityEngine.Random.value * int.MaxValue);
            
            // Use cell position as input to create spatially coherent patterns
            double x = pos.x * 10.0 + effectiveSeed * 0.1;
            double y = pos.y * 10.0 + effectiveSeed * 0.2;
            double z = pos.z * 10.0 + effectiveSeed * 0.3;
                
            // Simple hash-based noise (can be replaced with proper Perlin noise)
            double Hash(double a, double b, double c) {
                int hash = ((int)(a * 374761393) + (int)(b * 668265263) + (int)(c * 2147483647)) ^ effectiveSeed;
                hash = (hash ^ 61) ^ (hash >> 16);
                hash = hash + (hash << 3);
                hash = hash ^ (hash >> 4);
                hash = hash * 0x27d4eb2d;
                hash = hash ^ (hash >> 15);
                return (hash & 0x7FFFFFFF) / (double)0x7FFFFFFF;
            }
                
            // Combine multiple octaves for fractal noise
            double noise = 0;
            double amplitude = 1.0;
            double frequency = 1.0;
                
            for (int octave = 0; octave < 3; octave++) {
                noise += Hash(x * frequency, y * frequency, z * frequency) * amplitude;
                amplitude *= 0.5;
                frequency *= 2.0;
            }
                
            return noise / 1.75; // Normalize to roughly [0, 1]
        }

        #endregion

        #region Fractal Noise

        /// <summary>
        /// Fractal noise combining multiple octaves of spatial noise.
        /// </summary>
        public static double FractalNoise(Double3 pos, int? seed) {
            int effectiveSeed = seed ?? (int)(UnityEngine.Random.value * int.MaxValue);
            
            // Pseudo-code: you already have SpatialNoise, so just call it at different frequencies
            double f = 1.0;
            double amp = 1.0;
            double sum = 0.0;
            double norm = 0.0;

            for (int octave = 0; octave < 3; octave++) {
                var p = pos * f;
                double n = Noise.SpatialNoise(p, effectiveSeed + octave * 7919); // decorrelate with prime
                sum += n * amp;
                norm += amp;
                f *= 2.0;
                amp *= 0.5; // persistence
            }

            return sum / norm; // stays about [0,1] if SpatialNoise is [0,1]
        }
        
        /// <summary>
        /// Fractal Brownian Motion (fBm) noise - multi-octave noise.
        /// </summary>
        public static float FbmNoise(PerlinNoise3D noise, Double3 p, int octaves, float persistence) {
            float sum = 0f;
            float amplitude = 1f;
            float frequency = 1f;
            float maxValue = 0f;
            
            for (int i = 0; i < octaves; i++) {
                sum += (float)noise.Sample(p * frequency) * amplitude;
                maxValue += amplitude;
                amplitude *= persistence;
                frequency *= 2f;
            }
            
            return sum / maxValue; // Normalize to roughly [-1, 1]
        }

        #endregion

        public static float Simplex3DNoise(Vector3 point, double frequency, int seed) {
            // Convert to float3, scale by frequency
            float3 p3 = new float3((float)point.x, (float)point.y, (float)point.z); 
            float3 p = p3 * (float)frequency;
            
            // Use hash-based seed offset to avoid floating-point precision loss
            // Large seed * constant would dominate p3 and cause all cells to get the same value
            uint hash = (uint)seed;
            hash ^= hash >> 13;
            hash *= 0x5bd1e995;
            hash ^= hash >> 15;
            
            // Generate three decorrelated offsets in a reasonable range [0, 1000)
            float ox = (hash & 0xFFFF) * (1000f / 65536f);
            float oy = ((hash >> 8) & 0xFFFF) * (1000f / 65536f);
            float oz = ((hash >> 16) & 0xFFFF) * (1000f / 65536f);
            
            p += new float3(ox, oy, oz);

            // snoise returns a float noise value (simplex noise)
            return snoise(p);
        }

        public struct FractalBrownianMotion3DNoiseOptions {
            /// <summary>
            /// Base noise frequency. Lower = larger features. Default 1.0.
            /// Lower frequency = wavelength increases, so peaks/troughs span more of the sphere
            /// </summary>
            public double Frequency;
        
            /// <summary>
            /// Number of fBm octaves (3-5). Default 4.
            /// Fewer octaves = removes the small-scale detail that fragments continents
            /// </summary>
            public int Octaves;
        
            /// <summary>Amplitude decay per octave. Default 0.5.</summary>
            public float Gain;
        
            /// <summary>Frequency multiplier per octave. Default 2.0.</summary>
            public float Lacunarity;

            public static FractalBrownianMotion3DNoiseOptions Default(double frequency, int octaves) => new() {
                Frequency = frequency,
                Octaves = octaves,
                Gain = 0.5f,
                Lacunarity = 2.0f
            };
        }

        public static double FractalBrowninanMotion3DNoise(Vector3 p3, FractalBrownianMotion3DNoiseOptions options, int seed = 0) {
            double amp = 1f;
            double freq = options.Frequency;
            double sum = 0f;
            double norm = 0f;

            for (int i = 0; i < options.Octaves; i++) {
                sum += amp * Simplex3DNoise(p3, freq, seed + i * 101);
                norm += amp;

                amp *= options.Gain;
                freq *= options.Lacunarity;
            }

            return sum / math.max(norm, 1e-6f); // roughly [-1, 1]
        }
        
        public static Vector3 Warp3D(Vector3 p, float warpFreq, float warpAmp, int seed) {
            // Build tangent basis (t1, t2) at p
            Vector3 up = (Mathf.Abs(p.y) < 0.9f) ? Vector3.up : Vector3.right;
            Vector3 t1 = Vector3.Normalize(Vector3.Cross(up, p));
            Vector3 t2 = Vector3.Cross(p, t1);

            // 2D warp in tangent directions
            float u = Simplex3DNoise(p, warpFreq, seed + 11);
            float v = Simplex3DNoise(p, warpFreq, seed + 23);

            Vector3 warped = p + (u * t1 + v * t2) * warpAmp;
            return warped.normalized;
        }
    }
}

