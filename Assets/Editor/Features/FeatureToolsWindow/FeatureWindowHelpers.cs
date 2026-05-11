using System.Collections.Generic;
using System.Linq;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Static helpers shared between FeatureToolsWindow and FeatureInspectorWindow.
    /// </summary>
    public static class FeatureWindowHelpers {

        /// <summary>Returns a short type prefix for use in feature list rows.</summary>
        public static string GetTypePrefix(FeatureType type) {
            return type switch {
                FeatureType.Craton              => "[Cr]",
                FeatureType.ContinentalCrust    => "[Co]",
                FeatureType.OceanicCrust        => "[Oc]",
                FeatureType.Plate               => "[Pl]",
                FeatureType.RotationalAxisDriver => "[⟳]",
                FeatureType.PointVelocityDriver => "[⊙]",
                FeatureType.TrenchVelocityDriver => "[⌇]",
                FeatureType.RiftZone            => "[Rf]",
                FeatureType.SubductionZone      => "[Sz]",
                FeatureType.TransformFault      => "[Tf]",
                _                               => "[?]"
            };
        }

        /// <summary>Recursively collects all features rooted at <paramref name="feature"/> into <paramref name="result"/>.</summary>
        public static void CollectAllFeatures(Feature feature, List<Feature> result) {
            result.Add(feature);
            if (feature.Children == null) return;
            foreach (var child in feature.Children)
                CollectAllFeatures(child, result);
        }

        /// <summary>Returns the sibling list for a feature (the list that contains it).</summary>
        public static List<Feature> GetSiblingsList(Feature feature, Feature parent, FeaturesManager featuresManager) {
            if (parent != null)
                return parent.Children ?? new List<Feature>();
            return featuresManager.Features.ToList();
        }

        /// <summary>Moves <paramref name="feature"/> to <paramref name="newPosition"/> within its sibling list.</summary>
        public static void MoveFeatureToPosition(Feature feature, Feature parent, int newPosition, FeaturesManager featuresManager) {
            List<Feature> siblings;

            if (parent != null) {
                if (parent.Children == null) return;
                siblings = parent.Children;
            } else {
                siblings = featuresManager.Features.ToList();
            }

            int currentIndex = siblings.IndexOf(feature);
            if (currentIndex < 0 || currentIndex == newPosition) return;

            newPosition = Mathf.Clamp(newPosition, 0, siblings.Count - 1);

            if (parent != null) {
                parent.Children.Remove(feature);
                parent.Children.Insert(newPosition, feature);
                featuresManager.UpdateFeatureLayerScales();
            } else {
                featuresManager.MoveFeatureInOrder(feature, newPosition);
            }
        }

        /// <summary>Counts all features managed by <paramref name="featuresManager"/>, including descendants.</summary>
        public static int CountAllFeatures(FeaturesManager featuresManager) {
            int count = 0;
            foreach (var root in featuresManager.Features)
                count += CountFeatureAndDescendants(root);
            return count;
        }

        /// <summary>Counts <paramref name="feature"/> and all its descendants.</summary>
        public static int CountFeatureAndDescendants(Feature feature) {
            int count = 1;
            if (feature.Children != null) {
                foreach (var child in feature.Children)
                    count += CountFeatureAndDescendants(child);
            }
            return count;
        }
    }
}
