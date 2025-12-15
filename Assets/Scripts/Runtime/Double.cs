namespace Basanos.Runtime.Planet {
    public class Utils {
        public static double Lerp(double a, double b, double t) {
            return a * (1.0 - t) + b * t;
        }

        public static double Clamp01(double x) {
            if (x < 0.0) return 0.0;
            if (x > 1.0) return 1.0;
            
            return x;
        }
    }
}
