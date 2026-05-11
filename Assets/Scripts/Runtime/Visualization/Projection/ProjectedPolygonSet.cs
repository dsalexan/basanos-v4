using System;
using System.Collections.Generic;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Visualization.Projection {
    /// <summary>
    /// Explicit seam-aware projected polygon result.
    /// </summary>
    public readonly struct ProjectedPolygonSet {
        public readonly struct Piece {
            public Piece(IReadOnlyList<Vector3> worldVertices, IReadOnlyList<int> sourceIndices = null) {
                WorldVertices = worldVertices ?? Array.Empty<Vector3>();
                SourceIndices = sourceIndices ?? Array.Empty<int>();
            }

            public IReadOnlyList<Vector3> WorldVertices { get; }
            public IReadOnlyList<int> SourceIndices { get; }

            public int VertexCount => WorldVertices.Count;
        }

        public ProjectedPolygonSet(
            IReadOnlyList<Piece> pieces,
            int seamInsertionCount,
            SphereProjectionType projectionType) {
            Pieces = pieces ?? Array.Empty<Piece>();
            SeamInsertionCount = seamInsertionCount;
            ProjectionType = projectionType;
        }

        public IReadOnlyList<Piece> Pieces { get; }

        public int SeamInsertionCount { get; }

        public SphereProjectionType ProjectionType { get; }

        public bool IsSplit => Pieces.Count > 1;
    }
}
