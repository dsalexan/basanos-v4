using UnityEditor;
using UnityEngine;
using System.IO;
using Basanos.Runtime;
using Basanos.Runtime.Features;
using Basanos.ICS.Runtime.Shared;
using Basanos.ICS.Runtime.SubdividedIcosahedron;
using Basanos.ICS.Runtime.DualSubdividedIcosahedron;

namespace Basanos.Editor {
    /// <summary>
    /// Editor window for planet settings, timeline, and mesh generation.
    /// Consolidates planet configuration, geological timeline, and visualization controls.
    /// </summary>
    public class PlanetSettingsWindow : EditorWindow {
        const string PLANET_SETTINGS_PATH = "Assets/Settings/PlanetSettings.asset";
        const string MESH_SETTINGS_PATH = "Assets/Settings/PlanetMeshSettings.asset";
        const string MESH_PATH = "Assets/Generated/Planet/Icosphere.asset";
        const string MATERIAL_PATH = "Assets/Generated/Planet/DefaultPlanet.mat";

        PlanetSettings _planetSettings;
        PlanetMeshSettings _meshSettings;
        SerializedObject _serializedMeshSettings;
        SerializedObject _serializedPlanetSettings;
        bool _planetPropertiesFoldout = true;
        bool _meshGenerationFoldout = true;
        Mesh _generatedMesh;
        Vector2 _scrollPos;

        [MenuItem("Tools/Planet/Planet Settings")]
        static void OpenWindow() {
            var window = GetWindow<PlanetSettingsWindow>("Planet Settings");
            window.minSize = new Vector2(350, 500);
            window.Show();
        }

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

            bool settingsChanged = false;

            // Visualization Mode
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("Mode"), new GUIContent("Visualization Mode"));
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Subdivisions
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("Subdivisions"));
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Material
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("PlanetMaterial"));
            if (EditorGUI.EndChangeCheck()) settingsChanged = true;

            // Central Meridian Offset (only for Mollweide)
            if (_meshSettings.Mode == PlanetMeshSettings.GridMode.Mollweide) {
                EditorGUILayout.HelpBox("Mollweide mode creates a 2D flat map projection.", MessageType.Info);
                
                EditorGUI.BeginChangeCheck();
                EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("CentralMeridianOffset"), new GUIContent("Central Meridian Offset"));
                if (EditorGUI.EndChangeCheck()) settingsChanged = true;
            }

            // Display Mode
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_serializedMeshSettings.FindProperty("Display"));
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
                _serializedMeshSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(_meshSettings);
                AssetDatabase.SaveAssets();
                
                if (_meshSettings.AutoRegenerateMesh) RegenerateMesh();
            }

            EditorGUILayout.Space(5);

            // Manual Generate & Place button (only when auto-regenerate is off)
            if (!_meshSettings.AutoRegenerateMesh) {
                if (GUILayout.Button("Generate & Place Mesh", GUILayout.Height(30))) RegenerateMesh();
            }

            EditorGUILayout.Space(5);

            // Info section
            if (_generatedMesh != null) {
                EditorGUILayout.HelpBox($"Generated mesh: {_generatedMesh.vertexCount} vertices, {_generatedMesh.triangles.Length / 3} triangles", MessageType.Info);
            }

            EditorGUI.indentLevel--;
        }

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
            _serializedMeshSettings = new SerializedObject(_meshSettings);
        }

        /// <summary>
        /// Regenerates the mesh and places it in the scene.
        /// Combines GenerateIcosphere and PlacePlanetInScene functionality.
        /// </summary>
        void RegenerateMesh() {
            if (_meshSettings == null) {
                Debug.LogError("Mesh settings not loaded.");
                return;
            }

            // Generate mesh based on grid mode
            float radius = _meshSettings.GetRadius();
            int[] cellIndices = null;
            
            if (_meshSettings.Mode == PlanetMeshSettings.GridMode.Triangular)
                _generatedMesh = TriangularMeshBuilder.BuildTriangularMesh(radius, _meshSettings.Subdivisions);
            else if (_meshSettings.Mode == PlanetMeshSettings.GridMode.Hexagonal)
                _generatedMesh = HexagonalMeshBuilder.BuildHexagonalMesh(radius, _meshSettings.Subdivisions, out cellIndices);
            else if (_meshSettings.Mode == PlanetMeshSettings.GridMode.Mollweide)
                _generatedMesh = MollweideProjectionMeshBuilder.BuildMollweideProjectionMesh(radius, _meshSettings.Subdivisions, _meshSettings.CentralMeridianOffset, out cellIndices);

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

            string gridType = _meshSettings.Mode switch {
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
        /// Creates or updates the Planet GameObject in the current scene.
        /// </summary>
        void PlacePlanetInScene(int[] cellIndices) {
            if (_generatedMesh == null) _generatedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MESH_PATH);

            if (_generatedMesh == null) {
                Debug.LogWarning("No mesh found. Generate a mesh first.");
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

            Material material = _meshSettings.PlanetMaterial;
            if (material == null) material = GetOrCreateDefaultMaterial();

            renderer.ApplyMesh(_generatedMesh, material, cellIndices);

            // Initialize cell colors for hexagonal and Mollweide meshes
            Color[] cellColors = renderer.ComputeCellsColors(_meshSettings.Subdivisions, null);
            renderer.UpdateCellColors(cellColors);

            Selection.activeGameObject = planetGO;

            Debug.Log($"Placed Planet in scene with mesh '{_generatedMesh.name}'.");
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

