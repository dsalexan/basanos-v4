using System;
using Basanos.ICS.Runtime;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.Sphere;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Unity.Mathematics;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Utility class for converting between different coordinate representations.
    /// Handles lat/lon, packed indices, and address-based coordinates.
    /// </summary>
    public static class ICSCoordinateConverter {
    /// <summary>
    /// Converts a world position on the sphere to latitude/longitude.
    /// </summary>
    public static void WorldPositionToLatLon(Double3 worldPos, float radius, out double lat, out double lon) {
        Double3 direction = new Double3(worldPos.x, worldPos.y, worldPos.z).normalized;
        var geographic = Sphere.DirectionToGeographic(direction);
        lat = geographic.lat;
        lon = geographic.lon;
    }

    /// <summary>
    /// Converts latitude/longitude to a Triangle at the specified resolution.
    /// </summary>
    public static bool TryLatLonToTriangle(double lat, double lon, int resolution, out Triangle triangle, out string error) {
            triangle = default;
            error = null;

            try {
                SubdividedIcosahedron.EnsureResolution(resolution);
                Double3 direction = Sphere.GeographicToDirection(lat, lon);
                triangle = SubdividedIcosahedron.DirectionToTriangle(direction, resolution);
                return true;
            } catch (Exception e) {
                error = $"Failed to convert lat/lon to triangle: {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Converts latitude/longitude to a Vertex at the specified resolution.
        /// Finds the nearest vertex to the given geographic position.
        /// </summary>
        public static bool TryLatLonToVertex(double lat, double lon, int resolution, out Vertex vertex, out string error) {
            vertex = default;
            error = null;

            try {
                SubdividedIcosahedron.EnsureResolution(resolution);
                Double3 direction = Sphere.GeographicToDirection(lat, lon);
                
                // Get the face and barycentric coordinates
                Face face = Icosahedron.PickFace(direction);
                var barycentric = face.ToBarycentric(direction);
                
                // Convert to grid coordinates and quantize to nearest vertex
                int frequency = 1 << resolution;
                double uf = barycentric.x * frequency;
                double vf = barycentric.y * frequency;
                
                int i = (int)Math.Round(uf);
                int j = (int)Math.Round(vf);
                
                vertex = new Vertex(resolution, face.ID, new int2(i, j));
                vertex = SubdividedIcosahedron.GetSafe(vertex);
                return true;
            } catch (Exception e) {
                error = $"Failed to convert lat/lon to vertex: {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Converts a packed hex string to a CellID.
        /// </summary>
        public static bool TryPackedIndexToCellID(string input, out CellID cellID, out string error) {
            cellID = default;
            error = null;

            if (!CellID.TryUnpack(input, out cellID)) {
                error = "Invalid cell index format. Use hex format like 0x1A2B3C4D5E6F7890";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Converts a CellID to a Vertex.
        /// </summary>
        public static Vertex CellIDToVertex(CellID cellID) {
            return new Vertex(cellID.Resolution, cellID.Face, new int2(cellID.I, cellID.J));
        }

        /// <summary>
        /// Converts a packed hex string to a Vertex.
        /// </summary>
        public static bool TryPackedIndexToVertex(string input, int resolution, out Vertex vertex, out string error) {
            vertex = default;
            error = null;

            if (!TryPackedIndexToCellID(input, out CellID cellID, out error)) return false;

            try {
                SubdividedIcosahedron.EnsureResolution(cellID.Resolution);
                vertex = CellIDToVertex(cellID);
                return true;
            } catch (Exception e) {
                error = $"Failed to convert packed index to vertex: {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Converts a packed hex string to a Triangle.
        /// Note: This expects a custom packed format for triangles since TriangleID struct is in .txt files.
        /// For now, we'll use CellID format and add a sub-index manually.
        /// </summary>
        public static bool TryPackedIndexToTriangle(string input, int resolution, out Triangle triangle, out string error) {
            triangle = default;
            error = null;

            if (!TryPackedIndexToCellID(input, out CellID cellID, out error)) return false;

            try {
                SubdividedIcosahedron.EnsureResolution(cellID.Resolution);
                // Use isPentagon bit as sub-index for triangle
                byte subIndex = cellID.IsPentagon ? (byte)1 : (byte)0;
                triangle = new Triangle(cellID.Resolution, cellID.Face, cellID.I, cellID.J, subIndex);
                return true;
            } catch (Exception e) {
                error = $"Failed to convert packed index to triangle: {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Creates a Vertex from address coordinates.
        /// </summary>
        public static bool TryAddressToVertex(int resolution, int face, int i, int j, out Vertex vertex, out string error) {
            vertex = default;
            error = null;

            try {
                SubdividedIcosahedron.EnsureResolution(resolution);
                vertex = new Vertex(resolution, face, new int2(i, j));
                vertex = SubdividedIcosahedron.GetSafe(vertex);
                return true;
            } catch (Exception e) {
                error = $"Failed to create vertex from address: {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Creates a Triangle from address coordinates.
        /// </summary>
        public static bool TryAddressToTriangle(int resolution, int face, int i, int j, byte subIndex, out Triangle triangle, out string error) {
            triangle = default;
            error = null;

            try {
                SubdividedIcosahedron.EnsureResolution(resolution);
                triangle = new Triangle(resolution, face, i, j, subIndex);
                return true;
            } catch (Exception e) {
                error = $"Failed to create triangle from address: {e.Message}";
                return false;
            }
        }

        /// <summary>
        /// Converts a Vertex to latitude/longitude.
        /// </summary>
        public static void VertexToLatLon(Vertex vertex, out double lat, out double lon) {
            Double3 cartesian = SubdividedIcosahedron.GetCartesianSafe(vertex);
            var geographic = Sphere.DirectionToGeographic(cartesian);
            lat = geographic.lat;
            lon = geographic.lon;
        }

        /// <summary>
        /// Converts a Vertex to a packed index hex string.
        /// </summary>
        public static string VertexToPackedIndex(Vertex vertex) {
            CellID cellID = CellID.Pack(vertex.Resolution, vertex.Face, vertex.i, vertex.j, false);
            return cellID.ToHexString();
        }

        /// <summary>
        /// Converts a Triangle to latitude/longitude (using its centroid).
        /// </summary>
        public static void TriangleToLatLon(Triangle triangle, out double lat, out double lon) {
            Double3 centroid = SubdividedIcosahedron.GetCentroid(triangle, 1f);
            var geographic = Sphere.DirectionToGeographic(centroid);
            lat = geographic.lat;
            lon = geographic.lon;
        }

        /// <summary>
        /// Converts a Triangle to a packed index hex string.
        /// </summary>
        public static string TriangleToPackedIndex(Triangle triangle) {
            // Use isPentagon bit to encode sub-index
            CellID cellID = CellID.Pack(triangle.Resolution, triangle.Face, triangle.i, triangle.j, triangle.r != 0);
            return cellID.ToHexString();
        }
    }
}

