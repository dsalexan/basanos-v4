namespace Basanos.Utilities.Mathematics {
    /// <summary>
    /// Random number generation utilities.
    /// </summary>
    public class Random {
        #region Options Struct

        public struct Options {
            public double Weight;
            public int? Seed;
            
            public Options(double weight, int? seed) {
                Weight = weight;
                Seed = seed;
            }
            
            public Options(double weight) {
                Weight = weight;
                Seed = null;
            }
            
            public Options(float weight, int? seed) {
                Weight = weight;
                Seed = seed;
            }
            
            public Options(float weight) {
                Weight = weight;
                Seed = null;
            }

            public double Next(int? count) => Random.Next(Seed + (count ?? 0));
        }

        #endregion

        #region Static Methods

        public static System.Random GetEngine(int? seed) => seed.HasValue ? new System.Random(seed.Value) : null;

        public static double Next(int? seed) {
            var engine = GetEngine(seed);
            return engine?.NextDouble() ?? UnityEngine.Random.value;
        }

        #endregion
    }
}

