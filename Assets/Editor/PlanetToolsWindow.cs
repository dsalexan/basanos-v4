using UnityEditor;
using UnityEngine;
using System.IO;
using Basanos.Runtime;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for planet mesh generation and visualization tools.
    /// </summary>
    public class PlanetToolsWindow : EditorWindow {
        const string SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";
        const string MESH_PATH = "Assets/Generated/Planet/Icosphere.asset";
        const string MATERIAL_PATH = "Assets/Generated/Planet/DefaultPlanet.mat";

        PlanetMeshSettings _settings;
        SerializedObject _serializedSettings;
        bool _settingsFoldout = true;
        Mesh _generatedMesh;

        [MenuItem("Tools/Planet/Planet Tools")]
        static void OpenWindow() {
            var window = GetWindow<PlanetToolsWindow>("Planet Tools");
            window.minSize = new Vector2(320, 400);
            window.Show();
        }

        void OnEnable() {
            LoadOrCreateSettings();
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);
        }

        void OnGUI() {
            if (_settings == null || _serializedSettings == null || _serializedSettings.targetObject == null) {
                LoadOrCreateSettings();
                if (_settings == null) {
                    EditorGUILayout.HelpBox("Failed to load or create settings. Settings asset may have been deleted.", MessageType.Error);
                    if (GUILayout.Button("Recreate Settings Asset")) LoadOrCreateSettings();
                    return;
                }
            }

            _serializedSettings.Update();

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Planet Mesh Generation", EditorStyles.boldLabel);
            EditorGUILayout.Space(5);

            // Generate Mesh button (context-aware label)
            string buttonLabel = _settings.Mode == PlanetMeshSettings.GridMode.Mollweide ? "Generate Mollweide Map" : "Generate Icosphere";
            if (GUILayout.Button(buttonLabel, GUILayout.Height(30))) GenerateIcosphere();

            EditorGUILayout.Space(5);

            // Place Planet In Scene button
            if (GUILayout.Button("Place Planet In Scene", GUILayout.Height(30))) PlacePlanetInScene();

            EditorGUILayout.Space(5);

            // Toggle Grid Overlay button
            string overlayLabel = PlanetToolsState.H3OverlayEnabled ? "Disable ICS Grid Overlay" : "Enable ICS Grid Overlay";
            if (GUILayout.Button(overlayLabel, GUILayout.Height(30))) ToggleH3Overlay();

            EditorGUILayout.Space(10);

            // Settings foldout
            _settingsFoldout = EditorGUILayout.Foldout(_settingsFoldout, "Settings", true, EditorStyles.foldoutHeader);
            if (_settingsFoldout) {
                EditorGUI.indentLevel++;
                EditorGUILayout.Space(5);

                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("Mode"));
                
                // Show context-aware info for Mollweide mode
                if (_settings.Mode == PlanetMeshSettings.GridMode.Mollweide) {
                    EditorGUILayout.HelpBox("Mollweide mode creates a 2D flat map. Radius acts as scale factor for the projection.", MessageType.Info);
                    
                    // Central Meridian Offset slider
                    EditorGUI.BeginChangeCheck();
                    float newOffset = EditorGUILayout.Slider(
                        new GUIContent("Central Meridian Offset", "Rotates the planet around Y-axis before projection. Regenerate mesh to apply."),
                        OverlayVisualizationState.CentralMeridianOffsetDegrees,
                        -180f,
                        180f
                    );
                    if (EditorGUI.EndChangeCheck()) {
                        OverlayVisualizationState.CentralMeridianOffsetDegrees = newOffset;
                        SceneView.RepaintAll();
                    }
                }
                
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("Radius"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("Subdivisions"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("PlanetMaterial"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("Display"));

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("ICS Grid Preview", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("GridSampleLatDeg"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("GridSampleLonDeg"));
                EditorGUILayout.PropertyField(_serializedSettings.FindProperty("GridSampleRes"));

                EditorGUI.indentLevel--;
            }

            if (_serializedSettings.ApplyModifiedProperties()) {
                EditorUtility.SetDirty(_settings);
                AssetDatabase.SaveAssets();
            }

            EditorGUILayout.Space(10);

            // Info section
            if (_generatedMesh != null) {
                EditorGUILayout.HelpBox($"Generated mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles", MessageType.Info);
            }
        }

        /// <summary>
        /// Loads existing settings or creates a new asset if none exists.
        /// </summary>
        void LoadOrCreateSettings() {
            _settings = AssetDatabase.LoadAssetAtPath<PlanetMeshSettings>(SETTINGS_PATH);
            if (_settings == null) {
                _settings = CreateInstance<PlanetMeshSettings>();
                EnsureDirectoryExists(SETTINGS_PATH);
                AssetDatabase.CreateAsset(_settings, SETTINGS_PATH);
                AssetDatabase.SaveAssets();
                Debug.Log($"Created new PlanetMeshSettings at {SETTINGS_PATH}");
            }
            _serializedSettings = new SerializedObject(_settings);
        }

        /// <summary>
        /// Generates an icosphere mesh and saves it as an asset.
        /// </summary>
        void GenerateIcosphere() {
            if (_settings == null) {
                Debug.LogError("Settings not loaded.");
                return;
            }

            // Generate mesh based on grid mode
            if (_settings.Mode == PlanetMeshSettings.GridMode.Triangular)
                _generatedMesh = TriangularMeshBuilder.BuildTriangularMesh(_settings.Radius, _settings.Subdivisions);
            else if (_settings.Mode == PlanetMeshSettings.GridMode.Hexagonal)
                _generatedMesh = HexagonalMeshBuilder.BuildHexagonalMesh(_settings.Radius, _settings.Subdivisions);
            else if (_settings.Mode == PlanetMeshSettings.GridMode.Mollweide)
                _generatedMesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(_settings.Radius, _settings.Subdivisions);

            if (_generatedMesh == null) {
                Debug.LogError("Failed to generate mesh.");
                return;
            }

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

            string gridType = _settings.Mode switch {
                PlanetMeshSettings.GridMode.Triangular => "triangular",
                PlanetMeshSettings.GridMode.Hexagonal => "hexagonal",
                PlanetMeshSettings.GridMode.Mollweide => "Mollweide projection",
                _ => "unknown"
            };
            Debug.Log($"Generated {gridType} mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles at {MESH_PATH}");
            Repaint();
        }

        /// <summary>
        /// Creates or updates the Planet GameObject in the current scene.
        /// </summary>
        void PlacePlanetInScene() {
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);

            if (_generatedMesh == null) {
                Debug.LogWarning("No mesh found. Generate an icosphere first.");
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

            Material material = _settings.PlanetMaterial;
            if (material == null) material = GetOrCreateDefaultMaterial();

            renderer.ApplyMesh(_generatedMesh, material);

            Selection.activeGameObject = planetGO;
            SceneView.FrameLastActiveSceneView();

            Debug.Log($"Placed Planet in scene with mesh '{_generatedMesh.name}'.");
        }

        /// <summary>
        /// Toggles the ICS grid overlay in the scene view.
        /// </summary>
        void ToggleH3Overlay() {
            PlanetToolsState.H3OverlayEnabled = !PlanetToolsState.H3OverlayEnabled;
            SceneView.RepaintAll();
            Debug.Log($"ICS Grid Overlay: {(PlanetToolsState.H3OverlayEnabled ? "Enabled" : "Disabled")}");
        }

        /// <summary>
        /// Gets or creates the default URP/Lit material.
        /// </summary>
        Material GetOrCreateDefaultMaterial() {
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

        /// <summary>
        /// Ensures the directory for the given asset path exists.
        /// </summary>
        void EnsureDirectoryExists(string assetPath) {
            var directory = Path.GetDirectoryName(assetPath);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
        }
    }
}

