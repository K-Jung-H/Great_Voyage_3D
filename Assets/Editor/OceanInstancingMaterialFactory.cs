using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class OceanInstancingMaterialFactory
    {
        public static Material GetOrCreate(Shader shader, Material source)
        {
            if (!shader || !AssetDatabase.Contains(source))
                throw new InvalidOperationException("Expected a saved Ocean material and shader.");
            string path = AssetDatabase.GetAssetPath(source);
            string name = shader == source.shader ? "Internal Ocean instancing" : "Internal Ocean tessellation";
            var material = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().FirstOrDefault(m => m != source && m.name == name);
            if (!material)
            {
                material = new Material(shader)
                {
                    name = name,
                    enableInstancing = true,
                    hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable
                };
                AssetDatabase.AddObjectToAsset(material, source);
            }

            material.enableInstancing = true;
            material.hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
