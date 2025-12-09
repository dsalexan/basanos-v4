using Basanos.Utilities.Mathematics;

namespace Basanos.Utilities.Mathematics.Noise {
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

        #endregion
    }
}

