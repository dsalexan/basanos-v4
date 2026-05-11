using System;
using System.Collections.Generic;
using Basanos.Utilities.Projection;
using UnityEngine;

namespace Basanos.Runtime.Visualization.Projection {
    /// <summary>
    /// Explicit seam-aware projected polyline result.
    /// </summary>
    public readonly struct ProjectedPolyline {
        public readonly struct Piece {
            public Piece(IReadOnlyList<Vector3> worldVertices) {
                WorldVertices = worldVertices ?? Array.Empty<Vector3>();
            }

            public IReadOnlyList<Vector3> WorldVertices { get; }

            public int VertexCount => WorldVertices.Count;
        }

        public ProjectedPolyline(
            IReadOnlyList<Piece> pieces,
            bool isClosedLoop,
            int seamInsertionCount,
            SphereProjectionType projectionType) {
            Pieces = pieces ?? Array.Empty<Piece>();
            IsClosedLoop = isClosedLoop;
            SeamInsertionCount = seamInsertionCount;
            ProjectionType = projectionType;
        }

        public IReadOnlyList<Piece> Pieces { get; }

        public bool IsClosedLoop { get; }

        public int SeamInsertionCount { get; }

        public SphereProjectionType ProjectionType { get; }

        public bool IsSplit => Pieces.Count > 1;
    }
}
