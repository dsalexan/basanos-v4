namespace Basanos.Utilities.Mathematics {
    /// <summary>
    /// General utility methods.
    /// </summary>
    public static class DoubleUtils {
        public static double Lerp(double a, double b, double t) => a * (1.0 - t) + b * t;

        public static double Clamp01(this double x) {
            if (x < 0.0) return 0.0;
            if (x > 1.0) return 1.0;
            
            return x;
        }
    }
}

