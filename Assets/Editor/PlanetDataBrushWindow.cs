using System;
using System.Collections.Generic;
using Basanos.Interaction.Runtime;
using Basanos.Runtime;
using Basanos.Runtime.Planet;
using Basanos.Runtime.Planet.Coloring;
using Basanos.Topology.Runtime.DualSubdividedIcosahedron;
using Basanos.Runtime.Planet.Generation;
using UnityEditor;
using UnityEngine;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for interactively painting MaterialData properties onto planet cells.
    /// Activates the PaintBrush interaction mode and applies paint on each brush stroke.
    /// </summary>
    public class PlanetDataBrushWindow : EditorWindow {
        
        #region State

        private const string SESSION_KEY_PREFIX = "PlanetDataBrushWindow_";

        // --- Persisted in SessionState ---
        private int _selectedPropertyIndex = 0;       // Index into PaintableProperties list
        private float _paintFloatValue = 0f;           // Value for float properties
        private int _paintEnumValue = 0;               // Value for enum properties
        private float _blendStrength = 1f;             // 0 = no change, 1 = full overwrite
        private bool _brushFoldout = true;
        private bool _storeFoldout = true;
        private Vector2 _scrollPos;
        private bool _hasUncommittedChanges = false;   // survives domain reload for UI warning

        // --- Runtime only (not persisted) ---
        private InteractionController _controller;
        private PlanetDataStore _dataStore;
        private PlanetSettings _planetSettings;
        private bool _isActive;                        // True when in PaintBrush mode
        private int _totalCellsPaintedInSession;       // For status display
        private bool _strokeInProgress;

        // --- Session snapshot (lost on domain reload) ---
        /// <summary>
        /// Stores the original MaterialData for each cell that has been painted this session.
        /// Key: cell index at _snapshotResolution. Value: data BEFORE any paint in this session.
        /// </summary>
        private readonly Dictionary<int, MaterialData> _originalData = new();

        /// <summary>
        /// The queryResolution at which originals were captured.
        /// -1 means no snapshot is active.
        /// </summary>
        private int _snapshotResolution = -1;

        #endregion

        #region Paintable Properties

        private enum PropertyKind { Float, Enum }

        private struct PaintableProperty {
            public string DisplayName;
            public PropertyKind Kind;
            public float MinValue;    // For float: display range in UI
            public float MaxValue;
            public string[] EnumNames;  // For enum: option names
            public int EnumCount;
        }

        /// <summary>
        /// All MaterialData fields that can be painted. Index must match _selectedPropertyIndex.
        /// Computed properties (LithosphereThickness, Mobility, CompressYieldThreshold) are excluded
        /// since they derive from other fields and cannot be set directly.
        /// The debug Color field is also excluded (not a geological parameter).
        /// </summary>
        private static readonly PaintableProperty[] PaintableProperties = new PaintableProperty[] {
            // Float properties
            new() { DisplayName = "Temperature (°C)",        Kind = PropertyKind.Float, MinValue = 200f,  MaxValue = 1000f },
            new() { DisplayName = "Hydration (ppm H₂O)",     Kind = PropertyKind.Float, MinValue = 0f,    MaxValue = 600f  },
            new() { DisplayName = "Geothermal Gradient (°C/km)", Kind = PropertyKind.Float, MinValue = 10f, MaxValue = 40f },
            new() { DisplayName = "Pore Pressure Ratio",     Kind = PropertyKind.Float, MinValue = 0f,    MaxValue = 0.95f },
            new() { DisplayName = "Tensile Strength (MPa)",  Kind = PropertyKind.Float, MinValue = 0f,    MaxValue = 15f   },
            new() { DisplayName = "Cohesion (MPa)",          Kind = PropertyKind.Float, MinValue = 0f,    MaxValue = 30f   },
            new() { DisplayName = "Friction Coefficient",    Kind = PropertyKind.Float, MinValue = 0.2f,  MaxValue = 0.9f  },
            new() { DisplayName = "Sediment Thickness (0–1)",Kind = PropertyKind.Float, MinValue = 0f,    MaxValue = 1f    },
            new() { DisplayName = "Normal Stiffness (Pa/m)", Kind = PropertyKind.Float, MinValue = 1e7f,  MaxValue = 1e8f  },
            new() { DisplayName = "Tangential Stiffness (Pa/m)", Kind = PropertyKind.Float, MinValue = 1e7f, MaxValue = 1e8f },
            new() { DisplayName = "Crust Thickness (km)",    Kind = PropertyKind.Float, MinValue = 5f,    MaxValue = 75f   },
            new() { DisplayName = "Rigid Upper Mantle (km)", Kind = PropertyKind.Float, MinValue = 0f,    MaxValue = 250f  },
            new() { DisplayName = "Ocean Age (dist; -1=N/A)",Kind = PropertyKind.Float, MinValue = -1f,   MaxValue = 200f  },
            // Enum properties — blend strength is ignored (always overwrite)
            new() { DisplayName = "Crustal Basement",        Kind = PropertyKind.Enum, EnumNames = new[]{"Oceanic","Continental"}, EnumCount = 2 },
            new() { DisplayName = "Continental Kind",        Kind = PropertyKind.Enum, EnumNames = new[]{"Generic","Craton","Orogen"}, EnumCount = 3 },
        };

        private static string[] PaintablePropertyNames;  // Cached display names array for popup

        #endregion

        [MenuItem("Tools/Planet/Planet Data Brush")]
        static void OpenWindow() {
            var window = GetWindow<PlanetDataBrushWindow>("Planet Data Brush");
            window.minSize = new Vector2(300, 450);
            window.Show();
        }

        private void OnEnable() {
            LoadState();
            if (PaintablePropertyNames == null || PaintablePropertyNames.Length != PaintableProperties.Length)
                PaintablePropertyNames = Array.ConvertAll(PaintableProperties, p => p.DisplayName);

            // Subscribe to editor update for re-finding the controller after domain reload
            EditorApplication.update += EnsureController;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;

            EnsureController();
            TryLoadDataStore();
        }

        private void OnDisable() {
            SaveState();
            Deactivate();

            if (_originalData.Count > 0)
                Debug.Log($"[PlanetDataBrushWindow] Window closed with {_originalData.Count} uncommitted cell(s). " +
                          "Changes are saved to the PlanetDataStore asset. Reopen the window to ROLLBACK or COMMIT.");

            EditorApplication.update -= EnsureController;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;

            UnsubscribeController();
        }

        private void OnDestroy() {
            Deactivate();
            UnsubscribeController();
        }

        private void OnBeforeAssemblyReload() {
            SaveState();
            Deactivate();
            UnsubscribeController();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state) {
            if (state == PlayModeStateChange.ExitingEditMode)
                Deactivate();  // don't remain in PaintBrush mode during play mode
            if (state == PlayModeStateChange.EnteredEditMode) {
                EnsureController();
                TryLoadDataStore();
            }
        }

        private void SaveState() {
            SessionState.SetInt(SESSION_KEY_PREFIX + "PropertyIndex", _selectedPropertyIndex);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "FloatValue", _paintFloatValue);
            SessionState.SetInt(SESSION_KEY_PREFIX + "EnumValue", _paintEnumValue);
            SessionState.SetFloat(SESSION_KEY_PREFIX + "BlendStrength", _blendStrength);
            SessionState.SetBool(SESSION_KEY_PREFIX + "BrushFoldout", _brushFoldout);
            SessionState.SetBool(SESSION_KEY_PREFIX + "StoreFoldout", _storeFoldout);
            SessionState.SetBool(SESSION_KEY_PREFIX + "HasUncommittedChanges", _hasUncommittedChanges);
        }

        private void LoadState() {
            _selectedPropertyIndex = SessionState.GetInt(SESSION_KEY_PREFIX + "PropertyIndex", 0);
            _paintFloatValue = SessionState.GetFloat(SESSION_KEY_PREFIX + "FloatValue", 0f);
            _paintEnumValue = SessionState.GetInt(SESSION_KEY_PREFIX + "EnumValue", 0);
            _blendStrength = SessionState.GetFloat(SESSION_KEY_PREFIX + "BlendStrength", 1f);
            _brushFoldout = SessionState.GetBool(SESSION_KEY_PREFIX + "BrushFoldout", true);
            _storeFoldout = SessionState.GetBool(SESSION_KEY_PREFIX + "StoreFoldout", true);
            _hasUncommittedChanges = SessionState.GetBool(SESSION_KEY_PREFIX + "HasUncommittedChanges", false);
        }

        #region Controller Wiring

        private void EnsureController() {
            if (_controller != null) return;

            _controller = UnityEngine.Object.FindFirstObjectByType<InteractionController>();
            if (_controller == null) return;

            SubscribeController();
            Repaint();
        }

        private void SubscribeController() {
            if (_controller == null) return;
            _controller.OnPaintBrushApplied += OnPaintBrushApplied;
            _controller.OnEraseBrushApplied += OnEraseBrushApplied;
            _controller.OnModeEntered += OnModeEntered;
            _controller.OnModeExited += OnModeExited;
        }

        private void UnsubscribeController() {
            if (_controller == null) return;
            _controller.OnPaintBrushApplied -= OnPaintBrushApplied;
            _controller.OnEraseBrushApplied -= OnEraseBrushApplied;
            _controller.OnModeEntered -= OnModeEntered;
            _controller.OnModeExited -= OnModeExited;
            _controller = null;
        }

        private void OnModeEntered(InteractionController.InteractionMode mode) {
            _isActive = (mode == InteractionController.InteractionMode.PaintBrush);
            Repaint();
        }

        private void OnModeExited(InteractionController.InteractionMode mode) {
            if (mode == InteractionController.InteractionMode.PaintBrush)
                _isActive = false;
            Repaint();
        }

        #endregion

        #region Data Store

        private void TryLoadDataStore() {
            if (_dataStore != null) return;

            // Try to load the default store path (same as PlanetSettingsWindow.PLANET_DATA_PATH)
            _dataStore = AssetDatabase.LoadAssetAtPath<PlanetDataStore>(PlanetSettingsWindow.PLANET_DATA_PATH);

            // If it's loaded, ensure the provider is initialized
            if (_dataStore != null && _dataStore.HasData) {
                PlanetDataProvider.Instance.SetGlobalStore(_dataStore);
            }

            // Load planet settings
            _planetSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(PlanetSettingsWindow.PLANET_SETTINGS_PATH);
        }

        #endregion

        private void Activate() {
            if (_controller == null) {
                Debug.LogWarning("PlanetDataBrushWindow: No InteractionController found in scene.");
                return;
            }
            _controller.SetMode(InteractionController.InteractionMode.PaintBrush);
            _isActive = true;
            _totalCellsPaintedInSession = 0;
            Repaint();
        }

        private void Deactivate() {
            if (_controller != null && _controller.Mode == InteractionController.InteractionMode.PaintBrush)
                _controller.ExitCaptureMode();  // returns to RegionSelection
            _isActive = false;
            Repaint();
        }

        private void OnPaintBrushApplied(HashSet<int> cells) {
            if (!_isActive) return;
            if (_dataStore == null || !_dataStore.HasData) return;
            if (cells == null || cells.Count == 0) return;

            // Begin stroke: record undo once per drag-start, not per cell-update
            if (!_strokeInProgress) {
                Undo.RecordObject(_dataStore, "Paint Planet Data");
                _strokeInProgress = true;
                EditorApplication.delayCall += ResetStrokeFlag;
            }

            int queryResolution = _planetSettings != null
                ? _planetSettings.GetResolution()
                : _dataStore.DataResolution;

            // Guard: if resolution changed since snapshot was taken, auto-commit existing snapshot
            if (_snapshotResolution != -1 && queryResolution != _snapshotResolution) {
                Debug.LogWarning("[PlanetDataBrushWindow] Planet resolution changed mid-session. " +
                                 "Auto-committing snapshot — ROLLBACK is no longer available for previously painted cells.");
                CommitSnapshot();
            }

            // Set snapshot resolution on first paint of session
            if (_snapshotResolution == -1)
                _snapshotResolution = queryResolution;

            int cellsApplied = 0;
            foreach (int cellIndex in cells) {
                MaterialData current;
                try {
                    current = _dataStore.GetDataAtResolution(cellIndex, queryResolution);
                } catch (ArgumentException) {
                    continue; // cell not in store
                }

                // Capture original BEFORE first paint (snapshot)
                if (!_originalData.ContainsKey(cellIndex))
                    _originalData[cellIndex] = current;

                MaterialData painted = ApplyPaintOperation(current);
                _dataStore.SetDataAtResolution(cellIndex, queryResolution, painted);
                cellsApplied++;
            }

            if (cellsApplied > 0) {
                _totalCellsPaintedInSession += cellsApplied;
                _hasUncommittedChanges = _originalData.Count > 0;
                EditorUtility.SetDirty(_dataStore);
                PlanetDataProvider.Instance.SetGlobalStore(_dataStore);
                TriggerRedraw();
                Repaint();
            }
        }

        private void ResetStrokeFlag() {
            _strokeInProgress = false;
        }

        /// <summary>
        /// Restores cells to their original pre-session state when RMB is held over them.
        /// Only restores cells that have a snapshot in _originalData.
        /// </summary>
        private void OnEraseBrushApplied(HashSet<int> cells) {
            if (!_isActive) return;
            if (_dataStore == null || !_dataStore.HasData) return;
            if (cells == null || cells.Count == 0) return;
            if (_originalData.Count == 0) return;  // nothing to erase

            int cellsRestored = 0;
            foreach (int cellIndex in cells) {
                if (!_originalData.TryGetValue(cellIndex, out MaterialData original)) continue;

                try {
                    _dataStore.SetDataAtResolution(cellIndex, _snapshotResolution, original);
                    // Remove from snapshot — cell is back to original, no longer tracked
                    _originalData.Remove(cellIndex);
                    cellsRestored++;
                } catch (ArgumentException) {
                    // cell not in store; skip
                }
            }

            if (cellsRestored > 0) {
                _hasUncommittedChanges = _originalData.Count > 0;
                if (_originalData.Count == 0) _snapshotResolution = -1;
                EditorUtility.SetDirty(_dataStore);
                PlanetDataProvider.Instance.SetGlobalStore(_dataStore);
                TriggerRedraw();
                Repaint();
            }
        }

        /// <summary>
        /// Commits all painted changes: clears the snapshot, making the current state the new baseline.
        /// Repopulates material data for modified cells to ensure consistent geological properties.
        /// Does NOT save to disk — the asset is already dirty from individual paint operations.
        /// </summary>
        private void CommitSnapshot() {
            if (_dataStore != null && _dataStore.HasData && _snapshotResolution >= 0 && _originalData.Count > 0) {
                var dual = Builder.GetOrBuild(_snapshotResolution);
                uint seed = SupercontinentGeneratorV2Config.Default.Seed;
                foreach (var kvp in _originalData) {
                    int cellIndex = kvp.Key;
                    try {
                        MaterialData currentData = _dataStore.GetDataAtResolution(cellIndex, _snapshotResolution);
                        bool isLand = currentData.CrustalBasement == CrustalBasementType.Continental;
                        bool isCraton = currentData.ContinentalKind == ContinentalKind.Craton;
                        
                        MaterialData repopulated = SupercontinentGeneratorV2Generator.PopulateMaterialData(isLand, isCraton, cellIndex, dual, seed);
                        repopulated.Color = currentData.Color;
                        
                        _dataStore.SetDataAtResolution(cellIndex, _snapshotResolution, repopulated);
                    } catch (ArgumentException) {
                        // cell not in store; skip
                    }
                }
                EditorUtility.SetDirty(_dataStore);
                PlanetDataProvider.Instance.SetGlobalStore(_dataStore);
                TriggerRedraw();
            }

            _originalData.Clear();
            _snapshotResolution = -1;
            _hasUncommittedChanges = false;
            SaveState();
            Repaint();
        }

        /// <summary>
        /// Rolls back all painted changes: restores all snapshotted cells to their original values.
        /// Then calls CommitSnapshot() to clear the snapshot.
        /// </summary>
        private void RollbackSnapshot() {
            if (_originalData.Count == 0) {
                CommitSnapshot();
                return;
            }

            Undo.RecordObject(_dataStore, "Rollback Paint Planet Data");

            foreach (var kvp in _originalData) {
                int cellIndex = kvp.Key;
                MaterialData original = kvp.Value;
                try {
                    _dataStore.SetDataAtResolution(cellIndex, _snapshotResolution, original);
                } catch (ArgumentException) {
                    // cell not in store; skip
                }
            }

            EditorUtility.SetDirty(_dataStore);
            PlanetDataProvider.Instance.SetGlobalStore(_dataStore);
            TriggerRedraw();

            CommitSnapshot();
        }

        private MaterialData ApplyPaintOperation(MaterialData current) {
            var prop = PaintableProperties[_selectedPropertyIndex];

            if (prop.Kind == PropertyKind.Enum) {
                // Enum fields always overwrite — blend strength ignored
                return ApplyEnumPaint(current, _selectedPropertyIndex, _paintEnumValue);
            }

            // Float field: lerp between current and target by blend strength
            float target = _paintFloatValue;
            float strength = _blendStrength;
            return ApplyFloatPaint(current, _selectedPropertyIndex, target, strength);
        }

        private static MaterialData ApplyFloatPaint(MaterialData d, int propIdx, float target, float strength) {
            // Property index must match the order in PaintableProperties (indices 0-12)
            switch (propIdx) {
                case 0:  d.Temperature             = Mathf.Lerp(d.Temperature,             target, strength); break;
                case 1:  d.Hydration               = Mathf.Lerp(d.Hydration,               target, strength); break;
                case 2:  d.GeothermalGradient      = Mathf.Lerp(d.GeothermalGradient,      target, strength); break;
                case 3:  d.PorePressureRatio       = Mathf.Lerp(d.PorePressureRatio,       target, strength); break;
                case 4:  d.OpeningTensileStrength  = Mathf.Lerp(d.OpeningTensileStrength,  target, strength); break;
                case 5:  d.Cohesion                = Mathf.Lerp(d.Cohesion,                target, strength); break;
                case 6:  d.FrictionCoefficient     = Mathf.Lerp(d.FrictionCoefficient,     target, strength); break;
                case 7:  d.SedimentThickness       = Mathf.Lerp(d.SedimentThickness,       target, strength); break;
                case 8:  d.NormalStiffness         = Mathf.Lerp(d.NormalStiffness,         target, strength); break;
                case 9:  d.TangentialStiffness     = Mathf.Lerp(d.TangentialStiffness,     target, strength); break;
                case 10: d.CrustThickness          = Mathf.Lerp(d.CrustThickness,          target, strength); break;
                case 11: d.RigidUpperMantleThickness = Mathf.Lerp(d.RigidUpperMantleThickness, target, strength); break;
                case 12: d.OceanAge                = Mathf.Lerp(d.OceanAge,                target, strength); break;
            }
            return d;
        }

        private static MaterialData ApplyEnumPaint(MaterialData d, int propIdx, int enumValue) {
            switch (propIdx) {
                case 13: d.CrustalBasement  = (CrustalBasementType)enumValue;  break;
                case 14: d.ContinentalKind  = (ContinentalKind)enumValue;      break;
            }
            return d;
        }

        private void TriggerRedraw() {
            GridColorRefreshService.RequestRefresh(GridColorRefreshReason.PlanetDataChanged);
        }

        private void OnGUI() {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);
            EditorGUILayout.Space(8);

            DrawStatusSection();
            EditorGUILayout.Space(5);
            DrawStoreSection();
            EditorGUILayout.Space(5);
            DrawBrushConfigSection();

            EditorGUILayout.EndScrollView();
        }

        private void DrawStatusSection() {
            EditorGUILayout.LabelField("Planet Data Brush", EditorStyles.boldLabel);
            EditorGUILayout.Space(3);

            if (_controller == null) {
                EditorGUILayout.HelpBox(
                    "No InteractionController found in scene.\nAdd an InteractionManager + InteractionController to the scene.",
                    MessageType.Warning);
                return;
            }

            // Active / Inactive indicator
            var statusColor = _isActive ? new Color(0.4f, 0.9f, 0.4f) : new Color(0.9f, 0.5f, 0.5f);
            var prevColor = GUI.backgroundColor;
            GUI.backgroundColor = statusColor;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUI.backgroundColor = prevColor;

            string statusLabel = _isActive
                ? "ACTIVE — LMB paints  |  RMB erases"
                : "Inactive";
            EditorGUILayout.LabelField($"Status: {statusLabel}", EditorStyles.boldLabel);

            if (_isActive)
                EditorGUILayout.LabelField($"Cells painted this session: {_totalCellsPaintedInSession}");

            EditorGUILayout.EndVertical();

            // Uncommitted changes indicator
            bool snapshotLost = _hasUncommittedChanges && _originalData.Count == 0;
            bool hasSnapshot = _originalData.Count > 0;

            if (snapshotLost) {
                EditorGUILayout.HelpBox(
                    "Uncommitted changes exist from before a domain reload. " +
                    "The undo snapshot was lost — ROLLBACK is unavailable. " +
                    "Use Ctrl+Z to undo individual strokes, or click COMMIT to accept the current state.",
                    MessageType.Warning);

                if (GUILayout.Button("COMMIT  (accept current state)", GUILayout.Height(24)))
                    CommitSnapshot();

            } else if (hasSnapshot) {
                EditorGUILayout.Space(4);

                // Show snapshot stats
                var uncommittedColor = new Color(1f, 0.85f, 0.4f);
                GUI.backgroundColor = uncommittedColor;
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUI.backgroundColor = prevColor;
                EditorGUILayout.LabelField(
                    $"Uncommitted: {_originalData.Count} cell(s) tracked (R{_snapshotResolution})",
                    EditorStyles.miniLabel);
                EditorGUILayout.EndVertical();

                EditorGUILayout.Space(2);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("COMMIT", GUILayout.Height(26)))
                    CommitSnapshot();
                if (GUILayout.Button("ROLLBACK", GUILayout.Height(26)))
                    RollbackSnapshot();
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(3);

            if (!_isActive) {
                bool canActivate = _dataStore != null && _dataStore.HasData && _controller != null;
                EditorGUI.BeginDisabledGroup(!canActivate);
                if (GUILayout.Button("Activate Brush", GUILayout.Height(28))) Activate();
                EditorGUI.EndDisabledGroup();
                if (!canActivate)
                    EditorGUILayout.HelpBox("Load a PlanetDataStore with data before activating.", MessageType.Info);
            } else {
                if (GUILayout.Button("Deactivate Brush", GUILayout.Height(28))) Deactivate();
            }
        }

        private void DrawStoreSection() {
            _storeFoldout = EditorGUILayout.Foldout(_storeFoldout, "Data Store", true, EditorStyles.foldoutHeader);
            if (!_storeFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUI.BeginChangeCheck();
            _dataStore = (PlanetDataStore)EditorGUILayout.ObjectField("Data Store", _dataStore, typeof(PlanetDataStore), false);
            if (EditorGUI.EndChangeCheck() && _dataStore != null && _dataStore.HasData) {
                PlanetDataProvider.Instance.SetGlobalStore(_dataStore);
            }

            if (_dataStore != null) {
                EditorGUILayout.LabelField($"Resolution: {_dataStore.DataResolution}  |  Cells: {_dataStore.CellCount}");
                if (_planetSettings != null && _planetSettings.GetResolution() != _dataStore.DataResolution) {
                    EditorGUILayout.HelpBox(
                        $"Resolution mismatch: Planet is at R{_planetSettings.GetResolution()}, data is at R{_dataStore.DataResolution}. " +
                        "Painting will use ResolutionSampler to map cell indices — this is valid but may look blocky.",
                        MessageType.Warning);
                }
            } else {
                EditorGUILayout.HelpBox("No data store assigned. Open Tools > Planet > Planet Settings to load one.", MessageType.Info);
            }

            EditorGUI.indentLevel--;
        }

        private void DrawBrushConfigSection() {
            _brushFoldout = EditorGUILayout.Foldout(_brushFoldout, "Brush Configuration", true, EditorStyles.foldoutHeader);
            if (!_brushFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(3);

            // Property selector
            EditorGUI.BeginChangeCheck();
            _selectedPropertyIndex = EditorGUILayout.Popup("Property", _selectedPropertyIndex, PaintablePropertyNames);
            if (EditorGUI.EndChangeCheck()) SaveState();

            var prop = PaintableProperties[_selectedPropertyIndex];
            EditorGUILayout.Space(3);

            // Value field — type depends on property kind
            if (prop.Kind == PropertyKind.Float) {
                EditorGUI.BeginChangeCheck();
                _paintFloatValue = EditorGUILayout.Slider(
                    new GUIContent("Paint Value", $"Range: {prop.MinValue} – {prop.MaxValue}"),
                    _paintFloatValue, prop.MinValue, prop.MaxValue);
                if (EditorGUI.EndChangeCheck()) SaveState();

                // Blend strength (only meaningful for float fields)
                EditorGUI.BeginChangeCheck();
                _blendStrength = EditorGUILayout.Slider(
                    new GUIContent("Blend Strength", "0 = no change, 1 = full overwrite. Lerps existing value toward paint value."),
                    _blendStrength, 0f, 1f);
                if (EditorGUI.EndChangeCheck()) SaveState();
            } else {
                // Enum selector
                EditorGUI.BeginChangeCheck();
                _paintEnumValue = EditorGUILayout.Popup(
                    new GUIContent("Paint Value", "Enum fields always overwrite — blend strength does not apply."),
                    _paintEnumValue, prop.EnumNames);
                if (EditorGUI.EndChangeCheck()) SaveState();

                EditorGUILayout.HelpBox("Enum fields always overwrite (blend strength not applicable).", MessageType.None);
            }

            EditorGUILayout.Space(5);

            // Quick-reference: current cell value under brush
            DrawBrushPreviewValue();

            EditorGUI.indentLevel--;
        }

        private void DrawBrushPreviewValue() {
            if (_controller == null || _dataStore == null || !_dataStore.HasData) return;
            if (_controller.SelectedAnchorCell < 0) return;

            try {
                int queryRes = _planetSettings != null ? _planetSettings.GetResolution() : _dataStore.DataResolution;
                var data = _dataStore.GetDataAtResolution(_controller.SelectedAnchorCell, queryRes);
                var prop = PaintableProperties[_selectedPropertyIndex];
                string currentValStr = prop.Kind == PropertyKind.Float
                    ? GetFloatFieldValue(data, _selectedPropertyIndex).ToString("F3")
                    : GetEnumFieldValue(data, _selectedPropertyIndex).ToString();
                EditorGUILayout.LabelField($"Current value at anchor cell:", currentValStr, EditorStyles.miniLabel);
            } catch {
                // No data for anchor cell — don't show
            }
        }

        private static float GetFloatFieldValue(MaterialData d, int propIdx) {
            return propIdx switch {
                0 => d.Temperature,
                1 => d.Hydration,
                2 => d.GeothermalGradient,
                3 => d.PorePressureRatio,
                4 => d.OpeningTensileStrength,
                5 => d.Cohesion,
                6 => d.FrictionCoefficient,
                7 => d.SedimentThickness,
                8 => d.NormalStiffness,
                9 => d.TangentialStiffness,
                10 => d.CrustThickness,
                11 => d.RigidUpperMantleThickness,
                12 => d.OceanAge,
                _ => 0f
            };
        }

        private static int GetEnumFieldValue(MaterialData d, int propIdx) {
            return propIdx switch {
                13 => (int)d.CrustalBasement,
                14 => (int)d.ContinentalKind,
                _ => 0
            };
        }
    }
}
