using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using UnityEngine;
namespace Basanos.Utilities.Projection {
    public static class SphereProjection {
        /// <summary>
        /// Raycasts to find the sphere surface position under the given ray.
        /// Does not compute vertex - use this when only the surface position is needed.
        /// </summary>
        public static bool RaycastToSurface(SphereProjectionType projection, float radius, Ray ray, out Double3 sphereSurfacePos) {
            sphereSurfacePos = Double3.zero;
            Double3 center = Double3.zero;
            
            if (projection == SphereProjectionType.Mollweide) {
                if (Double3.RayPlaneIntersection(ray, center, Double3.forward, out Double3 planeHitPoint)) {
                    Double3 localHit = planeHitPoint - center;
                    
                    // Check if point is inside the Mollweide ellipse boundary
                    const double semiMajor = 2.8284271247461903; // 2√2
                    const double semiMinor = 1.4142135623730951; // √2
                    double nx = localHit.x / (semiMajor * radius);
                    double ny = localHit.y / (semiMinor * radius);
                    if (nx * nx + ny * ny > 1.0) return false;
                    
                    var sphereDir = Mollweide.UnprojectScaled(localHit.x, localHit.y, radius);
                    sphereSurfacePos = sphereDir ?? localHit.normalized;

                    return true;
                }
            } else {
                if (Double3.RaySphereIntersection(ray, center, radius, out Double3 hitPoint)) {
                    sphereSurfacePos = (hitPoint - center).normalized;
                    return true;
                }
            }
            
            return false;
        }
    }
}
