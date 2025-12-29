using System.Collections.Generic;
using Basanos.Utilities.Mathematics;
using UnityEngine;

namespace Basanos.Utilities {
    
    public static class Vector {
        /// <summary>
        /// Finds the closest element in the collection to the given target using squared distance.
        /// </summary>
        public static Double3 GetClosest(Double3 to, IList<Double3> list) {
            if (list == null || list.Count == 0) return to;
            
            Double3 closest = list[0];
            double closestDistSq = (closest - to).sqrMagnitude;
            
            for (int i = 1; i < list.Count; i++) {
                double distSq = (list[i] - to).sqrMagnitude;
                if (distSq < closestDistSq) {
                    closestDistSq = distSq;
                    closest = list[i];
                }
            }
            
            return closest;
        }
    }
}
