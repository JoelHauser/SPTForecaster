using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Forecaster
{
    /// <summary>IL2CPP stand-ins for Unity conveniences that take managed System.Type values.</summary>
    internal static class Il2CppCompat
    {
        /// <summary>new GameObject(name, typeof(RectTransform)).</summary>
        public static GameObject NewRect(string name)
        {
            var go = new GameObject(name);
            go.AddComponent<RectTransform>();
            return go;
        }

        /// <summary>new GameObject(name, typeof(A), typeof(B), ...): the component list as Il2CppSystem.Type.</summary>
        public static GameObject NewObject(string name, params Il2CppSystem.Type[] components)
        {
            return new GameObject(name, new Il2CppReferenceArray<Il2CppSystem.Type>(components));
        }
    }
}
