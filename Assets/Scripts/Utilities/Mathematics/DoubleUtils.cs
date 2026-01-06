using System;
using System.Collections.Generic;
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
        
        public static double SmoothStep(double from, double to, double t) {
            t = Clamp01(t);
            t = (float) (-2.0 * t * t * t + 3.0 * t * t);
            return (to * t + from * (1.0 - t));
        }
        
        public static double SmoothMax(double a, double b, double k) {
            double m = Math.Max(a, b);
            // m + log(exp(k(a-m)) + exp(k(b-m))) / k
            return m + Math.Log(Math.Exp(k * (a - m)) + Math.Exp(k * (b - m))) / k;
        }

        public static (double minimum, double maximum) ComputeExtremes(IList<double> values) {
            double Minimum = double.PositiveInfinity;
            double Maximum = double.NegativeInfinity;
            
            for (int i = 0; i < values.Count; i++) {
                Minimum = Math.Min(Minimum, values[i]);
                Maximum = Math.Max(Maximum, values[i]);
            }
            
            return (Minimum, Maximum);
        }
    }
}

