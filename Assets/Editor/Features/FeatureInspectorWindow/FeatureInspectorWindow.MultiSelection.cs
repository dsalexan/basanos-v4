using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features
{
    public partial class FeatureInspectorWindow
    {
        // ─── Multi-Selection State ──────────────────────────────────────────────

        // Transient dropdown state (not persisted — rebuilt each repaint)
        private int _multiSelectParentDropdownIndex = 0;

        // ─── Main Draw Method ───────────────────────────────────────────────────

        void DrawMultiSelectionSection()
        {
            // Only shown when 2+ features are selected
            if (!State.IsMultiSelection) return;

            var selectedFeatures = GetSelectedFeatures();
            if (selectedFeatures.Count == 0) return;

            EditorGUILayout.Space(4);

            // Count badge
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    $"{selectedFeatures.Count} features selected",
                    EditorStyles.boldLabel);

                EditorGUILayout.Space(2);

                DrawBatchParentSection(selectedFeatures);
                EditorGUILayout.Space(4);
                DrawBatchReorderSection(selectedFeatures);
                EditorGUILayout.Space(4);

                if (GUILayout.Button("Clear Selection"))
                {
                    State.ClearSelection();
                    _interactionController?.SetSelectedFeature(null);
                    Repaint();
                }
            }
        }

        // ─── Resolve Selected Features ──────────────────────────────────────────

        /// <summary>
        /// Resolves SelectedFeatureIds to live Feature references.
        /// Prunes any IDs that no longer exist.
        /// </summary>
        List<Feature> GetSelectedFeatures()
        {
            var result = new List<Feature>();
            var toRemove = new List<string>();

            foreach (var id in State.SelectedFeatureIds)
            {
                var f = FeaturesManager.Instance?.FindFeatureById(id);
                if (f != null) result.Add(f);
                else toRemove.Add(id);
            }

            // Prune stale IDs
            foreach (var id in toRemove)
                State.SelectedFeatureIds.Remove(id);
            if (toRemove.Count > 0)
                State.SelectedFeatureId = State.SelectedFeatureIds.Count > 0
                    ? State.SelectedFeatureIds[^1] : null;

            return result;
        }

        // ─── Batch Set Parent ───────────────────────────────────────────────────

        void DrawBatchParentSection(List<Feature> selectedFeatures)
        {
            EditorGUILayout.LabelField("Set Parent", EditorStyles.boldLabel);

            // Build candidate parent list: all features except those in the
            // selection set and any feature that is a descendant of a selected feature.
            var forbidden = GetForbiddenParents(selectedFeatures);
            var candidates = BuildParentCandidates(forbidden);

            // "Make Root" button
            if (GUILayout.Button("Make Root (remove parent)"))
            {
                BatchSetParent(selectedFeatures, null);
            }

            // Parent dropdown
            if (candidates.Count > 0)
            {
                var labels = candidates.Select(f => {
                    var shortId = f.ID.Length > 8 ? f.ID[..8] + "…" : f.ID;
                    return $"{FeatureWindowHelpers.GetTypePrefix(f.Type)} {shortId}";
                }).ToArray();
                
                _multiSelectParentDropdownIndex = Mathf.Clamp(
                    _multiSelectParentDropdownIndex, 0, labels.Length - 1);

                EditorGUILayout.BeginHorizontal();
                _multiSelectParentDropdownIndex = EditorGUILayout.Popup(
                    _multiSelectParentDropdownIndex, labels);
                if (GUILayout.Button("Set Parent", GUILayout.Width(90)))
                {
                    var targetParent = candidates[_multiSelectParentDropdownIndex];
                    BatchSetParent(selectedFeatures, targetParent);
                }
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "No valid parent candidates (all features excluded to prevent circular hierarchy).",
                    MessageType.Warning);
            }
        }

        /// <summary>
        /// Returns the set of feature IDs that cannot be the new parent:
        /// the selected features themselves, and all their descendants.
        /// </summary>
        HashSet<string> GetForbiddenParents(List<Feature> selectedFeatures)
        {
            var forbidden = new HashSet<string>();
            foreach (var f in selectedFeatures)
            {
                forbidden.Add(f.ID);
                foreach (var desc in f.GetAllDescendants())
                    forbidden.Add(desc.ID);
            }
            return forbidden;
        }

        /// <summary>
        /// Builds the list of valid parent candidates (container features and
        /// geometry features not in the forbidden set).
        /// </summary>
        List<Feature> BuildParentCandidates(HashSet<string> forbidden)
        {
            var all = new List<Feature>();
            if (FeaturesManager.Instance != null && FeaturesManager.Instance.Features != null) {
                foreach (var root in FeaturesManager.Instance.Features) {
                    FeatureWindowHelpers.CollectAllFeatures(root, all);
                }
            }
            return all
                .Where(f => !forbidden.Contains(f.ID))
                .Where(f => !f.IsDriver && !f.IsEdgeFeature)
                .ToList();
        }

        void BatchSetParent(List<Feature> features, Feature newParent)
        {
            Undo.RecordObject(FeaturesManager.Instance, "Batch Set Parent");

            foreach (var feature in features)
            {
                FeaturesManager.Instance.SetParent(feature, newParent);
            }

            EditorUtility.SetDirty(FeaturesManager.Instance);
            FeaturesManager.Instance.RefreshAllFeatures();
            SceneView.RepaintAll();
            Repaint();
        }

        // ─── Batch Reorder ──────────────────────────────────────────────────────

        void DrawBatchReorderSection(List<Feature> selectedFeatures)
        {
            EditorGUILayout.LabelField("Reorder", EditorStyles.boldLabel);

            // Reorder only available when all selected features share the same parent
            bool sameParent = AllShareSameParent(selectedFeatures);

            if (!sameParent)
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.HelpBox(
                        "Reorder is only available when all selected features share the same parent.",
                        MessageType.None);
                }
                return;
            }

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("⇤ To First"))
                BatchMoveToPosition(selectedFeatures, MoveTarget.First);

            if (GUILayout.Button("↑ Up"))
                BatchMoveUp(selectedFeatures);

            if (GUILayout.Button("↓ Down"))
                BatchMoveDown(selectedFeatures);

            if (GUILayout.Button("⇥ To Last"))
                BatchMoveToPosition(selectedFeatures, MoveTarget.Last);

            EditorGUILayout.EndHorizontal();
        }

        bool AllShareSameParent(List<Feature> features)
        {
            if (features.Count == 0) return false;
            var firstParentId = features[0].ParentID;
            return features.All(f => f.ParentID == firstParentId);
        }

        enum MoveTarget { First, Last }

        /// <summary>
        /// Moves the selected features up by one position within their shared sibling list.
        /// Moves the group as a block: the topmost selected feature moves up, and the rest follow.
        /// </summary>
        void BatchMoveUp(List<Feature> selectedFeatures)
        {
            Undo.RecordObject(FeaturesManager.Instance, "Move Features Up");

            var firstFeature = selectedFeatures[0];
            var parent = FeaturesManager.Instance.GetParent(firstFeature);
            var siblings = FeatureWindowHelpers.GetSiblingsList(firstFeature, parent, FeaturesManager.Instance);
            var selectedIds = new HashSet<string>(selectedFeatures.Select(f => f.ID));

            // Find the topmost selected feature in the sibling list
            int topIndex = -1;
            for (int i = 0; i < siblings.Count; i++)
            {
                if (selectedIds.Contains(siblings[i].ID)) { topIndex = i; break; }
            }

            // Can't move up if the top selected feature is already first
            if (topIndex <= 0) return;

            // Move each selected feature up by 1 (in order, from top to bottom)
            foreach (var f in selectedFeatures.OrderBy(f => siblings.IndexOf(f)))
            {
                int currentIndex = siblings.IndexOf(f);
                if (currentIndex > 0)
                {
                    FeatureWindowHelpers.MoveFeatureToPosition(f, parent, currentIndex - 1, FeaturesManager.Instance);
                    // get refreshed siblings for next iteration
                    siblings = FeatureWindowHelpers.GetSiblingsList(firstFeature, parent, FeaturesManager.Instance);
                }
            }

            EditorUtility.SetDirty(FeaturesManager.Instance);
            Repaint();
        }

        /// <summary>
        /// Moves the selected features down by one position.
        /// </summary>
        void BatchMoveDown(List<Feature> selectedFeatures)
        {
            Undo.RecordObject(FeaturesManager.Instance, "Move Features Down");

            var firstFeature = selectedFeatures[0];
            var parent = FeaturesManager.Instance.GetParent(firstFeature);
            var siblings = FeatureWindowHelpers.GetSiblingsList(firstFeature, parent, FeaturesManager.Instance);
            var selectedIds = new HashSet<string>(selectedFeatures.Select(f => f.ID));

            // Find the bottommost selected feature
            int bottomIndex = -1;
            for (int i = siblings.Count - 1; i >= 0; i--)
            {
                if (selectedIds.Contains(siblings[i].ID)) { bottomIndex = i; break; }
            }

            // Can't move down if bottom selected feature is already last
            if (bottomIndex >= siblings.Count - 1) return;

            // Move in reverse order (bottom first) to avoid collisions
            foreach (var f in selectedFeatures.OrderByDescending(f => siblings.IndexOf(f)))
            {
                int currentIndex = siblings.IndexOf(f);
                if (currentIndex < siblings.Count - 1)
                {
                    FeatureWindowHelpers.MoveFeatureToPosition(f, parent, currentIndex + 1, FeaturesManager.Instance);
                    siblings = FeatureWindowHelpers.GetSiblingsList(firstFeature, parent, FeaturesManager.Instance);
                }
            }

            EditorUtility.SetDirty(FeaturesManager.Instance);
            Repaint();
        }

        void BatchMoveToPosition(List<Feature> selectedFeatures, MoveTarget target)
        {
            Undo.RecordObject(FeaturesManager.Instance, target == MoveTarget.First
                ? "Move Features to First"
                : "Move Features to Last");

            var firstFeature = selectedFeatures[0];
            var parent = FeaturesManager.Instance.GetParent(firstFeature);
            var siblings = FeatureWindowHelpers.GetSiblingsList(firstFeature, parent, FeaturesManager.Instance);
            int iterations = siblings.Count; // safety bound

            if (target == MoveTarget.First)
            {
                // Move each selected feature to the front in order (process top-first)
                var orderedSelected = selectedFeatures
                    .OrderBy(f => siblings.IndexOf(f)).ToList();

                for (int slot = 0; slot < orderedSelected.Count; slot++)
                {
                    var f = orderedSelected[slot];
                    // Move to position `slot` by repeatedly moving up
                    for (int iter = 0; iter < iterations; iter++)
                    {
                        siblings = FeatureWindowHelpers.GetSiblingsList(f, parent, FeaturesManager.Instance);
                        int cur = siblings.IndexOf(f);
                        if (cur <= slot) break;
                        FeatureWindowHelpers.MoveFeatureToPosition(f, parent, cur - 1, FeaturesManager.Instance);
                    }
                }
            }
            else // Last
            {
                var orderedSelected = selectedFeatures
                    .OrderByDescending(f => siblings.IndexOf(f)).ToList();

                int lastSlot = siblings.Count - 1;

                for (int slot = 0; slot < orderedSelected.Count; slot++)
                {
                    var f = orderedSelected[slot];
                    int targetSlot = lastSlot - slot;
                    for (int iter = 0; iter < iterations; iter++)
                    {
                        siblings = FeatureWindowHelpers.GetSiblingsList(f, parent, FeaturesManager.Instance);
                        int cur = siblings.IndexOf(f);
                        if (cur >= targetSlot) break;
                        FeatureWindowHelpers.MoveFeatureToPosition(f, parent, cur + 1, FeaturesManager.Instance);
                    }
                }
            }

            EditorUtility.SetDirty(FeaturesManager.Instance);
            Repaint();
        }
    }
}
