using System;
using System.Collections.Generic;

using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Shared feature-target selection helpers for dedicated analysis windows.
    /// Analyses may target geometry features directly or container features whose descendants own geometry.
    /// </summary>
    public static class AnalysisWindowFeatureTargets {
        public static bool IsSupportedTargetFeature(Feature feature) {
            return feature != null && (feature.HasGeometry || HasGeometryDescendants(feature));
        }

        public static bool HasGeometryDescendants(Feature feature) {
            if (feature?.Children == null) {
                return false;
            }

            foreach (Feature descendant in feature.GetAllDescendants()) {
                if (descendant.HasGeometry) {
                    return true;
                }
            }

            return false;
        }

        public static List<Feature> GetSupportedTargetFeatures(FeaturesManager manager) {
            List<Feature> candidates = new();
            if (manager == null) {
                return candidates;
            }

            HashSet<string> seenIds = new(StringComparer.Ordinal);
            foreach (Feature root in manager.Features) {
                CollectSupportedTargets(root, candidates, seenIds);
            }

            return candidates;
        }

        public static Feature GetPrimarySharedSelectionTarget(FeaturesManager manager) {
            if (manager == null) {
                return null;
            }

            string selectedFeatureId = FeatureToolsWindowState.Instance.SelectedFeatureId;
            if (string.IsNullOrEmpty(selectedFeatureId)) {
                return null;
            }

            Feature feature = manager.FindFeatureById(selectedFeatureId);
            return IsSupportedTargetFeature(feature) ? feature : null;
        }

        public static string GetDisplayName(Feature feature, double timelineValue) {
            if (feature == null) {
                return "-- Select Feature --";
            }

            string status = feature.TemporalRange.IsActiveAtTime(timelineValue) ? "active" : "inactive";
            string typeLabel = feature.IsContainer ? "Plate" : feature.Type.ToString();
            string idLabel = feature.ID;
            if (!string.IsNullOrEmpty(idLabel) && idLabel.Length > 8) {
                idLabel = idLabel.Substring(0, 8);
            }

            return string.Format("{0} [{1}] {2}", status, typeLabel, idLabel);
        }

        private static void CollectSupportedTargets(Feature feature, ICollection<Feature> results, ISet<string> seenIds) {
            if (feature == null) {
                return;
            }

            if (IsSupportedTargetFeature(feature) && seenIds.Add(feature.ID)) {
                results.Add(feature);
            }

            if (feature.Children == null) {
                return;
            }

            foreach (Feature child in feature.Children) {
                CollectSupportedTargets(child, results, seenIds);
            }
        }
    }
}
