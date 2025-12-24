using UnityEngine;

namespace Basanos.Utilities.Unity {
    public static class MaterialUtils {
        private static Material _unlitMaterial = null;
        public static Material GetUnlitMaterial() {
            if (!_unlitMaterial) {
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Unlit/Color");
                if (!shader) shader = Shader.Find("Standard");

                _unlitMaterial = new Material(shader) {
                    name = "UnlitMaterial"
                };
            }

            return _unlitMaterial;
        }
        
        private static Material _spriteMaterial = null;
        public static Material GetSpriteMaterial() {
            if (_spriteMaterial == null) {
                var shader = Shader.Find("Sprites/Default");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                
                _spriteMaterial = new Material(shader) {
                    name = "SpriteMaterial"
                };
            }

            return _spriteMaterial;
        }

        public static void EnableTransparency(Material material) {
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.renderQueue = 3000;
        }
    }
}
