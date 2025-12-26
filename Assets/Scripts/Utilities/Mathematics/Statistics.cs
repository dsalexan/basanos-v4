using System;
namespace Basanos.Utilities.Mathematics {
    public static class Statistics {
        /// <summary>
        /// Computes harmonic mean of two values, handling edge cases.
        /// It is the most appropriate average for ratios and rates such as speeds.
        /// </summary>
        public static double HarmonicMean(double a, double b) {
            if (a < 1e-10 || b < 1e-10) return Math.Max(a, b);
            return 2.0 * a * b / (a + b);
        }
    }
}
