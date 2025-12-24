using UnityEngine;
namespace Basanos.Utilities.Utilities.Unity {
    public static class GameObjectUtils {
        public static GameObject CreateChild(Transform parentTransform, string name) {
            var obj = new GameObject(name);
            
            obj.transform.SetParent(parentTransform, worldPositionStays: false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;
            
            return obj;
        }
    }
}
