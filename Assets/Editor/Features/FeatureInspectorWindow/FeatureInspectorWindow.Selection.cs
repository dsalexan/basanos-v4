using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;
using UnityEditor;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing selection info display section.
    /// </summary>
    public partial class FeatureInspectorWindow {
        #region Selection State

        // Cached selection info from interaction (transient, not persisted)
        private CellRegionSpec? _currentSelection;
        private HashSet<int> _currentSelectionCells;
        private int _currentSelectionAnchorCell;
        private Double3 _currentSelectionAnchorPosition;

        #endregion

        #region Selection Section

        /// <summary>
        /// Handles selection changes from InteractionController.
        /// </summary>
        void HandleSelectionChanged(CellRegionSpec? selection, HashSet<int> cells, int anchorCell, Double3 anchorPosition) {
            _currentSelection = selection;
            _currentSelectionCells = cells;
            _currentSelectionAnchorCell = anchorCell;
            _currentSelectionAnchorPosition = anchorPosition;
            Repaint();
        }

        /// <summary>
        /// Draws the selection info section.
        /// </summary>
        void DrawSelectionInfoSection() {
            var selectionInfoFoldout = State.GetFoldout("i_selectionInfo", true);
            selectionInfoFoldout = EditorGUILayout.Foldout(selectionInfoFoldout, "Selection", true, EditorStyles.foldoutHeader);
            State.SetFoldout("i_selectionInfo", selectionInfoFoldout);
            if (!selectionInfoFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            if (_interactionController == null) {
                EditorGUILayout.HelpBox("InteractionController not found. Open Interaction window or assign one in the scene.", MessageType.Warning);
            } else if (!_interactionController.IsEnabled) {
                EditorGUILayout.HelpBox("Selection is disabled. Enable it via Interaction tools to use selection features.", MessageType.Warning);
            } else if (_currentSelection == null || _currentSelectionCells == null || _currentSelectionCells.Count == 0) {
                EditorGUILayout.HelpBox("No cell selection available. Use Interaction tools to pick a cell.", MessageType.Info);
            } else {
                EditorGUILayout.LabelField("Selection Type:", _currentSelection.Value.Mode.ToString());
                EditorGUILayout.LabelField("Vertex:", $"R{_currentSelection.Value.Vertex.Resolution}:F{_currentSelection.Value.Vertex.Face} ({_currentSelection.Value.Vertex.i}, {_currentSelection.Value.Vertex.j})");
                
                var dual = Builder.GetOrBuild(_currentSelection.Value.Vertex.Resolution);
                var cell = dual.GetCellByVertex(_currentSelection.Value.Vertex);
                
                EditorGUILayout.LabelField("Cell:", $"#{cell.Index}");
                EditorGUILayout.LabelField("Selected Cells:", _currentSelectionCells.Count.ToString());
                
                if (_currentSelection.Value.Mode == CellRegionSpec.RegionMode.Growth && _currentSelection.Value.GrowthOptions.HasValue) {
                    var growth = _currentSelection.Value.GrowthOptions.Value;
                    EditorGUILayout.LabelField("Growth Radius:", growth.radius.ToString());
                    EditorGUILayout.LabelField("Randomness:", growth.randomness.ToString("F2"));
                }
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }
        
        #endregion
    }
}
