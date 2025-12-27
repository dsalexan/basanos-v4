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
            // Legacy/Standard shader properties
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            
            // URP shader properties for transparency
            material.SetFloat("_Surface", 1); // 0 = Opaque, 1 = Transparent
            material.SetFloat("_Blend", 0);   // 0 = Alpha, 1 = Premultiply, 2 = Additive, 3 = Multiply
            material.SetFloat("_AlphaClip", 0);
            
            // Enable alpha blending keywords for URP
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }
}
