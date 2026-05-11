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

        
        #region Interaction Helpers
        
        void AutoFindInteractionTargets() {
            _planetSettings ??= TryGetPlanetSettings();
            _interactionManager ??= FindFirstObjectByType<InteractionManager>();
            _interactionController ??= _interactionManager != null ? _interactionManager.controller : FindFirstObjectByType<InteractionController>();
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
