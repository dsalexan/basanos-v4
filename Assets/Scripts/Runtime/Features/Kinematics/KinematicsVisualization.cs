using System;
using System.Collections.Generic;
using Basanos.Runtime.Features.Analysis;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics.Renderer.Drivers;
using Basanos.Runtime.Features.Kinematics.Renderer.Forces;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Visualization;
using Basanos.Utilities.Mathematics;
using Basanos.Utilities.Mathematics.Projection;
using Basanos.Utilities.Projection;
using Basanos.Utilities.Spherical;
using UnityEngine;
using UnityEngine.PlayerLoop;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Runtime.Features.Kinematics {
    #region Editor Reload Handler
#if UNITY_EDITOR
    /// <summary>
    /// Handles domain reload in the editor to ensure kinematics preview is recreated after code changes.
    /// </summary>
    [InitializeOnLoad]
    static class KinematicsManagerEditorReloadHandler {
        static KinematicsManagerEditorReloadHandler() {
            EditorApplication.delayCall += OnDomainReloadComplete;
        }

        static void OnDomainReloadComplete() {
            if (Application.isPlaying) return;
            
            // Find all KinematicsManager instances in the scene
            var managers = Object.FindObjectsByType<KinematicsVisualization>(FindObjectsSortMode.None);
            foreach (var manager in managers) {
                manager.EditorRebuildPreview();
            }
        }
    }
#endif
    #endregion
    
    #region KinematicsManager
    
    /// <summary>
    /// Manages kinematics visualization objects such as rotation axis and arc previews.
    /// Uses specialized renderers for each force type.
    /// Should be added as a child of FeaturesManager in the scene hierarchy.
    /// </summary>
    [ExecuteAlways]
    public class KinematicsVisualization : MonoBehaviour {
        #region Singleton

        private static KinematicsVisualization _instance;

        /// <summary>
        /// Gets the singleton instance of KinematicsManager.
        /// Returns null if not present in scene (user must add it manually).
        /// </summary>
        public static KinematicsVisualization Instance {
            get {
                if (_instance == null) {
                    _instance = FindFirstObjectByType<KinematicsVisualization>();
                }
                return _instance;
            }
        }

        #endregion

        #region Fields

        private GameObject _previewContainer;
        private Feature _currentPreviewFeature;
        private bool _isPreviewActive;
        
        // Specialized driver renderers
        private Dictionary<string, KinematicDriverBuilder> _driverRenderers = new ();
        
        private AnalysisVisualizationHost _analysisVisualizationHost = null;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether the preview is currently active.
        /// </summary>
        public bool IsPreviewActive => _isPreviewActive;

        /// <summary>
        /// Gets the feature currently being previewed, or null if no preview is active.
        /// </summary>
        public Feature CurrentPreviewFeature => _currentPreviewFeature;

        #endregion

        #region Unity Lifecycle

        void OnEnable() {
            // Enforce singleton
            if (_instance != null && _instance != this) {
                Debug.LogWarning("Multiple KinematicsVisualization instances detected. Destroying duplicate.");
                if (Application.isPlaying) {
                    Destroy(gameObject);
                } else {
                    // Using delayCall to avoid destroying while Unity is still enabling the object
#if UNITY_EDITOR
                    EditorApplication.delayCall += () => {
                        if (this != null && gameObject != null) {
                            DestroyImmediate(gameObject);
                        }
                    };
#else
                    DestroyImmediate(gameObject);
#endif
                }
                return;
            }
            _instance = this;
        }

        void Awake() {
            if (_instance != null && _instance != this) return;
            
            // Clean slate on reload - destroy any orphaned preview objects
            DestroyAllPreviewObjects();
        }

        void OnDestroy() {
            if (_instance == this) _instance = null;
            HidePreview();
        }

        #endregion

        #region Preview Management

        /// <summary>
        /// Shows the kinematics preview for the specified feature.
        /// </summary>
        /// <param name="feature">The feature to preview.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        public void ShowPreview(Feature feature, float sphereRadius) {
            if (feature == null) {
                HidePreview();
                return;
            }

            _currentPreviewFeature = feature;
            _isPreviewActive = true;

            EnsurePreviewContainer();
            UpdatePreview(feature, sphereRadius);
            
            if (_previewContainer != null) _previewContainer.SetActive(true);
        }

        /// <summary>
        /// Hides the kinematics preview.
        /// </summary>
        public void HidePreview() {
            _isPreviewActive = false;
            _currentPreviewFeature = null;

            // Remove preview container instead of deactivating it
            if (_previewContainer != null) {
                if (Application.isPlaying) Destroy(_previewContainer);
                else DestroyImmediate(_previewContainer);
                _previewContainer = null;
            }
            
            DestroyDriveRenderers();
            
            if (_analysisVisualizationHost) _analysisVisualizationHost.ClearAll();
            _analysisVisualizationHost = null;
        }

        /// <summary>
        /// Updates the preview for the current feature with new driver data.
        /// </summary>
        /// <param name="feature">The feature with updated driver data.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        public void UpdatePreview(Feature feature, float sphereRadius) {
            if (!_isPreviewActive || feature == null) return;

            _currentPreviewFeature = feature;
            VisualizationContext visualizationContext = VisualizationService.GetCurrentContext();
            VisualizationContext previewContext = new(
                visualizationContext.PlanetSettings,
                sphereRadius,
                visualizationContext.Resolution,
                visualizationContext.DisplayMode,
                visualizationContext.ProjectionType,
                visualizationContext.CentralMeridianOffsetDegrees,
                visualizationContext.EquatorOffsetDegrees,
                visualizationContext.SphereLayerScaleStep,
                visualizationContext.MapLayerDepthStep,
                visualizationContext.SharedGridEdgeBandCount,
                visualizationContext.SharedGridEdgeBandWidthFraction);

            // Ensure container exists and is active
            EnsurePreviewContainer();
            if (_previewContainer != null && !_previewContainer.activeSelf) _previewContainer.SetActive(true);

            // Track which renderers are actually used in this update
            HashSet<string> usedKeys = new HashSet<string>();

            // Iterate over driver children instead of Forces dictionary
            if (feature.Children != null) {
                for (int i = 0; i < feature.Children.Count; i++) {
                    var driverFeature = feature.Children[i];
                    if (!driverFeature.IsDriver || driverFeature.DriverData == null) continue;
                    
                    var key = $"{driverFeature.Type}_{driverFeature.ID}";
                    usedKeys.Add(key);

                    KinematicDriverBuilder component;
                    if (_driverRenderers.TryGetValue(key, out var driverRenderer) && driverRenderer != null) {
                        component = driverRenderer;
                    } else {
                        var rendererGameObject = new GameObject(key);
                        rendererGameObject.transform.SetParent(_previewContainer.transform, worldPositionStays: false);
                        component = rendererGameObject.AddComponent<KinematicDriverBuilder>();
                        _driverRenderers[key] = component;
                    }
                    
                    // Use new signature: Render(Feature driverFeature, Feature parentFeature, ...)
                    component.Render(driverFeature, feature, previewContext);
                }
            }

            // Remove and destroy any renderers that were NOT used in this update
            List<string> keysToRemove = new List<string>();
            foreach (var key in _driverRenderers.Keys) {
                if (!usedKeys.Contains(key)) {
                    keysToRemove.Add(key);
                }
            }

            foreach (var key in keysToRemove) {
                var component = _driverRenderers[key];
                if (component) {
                    if (Application.isPlaying) {
                        Destroy(component.gameObject);
                    } else {
                        DestroyImmediate(component.gameObject);
                    }
                }
                _driverRenderers.Remove(key);
            }
        }
        
        /// <summary>
        /// Gets or creates the shared analysis visualization host.
        /// </summary>
        public AnalysisVisualizationHost GetAnalysisVisualizationHost() {
            EnsurePreviewContainer();

            if (_analysisVisualizationHost == null) {
                var existing = _previewContainer.transform.Find("AnalysisVisualization");
                if (existing != null) {
                    _analysisVisualizationHost = existing.GetComponent<AnalysisVisualizationHost>();
                }

                if (_analysisVisualizationHost == null) {
                    var hostObject = new GameObject("AnalysisVisualization");
                    hostObject.transform.SetParent(_previewContainer.transform, false);
                    _analysisVisualizationHost = hostObject.AddComponent<AnalysisVisualizationHost>();
                }
            }

            return _analysisVisualizationHost;
        }

        #endregion

        #region Internal Helpers

        /// <summary>
        /// Ensures the preview container GameObject exists.
        /// </summary>
        void EnsurePreviewContainer() {
            if (_previewContainer == null) {
                // Check if container already exists as child (handles reference loss after domain reload)
                var existing = transform.Find("KinematicsPreview");
                if (existing != null) {
                    _previewContainer = existing.gameObject;
                } else {
                    _previewContainer = new GameObject("KinematicsPreview");
                    _previewContainer.transform.SetParent(transform, worldPositionStays: false);
                    _previewContainer.transform.localPosition = Vector3.zero;
                    _previewContainer.transform.localRotation = Quaternion.identity;
                    _previewContainer.transform.localScale = Vector3.one;
                }
            }
        }

        void DestroyDriveRenderers() {
            foreach (var renderer in _driverRenderers.Values) {
                if (renderer && renderer.gameObject) {
                    if (Application.isPlaying) {
                        Destroy(renderer.gameObject);
                    } else {
                        DestroyImmediate(renderer.gameObject);
                    }
                }
            }
            _driverRenderers.Clear();
        }

        /// <summary>
        /// Destroys all preview objects and clears references.
        /// Called on reload to ensure a clean slate before recreating.
        /// </summary>
        void DestroyAllPreviewObjects() {
            // Find and destroy any existing containers (handles orphans)
            var orphans = new List<GameObject>();
            foreach (Transform child in transform) {
                if (child.name == "KinematicsPreview") orphans.Add(child.gameObject);
            }
            
            foreach (var orphan in orphans) {
                if (Application.isPlaying) Destroy(orphan);
                else DestroyImmediate(orphan);
            }

            // Clear references
            _previewContainer = null;
            _currentPreviewFeature = null;
            _isPreviewActive = false;
            _analysisVisualizationHost = null;
            
            // Destroy specialized renderer children
            DestroyDriveRenderers();
        }

        #endregion

        #region Editor Support
#if UNITY_EDITOR
        /// <summary>
        /// Called from editor after domain reload to rebuild preview objects.
        /// </summary>
        public void EditorRebuildPreview() {
            if (Application.isPlaying) return;
            
            DestroyAllPreviewObjects();
            
            // Preview will be recreated when user enables it again in the tools window
            // We don't auto-restore preview state since the feature reference would be invalid after reload
        }
#endif
        #endregion
    }
    
    #endregion
}
