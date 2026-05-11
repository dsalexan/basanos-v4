using System.Collections.Generic;
using System.Linq;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet;

using UnityEditor;

using UnityEngine;

namespace Basanos.Editor.Features {
    public partial class TectonicBoundariesWindow {
        private static readonly string[] _edgeFeatureFilters = { "All", "Rift", "Subduction", "Transform" };

        private void DrawEdgeFeatureListSection() {
            _state.EdgeFeatureListFoldout = EditorGUILayout.BeginFoldoutHeaderGroup(_state.EdgeFeatureListFoldout, "Edge Features");
            if (!_state.EdgeFeatureListFoldout) {
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) {
                EditorGUILayout.HelpBox("FeaturesManager not found.", MessageType.Warning);
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();
            _state.EdgeListFilterType = GUILayout.Toolbar(_state.EdgeListFilterType, _edgeFeatureFilters);
            if (EditorGUI.EndChangeCheck()) {
                _state.Save();
            }

            EditorGUILayout.Space(5);

            List<Feature> allFeatures = featuresManager.Features.Where(f => f.IsEdgeFeature).ToList();
            List<Feature> filteredFeatures = allFeatures.Where(f => {
                if (_state.EdgeListFilterType == 0) return true;
                if (_state.EdgeListFilterType == 1 && f.Type == FeatureType.RiftZone) return true;
                if (_state.EdgeListFilterType == 2 && f.Type == FeatureType.SubductionZone) return true;
                if (_state.EdgeListFilterType == 3 && f.Type == FeatureType.TransformFault) return true;
                return false;
            }).ToList();

            if (filteredFeatures.Count == 0) {
                EditorGUILayout.HelpBox("No edge features match the current filter.", MessageType.Info);
            } else {
                _state.EdgeListScrollPos = EditorGUILayout.BeginScrollView(_state.EdgeListScrollPos, GUILayout.Height(150));

                foreach (Feature feature in filteredFeatures) {
                    DrawEdgeFeatureRow(feature);
                }

                EditorGUILayout.EndScrollView();
            }

            EditorGUILayout.Space(5);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Rift Zone")) CreateEdgeFeature(FeatureType.RiftZone);
            if (GUILayout.Button("+ Subduction Zone")) CreateEdgeFeature(FeatureType.SubductionZone);
            if (GUILayout.Button("+ Transform Fault")) CreateEdgeFeature(FeatureType.TransformFault);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawEdgeFeatureRow(Feature feature) {
            bool isSelected = feature.ID == _state.SelectedEdgeFeatureID;

            EditorGUILayout.BeginHorizontal(isSelected ? EditorStyles.selectionRect : GUIStyle.none);

            Rect swatchRect = GUILayoutUtility.GetRect(16, 16, GUILayout.Width(16));
            EditorGUI.DrawRect(swatchRect, feature.FillColor);

            string typeTag = feature.Type switch {
                FeatureType.RiftZone => "[Rift]",
                FeatureType.SubductionZone => "[Subd]",
                FeatureType.TransformFault => "[Trns]",
                _ => "[?]"
            };

            string idTag = feature.ID.Substring(0, 8);
            int pointCount = feature.EdgeData?.Points?.Count ?? 0;
            string label = $"{typeTag} {idTag} ({pointCount} pts)";

            if (GUILayout.Button(label, EditorStyles.label, GUILayout.ExpandWidth(true))) {
                ToggleEdgeFeatureSelection(feature);
            }

            if (GUILayout.Button("Select", EditorStyles.miniButtonLeft, GUILayout.Width(50))) {
                ToggleEdgeFeatureSelection(feature);
            }

            if (GUILayout.Button("Delete", EditorStyles.miniButtonRight, GUILayout.Width(50))) {
                if (EditorUtility.DisplayDialog("Delete Edge Feature", $"Are you sure you want to delete {feature.ID}?", "Yes", "No")) {
                    DeleteEdgeFeature(feature.ID);
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private void CreateEdgeFeature(FeatureType type) {
            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            Undo.RecordObject(featuresManager, $"Create {type}");

            Feature feature = new() {
                Type = type,
                FillColor = GetDefaultColorForType(type),
                UseFillColor = true,
                TemporalRange = new TemporalRange { StartTimestamp = 0, EndTimestamp = 4600 }
            };

            feature.EdgeData = type switch {
                FeatureType.RiftZone => new RiftZoneData(),
                FeatureType.SubductionZone => new SubductionZoneData(),
                FeatureType.TransformFault => new TransformFaultData(),
                _ => null
            };

            featuresManager.AddFeature(feature);
            EditorUtility.SetDirty(featuresManager);

            _state.SelectedEdgeFeatureID = feature.ID;
            _state.Save();

            Repaint();
        }

        private void ToggleEdgeFeatureSelection(Feature feature) {
            if (feature == null) return;

            if (_state.SelectedEdgeFeatureID == feature.ID) {
                ClearEdgeFeatureSelection(feature.ID);
                return;
            }

            _state.SelectedEdgeFeatureID = feature.ID;
            _state.Save();
            GUI.FocusControl(null);

            FeatureToolsWindowState.Instance.SetSingleSelection(feature.ID);
            _interactionController?.SetSelectedFeature(feature);

            Repaint();
        }

        private void ClearEdgeFeatureSelection(string featureId = null) {
            if (!string.IsNullOrEmpty(featureId) && _state.SelectedEdgeFeatureID != featureId) return;

            _state.SelectedEdgeFeatureID = null;
            _state.Save();
            GUI.FocusControl(null);

            if (!string.IsNullOrEmpty(featureId) && FeatureToolsWindowState.Instance.SelectedFeatureId == featureId) {
                FeatureToolsWindowState.Instance.ClearSelection();
            }

            if (!string.IsNullOrEmpty(featureId) && _interactionController?.SelectedFeature?.ID == featureId) {
                _interactionController.ClearSelectedFeature();
            }

            Repaint();
        }

        private void DeleteEdgeFeature(string featureID) {
            FeaturesManager featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return;

            Undo.RecordObject(featuresManager, "Delete Edge Feature");
            featuresManager.RemoveFeature(featureID);
            EditorUtility.SetDirty(featuresManager);

            if (_state.SelectedEdgeFeatureID == featureID) {
                ClearEdgeFeatureSelection(featureID);
            }

            Repaint();
        }

        private Color GetDefaultColorForType(FeatureType type) {
            return type switch {
                FeatureType.RiftZone => new Color(0.3f, 0.8f, 1.0f),
                FeatureType.SubductionZone => new Color(0.9f, 0.2f, 0.2f),
                FeatureType.TransformFault => new Color(1.0f, 0.85f, 0.1f),
                _ => Color.white
            };
        }
    }
}
