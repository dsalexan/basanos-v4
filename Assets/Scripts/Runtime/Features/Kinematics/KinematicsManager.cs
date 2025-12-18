using Basanos.Runtime.Features.Kinematics.Renderer.Forces;
using Basanos.Runtime.Planet;
using Basanos.Utilities.Mathematics;
using UnityEngine;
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
            var managers = Object.FindObjectsByType<KinematicsManager>(FindObjectsSortMode.None);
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
    public class KinematicsManager : MonoBehaviour {
        #region Singleton

        private static KinematicsManager _instance;

        /// <summary>
        /// Gets the singleton instance of KinematicsManager.
        /// Returns null if not present in scene (user must add it manually).
        /// </summary>
        public static KinematicsManager Instance {
            get {
                if (_instance == null) {
                    _instance = FindFirstObjectByType<KinematicsManager>();
                }
                return _instance;
            }
        }

        #endregion

        #region Fields

        private GameObject _previewContainer;
        private Feature _currentPreviewFeature;
        private bool _isPreviewActive;
        
        // Specialized renderers
        private PointTractionForceRenderer _pointTractionRenderer;
        private TrenchTractionForceRenderer _trenchTractionRenderer;
        private RotationalAxisForceRenderer _rotationalAxisRenderer;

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

        /// <summary>
        /// Gets the point traction force renderer, or null if not created yet.
        /// </summary>
        public PointTractionForceRenderer PointTractionRenderer => _pointTractionRenderer;
        
        /// <summary>
        /// Gets the trench traction force renderer, or null if not created yet.
        /// </summary>
        public TrenchTractionForceRenderer TrenchTractionRenderer => _trenchTractionRenderer;
        
        /// <summary>
        /// Gets the rotational axis force renderer, or null if not created yet.
        /// </summary>
        public RotationalAxisForceRenderer RotationalAxisRenderer => _rotationalAxisRenderer;

        #endregion

        #region Unity Lifecycle

        void Awake() {
            if (_instance != null && _instance != this) {
                Debug.LogWarning("Multiple KinematicsManager instances detected. Destroying duplicate.");
                Destroy(gameObject);
                return;
            }
            _instance = this;
            
            // Clean slate on reload - destroy any orphaned preview objects
            DestroyAllPreviewObjects();
        }

        void OnDestroy() {
            if (_instance == this) {
                _instance = null;
            }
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
            EnsureRenderers();

            Double3? centroid = CalculateFeatureCentroid(feature);
            int resolution = PlanetSettings.GetInstance()?.GetResolution() ?? 4;
            
            // Setup each specialized renderer with appropriate force data
            // Always call Setup() even with empty/null lists - Setup() handles clearing internally
            if (_pointTractionRenderer != null) {
                _pointTractionRenderer.Setup(feature.PointForces, sphereRadius, centroid, resolution, 
                                            feature.SphericalPolygon);
            }
            
            if (_trenchTractionRenderer != null) {
                _trenchTractionRenderer.Setup(feature.TrenchForces, sphereRadius, centroid, 
                                             feature.SphericalPolygon, resolution);
            }
            
            if (_rotationalAxisRenderer != null) {
                _rotationalAxisRenderer.Setup(feature.RotationalForces, sphereRadius, centroid, resolution,
                                             feature.SphericalPolygon);
            }
            
            _previewContainer.SetActive(true);
        }

        /// <summary>
        /// Hides the kinematics preview.
        /// </summary>
        public void HidePreview() {
            _isPreviewActive = false;
            _currentPreviewFeature = null;

            if (_previewContainer != null) {
                _previewContainer.SetActive(false);
            }
            
            // Clear all renderers
            _pointTractionRenderer?.Clear();
            _trenchTractionRenderer?.Clear();
            _rotationalAxisRenderer?.Clear();
        }

        /// <summary>
        /// Updates the preview for the current feature with new force data.
        /// </summary>
        /// <param name="feature">The feature with updated force data.</param>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        public void UpdatePreview(Feature feature, float sphereRadius) {
            if (!_isPreviewActive || feature == null) return;

            _currentPreviewFeature = feature;

            Double3? centroid = CalculateFeatureCentroid(feature);
            int resolution = PlanetSettings.GetInstance()?.GetResolution() ?? 4;
            
            // Always call Setup() even with empty/null lists - Setup() handles clearing internally
            if (_pointTractionRenderer != null) {
                _pointTractionRenderer.Setup(feature.PointForces, sphereRadius, centroid, resolution,
                                            feature.SphericalPolygon);
            }
            
            if (_trenchTractionRenderer != null) {
                _trenchTractionRenderer.Setup(feature.TrenchForces, sphereRadius, centroid,
                                             feature.SphericalPolygon, resolution);
            }
            
            if (_rotationalAxisRenderer != null) {
                _rotationalAxisRenderer.Setup(feature.RotationalForces, sphereRadius, centroid, resolution,
                                             feature.SphericalPolygon);
            }
        }

        /// <summary>
        /// Updates the preview using the current feature's data.
        /// </summary>
        /// <param name="sphereRadius">The radius of the planet sphere.</param>
        public void RefreshPreview(float sphereRadius) {
            if (_currentPreviewFeature != null && _isPreviewActive) {
                UpdatePreview(_currentPreviewFeature, sphereRadius);
            }
        }

        /// <summary>
        /// Calculates the centroid of a feature's spherical polygon.
        /// </summary>
        Double3? CalculateFeatureCentroid(Feature feature) {
            if (feature == null || feature.SphericalPolygon == null || feature.SphericalPolygon.Count == 0) {
                return null;
            }

            Double3 sum = Double3.zero;
            foreach (var point in feature.SphericalPolygon) {
                sum += point;
            }

            Double3 centroid = sum / feature.SphericalPolygon.Count;
            
            // Normalize to place on unit sphere
            if (centroid.sqrMagnitude > Double3.kEpsilon) {
                return centroid.normalized;
            }

            return null;
        }

        #endregion

        #region Internal Helpers

        /// <summary>
        /// Ensures the preview container GameObject exists.
        /// </summary>
        void EnsurePreviewContainer() {
            if (_previewContainer == null) {
                _previewContainer = new GameObject("KinematicsPreview");
                _previewContainer.transform.SetParent(transform, worldPositionStays: false);
                _previewContainer.transform.localPosition = Vector3.zero;
                _previewContainer.transform.localRotation = Quaternion.identity;
                _previewContainer.transform.localScale = Vector3.one;
            }
        }

        /// <summary>
        /// Ensures all specialized renderers exist.
        /// </summary>
        void EnsureRenderers() {
            if (_previewContainer == null) return;
            
            // Point Traction Force Renderer
            if (_pointTractionRenderer == null) {
                var pointObj = new GameObject("PointTractionForces");
                pointObj.transform.SetParent(_previewContainer.transform, worldPositionStays: false);
                _pointTractionRenderer = pointObj.AddComponent<PointTractionForceRenderer>();
            }
            
            // Trench Traction Force Renderer
            if (_trenchTractionRenderer == null) {
                var trenchObj = new GameObject("TrenchTractionForces");
                trenchObj.transform.SetParent(_previewContainer.transform, worldPositionStays: false);
                _trenchTractionRenderer = trenchObj.AddComponent<TrenchTractionForceRenderer>();
            }
            
            // Rotational Axis Force Renderer
            if (_rotationalAxisRenderer == null) {
                var rotationalObj = new GameObject("RotationalAxisForces");
                rotationalObj.transform.SetParent(_previewContainer.transform, worldPositionStays: false);
                _rotationalAxisRenderer = rotationalObj.AddComponent<RotationalAxisForceRenderer>();
            }
        }

        /// <summary>
        /// Destroys all preview objects and clears references.
        /// Called on reload to ensure a clean slate before recreating.
        /// </summary>
        void DestroyAllPreviewObjects() {
            // Clear references
            _pointTractionRenderer = null;
            _trenchTractionRenderer = null;
            _rotationalAxisRenderer = null;
            _previewContainer = null;
            _currentPreviewFeature = null;
            _isPreviewActive = false;
            
            // Destroy specialized renderer children
            var pointRenderers = GetComponentsInChildren<PointTractionForceRenderer>();
            foreach (var renderer in pointRenderers) {
                if (renderer != null && renderer.gameObject != null) {
                    DestroyImmediate(renderer.gameObject);
                }
            }
            
            var trenchRenderers = GetComponentsInChildren<TrenchTractionForceRenderer>();
            foreach (var renderer in trenchRenderers) {
                if (renderer != null && renderer.gameObject != null) {
                    DestroyImmediate(renderer.gameObject);
                }
            }
            
            var rotationalRenderers = GetComponentsInChildren<RotationalAxisForceRenderer>();
            foreach (var renderer in rotationalRenderers) {
                if (renderer != null && renderer.gameObject != null) {
                    DestroyImmediate(renderer.gameObject);
                }
            }
            
            // Also destroy any orphaned "KinematicsPreview" named children
            for (int i = transform.childCount - 1; i >= 0; i--) {
                var child = transform.GetChild(i);
                if (child.name == "KinematicsPreview") {
                    DestroyImmediate(child.gameObject);
                }
            }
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
