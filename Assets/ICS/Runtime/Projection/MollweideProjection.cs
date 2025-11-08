using System;
using System.Collections.Generic;
using Basanos.ICS.Runtime.Base;
using UnityEngine;

namespace Basanos.ICS.Runtime.Projection {
    public static class MollweideProjection {
        /// <summary>
        /// Projects a 3D sphere point to 2D Mollweide coordinates.
        /// </summary>
        public static Vector2 Project(Double3 point) {
            // Convert to latitude and longitude
            Double3 normalized = point.normalized;
            double lat = Math.Asin(normalized.y); // latitude in radians [-π/2, π/2]
            double lon = Math.Atan2(normalized.z, normalized.x); // longitude in radians [-π, π]

            // Mollweide projection
            // Solve: 2θ + sin(2θ) = π·sin(lat)
            double theta = SolveMollweideTheta(lat);

            // Calculate x and y
            double x = (2.0 * Math.Sqrt(2.0) / Math.PI) * lon * Math.Cos(theta);
            double y = Math.Sqrt(2.0) * Math.Sin(theta);

            return new Vector2((float)x, (float)y);
        }

        /// <summary>
        /// Solves for theta in the Mollweide projection equation: 2θ + sin(2θ) = π·sin(lat)
        /// Uses Newton-Raphson iteration for numerical solution.
        /// </summary>
        private static double SolveMollweideTheta(double lat) {
            const int maxIterations = 10;
            const double tolerance = 1e-7;

            double target = Math.PI * Math.Sin(lat);
            double theta = lat; // Initial guess

            for (int i = 0; i < maxIterations; i++) {
                double f = 2.0 * theta + Math.Sin(2.0 * theta) - target;
                if (Math.Abs(f) < tolerance) break;

                double fPrime = 2.0 + 2.0 * Math.Cos(2.0 * theta); // Derivative
                theta -= f / fPrime;
            }

            return theta;
        }
        

        /// <summary>
        /// Interpolates between two 3D sphere points to find the point that projects to a target x-coordinate.
        /// Uses spherical linear interpolation (slerp) and binary search to find the intersection.
        /// </summary>
        public static Vector2 InterpolateAndProject(Double3 point1, Double3 point2, float targetX) {
            const int maxIterations = 20;
            const double tolerance = 0.001;
            
            double t = 0.5; // Start at midpoint
            double tMin = 0.0;
            double tMax = 1.0;
            
            for (int i = 0; i < maxIterations; i++) {
                // Spherical linear interpolation
                Double3 interpolated = Double3.Slerp(point1, point2, t);
                Vector2 projected = Project(interpolated);
                
                double error = projected.x - targetX;
                if (Math.Abs(error) < tolerance) return projected;
                
                // Binary search adjustment
                if (error > 0) tMax = t;
                else tMin = t;
                
                t = (tMin + tMax) * 0.5;
            }
            
            // Return best approximation
            Double3 finalInterpolated = Double3.Slerp(point1, point2, t);
            return Project(finalInterpolated);
        }

        /// <summary>
        /// Data about antimeridian crossings in a cell boundary.
        /// </summary>
        public struct AntimeridianCrossing {
            public List<int> CrossingEdges; // Indices of edges that cross
            public float Threshold;
        }

        /// <summary>
        /// Checks if a projected polygon crosses the antimeridian (±180° longitude).
        /// This is detected by looking for large jumps in x coordinates.
        /// </summary>
        public static bool CrossesAntimeridian(List<Vector2> projectedBoundary, out AntimeridianCrossing crossingData) {
            crossingData = new AntimeridianCrossing {
                CrossingEdges = new List<int>(),
                Threshold = 3.0f
            };

            if (projectedBoundary.Count < 2) return false;

            for (int i = 0; i < projectedBoundary.Count; i++) {
                int next = (i + 1) % projectedBoundary.Count;
                float dx = Math.Abs(projectedBoundary[next].x - projectedBoundary[i].x);
                if (dx > crossingData.Threshold) crossingData.CrossingEdges.Add(i);
            }

            return crossingData.CrossingEdges.Count > 0;
        }
    }
}
