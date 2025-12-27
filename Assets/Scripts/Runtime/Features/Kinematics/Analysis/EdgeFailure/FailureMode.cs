using UnityEngine;
namespace Basanos.Runtime.Features.Kinematics.Analysis.EdgeFailure {
    /// <summary>
    /// Classification of tectonic failure modes at cell edges.
    /// Extended to include oblique modes (combined normal + shear).
    /// </summary>
    public enum FailureMode : byte {
        /// <summary>No failure - edge is intact.</summary>
        None = 0,
        /// <summary>Rift failure - tensile opening exceeds strength, causes splitting.</summary>
        Rift = 1,
        /// <summary>Thrust failure - compressive shortening, accumulates strain but doesn't split.</summary>
        Thrust = 2,
        /// <summary>Transform failure - shear exceeds strength, causes splitting.</summary>
        Transform = 3,
        /// <summary>Transtension - combined rifting + strike-slip (oblique divergent).</summary>
        Transtension = 4,
        /// <summary>Transpression - combined thrusting + strike-slip (oblique convergent).</summary>
        Transpression = 5
    }
    
    /// <summary>
    /// Color palette for tectonic failure mode visualization.
    /// </summary>
    public static class FailureModeColors {
        /// <summary>Rift (extension) - red.</summary>
        public static readonly Color Rift = new Color(1f, 0.02f, 0.02f, 1f);
        
        /// <summary>Thrust (compression) - blue.</summary>
        public static readonly Color Thrust = new Color(0.02f, 0.25f, 1f, 1f);
        
        /// <summary>Transform (shear) - green.</summary>
        public static readonly Color Transform = new Color(0.02f, 1f, 0.1f, 1f);
        
        /// <summary>Transtension (oblique divergent) - red with hint of orange.</summary>
        public static readonly Color Transtension = new Color(1f, 0.12f, 0.02f, 1f);

        /// <summary>Transpression (oblique convergent) - blue with hint of purple.</summary>
        public static readonly Color Transpression = new Color(0.12f, 0.25f, 1f, 1f);
        
        /// <summary>None (no failure) - grey.</summary>
        public static readonly Color None = new Color(0.620f, 0.620f, 0.620f, 1f);
        
        /// <summary>
        /// Gets the color for a given failure mode.
        /// </summary>
        public static Color GetColor(FailureMode mode) {
            return mode switch {
                FailureMode.Rift => Rift,
                FailureMode.Thrust => Thrust,
                FailureMode.Transform => Transform,
                FailureMode.Transtension => Transtension,
                FailureMode.Transpression => Transpression,
                _ => None
            };
        }
    }
}
