using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using UnityEngine;

namespace Basanos.Runtime {
    /// <summary>
    /// Builds triangular mesh from subdivided icosahedron using ICS.
    /// </summary>
    public static class TriangularMeshBuilder {
        /// <summary>
        /// Builds a triangular mesh with the specified radius and resolution.
        /// </summary>
        /// <param name="radius">Radius of the sphere in Unity units.</param>
        /// <param name="resolution">Resolution level (0-15). Higher values produce more detailed geometry.</param>
        /// <returns>A new Mesh instance representing the triangular icosphere.</returns>
        public static Mesh BuildTriangularMesh(float radius, int resolution) {
            var meshResolution = SubdividedIcosahedronBuilder.GetOrBuild(resolution);
            return meshResolution.ToMesh(radius);
        }
    }
}

