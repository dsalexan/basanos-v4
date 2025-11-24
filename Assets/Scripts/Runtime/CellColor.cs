using System;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using JetBrains.Annotations;
using UnityEngine;

namespace Basanos.Runtime {
    public static class CellColor {
        public struct ComputeOptions {
            [CanBeNull] public Func<int, bool> IsProbed;
        }
        
        /// <summary>
        /// Generate color based on index
        /// </summary>
        public static Color Generate(int cellIndex) {
            // Use golden ratio for good hue distribution
            float hue = (cellIndex * 0.618033988749895f) % 1.0f;

            // Vary saturation between 0.5 and 0.95 using a different irrational number
            float saturation = 0.5f + 0.45f * ((cellIndex * 0.5443310539518174f) % 1.0f);

            // Vary value/brightness between 0.7 and 0.95 using another irrational offset
            float value = 0.5f + 0.45f * ((cellIndex * 0.3249196962329063f) % 1.0f);

            return Color.HSVToRGB(hue, saturation, value);
        }

        /// <summary>
        /// Compute cell color
        /// </summary>
        public static Color Compute(DualSubdividedIcosahedronResolution topology, int cellIndex, ComputeOptions? options) {
            if (options.HasValue) {
                if (options.Value.IsProbed != null) {
                    var isProbed = options.Value.IsProbed(cellIndex);
                    if (isProbed) return Color.white;
                }
            }
            
            var cell = topology.Cells[cellIndex];
            if (cell.Centre is { x: 0, y: 0, z: -1f }) return Color.red;
            
            return Generate(cellIndex);
        }
    }
}
