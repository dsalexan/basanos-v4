using System.Collections.Generic;
using Basanos.ICS.Editor.Overlay;
using Basanos.ICS.Runtime.Base;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;
using Basanos.ICS.Runtime.Sphere;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.Runtime;
using Basanos.Runtime.Selection;
using UnityEditor;
using UnityEngine;

namespace Basanos.ICS.Editor {
    /// <summary>
    /// Handles probe input processing and updates the overlay drawer.
    /// Converts user input to Triangle/Vertex and manages error handling.
    /// </summary>
    public class ICSProbeController {
        // Runtime probe state
        private Vertex? _probedVertex;
        private Triangle? _probedTriangle;
        private bool _hasValidProbe;
        private string _lastError;

        /// <summary>
        /// Gets the currently probed vertex (if any).
        /// </summary>
        public Vertex? ProbedVertex => _probedVertex;

        /// <summary>
        /// Gets the currently probed triangle (if any).
        /// </summary>
        public Triangle? ProbedTriangle => _probedTriangle;

        /// <summary>
        /// Gets whether a valid probe is currently set.
        /// </summary>
        public bool HasValidProbe => _hasValidProbe;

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
            ICSCoordinateConverter.WorldPositionToLatLon(worldPos, SelectionState.Radius, out double lat, out double lon);
            
            // Convert lat/lon to vertex
            if (!ICSCoordinateConverter.TryLatLonToVertex(lat, lon, SelectionState.Resolution, out Vertex vertex, out string error)) {
                SetError(error);
                return false;
            }

            // Update probe data
            if (SelectionState.EntityType == EntityType.Triangle) {
                // For triangular mode, convert to triangle
                Double3 direction = Sphere.GeographicToDirection(lat, lon);
                Triangle triangle = SubdividedIcosahedron.DirectionToTriangle(direction, SelectionState.Resolution);
                _probedTriangle = triangle;
                _hasValidProbe = true;
                
                SyncAllCoordinatesFromTriangle(triangle);
                SelectionOverlayDrawer.SetProbeOrientation(triangle.r);
                
                if (jumpToCell) JumpToTriangle(triangle);
                
                Vector3 centroid = SubdividedIcosahedron.GetCentroid(triangle, SelectionState.Radius).ToVector3();
                // Debug.Log($"ICS: Set primal probe from world position R{triangle.Resolution}:F{triangle.Face} ({triangle.i}, {triangle.j}){triangle.r} at ({centroid.x:F2}, {centroid.y:F2}, {centroid.z:F2})");
            } else {
                // For hexagonal modes, use vertex
                _probedVertex = vertex;
                _hasValidProbe = true;
                
                SyncAllCoordinatesFromVertex(vertex);
                
                // Broadcast selection to SelectionState (triggers repaint)
                if (SelectionState.IsSingleCollection) {
                    SelectionState.SetSelection(vertex, true);
                } else if (SelectionState.GrowthRadius > 0) {
                    SelectionState.SetSelection(vertex, false, SelectionState.GrowthRadius, SelectionState.GrowthRandomness);
                } else {
                    SelectionState.SetSelection(vertex, true);
                }
                
                if (jumpToCell) JumpToVertex(vertex);
                
                Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * SelectionState.Radius).ToVector3();
                // Debug.Log($"ICS: Set dual probe from world position R{vertex.Resolution}:F{vertex.Face} ({vertex.i}, {vertex.j}) at ({center.x:F2}, {center.y:F2}, {center.z:F2})");
                
                // Update mesh colors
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
            ClearProbe();

            try {
                if (SelectionState.EntityType == EntityType.Triangle) {
                    return UpdatePrimalProbe(jumpToCell);
                } else {
                    // Hexagonal uses dual (vertex) probing
                    return UpdateDualProbe(jumpToCell);
                }
            } catch (System.Exception e) {
                SetError($"Failed to probe: {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Clears the probed results.
        /// </summary>
        public void ClearProbe() {
            _probedVertex = null;
            _probedTriangle = null;
            _hasValidProbe = false;
        }

        /// <summary>
        /// Updates the dual (vertex) probe.
        /// </summary>
        private bool UpdateDualProbe(bool jumpToCell) {
            Vertex vertex;
            string error;

            var probeMode = (ProbeModeEnum)ICSEditorPreferences.ProbeMode;
            switch (probeMode) {
                case ProbeModeEnum.LatLon:
                    if (!ICSCoordinateConverter.TryLatLonToVertex(ICSEditorPreferences.ProbeLat, ICSEditorPreferences.ProbeLon, SelectionState.Resolution, out vertex, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ProbeModeEnum.PackedIndex:
                    if (!ICSCoordinateConverter.TryPackedIndexToVertex(ICSEditorPreferences.PackedIndexInput, SelectionState.Resolution, out vertex, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ProbeModeEnum.Address:
                    if (!ICSCoordinateConverter.TryAddressToVertex(SelectionState.Resolution, ICSEditorPreferences.AddressFace, ICSEditorPreferences.AddressI, ICSEditorPreferences.AddressJ, out vertex, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                default:
                    SetError("Unknown probe mode");
                    return false;
            }

            _probedVertex = vertex;
            _hasValidProbe = true;

            // Sync all coordinate representations
            SyncAllCoordinatesFromVertex(vertex);

            // Broadcast selection to SelectionState (triggers overlay repaint)
            if (SelectionState.IsSingleCollection) {
                SelectionState.SetSelection(vertex, true);
            } else if (SelectionState.GrowthRadius > 0) {
                SelectionState.SetSelection(vertex, false, SelectionState.GrowthRadius, SelectionState.GrowthRandomness);
            } else {
                SelectionState.SetSelection(vertex, true);
            }

            if (jumpToCell) JumpToVertex(vertex);

            Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * SelectionState.Radius).ToVector3();
            // Debug.Log($"ICS: Set dual probe R{vertex.Resolution}:F{vertex.Face} ({vertex.i}, {vertex.j}) at ({center.x:F2}, {center.y:F2}, {center.z:F2})");

            // Update mesh colors
            UpdatePlanetMeshColors();

            return true;
        }

        /// <summary>
        /// Probe mode enum for input methods.
        /// </summary>
        public enum ProbeModeEnum { LatLon, PackedIndex, Address }

        /// <summary>
        /// Updates the primal (triangle) probe.
        /// </summary>
        private bool UpdatePrimalProbe(bool jumpToCell) {
            Triangle triangle;
            string error;

            var probeMode = (ProbeModeEnum)ICSEditorPreferences.ProbeMode;
            switch (probeMode) {
                case ProbeModeEnum.LatLon:
                    if (!ICSCoordinateConverter.TryLatLonToTriangle(ICSEditorPreferences.ProbeLat, ICSEditorPreferences.ProbeLon, SelectionState.Resolution, out triangle, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ProbeModeEnum.PackedIndex:
                    if (!ICSCoordinateConverter.TryPackedIndexToTriangle(ICSEditorPreferences.PackedIndexInput, SelectionState.Resolution, out triangle, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                case ProbeModeEnum.Address:
                    if (!ICSCoordinateConverter.TryAddressToTriangle(SelectionState.Resolution, ICSEditorPreferences.AddressFace, ICSEditorPreferences.AddressI, ICSEditorPreferences.AddressJ, ICSEditorPreferences.AddressSubIndex, out triangle, out error)) {
                        SetError(error);
                        return false;
                    }
                    break;

                default:
                    SetError("Unknown probe mode");
                    return false;
            }

            _probedTriangle = triangle;
            _hasValidProbe = true;

            // Sync all coordinate representations
            SyncAllCoordinatesFromTriangle(triangle);

            // Set orientation for triangular mode overlay
            SelectionOverlayDrawer.SetProbeOrientation(_probedTriangle.Value.r);

            // Note: Triangular mode doesn't broadcast selection to SelectionState
            // as features typically work with hexagonal cells

            if (jumpToCell) JumpToTriangle(triangle);

            // Vector3 centroid = SubdividedIcosahedron.GetCentroid(triangle, SelectionState.Radius).ToVector3();
            // Debug.Log($"ICS: Set primal probe R{triangle.Resolution}:F{triangle.Face} ({triangle.i}, {triangle.j}){triangle.r} at ({centroid.x:F2}, {centroid.y:F2}, {centroid.z:F2})");

            return true;
        }

        /// <summary>
        /// Jumps the scene view to the vertex position.
        /// </summary>
        private void JumpToVertex(Vertex vertex) {
            if (UnityEditor.SceneView.lastActiveSceneView == null) return;

            Vector3 center = (SubdividedIcosahedron.GetCartesianSafe(vertex) * SelectionState.Radius).ToVector3();
            UnityEditor.SceneView.lastActiveSceneView.pivot = center;
            UnityEditor.SceneView.lastActiveSceneView.size = SelectionState.Radius * 0.1f;
            UnityEditor.SceneView.lastActiveSceneView.Repaint();
        }

        /// <summary>
        /// Jumps the scene view to the triangle centroid.
        /// </summary>
        private void JumpToTriangle(Triangle triangle) {
            if (UnityEditor.SceneView.lastActiveSceneView == null) return;

            Vector3 centroid = SubdividedIcosahedron.GetCentroid(triangle, SelectionState.Radius).ToVector3();
            UnityEditor.SceneView.lastActiveSceneView.pivot = centroid;
            UnityEditor.SceneView.lastActiveSceneView.size = SelectionState.Radius * 0.1f;
            UnityEditor.SceneView.lastActiveSceneView.Repaint();
        }

        /// <summary>
        /// Syncs all coordinate representations from a vertex.
        /// Updates LatLon, PackedIndex, and Address fields in preferences.
        /// </summary>
        private void SyncAllCoordinatesFromVertex(Vertex vertex) {
            // Update LatLon
            ICSCoordinateConverter.VertexToLatLon(vertex, out double lat, out double lon);
            ICSEditorPreferences.ProbeLat = lat;
            ICSEditorPreferences.ProbeLon = lon;

            // Update PackedIndex
            ICSEditorPreferences.PackedIndexInput = ICSCoordinateConverter.VertexToPackedIndex(vertex);

            // Update Address
            ICSEditorPreferences.AddressFace = vertex.Face;
            ICSEditorPreferences.AddressI = vertex.i;
            ICSEditorPreferences.AddressJ = vertex.j;
            ICSEditorPreferences.AddressSubIndex = 0; // Vertices don't have sub-indices
        }

        /// <summary>
        /// Syncs all coordinate representations from a triangle.
        /// Updates LatLon, PackedIndex, and Address fields in preferences.
        /// </summary>
        private void SyncAllCoordinatesFromTriangle(Triangle triangle) {
            // Update LatLon
            ICSCoordinateConverter.TriangleToLatLon(triangle, out double lat, out double lon);
            ICSEditorPreferences.ProbeLat = lat;
            ICSEditorPreferences.ProbeLon = lon;

            // Update PackedIndex
            ICSEditorPreferences.PackedIndexInput = ICSCoordinateConverter.TriangleToPackedIndex(triangle);

            // Update Address
            ICSEditorPreferences.AddressFace = triangle.Face;
            ICSEditorPreferences.AddressI = triangle.i;
            ICSEditorPreferences.AddressJ = triangle.j;
            ICSEditorPreferences.AddressSubIndex = triangle.r;
        }

        /// <summary>
        /// Sets an error message.
        /// </summary>
        private void SetError(string message) {
            _lastError = message;
            Debug.LogError($"ICS: {message}");
        }

        /// <summary>
        /// Updates the planet mesh colors to highlight the selected cells.
        /// Gets selection from SelectionState (respects enabled state).
        /// </summary>
        private void UpdatePlanetMeshColors() {
            // Only update for hexagonal cell type
            if (SelectionState.EntityType != EntityType.Hexagon) return;

            // Try to get the renderer from the scene
            var renderer = PlanetToolsState.GetPlanetRenderer();
            if (renderer != null) {
                // Get selection from SelectionState (respects disabled state)
                CellCollection? selection = SelectionState.GetCurrentSelection();
                
                // Build cell color array based on mode
                var colors = renderer.ComputeCellsColors(SelectionState.Resolution, selection);
                renderer.UpdateCellColors(colors);
            }
        }
    }
}
