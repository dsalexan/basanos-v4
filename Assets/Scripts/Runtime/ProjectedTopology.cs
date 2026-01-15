using System;
using Basanos.Topology.Icosahedron;
using Basanos.Topology.Runtime.SubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using Unity.Mathematics;
using UnityEngine;
namespace Basanos.Runtime {
    public static class ProjectedTopology {
        /// <summary>
        /// Converts lat/lon to a vertex at the current resolution.
        /// </summary>
        public static Vertex? GeographicToVertex(Primal topology, double latitude, double longitude) {
            try {
                Double3 direction = Sphere.FromGeographic(latitude, longitude);
                
                Face face = Basanos.Topology.Icosahedron.Icosahedron.PickFace(direction);
                var barycentric = face.ToBarycentric(direction);
                
                int frequency = 1 << topology.Resolution;
                double uf = barycentric.x * frequency;
                double vf = barycentric.y * frequency;
                
                int i = (int)Math.Round(uf);
                int j = (int)Math.Round(vf);
                
                var vertex = new Vertex(topology.Resolution, face.ID, new int2(i, j));
                return vertex.GetSafe();
            } catch (Exception e) {
                Debug.LogWarning($"[InteractionManager] Failed to convert lat/lon to vertex: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// Converts a Mollweide plane position to a vertex.
        /// </summary>
        /// <summary>
        /// Converts a direction (from RaycastToSurface) to a vertex.
        /// Note: RaycastToSurface already unprojects to a direction for all projection types,
        /// so this method treats the input as a direction regardless of projection.
        /// </summary>
        public static Vertex? ProjectedPositionToVertex(Primal topology, SphereProjectionType projection, float radius, Double3 direction) {
            var geographic = Sphere.ToGeographic(direction.normalized);
            return GeographicToVertex(topology, geographic.latitude, geographic.longitude);
        }
    }
}
