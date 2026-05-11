using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Basanos.Runtime.Features;
using Basanos.Runtime.Features.Data;
using Basanos.Runtime.Features.Kinematics;
using Basanos.Runtime.Features.Timeline;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Runtime.Visualization;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Utilities.Mathematics;

using UnityEngine;

using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Basanos.Runtime.Planet {
    #region Editor Reload Handler
    #if UNITY_EDITOR
    /// <summary>
    ///     Handles domain reload in the editor to ensure features are recreated after code changes.
    /// </summary>
    [InitializeOnLoad]
    internal static class FeaturesManagerEditorReloadHandler {
        static FeaturesManagerEditorReloadHandler() {
            EditorApplication.delayCall += OnDomainReloadComplete;
        }

        private static void OnDomainReloadComplete() {
            if (Application.isPlaying) return;

            FeaturesManager[] managers = Object.FindObjectsByType<FeaturesManager>(FindObjectsSortMode.None);
            foreach (FeaturesManager manager in managers) {
                manager.EditorRebuildFeatures();
            }
        }
    }
    #endif
    #endregion

    /// <summary>
    ///     Manages all geological features and their GameObjects.
    ///     Supports hierarchical features with parent-child relationships.
    /// </summary>
    public class FeaturesManager : MonoBehaviour {
        #region Editor Support
        #if UNITY_EDITOR
        public void EditorRebuildFeatures() {
            if (Application.isPlaying) return;

            LoadFeatures();
            DestroyAllFeatureObjects();
            UpdateActiveFeatures();

            if (Timeline.Instance != null) {
                UpdateAllKinematics(Timeline.Instance.CurrentTime);
            }

            UpdateFeatureLayerScales();
            OnFeaturesRecreated?.Invoke();
        }
        #endif
        #endregion
        #region Constants
        private const string RUNTIME_SAVE_FILENAME = "features.json";

        /// <summary>
        ///     Scale step per feature layer. Features at top of list get larger scale to render "on top".
        /// </summary>
        private const float LayerScaleStep = 0.0001f;

        /// <summary>
        ///     Extra layer separation per geometry ancestor so higher-precedence descendants keep a visible
        ///     gap from broader overlapping geometry even when they are adjacent in sibling order.
        /// </summary>
        private const float GeometryDepthLayerStep = 0.00005f;

        /// <summary>
        ///     Fraction of the shared Mollweide feature-layer depth reserved for hierarchy-precedence offsets.
        ///     Keeping this below 1 preserves the gap to the next shared map layer.
        /// </summary>
        private const float MollweideHierarchyDepthBudgetFraction = 0.85f;
        #endregion

        #region Fields
        private static FeaturesManager _instance;
        private static string _highlightedFeatureID;

        [SerializeField]
        [Tooltip("Reference to the FeaturesData ScriptableObject asset")]
        private FeaturesData _featuresData;

        /// <summary>
        ///     Runtime list of root features (features with no parent).
        ///     Child features are stored within their parent's Children list.
        /// </summary>
        private List<Feature> _runtimeFeatures = new();

        private readonly Dictionary<string, GameObject> _activeFeatureObjects = new();
        private readonly Dictionary<string, EdgeFeatureObject> _edgeFeatureObjects = new();
        private bool _isInitialized;
        private VisualizationSettings _visualizationSettings;

        /// <summary>
        ///     Event fired when features are recreated after a domain reload in the editor.
        /// </summary>
        public static event Action OnFeaturesRecreated;
        #endregion

        #region Properties
        public static FeaturesManager Instance {
            get {
                if (_instance == null) {
                    _instance = FindObjectOfType<FeaturesManager>();
                    if (_instance == null) {
                        GameObject go = new("FeaturesManager");
                        _instance = go.AddComponent<FeaturesManager>();
                    }
                }
                return _instance;
            }
        }

        public static string HighlightedFeatureID => _highlightedFeatureID;

        /// <summary>
        ///     Gets all root features (features without parents).
        /// </summary>
        public IReadOnlyList<Feature> Features => _runtimeFeatures;

        /// <summary>
        ///     Gets the backing FeaturesData asset used for edit-mode persistence.
        /// </summary>
        public FeaturesData FeaturesDataAsset => _featuresData;

        /// <summary>
        ///     Event fired when a feature is removed.
        /// </summary>
        public event Action<string> OnFeatureRemoved;

        private string RuntimeSavePath => Path.Combine(Application.persistentDataPath, RUNTIME_SAVE_FILENAME);
        #endregion

        #region Unity Lifecycle
        private void Awake() {
            if (_instance != null && _instance != this) {
                Destroy(gameObject);
                return;
            }
            _instance = this;

            LoadFeatures();
            DestroyAllFeatureObjects();
            _isInitialized = true;

            UpdateActiveFeatures();
            if (Timeline.Instance != null) {
                UpdateAllKinematics(Timeline.Instance.CurrentTime);
            }
        }

        private void DestroyAllFeatureObjects() {
            _activeFeatureObjects.Clear();
            _edgeFeatureObjects.Clear();

            FeatureObject[] featureObjects = GetComponentsInChildren<FeatureObject>();
            foreach (FeatureObject featureObject in featureObjects) {
                if (featureObject != null && featureObject.gameObject != null) {
                    if (featureObject.GetComponent<KinematicsVisualization>() != null) continue;
                    DestroyImmediate(featureObject.gameObject);
                }
            }

            EdgeFeatureObject[] edgeFeatureObjects = GetComponentsInChildren<EdgeFeatureObject>();
            foreach (EdgeFeatureObject edgeObject in edgeFeatureObjects) {
                if (edgeObject != null && edgeObject.gameObject != null) {
                    DestroyImmediate(edgeObject.gameObject);
                }
            }
        }

        private void OnEnable() {
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged += HandleTimeChanged;
            SubscribeToVisualizationChanges();
            PlanetSettings.OnResolutionChanged += HandleResolutionChanged;
        }

        private void OnDisable() {
            if (Timeline.Instance != null) Timeline.Instance.OnTimeChanged -= HandleTimeChanged;
            UnsubscribeFromVisualizationChanges();
            PlanetSettings.OnResolutionChanged -= HandleResolutionChanged;
        }

        private void Start() {
            UpdateActiveFeatures();
        }

        private void OnApplicationQuit() {
            SaveFeatures();
        }

        private void OnApplicationPause(bool pauseStatus) {
            if (pauseStatus) SaveFeatures();
        }
        #endregion

        #region Persistence
        private void LoadFeatures() {
            _runtimeFeatures.Clear();

            #if UNITY_EDITOR
            if (_featuresData != null) {
                if (Application.isPlaying) {
                    _runtimeFeatures = DeepCopyFeatures(_featuresData.Features);
                } else {
                    _runtimeFeatures = _featuresData.Features;
                }
            }
            #else
            if (File.Exists(RuntimeSavePath)) {
                LoadFromJson();
            } else if (_featuresData != null) {
                _runtimeFeatures = DeepCopyFeatures(_featuresData.Features);
            }
            #endif
        }

        public void SaveFeatures() {
            if (!_isInitialized) return;

            #if UNITY_EDITOR
            if (Application.isPlaying) {
                SaveToJson();
            } else {
                SaveToScriptableObject();
            }
            #else
            SaveToJson();
            #endif
        }

        private void SaveToScriptableObject() {
            #if UNITY_EDITOR
            if (_featuresData == null) {
                Debug.LogWarning("FeaturesManager: No FeaturesData asset assigned. Cannot save features.");
                return;
            }

            List<Feature> featuresToSave = new(_runtimeFeatures);

            _featuresData.ClearFeatures();
            foreach (Feature feature in featuresToSave) {
                _featuresData.AddFeature(feature);
            }

            _runtimeFeatures = _featuresData.Features;

            EditorUtility.SetDirty(_featuresData);
            #endif
        }

        private void SaveToJson() {
            try {
                FeaturesWrapper wrapper = new() { Features = _runtimeFeatures };
                string json = JsonUtility.ToJson(wrapper, true);
                File.WriteAllText(RuntimeSavePath, json);
            } catch (Exception e) {
                Debug.LogError($"FeaturesManager: Failed to save features to JSON: {e.Message}");
            }
        }

        private void LoadFromJson() {
            try {
                string json = File.ReadAllText(RuntimeSavePath);
                FeaturesWrapper wrapper = JsonUtility.FromJson<FeaturesWrapper>(json);
                if (wrapper?.Features != null) {
                    _runtimeFeatures = wrapper.Features;
                }
            } catch (Exception e) {
                Debug.LogError($"FeaturesManager: Failed to load features from JSON: {e.Message}");
            }
        }

        /// <summary>
        ///     Creates a deep copy of the features list, including all children recursively.
        /// </summary>
        private List<Feature> DeepCopyFeatures(List<Feature> source) {
            if (source == null) return new List<Feature>();

            List<Feature> copy = new(source.Count);
            foreach (Feature feature in source) {
                copy.Add(DeepCopyFeature(feature));
            }
            return copy;
        }

        /// <summary>
        ///     Creates a deep copy of a single feature, including its children and driver data.
        /// </summary>
        private Feature DeepCopyFeature(Feature source) {
            if (source == null) return null;

            TemporalRange temporalRangeCopy = new(source.TemporalRange.StartTimestamp, source.TemporalRange.EndTimestamp);

            Feature copy;

            if (source.IsDriver && source.DriverData != null) {
                // Deep copy driver data
                DriverData driverDataCopy = source.DriverData switch {
                    RotationalAxisDriverData rot => new RotationalAxisDriverData(
                        rot.Axis, rot.Velocity, rot.Color, rot.IsPreviewVisible, rot.PropagationDirection),
                    PointDriverData point => new PointDriverData(
                        point.AnchorPoint, point.Velocity, point.Color, point.IsPreviewVisible, point.PropagationDirection),
                    TrenchDriverData trench => new TrenchDriverData(
                        new List<Double3>(trench.Points), trench.Velocity, trench.Color, trench.IsPreviewVisible, trench.PropagationDirection),
                    SubductionZoneDriverData sz => new SubductionZoneDriverData(
                        new List<Double3>(sz.TrenchPoints),
                        sz.IsLeftSideSubducting,
                        sz.ConvergenceRate,
                        sz.RollbackRate,
                        sz.TrenchParallelRate,
                        sz.OverridingCompressionCoupling,
                        sz.InfluenceWidth,
                        sz.MaxInfluence,
                        sz.Closed,
                        sz.Color,
                        sz.IsPreviewVisible,
                        sz.PropagationDirection) { OverridingPlateID = sz.OverridingPlateID },
                    _ => null
                };

                copy = new Feature(source.ID, source.Type, driverDataCopy, temporalRangeCopy);
            } else {
                // Geometry or container feature
                List<Double3> polygonCopy = source.SphericalPolygons.Count > 0
                    ? new List<Double3>(source.SphericalPolygons[0])
                    : new List<Double3>();

                copy = new Feature(source.ID, source.Type, polygonCopy, temporalRangeCopy, source.FillColor);

                // Copy additional polygons
                for (int i = 1; i < source.SphericalPolygons.Count; i++) {
                    copy.SphericalPolygons.Add(new List<Double3>(source.SphericalPolygons[i]));
                }
            }

            copy.ParentID = source.ParentID;
            copy.FillColor = source.FillColor;
            copy.UseFillColor = source.UseFillColor;
            copy.BorderColor = source.BorderColor;
            copy.UseBorderColor = source.UseBorderColor;
            copy.BorderContourMode = source.BorderContourMode;
            copy.UsePlanetSettings = source.UsePlanetSettings;
            copy.CellColorMode = source.CellColorMode;
            copy.EdgeColorMode = source.EdgeColorMode;
            copy.PerimeterRibbonWidthFraction = source.PerimeterRibbonWidthFraction;

            // Deep-copy EdgeData
            if (source.EdgeData != null) {
                copy.EdgeData = source.Type switch {
                    FeatureType.RiftZone => CopyBaseEdgeFields(new RiftZoneData {
                        PolylinePoints = ClonePolylinePoints(source.EdgeData),
                        Points = new List<Double3>(source.EdgeData.GetCorePointCentres()),
                    }, source.EdgeData),
                    FeatureType.TransformFault => CopyBaseEdgeFields(new TransformFaultData {
                        PolylinePoints = ClonePolylinePoints(source.EdgeData),
                        Points = new List<Double3>(source.EdgeData.GetCorePointCentres()),
                    }, source.EdgeData),
                    FeatureType.SubductionZone => DeepCopySubductionZoneData((SubductionZoneData)source.EdgeData),
                    _ => null
                };
            }

            // Recursively copy children
            if (source.Children != null) {
                foreach (Feature child in source.Children) {
                    Feature childCopy = DeepCopyFeature(child);
                    copy.AddChild(childCopy);
                }
            }

            return copy;
        }

        /// <summary>Copies all EdgeFeatureData base fields from src into dst and returns dst.</summary>
        private static T CopyBaseEdgeFields<T>(T dst, EdgeFeatureData src) where T : EdgeFeatureData {
            dst.PolylinePoints = ClonePolylinePoints(src);
            dst.Points = src.Points != null
                ? new List<Double3>(src.Points)
                : new List<Double3>(src.GetCorePointCentres());
            dst.Closed = src.Closed;
            dst.IsPreviewVisible = src.IsPreviewVisible;
            dst.AnchorFeatureID = src.AnchorFeatureID;
            dst.AnchorMarginKm = src.AnchorMarginKm;
            dst.AnchorCellIndices = src.AnchorCellIndices != null
                ? new List<int>(src.AnchorCellIndices)
                : new List<int>();
            dst.AnchorPointUsesLocalMargin = src.AnchorPointUsesLocalMargin != null
                ? new List<bool>(src.AnchorPointUsesLocalMargin)
                : new List<bool>();
            dst.AnchorPointMarginKm = src.AnchorPointMarginKm != null
                ? new List<double>(src.AnchorPointMarginKm)
                : new List<double>();
            dst.AnchorResolution = src.AnchorResolution;
            dst.AnchorContour = src is SubductionZoneData subductionData
                ? subductionData.ContourMode
                : src.AnchorContour;
            dst.EnsureAnchorPointMarginData();
            return dst;
        }

        private static SubductionZoneData DeepCopySubductionZoneData(SubductionZoneData src) {
            var dst = new SubductionZoneData {
                PolylinePoints = ClonePolylinePoints(src),
                Points = src.Points != null
                    ? new List<Double3>(src.Points)
                    : new List<Double3>(src.GetCorePointCentres()),
                ContourMode = src.ContourMode,
                UseStartAppendage = src.UseStartAppendage,
                StartAppendagePoint = src.StartAppendagePoint,
                UseEndAppendage = src.UseEndAppendage,
                EndAppendagePoint = src.EndAppendagePoint,
                IsLeftSideSubducting = src.IsLeftSideSubducting,
                ConvergenceRate = src.ConvergenceRate,
                RollbackRate = src.RollbackRate,
                TrenchParallelRate = src.TrenchParallelRate,
                OverridingCompressionCoupling = src.OverridingCompressionCoupling,
                InfluenceWidth = src.InfluenceWidth,
                MaxInfluence = src.MaxInfluence
            };
            return CopyBaseEdgeFields(dst, src);
        }

        private static List<EdgePolylinePoint> ClonePolylinePoints(EdgeFeatureData source) {
            if (source == null) {
                return new List<EdgePolylinePoint>();
            }

            IReadOnlyList<EdgePolylinePoint> points = source.GetPolylinePoints();
            List<EdgePolylinePoint> clone = new(points.Count);
            for (int index = 0; index < points.Count; index++) {
                EdgePolylinePoint point = points[index];
                clone.Add(new EdgePolylinePoint(point.CellCentre, point.Kind, point.AnchorCellIndex) {
                    UseLocalMargin = point.UseLocalMargin,
                    LocalMarginKm = point.LocalMarginKm
                });
            }

            return clone;
        }

        private void MarkDirty() {
            #if UNITY_EDITOR
            if (!Application.isPlaying && _featuresData != null) {
                SaveToScriptableObject();
            }
            #endif
        }

        public void ClearRuntimeSave() {
            if (File.Exists(RuntimeSavePath)) {
                File.Delete(RuntimeSavePath);
            }
        }

        [Serializable]
        private class FeaturesWrapper {
            public List<Feature> Features = new();
        }
        #endregion

        #region Hierarchy Helpers
        /// <summary>
        ///     Finds a feature by ID anywhere in the hierarchy.
        /// </summary>
        public Feature FindFeatureById(string id) {
            foreach (Feature root in _runtimeFeatures) {
                Feature found = FindFeatureByIdRecursive(root, id);
                if (found != null) return found;
            }
            return null;
        }

        private Feature FindFeatureByIdRecursive(Feature current, string id) {
            if (current.ID == id) return current;
            if (current.Children == null) return null;

            foreach (Feature child in current.Children) {
                Feature found = FindFeatureByIdRecursive(child, id);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>
        ///     Gets the parent feature of a given feature.
        /// </summary>
        public Feature GetParent(Feature feature) {
            if (feature == null || string.IsNullOrEmpty(feature.ParentID)) return null;
            return FindFeatureById(feature.ParentID);
        }

        /// <summary>
        ///     Sets the parent of a feature. Pass null to make it a root feature.
        ///     Handles removing from old parent/root and adding to new parent/root.
        /// </summary>
        public void SetParent(Feature child, Feature newParent) {
            if (child == null) return;
            if (newParent != null && child.ID == newParent.ID) return; // Can't parent to self

            // Remove from current parent or root list
            Feature currentParent = GetParent(child);
            if (currentParent != null) {
                currentParent.RemoveChild(child.ID);
            } else {
                _runtimeFeatures.Remove(child);
            }

            // Add to new parent or root list
            if (newParent != null) {
                newParent.AddChild(child);
            } else {
                child.ParentID = null;
                if (!_runtimeFeatures.Contains(child)) {
                    _runtimeFeatures.Add(child);
                }
            }

            MarkDirty();
            UpdateActiveFeatures();
        }

        /// <summary>
        ///     Moves a root-level feature to a specific position in the Features list.
        /// </summary>
        public void MoveFeatureInOrder(Feature feature, int newPosition) {
            if (feature == null) return;

            int currentIndex = _runtimeFeatures.IndexOf(feature);
            if (currentIndex < 0) return; // Not a root feature
            if (currentIndex == newPosition) return; // Already at position

            newPosition = Mathf.Clamp(newPosition, 0, _runtimeFeatures.Count - 1);

            _runtimeFeatures.Remove(feature);
            _runtimeFeatures.Insert(newPosition, feature);

            MarkDirty();
            UpdateFeatureLayerScales();
        }

        /// <summary>
        ///     Gets all geometry features in the entire hierarchy.
        /// </summary>
        public List<Feature> GetAllGeometryFeatures() {
            List<Feature> result = new();
            foreach (Feature root in _runtimeFeatures) {
                CollectGeometryFeatures(root, result);
            }
            return result;
        }

        private void CollectGeometryFeatures(Feature feature, List<Feature> result) {
            if (feature.HasGeometry) result.Add(feature);
            if (feature.Children == null) return;
            foreach (Feature child in feature.Children) {
                CollectGeometryFeatures(child, result);
            }
        }

        /// <summary>
        ///     Gets all driver features in the entire hierarchy.
        /// </summary>
        public List<Feature> GetAllDriverFeatures() {
            List<Feature> result = new();
            foreach (Feature root in _runtimeFeatures) {
                CollectDriverFeatures(root, result);
            }
            return result;
        }

        private void CollectDriverFeatures(Feature feature, List<Feature> result) {
            if (feature.IsDriver) result.Add(feature);
            if (feature.Children == null) return;
            foreach (Feature child in feature.Children) {
                CollectDriverFeatures(child, result);
            }
        }
        #endregion

        #region Edge Features Helpers
        /// <summary>
        ///     Returns all root-level edge features (RiftZone, SubductionZone, TransformFault).
        /// </summary>
        public List<Feature> GetEdgeFeatures() {
            List<Feature> result = new();
            foreach (Feature f in Features) {
                if (f.IsEdgeFeature) result.Add(f);
            }
            return result;
        }

        #endregion

        #region Event Handlers
        private void HandleTimeChanged(double newTime) {
            UpdateActiveFeatures();
            UpdateAllKinematics(newTime);
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.TimelineChanged);
        }

        private void HandleProjectionChanged(Basanos.Utilities.Projection.SphereProjectionType _) {
            RefreshForVisualizationChange();
        }

        private void HandleCentralMeridianChanged(double _) {
            RefreshForVisualizationChange();
        }

        private void HandleEquatorOffsetChanged(double _) {
            RefreshForVisualizationChange();
        }

        private void HandleSharedGridColoringChanged() {
            RefreshForVisualizationChange();
        }

        // Shared visualization changes such as projection and map-orientation updates
        // rebuild active geometry features through the manager so edit mode and play
        // mode use the same border-refresh ownership chain.
        public void RefreshForVisualizationChange() {
            RefreshAllFeatures();
            foreach (EdgeFeatureObject efo in _edgeFeatureObjects.Values) {
                efo.MarkDirty();
            }
        }

        private void SubscribeToVisualizationChanges() {
            if (_visualizationSettings != null) {
                return;
            }

            try {
                _visualizationSettings = VisualizationSettings.GetInstance();
                _visualizationSettings.OnProjectionChanged += HandleProjectionChanged;
                _visualizationSettings.OnCentralMeridianChanged += HandleCentralMeridianChanged;
                _visualizationSettings.OnEquatorOffsetChanged += HandleEquatorOffsetChanged;
                _visualizationSettings.OnSharedGridColoringChanged += HandleSharedGridColoringChanged;
            } catch {
                _visualizationSettings = null;
            }
        }

        private void UnsubscribeFromVisualizationChanges() {
            if (_visualizationSettings == null) {
                return;
            }

            _visualizationSettings.OnProjectionChanged -= HandleProjectionChanged;
            _visualizationSettings.OnCentralMeridianChanged -= HandleCentralMeridianChanged;
            _visualizationSettings.OnEquatorOffsetChanged -= HandleEquatorOffsetChanged;
            _visualizationSettings.OnSharedGridColoringChanged -= HandleSharedGridColoringChanged;
            _visualizationSettings = null;
        }

        private void HandleResolutionChanged(int newResolution) {
            Dual newDual = Builder.GetOrBuild(newResolution);
            bool anyChanged = false;

            foreach (Feature feature in _runtimeFeatures) {
                if (!feature.IsEdgeFeature || feature.EdgeData == null) continue;
                feature.EdgeData.EnsurePolylinePointData();

                bool hasAnchoredPoints = false;
                IReadOnlyList<EdgePolylinePoint> points = feature.EdgeData.GetPolylinePoints();
                List<int> boundaryCells = null;
                if (feature.EdgeData.HasAnchoredPoints && !string.IsNullOrEmpty(feature.EdgeData.AnchorFeatureID)) {
                    Feature anchorFeature = FindFeatureById(feature.EdgeData.AnchorFeatureID);
                    boundaryCells = anchorFeature != null
                        ? FeatureDataCache.GetPrimaryBoundaryLoopForFeatureOrDescendants(anchorFeature, newResolution)
                        : null;
                }

                for (int pointIndex = 0; pointIndex < points.Count; pointIndex++) {
                    EdgePolylinePoint point = points[pointIndex];
                    if (point.IsAnchored) {
                        hasAnchoredPoints = true;
                        int newAnchorCell = FindNearestBoundaryCell(point.CellCentre, boundaryCells, newDual);
                        feature.EdgeData.ResnapAnchoredPoint(pointIndex, newAnchorCell, newDual.Cells[newAnchorCell].Centre);
                    } else if (point.IsControl) {
                        int snappedCell = newDual.GetClosestCell(point.CellCentre).Index;
                        feature.EdgeData.ResnapControlPoint(pointIndex, newDual.Cells[snappedCell].Centre);
                    } else {
                        int snappedCell = newDual.GetClosestCell(point.CellCentre).Index;
                        feature.EdgeData.ResnapFreePoint(pointIndex, newDual.Cells[snappedCell].Centre);
                    }
                }

                if (hasAnchoredPoints) {
                    feature.EdgeData.AnchorResolution = newResolution;
                }

                if (_edgeFeatureObjects.TryGetValue(feature.ID, out EdgeFeatureObject efo))
                    efo.MarkDirty();

                anyChanged = true;
            }

            if (anyChanged) MarkDirty();
        }

        private static int FindNearestBoundaryCell(Double3 position, IReadOnlyList<int> boundaryCells, Dual dual) {
            if (boundaryCells == null || boundaryCells.Count == 0) {
                return dual.GetClosestCell(position).Index;
            }

            int nearest = boundaryCells[0];
            double bestDot = double.NegativeInfinity;
            for (int index = 0; index < boundaryCells.Count; index++) {
                int boundaryCell = boundaryCells[index];
                if (boundaryCell < 0 || boundaryCell >= dual.Cells.Length) {
                    continue;
                }

                double dot = Double3.Dot(position, dual.Cells[boundaryCell].Centre);
                if (dot > bestDot) {
                    bestDot = dot;
                    nearest = boundaryCell;
                }
            }

            return nearest;
        }
        #endregion

        #region Feature Updates
        private void UpdateActiveFeatures() {
            Timeline timeline = Timeline.Instance;
            if (timeline == null) return;

            HashSet<string> activeFeatureIDs = new();
            HashSet<string> activeEdgeFeatureIDs = new();

            // Process all features recursively
            foreach (Feature feature in _runtimeFeatures) {
                UpdateActiveFeaturesRecursive(feature, timeline, activeFeatureIDs, activeEdgeFeatureIDs);
            }

            List<string> inactiveIDs = _activeFeatureObjects.Keys.Where(id => !activeFeatureIDs.Contains(id)).ToList();
            foreach (string id in inactiveIDs) DestroyFeatureObject(id);

            List<string> inactiveEdgeIDs = _edgeFeatureObjects.Keys.Where(id => !activeEdgeFeatureIDs.Contains(id)).ToList();
            foreach (string id in inactiveEdgeIDs) DestroyEdgeFeatureObject(id);

            UpdateFeatureLayerScales();
        }

        private void UpdateActiveFeaturesRecursive(Feature feature, Timeline timeline, HashSet<string> activeFeatureIDs, HashSet<string> activeEdgeFeatureIDs) {
            if (timeline.IsFeatureActive(feature)) {
                // Only create GameObjects for geometry features
                if (feature.HasGeometry) {
                    activeFeatureIDs.Add(feature.ID);
                    if (!_activeFeatureObjects.ContainsKey(feature.ID)) CreateFeatureObject(feature);
                } else if (feature.IsEdgeFeature) {
                    activeEdgeFeatureIDs.Add(feature.ID);
                    if (!_edgeFeatureObjects.ContainsKey(feature.ID)) CreateEdgeFeatureObject(feature);
                }

                // Process children
                if (feature.Children != null) {
                    foreach (Feature child in feature.Children) {
                        UpdateActiveFeaturesRecursive(child, timeline, activeFeatureIDs, activeEdgeFeatureIDs);
                    }
                }
            }
        }

        private void CreateEdgeFeatureObject(Feature feature) {
            if (!feature.IsEdgeFeature) return;

            GameObject go = new($"EdgeFeature_{feature.ID}");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one;

            EdgeFeatureObject efo = go.AddComponent<EdgeFeatureObject>();
            efo.Initialize(feature.ID);

            _edgeFeatureObjects[feature.ID] = efo;
        }

        private void DestroyEdgeFeatureObject(string featureID) {
            if (_edgeFeatureObjects.TryGetValue(featureID, out EdgeFeatureObject efo)) {
                _edgeFeatureObjects.Remove(featureID);
                if (efo != null && efo.gameObject != null) {
                    DestroyImmediate(efo.gameObject);
                }
            }
        }

        public EdgeFeatureObject GetEdgeFeatureObject(string featureID) {
            return _edgeFeatureObjects.TryGetValue(featureID, out EdgeFeatureObject efo) ? efo : null;
        }

        private void CreateFeatureObject(Feature feature) {
            if (!feature.HasGeometry) return; // Only geometry features get GameObjects

            GameObject go = new();
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one;

            PlanetSettings planetSettings = PlanetSettings.GetInstance();

            FeatureObject featureObject = go.AddComponent<FeatureObject>();
            featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());

            _activeFeatureObjects[feature.ID] = go;
        }

        private void DestroyFeatureObject(string featureID) {
            GameObject go = null;

            if (_activeFeatureObjects.TryGetValue(featureID, out go)) {
                _activeFeatureObjects.Remove(featureID);
                if (go != null) DestroyImmediate(go);
            } else {
                FeatureObject[] featureObjects = GetComponentsInChildren<FeatureObject>();
                foreach (FeatureObject featureObject in featureObjects) {
                    if (featureObject.FeatureID == featureID) {
                        DestroyImmediate(featureObject.gameObject);
                        break;
                    }
                }
            }
        }

        private void UpdateAllKinematics(double currentTime) {
            foreach (KeyValuePair<string, GameObject> kvp in _activeFeatureObjects) {
                FeatureObject featureObject = kvp.Value?.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    featureObject.UpdateKinematics(currentTime);
                }
            }
        }

        /// <summary>
        ///     Updates feature layering from hierarchy precedence.
        ///     On the sphere, higher-precedence features get slightly larger scale to render on top.
        ///     In Mollweide, hierarchy precedence is remapped into a bounded negative Z offset inside the shared feature layer.
        /// </summary>
        public void UpdateFeatureLayerScales() {
            // Collect all geometry features in hierarchy-precedence order.
            List<FeatureLayerInfo> orderedFeatures = new();
            foreach (Feature root in _runtimeFeatures) {
                CollectFeaturesInOrder(root, orderedFeatures, 0);
            }

            int totalCount = orderedFeatures.Count;
            if (totalCount == 0) return;

            Visualization.VisualizationContext visualizationContext = Visualization.VisualizationService.GetCurrentContext();
            bool isMollweide = visualizationContext.IsMollweide;
            float maxPrecedenceOffset = 0f;

            if (isMollweide) {
                for (int i = 0; i < totalCount; i++) {
                    FeatureLayerInfo hierarchyEntry = orderedFeatures[i];
                    float hierarchyOffset = ((totalCount - i - 1) * LayerScaleStep) +
                        (hierarchyEntry.GeometryDepth * GeometryDepthLayerStep);
                    maxPrecedenceOffset = Mathf.Max(maxPrecedenceOffset, hierarchyOffset);
                }
            }

            for (int i = 0; i < totalCount; i++) {
                FeatureLayerInfo entry = orderedFeatures[i];
                if (!_activeFeatureObjects.TryGetValue(entry.Feature.ID, out GameObject go)) continue;
                if (go == null) continue;

                float precedenceOffset = ((totalCount - i - 1) * LayerScaleStep) +
                    (entry.GeometryDepth * GeometryDepthLayerStep);

                if (isMollweide) {
                    // Mollweide: use negative Z-position for layering (top layer = most negative Z, viewer-facing).
                    // Index 0 (top) → most negative Z, Index N-1 (bottom) → Z closest to 0
                    float maxHierarchyDepth = visualizationContext.MapLayerDepthStep * MollweideHierarchyDepthBudgetFraction;
                    float normalizedPrecedence = maxPrecedenceOffset > 0f
                        ? precedenceOffset / maxPrecedenceOffset
                        : 0f;
                    float z = -maxHierarchyDepth * normalizedPrecedence;
                    go.transform.localPosition = new Vector3(0, 0, z);
                    go.transform.localScale = Vector3.one;
                } else {
                    // Spherical: use scale for layering
                    // Index 0 (top) → largest scale, Index N-1 (bottom) → scale = 1.0
                    float scale = 1.0f + precedenceOffset;
                    go.transform.localScale = new Vector3(scale, scale, scale);
                    go.transform.localPosition = Vector3.zero;
                }
            }
        }

        /// <summary>
        ///     Gets all geometry features in layer order (topmost first).
        /// </summary>
        public List<Feature> GetFeaturesInLayerOrder() {
            List<Feature> result = new();
            foreach (Feature root in _runtimeFeatures) {
                CollectFeaturesInOrder(root, result, 0);
            }
            return result;
        }

        /// <summary>
        ///     Collects geometry features in post-order (children before parents) for layer ordering.
        ///     This ensures children render above their parents.
        /// </summary>
        private void CollectFeaturesInOrder(Feature feature, List<Feature> result, int geometryDepth) {
            // Collect children first (so they get earlier indices = larger scales = render on top)
            if (feature.Children != null) {
                int childGeometryDepth = feature.HasGeometry ? geometryDepth + 1 : geometryDepth;
                foreach (Feature child in feature.Children) {
                    CollectFeaturesInOrder(child, result, childGeometryDepth);
                }
            }

            // Then add the parent
            if (feature.HasGeometry) {
                result.Add(feature);
            }
        }

        private void CollectFeaturesInOrder(Feature feature, List<FeatureLayerInfo> result, int geometryDepth) {
            if (feature.Children != null) {
                int childGeometryDepth = feature.HasGeometry ? geometryDepth + 1 : geometryDepth;
                foreach (Feature child in feature.Children) {
                    CollectFeaturesInOrder(child, result, childGeometryDepth);
                }
            }

            if (feature.HasGeometry) {
                result.Add(new FeatureLayerInfo(feature, geometryDepth));
            }
        }

        private readonly struct FeatureLayerInfo {
            public FeatureLayerInfo(Feature feature, int geometryDepth) {
                Feature = feature;
                GeometryDepth = geometryDepth;
            }

            public Feature Feature { get; }
            public int GeometryDepth { get; }
        }

        /// <summary>
        ///     Adds a root feature.
        /// </summary>
        public void AddFeature(Feature feature) {
            if (feature == null) return;
            if (FindFeatureById(feature.ID) != null) {
                Debug.LogWarning($"Feature with ID {feature.ID} already exists.");
                return;
            }

            _runtimeFeatures.Add(feature);
            MarkDirty();
            UpdateActiveFeatures();
        }

        /// <summary>
        ///     Adds a child feature to a parent.
        /// </summary>
        public void AddChildFeature(Feature parent, Feature child) {
            if (parent == null || child == null) return;
            parent.AddChild(child);
            MarkDirty();
            UpdateActiveFeatures();
        }

        public void RemoveFeature(string featureID) {
            // Try root features first
            Feature feature = _runtimeFeatures.FirstOrDefault(f => f.ID == featureID);
            if (feature != null) {
                _runtimeFeatures.Remove(feature);
            } else {
                // Search in hierarchy and remove from parent
                Feature found = FindFeatureById(featureID);
                if (found != null) {
                    Feature parent = GetParent(found);
                    parent?.RemoveChild(featureID);
                }
            }

            DestroyFeatureObject(featureID);
            FeatureDataCache.Remove(featureID);
            MarkDirty();

            KinematicsVisualization kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null && kinematicsManager.CurrentPreviewFeature?.ID == featureID) {
                kinematicsManager.HidePreview();
            }

            OnFeatureRemoved?.Invoke(featureID);
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.FeatureAuthoringChanged);
        }

        public void RemoveFeature(Feature feature) {
            if (feature != null) RemoveFeature(feature.ID);
        }

        public List<Feature> GetFeaturesByType(FeatureType type) {
            List<Feature> result = new();
            foreach (Feature root in _runtimeFeatures) {
                CollectFeaturesByType(root, type, result);
            }
            return result;
        }

        private void CollectFeaturesByType(Feature feature, FeatureType type, List<Feature> result) {
            if (feature.Type == type) result.Add(feature);
            if (feature.Children == null) return;
            foreach (Feature child in feature.Children) {
                CollectFeaturesByType(child, type, result);
            }
        }

        public Feature GetFeature(string featureID) {
            return FindFeatureById(featureID);
        }

        public void ClearFeatures() {
            foreach (string id in _activeFeatureObjects.Keys.ToList()) DestroyFeatureObject(id);
            foreach (string id in _edgeFeatureObjects.Keys.ToList()) DestroyEdgeFeatureObject(id);

            _runtimeFeatures.Clear();
            FeatureDataCache.InvalidateAll();
            MarkDirty();

            KinematicsVisualization kinematicsManager = KinematicsVisualization.Instance;
            if (kinematicsManager != null) {
                kinematicsManager.HidePreview();
            }

            OnFeatureRemoved?.Invoke(null);
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.FeatureAuthoringChanged);
        }

        /// <summary>
        /// Rebuilds all active geometry feature visuals from the current shared visualization context.
        /// This is the manager-owned path for broad projection/meridian refreshes.
        /// </summary>
        public void RefreshAllFeatures() {
            PlanetSettings planetSettings = PlanetSettings.GetInstance();

            foreach (KeyValuePair<string, GameObject> kvp in _activeFeatureObjects) {
                FeatureObject featureObject = kvp.Value.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    Feature feature = FindFeatureById(kvp.Key);
                    if (feature != null) featureObject.Initialize(feature, planetSettings.GetResolution(), planetSettings.GetRadius());
                }
            }

            UpdateFeatureLayerScales();
        }

        /// <summary>
        /// Rebuilds one geometry feature visual without invalidating cached feature geometry.
        /// Use this after visualization-setting changes that keep the feature footprint intact.
        /// </summary>
        public void UpdateFeatureVisualization(string featureID) {
            Feature feature = FindFeatureById(featureID);
            if (feature == null || !feature.HasGeometry) return;

            if (_activeFeatureObjects.TryGetValue(featureID, out GameObject go)) {
                PlanetSettings planetSettings = PlanetSettings.GetInstance();
                FeatureObject featureObject = go.GetComponent<FeatureObject>();
                if (featureObject != null) {
                    featureObject.UpdateFeatureReference(feature);
                    featureObject.UpdateVisualization(planetSettings.GetResolution(), planetSettings.GetRadius());
                }
            } else {
                CreateFeatureObject(feature);
            }
        }

        /// <summary>
        /// Marks one feature dirty and refreshes its live visualization. This is the primary
        /// path after authoring changes that alter the feature data or cached border inputs.
        /// </summary>
        public void NotifyFeatureModified(string featureID) {
            MarkDirty();
            FeatureDataCache.MarkAllDirty(featureID);
            UpdateFeatureVisualization(featureID);
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.FeatureAuthoringChanged);

            if (_edgeFeatureObjects.TryGetValue(featureID, out EdgeFeatureObject efo)) {
                efo.MarkDirty();
            }
        }

        public static void SetHighlightedFeature(string featureID) {
            if (_highlightedFeatureID == featureID) {
                return;
            }

            string previousHighlightedFeatureID = _highlightedFeatureID;
            _highlightedFeatureID = featureID;

            if (_instance == null) {
                return;
            }

            if (!string.IsNullOrEmpty(previousHighlightedFeatureID) &&
                _instance._edgeFeatureObjects.TryGetValue(previousHighlightedFeatureID, out EdgeFeatureObject previousEdgeObject)) {
                previousEdgeObject.MarkDirty();
            }

            if (!string.IsNullOrEmpty(featureID) &&
                _instance._edgeFeatureObjects.TryGetValue(featureID, out EdgeFeatureObject highlightedEdgeObject)) {
                highlightedEdgeObject.MarkDirty();
            }
        }
        #endregion
    }
}
