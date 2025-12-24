using System.Collections.Generic;
using Basanos.Utilities.Utilities.Unity;
using UnityEngine;

namespace Basanos.Utilities.Unity {
    public abstract class MeshBuilder : MonoBehaviour {
        public List<GameObject> GameObjects = new();
        public List<Mesh> Meshes = new();
        public List<Material> Materials = new();

        #region Lifecycle
        
        public void Clear() {
            foreach(var localGameObject in GameObjects) if (localGameObject != null) UnityEngine.Object.DestroyImmediate(localGameObject);
            foreach(var mesh in Meshes) if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
            foreach(var material in Materials) if (material != null) UnityEngine.Object.DestroyImmediate(material);
            
            GameObjects.Clear();
            Meshes.Clear();
            Materials.Clear();
        }
        
        #endregion

        public GameObject CreateChild(string childName) {
            var go = GameObjectUtils.CreateChild(transform, childName);
            GameObjects.Add(go);
            
            return go;
        }

        public Mesh CreateMesh(string name) {
            var mesh = new Mesh() {
                name = name
            };
            Meshes.Add(mesh);
            
            return mesh;
        }

        public Material CreateMaterial(string name, Material baseMaterial = null) {
            var material = new Material(baseMaterial) {
                name = name
            };
            Materials.Add(material);
            
            return material;
        }
    }
}
