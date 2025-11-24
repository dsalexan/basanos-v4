using System.Collections.Generic;
using Basanos.ICS.Editor.Overlay;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Sphere;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Handles probe input processing and updates the overlay drawer.
    /// Converts user input to Triangle/Vertex and manages error handling.
    /// </summary>
    public class ICSProbeController {
        private ICSProbeData _data;
        private string _lastError;

        public ICSProbeController(ICSProbeData data) {
            _data = data;
        }

        /// <summary>
        /// Gets the last error message.
        /// </summary>
        public string GetLastError() => _lastError;

        /// <summary>
        /// Checks if there was an error in the last operation.
        /// </summary>
        public bool HasError() => !string.IsNullOrEmpty(_lastError);

        /// <summary>
        /// Clears the last error.
        /// </summary>
        public void ClearError() => _lastError = null;

        /// <summary>
        /// Manually triggers a mesh color update for the current probed vertex.
        /// Useful when mesh is regenerated or needs to be refreshed.
        /// </summary>
        public void RefreshMeshColors() => UpdatePlanetMeshColors();

        /// <summary>
        /// Sets the probe from a world position on the sphere.
        /// Converts the position to all coordinate representations.
        /// Maintains the current probe mode.
        /// </summary>
        public bool SetProbeFromWorldPosition(Double3 worldPos, bool jumpToCell = false) {
            ICSCoordinateConverter.WorldPositionToLatLon(worldPos, _data.Radius, out double lat, out double lon);
            
            // Convert lat/lon to vertex
            if (!ICSCoordinateConverter.TryLatLonToVertex(lat, lon, _data.Resolution, out Vertex vertex, out string error)) {
                SetError(error);
                return false;
            }

            // Update probe data
            if (_data.MeshMode == ICSProbeData.MeshModeEnum.Triangular) {
                // For triangular mode, convert to triangle
                Double3 direction = Sphere.GeographicToDirection(lat, lon);
                Triangle triangle = SubdividedIcosahedron.DirectionToTriangle(direction, _data.Resolution);
                _data.ProbedTriangle = triangle;
                _data.HasValidProbe = true;
                
                SyncAllCoordinatesFromTriangle(triangle);
                OverlayDrawer.SetProbe(_data.Resolution, _data.Radius, _data.CentralMeridianOffset, _data.MeshMode, triangle.Vertex(), triangle.r, growth: (_data.GrowthRadius, _data.GrowthRandomness));
                
                if (jumpToCell) JumpToTriangle(triangle);
                
                Vector3 centroid = SubdividedIcosahedron.GetCentroid(triangle, _data.Radius).ToVector3();
                // Debug.Log($"ICS: Set primal probe from world position R{triangle.Resolution}:F{triangle.Face} ({triangle.i}, {triangle.j}){triangle.r} at ({centroid.x:F2}, {centroid.y:F2}, {centroid.z:F2})");
            } else {
                // For hexagonal/Mollweide modes, use vertex
                _data.ProbedVertex = vertex;
                _data.HasValidProbe = true;
                
                SyncAllCoordinatesFromVertex(vertex);
                OverlayDrawer.SetProbe(_data.Resolution, _data.Radius, _data.CentralMeridianOffset, _data.MeshMode, vertex, null, growth: (_data.GrowthRadius, _data.GrowthRandomness));
                
                if (jumpToCell) JumpToVertex(vertex);
                
                Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * _data.Radius).ToVector3();
                // Debug.Log($"ICS: Set dual probe from world position R{vertex.Resolution}:F{vertex.Face} ({vertex.i}, {vertex.j}) at ({center.x:F2}, {center.y:F2}, {center.z:F2})");
                
                // Update mesh colors if in hexagonal mode
                UpdatePlanetMeshColors();
            }

            ClearError();
            return true;
        }

        /// <summary>
        /// Updates the probe based on current data and mode.
        /// </summary>
        public bool UpdateProbe(bool jumpToCell = false) {
            ClearError();
            _data.ClearProbe();

            try {
                if (_data.MeshMode == ICSProbeData.MeshModeEnum.Triangular) {
                    return UpdatePrimalProbe(jumpToCell);
                } else {
                    // Both Hexagonal and Mollweide use dual (vertex) probing
                    return UpdateDualProbe(jumpToCell);
                }
            } catch (System.Exception e) {
                SetError($"Failed to probe: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Updates the dual (vertex) probe.
        /// </summary>
        private bool UpdateDualProbe(bool jumpToCell) {
            Vertex vertex;
            string error;

            switch (_data.ProbeMode) {
                case ICSProbeData.ProbeModeEnum.LatLon:
                    if (!ICSCoordinateConverter.TryLatLonToVertex(_data.ProbeLat, _data.ProbeLon, _data.Resolution, out vertex, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ICSProbeData.ProbeModeEnum.PackedIndex:
                    if (!ICSCoordinateConverter.TryPackedIndexToVertex(_data.PackedIndexInput, _data.Resolution, out vertex, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ICSProbeData.ProbeModeEnum.Address:
                    if (!ICSCoordinateConverter.TryAddressToVertex(_data.Resolution, _data.AddressFace, _data.AddressI, _data.AddressJ, out vertex, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                default:
                    SetError("Unknown probe mode");
                    return false;
            }

            _data.ProbedVertex = vertex;
            _data.HasValidProbe = true;

            // Sync all coordinate representations
            SyncAllCoordinatesFromVertex(vertex);

            OverlayDrawer.SetProbe(_data.Resolution, _data.Radius, _data.CentralMeridianOffset, _data.MeshMode, vertex, null, growth: (_data.GrowthRadius, _data.GrowthRandomness));

            if (jumpToCell) JumpToVertex(vertex);

            Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * _data.Radius).ToVector3();
            // Debug.Log($"ICS: Set dual probe R{vertex.Resolution}:F{vertex.Face} ({vertex.i}, {vertex.j}) at ({center.x:F2}, {center.y:F2}, {center.z:F2})");

            // Update mesh colors if in hexagonal mode
            UpdatePlanetMeshColors();

            return true;
        }

        /// <summary>
        /// Updates the primal (triangle) probe.
        /// </summary>
        private bool UpdatePrimalProbe(bool jumpToCell) {
            Triangle triangle;
            string error;

            switch (_data.ProbeMode) {
                case ICSProbeData.ProbeModeEnum.LatLon:
                    if (!ICSCoordinateConverter.TryLatLonToTriangle(_data.ProbeLat, _data.ProbeLon, _data.Resolution, out triangle, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ICSProbeData.ProbeModeEnum.PackedIndex:
                    if (!ICSCoordinateConverter.TryPackedIndexToTriangle(_data.PackedIndexInput, _data.Resolution, out triangle, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ICSProbeData.ProbeModeEnum.Address:
                    if (!ICSCoordinateConverter.TryAddressToTriangle(_data.Resolution, _data.AddressFace, _data.AddressI, _data.AddressJ, _data.AddressSubIndex, out triangle, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                default:
                    SetError("Unknown probe mode");
                    return false;
            }

            _data.ProbedTriangle = triangle;
            _data.HasValidProbe = true;

            // Sync all coordinate representations
            SyncAllCoordinatesFromTriangle(triangle);

            OverlayDrawer.SetProbe(_data.Resolution, _data.Radius, _data.CentralMeridianOffset, _data.MeshMode, _data.ProbedTriangle.Value.Vertex(), _data.ProbedTriangle.Value.r, growth: (_data.GrowthRadius, _data.GrowthRandomness));

            if (jumpToCell) JumpToTriangle(triangle);

            // Vector3 centroid = SubdividedIcosahedron.GetCentroid(triangle, _data.Radius).ToVector3();
            // Debug.Log($"ICS: Set primal probe R{triangle.Resolution}:F{triangle.Face} ({triangle.i}, {triangle.j}){triangle.r} at ({centroid.x:F2}, {centroid.y:F2}, {centroid.z:F2})");

            return true;
        }

        /// <summary>
        /// Jumps the scene view to the vertex position.
        /// </summary>
        private void JumpToVertex(Vertex vertex) {
            if (UnityEditor.SceneView.lastActiveSceneView == null) return;

            Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * _data.Radius).ToVector3();
            UnityEditor.SceneView.lastActiveSceneView.pivot = center;
            UnityEditor.SceneView.lastActiveSceneView.size = _data.Radius * 0.1f;
            UnityEditor.SceneView.lastActiveSceneView.Repaint();
        }

        /// <summary>
        /// Jumps the scene view to the triangle centroid.
        /// </summary>
        private void JumpToTriangle(Triangle triangle) {
            if (UnityEditor.SceneView.lastActiveSceneView == null) return;

            Vector3 centroid = SubdividedIcosahedron.GetCentroid(triangle, _data.Radius).ToVector3();
            UnityEditor.SceneView.lastActiveSceneView.pivot = centroid;
            UnityEditor.SceneView.lastActiveSceneView.size = _data.Radius * 0.1f;
            UnityEditor.SceneView.lastActiveSceneView.Repaint();
        }

        /// <summary>
        /// Syncs all coordinate representations from a vertex.
        /// Updates LatLon, PackedIndex, and Address fields in the probe data.
        /// </summary>
        private void SyncAllCoordinatesFromVertex(Vertex vertex) {
            // Update LatLon
            ICSCoordinateConverter.VertexToLatLon(vertex, out double lat, out double lon);
            _data.ProbeLat = lat;
            _data.ProbeLon = lon;

            // Update PackedIndex
            _data.PackedIndexInput = ICSCoordinateConverter.VertexToPackedIndex(vertex);

            // Update Address
            _data.AddressFace = vertex.Face;
            _data.AddressI = vertex.i;
            _data.AddressJ = vertex.j;
            _data.AddressSubIndex = 0; // Vertices don't have sub-indices
        }

        /// <summary>
        /// Syncs all coordinate representations from a triangle.
        /// Updates LatLon, PackedIndex, and Address fields in the probe data.
        /// </summary>
        private void SyncAllCoordinatesFromTriangle(Triangle triangle) {
            // Update LatLon
            ICSCoordinateConverter.TriangleToLatLon(triangle, out double lat, out double lon);
            _data.ProbeLat = lat;
            _data.ProbeLon = lon;

            // Update PackedIndex
            _data.PackedIndexInput = ICSCoordinateConverter.TriangleToPackedIndex(triangle);

            // Update Address
            _data.AddressFace = triangle.Face;
            _data.AddressI = triangle.i;
            _data.AddressJ = triangle.j;
            _data.AddressSubIndex = triangle.r;
        }

        /// <summary>
        /// Sets an error message.
        /// </summary>
        private void SetError(string message) {
            _lastError = message;
            Debug.LogError($"ICS: {message}");
        }

        /// <summary>
        /// Updates the planet mesh colors to highlight the probed vertex.
        /// Only applies to hexagonal and Mollweide mesh modes.
        /// </summary>
        private void UpdatePlanetMeshColors() {
            // Only update for hexagonal and Mollweide mesh modes
            if (_data.MeshMode != ICSProbeData.MeshModeEnum.Hexagonal && 
                _data.MeshMode != ICSProbeData.MeshModeEnum.Mollweide) return;

            // Try to get the renderer from the scene
            var renderer = PlanetToolsState.GetPlanetRenderer();
            if (renderer != null) {
                CellCollection? Probe = null;
                if (_data.ProbedVertex.HasValue) {
                    Probe = CellCollection.Single(_data.ProbedVertex.Value);
                    if (_data.GrowthRadius >= 1) {
                        Probe = CellCollection.Growth(_data.ProbedVertex.Value, _data.GrowthRadius, _data.GrowthRandomness, 1);
                    }
                }
                
                // Build cell color array based on mode
                var colors = renderer.ComputeCellsColors(_data.Resolution, Probe);
                renderer.UpdateCellColors(colors);
            }
        }
    }
}

