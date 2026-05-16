using Basanos.Interaction.Runtime;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Planet;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor.Features {
    public partial class FeatureInspectorWindow {
        #region FeatureObject Helpers
        FeatureObject GetFeatureObject(string featureID) {
            var fm = FeaturesManager.Instance;
            if (fm == null) return null;
            foreach (var fo in fm.GetComponentsInChildren<FeatureObject>()) {
                if (fo.FeatureID == featureID) return fo;
            }
            return null;
        }

        #endregion

        #region Interaction Helpers
        void AutoFindInteractionTargets() {
            _planetSettings ??= TryGetPlanetSettings();
            _interactionManager ??= FindFirstObjectByType<InteractionManager>();
            _interactionController ??= _interactionManager != null
                ? _interactionManager.controller
                : FindFirstObjectByType<InteractionController>();
            _currentSelection = GetCurrentSelectionSpec();
            _currentSelectionCells = _interactionController?.SelectedRegionCells;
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
            if (_interactionController.SelectedRegionCells?.Count > 0)
                return _interactionController.SelectedRegionSpec;
            if (_interactionController.HoveredRegionCells?.Count > 0)
                return _interactionController.HoveredRegionSpec;
            return null;
        }

        PlanetSettings TryGetPlanetSettings() => PlanetSettings.GetInstance();

        void SubscribeFeatureEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedFeatureChanged += HandleFeatureChanged;
        }

        void UnsubscribeFeatureEvents() {
            if (_interactionController == null) return;
            _interactionController.SelectedFeatureChanged -= HandleFeatureChanged;
        }

        void HandleFeatureChanged(Feature feature) {
            if (_isFeatureMoveModeEnabled && feature?.ID != _featureMoveFeatureId) {
                ExitFeatureMoveMode(cancelActiveDrag: true);
            }

            Repaint();
        }
        #endregion
    }
}
