using JetBrains.Annotations;

namespace Basanos.Runtime.Planet {
    public class Random {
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
        
        public static System.Random GetEngine(int? seed) => seed.HasValue ? new System.Random(seed.Value) : null;

        public static double Next(int? seed) {
            var engine = GetEngine(seed);
            return engine?.NextDouble() ?? UnityEngine.Random.value;
        }
    }
}
