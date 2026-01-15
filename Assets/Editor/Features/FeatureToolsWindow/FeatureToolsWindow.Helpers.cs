using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using UnityEngine;

namespace Basanos.Editor.Features {
    /// <summary>
    /// Partial class containing shared helper methods for FeatureToolsWindow.
    /// </summary>
    public partial class FeatureToolsWindow {
        #region FeatureObject Helpers
        
        /// <summary>
        /// Finds the FeatureObject for a given feature ID.
        /// </summary>
        FeatureObject GetFeatureObject(string featureID) {
            var featuresManager = FeaturesManager.Instance;
            if (featuresManager == null) return null;
            
            var featureObjects = featuresManager.GetComponentsInChildren<FeatureObject>();
            foreach (var fo in featureObjects) {
                if (fo.FeatureID == featureID) return fo;
            }
            return null;
        }
        
        #endregion
        
        #region Interaction Helpers
        
        void AutoFindInteractionTargets() {
            _planetSettings ??= TryGetPlanetSettings();
            _interactionManager ??= FindFirstObjectByType<InteractionManager>();
            _interactionController ??= _interactionManager != null ? _interactionManager.controller : FindFirstObjectByType<InteractionController>();
            _currentSelection = GetCurrentSelectionSpec();
            _currentSelectionCells = _interactionController != null ? _interactionController.SelectedRegionCells : null;
        }

        void SubscribeInteractionEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedRegionChanged += HandleSelectionChanged;
        }

        void UnsubscribeInteractionEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedRegionChanged -= HandleSelectionChanged;
        }

        CellRegionSpec? GetCurrentSelectionSpec() {
            if (_interactionController == null) return null;
            if (_interactionController.SelectedRegionCells != null && _interactionController.SelectedRegionCells.Count > 0)
                return _interactionController.SelectedRegionSpec;
            if (_interactionController.HoveredRegionCells != null && _interactionController.HoveredRegionCells.Count > 0)
                return _interactionController.HoveredRegionSpec;
            return null;
        }

        PlanetSettings TryGetPlanetSettings() {
            return PlanetSettings.GetInstance();
        }

        void SubscribeFeatureEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedFeatureChanged += HandleFeatureChanged;
        }

        void UnsubscribeFeatureEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedFeatureChanged -= HandleFeatureChanged;
        }

        void HandleFeatureChanged(Feature feature) {
            Repaint();
        }
        
        #endregion
    }
}
