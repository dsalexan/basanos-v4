using UnityEditor;
using UnityEngine;
using System.IO;
using Basanos.Runtime;
using Basanos.Runtime.Features;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for planet settings, timeline, and mesh generation.
    /// Consolidates planet configuration, geological timeline, and visualization controls.
    /// </summary>
    public class PlanetSettingsWindow : EditorWindow {
        #region Fields
        public const string PLANET_SETTINGS_PATH = "Assets/Settings/PlanetSettings.asset";
        public const string MESH_SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";
        public const string MESH_PATH = "Assets/Generated/Planet/Icosphere.asset";
        public const string MATERIAL_PATH = "Assets/Generated/Planet/DefaultPlanet.mat";

        PlanetSettings _planetSettings;
        PlanetMeshSettings _meshSettings;
        SerializedObject _serializedMeshSettings;
        SerializedObject _serializedPlanetSettings;
        bool _planetPropertiesFoldout = true;
        bool _meshGenerationFoldout = true;
        Mesh _generatedMesh;
        Vector2 _scrollPos;
        #endregion

        #region Menu
        [MenuItem("Tools/Planet/Planet Settings")]
        static void OpenWindow() {
            var window = GetWindow<PlanetSettingsWindow>("Planet Settings");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }
        #endregion

        #region Unity
        void OnEnable() {
            LoadOrCreateSettings();
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
        }

        void OnGUI() {
            if (_planetSettings == null || _meshSettings == null) {
                LoadOrCreateSettings();
                if (_planetSettings == null || _meshSettings == null) {
                    EditorGUILayout.HelpBox("Failed to load settings. Settings assets may have been deleted.", MessageType.Error);
                    if (GUILayout.Button("Recreate Settings Assets")) LoadOrCreateSettings();
                    return;
                }
            }

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Planet Settings", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            DrawPlanetPropertiesSection();
            DrawMeshGenerationSection();

            EditorGUILayout.EndScrollView();
        }
        #endregion

        #region GUI
        /// <summary>
        /// Draws the planet properties section (radius and timeline).
        /// </summary>
        void DrawPlanetPropertiesSection() {
            _planetPropertiesFoldout = EditorGUILayout.Foldout(_planetPropertiesFoldout, "Planet Properties", true, EditorStyles.foldoutHeader);
            if (!_planetPropertiesFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            _serializedPlanetSettings.Update();

            // Planet Radius
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedPlanetSettings.FindProperty("Radius"), new GUIContent("Planet Radius"));
            if (EditorGUI.EndChangeCheck()) {
                _serializedPlanetSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_planetSettings);
                AssetDatabase.SaveAssets();
                if (_meshSettings.AutoRegenerateMesh) RegenerateMesh();
            }

            EditorGUILayout.Space(5);

            // Timeline
            var timeline = Timeline.Instance;
            if (timeline == null) {
                EditorGUILayout.HelpBox("Timeline not found in scene. Features system requires Timeline.", MessageType.Info);
                if (GUILayout.Button("Create Timeline")) {
                    var go = new GameObject("Timeline");
                    go.AddComponent<Timeline>();
                    Undo.RegisterCreatedObjectUndo(go, "Create Timeline");
                }
            } else {
                EditorGUI.BeginChangeCheck();
                double newTime = EditorGUILayout.DoubleField("Timeline (Ma)", timeline.CurrentTime);
                if (EditorGUI.EndChangeCheck()) {
                    timeline.CurrentTime = newTime;
                    SceneView.RepaintAll();
                }
            }

            EditorGUILayout.Space(5);
            EditorGUI.indentLevel--;
        }

        /// <summary>
        /// Draws the mesh generation section.
        /// </summary>
        void DrawMeshGenerationSection() {
            _meshGenerationFoldout = EditorGUILayout.Foldout(_meshGenerationFoldout, "Mesh Generation", true, EditorStyles.foldoutHeader);
            if (!_meshGenerationFoldout) return;

            EditorGUI.indentLevel++;
            EditorGUILayout.Space(5);

            _serializedMeshSettings.Update();
            _serializedPlanetSettings.Update();

            bool settingsChanged = false;

            var gridModeProp = _serializedPlanetSettings.FindProperty("GridMode");
            var resolutionProp = _serializedPlanetSettings.FindProperty("Resolution");
            var planetMaterialProp = _serializedPlanetSettings.FindProperty("PlanetMaterial");
            var centralMeridianProp = _serializedPlanetSettings.FindProperty("CentralMeridianOffset");
            var displayProp = _serializedPlanetSettings.FindProperty("Display");

            // Visualization Mode
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(gridModeProp, new GUIContent("Visualization Mode"));
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Resolution
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(resolutionProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Material
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(planetMaterialProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Central Meridian Offset (only for Mollweide)
            if (gridModeProp.enumValueIndex == (int)PlanetMeshSettings.GridMode.Mollweide) {
                EditorGUILayout.HelpBox("Mollweide mode creates a 2D flat map projection.", MessageType.Info);
                
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(centralMeridianProp, new GUIContent("Central Meridian Offset"));
                if (EditorGUI.EndChangeCheck()) settingsChanged = true;
            }

            // Display Mode
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(displayProp);
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            EditorGUILayout.Space(5);

            // Auto-Regenerate Mesh
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("AutoRegenerateMesh"), new GUIContent("Auto-Regenerate Mesh"));
            if (EditorGUI.EndChangeCheck()) {
                _serializedMeshSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_meshSettings);
                AssetDatabase.SaveAssets();
            }

            // Apply changes and auto-regenerate if enabled
            if (settingsChanged) {
                _serializedPlanetSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_planetSettings);
                SyncMeshSettingsFromPlanet();
                AssetDatabase.SaveAssets();
                
                if (_meshSettings.AutoRegenerateMesh) RegenerateMesh();
            }

            EditorGUILayout.Space(5);

            // Manual Generate & Place button (only when auto-regenerate is off)
            if (!_meshSettings.AutoRegenerateMesh) {
                if (GUILayout.Button("Generate & Place Mesh", GUILayout.Height(30))) RegenerateMesh();
            }

            if (GUILayout.Button("Redraw Mesh (reapply colors)", GUILayout.Height(24))) RedrawMesh();

            EditorGUILayout.Space(5);

            // Info section
            if (_generatedMesh != null) {
                EditorGUILayout.HelpBox($"Generated mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles", MessageType.Info);
            }

            EditorGUI.indentLevel--;
        }
        #endregion

        #region Settings
        /// <summary>
        /// Loads existing settings or creates new assets if none exist.
        /// </summary>
        void LoadOrCreateSettings() {
            // Load or create PlanetSettings
            _planetSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(PLANET_SETTINGS_PATH);
            if (_planetSettings == null) {
                _planetSettings = CreateInstance<PlanetSettings>();
                EnsureDirectoryExists(PLANET_SETTINGS_PATH);
                AssetDatabase.CreateAsset(_planetSettings, PLANET_SETTINGS_PATH);
                AssetDatabase.SaveAssets();
                Debug.Log($"Created new PlanetSettings at {PLANET_SETTINGS_PATH}");
            }
            _serializedPlanetSettings = new SerializedObject(_planetSettings);

            // Load or create PlanetMeshSettings
            _meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(MESH_SETTINGS_PATH);
            if (_meshSettings == null) {
                _meshSettings = CreateInstance<PlanetMeshSettings>();
                _meshSettings.PlanetSettings = _planetSettings;
                EnsureDirectoryExists(MESH_SETTINGS_PATH);
                AssetDatabase.CreateAsset(_meshSettings, MESH_SETTINGS_PATH);
                AssetDatabase.SaveAssets();
                Debug.Log($"Created new PlanetMeshSettings at {MESH_SETTINGS_PATH}");
            }

            // Keep linkage and mirror core values for systems still reading PlanetMeshSettings.
            if (_meshSettings.PlanetSettings != _planetSettings) {
                _meshSettings.PlanetSettings = _planetSettings;
                EditorUtility.SetDirty(_meshSettings);
            }
            SyncMeshSettingsFromPlanet();

            _serializedMeshSettings = new SerializedObject(_meshSettings);
        }
        #endregion

        #region Mesh Generation
        /// <summary>
        /// Regenerates the mesh and places it in the scene.
        /// Combines GenerateIcosphere and PlacePlanetInScene functionality.
        /// </summary>
        void RegenerateMesh() {
            if (_meshSettings == null || _planetSettings == null) {
                Debug.LogError("Mesh or planet settings not loaded.");
                return;
            }

            SyncMeshSettingsFromPlanet();

            float radius = _planetSettings.GetRadius();
            int resolution = _planetSettings.GetResolution();
            var mode = _planetSettings.GetGridMode();
            float centralMeridianOffset = _planetSettings.GetCentralMeridianOffset();

            // Generate mesh based on grid mode
            int[] cellIndices = null;
            
            if (mode == PlanetMeshSettings.GridMode.Triangular)
                _generatedMesh = TriangularMeshBuilder.BuildTriangularMesh(radius, resolution);
            else if (mode == PlanetMeshSettings.GridMode.Hexagonal)
                _generatedMesh = HexagonalMeshBuilder.BuildHexagonalMesh(radius, resolution, out cellIndices);
            else if (mode == PlanetMeshSettings.GridMode.Mollweide)
                _generatedMesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(radius, resolution, centralMeridianOffset, out cellIndices);

            if (_generatedMesh == null) {
                Debug.LogError("Failed to generate mesh.");
                return;
            }

            // Save mesh
            EnsureDirectoryExists(MESH_PATH);
            var existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
            if (existingMesh != null) {
                existingMesh.Clear();
                EditorUtility.CopySerialized(_generatedMesh, existingMesh);
                DestroyImmediate(_generatedMesh);
                _generatedMesh = existingMesh;
            } else {
                AssetDatabase.CreateAsset(_generatedMesh, MESH_PATH);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string gridType = mode switch {
                PlanetMeshSettings.GridMode.Triangular => "triangular",
                PlanetMeshSettings.GridMode.Hexagonal => "hexagonal",
                PlanetMeshSettings.GridMode.Mollweide => "Mollweide projection",
                _ => "unknown"
            };
            Debug.Log($"Generated {gridType} mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles");

            // Place in scene
            PlacePlanetInScene(cellIndices);
            
            Repaint();
        }

        /// <summary>
        /// Rebuilds buffers and reapplies colors without forcing asset regeneration.
        /// </summary>
        void RedrawMesh() {
            if (_meshSettings == null || _planetSettings == null) {
                Debug.LogWarning("Mesh or planet settings not loaded.");
                return;
            }

            SyncMeshSettingsFromPlanet();

            _generatedMesh = BuildMesh(_planetSettings, _meshSettings, _generatedMesh, out int[] cellIndices);
            if (_generatedMesh != null) PlacePlanetInScene(cellIndices);
            SceneView.RepaintAll();
        }

        /// <summary>
        /// Creates or updates the Planet GameObject in the current scene.
        /// </summary>
        void PlacePlanetInScene(int[] cellIndices) {
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);

            ApplyMeshToScene(_generatedMesh, _planetSettings, _meshSettings, cellIndices);
        }

        /// <summary>
        /// Gets or creates the default URP/Lit material.
        /// </summary>
        public static Material GetOrCreateDefaultMaterial() {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
            if (mat != null) return mat;

            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = "DefaultPlanet";
            EnsureDirectoryExists(MATERIAL_PATH);
            AssetDatabase.CreateAsset(mat, MATERIAL_PATH);
            AssetDatabase.SaveAssets();
            Debug.Log($"Created default material at {MATERIAL_PATH}");
            return mat;
        }
        #endregion

        #region Helpers
        /// <summary>
        /// Mirrors PlanetSettings values into PlanetMeshSettings for legacy consumers.
        /// </summary>
        void SyncMeshSettingsFromPlanet() {
            if (_meshSettings == null || _planetSettings == null) return;

            _meshSettings.PlanetSettings = _planetSettings;
            _meshSettings.Mode = _planetSettings.GridMode;
            _meshSettings.Resolution = _planetSettings.Resolution;
            _meshSettings.CentralMeridianOffset = _planetSettings.CentralMeridianOffset;
            _meshSettings.PlanetMaterial = _planetSettings.PlanetMaterial;
            _meshSettings.Display = _planetSettings.Display;

            EditorUtility.SetDirty(_meshSettings);
        }

        /// <summary>
        /// Ensures the directory for the given asset path exists.
        /// </summary>
        static void EnsureDirectoryExists(string assetPath) {
            var directory = Path.GetDirectoryName(assetPath);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
        }

        /// <summary>
        /// Builds a mesh for the given settings without touching assets on disk.
        /// </summary>
        public static Mesh BuildMesh(PlanetSettings planetSettings, PlanetMeshSettings meshSettings, Mesh fallbackMesh, out int[] cellIndices) {
            cellIndices = null;

            float radius = planetSettings.GetRadius();
            int resolution = planetSettings.GetResolution();
            var mode = planetSettings.GetGridMode();
            float centralMeridianOffset = planetSettings.GetCentralMeridianOffset();

            Mesh mesh = fallbackMesh != null ? fallbackMesh : AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);

            if (mode == PlanetMeshSettings.GridMode.Triangular)
                mesh = TriangularMeshBuilder.BuildTriangularMesh(radius, resolution);
            else if (mode == PlanetMeshSettings.GridMode.Hexagonal)
                mesh = HexagonalMeshBuilder.BuildHexagonalMesh(radius, resolution, out cellIndices);
            else if (mode == PlanetMeshSettings.GridMode.Mollweide)
                mesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(radius, resolution, centralMeridianOffset, out cellIndices);

            return mesh;
        }

        /// <summary>
        /// Applies the mesh and reuploads colors to the scene's Planet renderer.
        /// </summary>
        public static void ApplyMeshToScene(Mesh mesh, PlanetSettings planetSettings, PlanetMeshSettings meshSettings, int[] cellIndices) {
            if (mesh == null || planetSettings == null || meshSettings == null) {
                Debug.LogWarning("Redraw failed: mesh or settings unavailable.");
                return;
            }

            var planetGO = GameObject.Find("Planet");
            if (planetGO == null) {
                planetGO = new GameObject("Planet");
                Undo.RegisterCreatedObjectUndo(planetGO, "Create Planet");
            }

            var renderer = planetGO.GetComponent<PlanetRenderer>();
            if (renderer == null) {
                renderer = planetGO.AddComponent<PlanetRenderer>();
                Undo.RegisterCreatedObjectUndo(renderer, "Add PlanetRenderer");
            }

            Material material = planetSettings.PlanetMaterial;
            if (material == null) material = GetOrCreateDefaultMaterial();

            renderer.ApplyMesh(mesh, material, cellIndices);

            Color[] cellColors = renderer.ComputeCellsColors(meshSettings.Resolution, null);
            renderer.UpdateCellColors(cellColors);

            Selection.activeGameObject = planetGO;

            Debug.Log($"Placed Planet in scene with mesh '{mesh.name}'.");
        }
        #endregion
    }

    #region Reload Hooks
    [InitializeOnLoad]
    static class PlanetMeshAutoRedraw {
        static PlanetMeshAutoRedraw() => EditorApplication.delayCall += Redraw;

        /// <summary>
        /// Schedules a redraw on the next editor update (and one frame later) to run after saves complete.
        /// </summary>
        public static void RedrawDeferred() => EditorApplication.delayCall += () => EditorApplication.delayCall += Redraw;

        public static void Redraw() {
            Debug.Log("Reloading assets...");

            var planetSettings = AssetDatabase.LoadAssetAtPath<PlanetSettings>(PlanetSettingsWindow.PLANET_SETTINGS_PATH);
            var meshSettings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(PlanetSettingsWindow.MESH_SETTINGS_PATH);
            if (planetSettings == null || meshSettings == null) return;

            int[] cellIndices;
            var mesh = PlanetSettingsWindow.BuildMesh(planetSettings, meshSettings, AssetDatabase.LoadAssetAtPath<Mesh>(PlanetSettingsWindow.MESH_PATH), out cellIndices);
            if (mesh == null) return;

            PlanetSettingsWindow.ApplyMeshToScene(mesh, planetSettings, meshSettings, cellIndices);
            SceneView.RepaintAll();
        }
    }

    class PlanetMeshAutoRedrawSaveHook : AssetModificationProcessor {
        static string[] OnWillSaveAssets(string[] paths) {
            Debug.Log("[OnWillSaveAssets]");

            PlanetMeshAutoRedraw.RedrawDeferred();
            return paths;
        }
    }
    #endregion
}

