using System;
using System.Linq;
using GreatVoyage.Movement;
using GreatVoyage.Ocean;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class OceanWaveFieldSetup
    {
        [MenuItem("Great Voyage/Ocean/Apply shared Wave Field to current stage")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.isDirty || scene.path!="Assets/Scenes/DeckTransitionStage.unity")
                throw new InvalidOperationException("Open the saved DeckTransitionStage in Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            var adapters=roots.SelectMany(root=>root.GetComponentsInChildren<DwtWaterInteractions>(true))
                .Where(adapter=>adapter.ContactShader).ToArray();
            var regions=roots.SelectMany(root=>root.GetComponentsInChildren<DwtOceanRegion>(true)).ToArray();
            if(adapters.Length!=1 || regions.Length==0) throw new InvalidOperationException("Expected one legacy adapter and at least one region.");
            var adapter=adapters[0];
            var field=adapter.SharedField;
            if(!field)
            {
                if(roots.SelectMany(root=>root.GetComponentsInChildren<DwtWaveField>(true)).Any())
                    throw new InvalidOperationException("Unbound Wave Field exists; bind it explicitly before migration.");
                if(!adapter.ContactShader || !adapter.WaveMaterial)
                    throw new InvalidOperationException("Legacy material/query shader missing.");
                var profile=AssetDatabase.LoadAssetAtPath<DwtOceanQualityProfile>("Assets/Ocean/DWT/OceanQuality.asset");
                if(!profile)
                {
                    profile=ScriptableObject.CreateInstance<DwtOceanQualityProfile>();
                    regions[0].CopyLegacyQualityTo(profile);
                    AssetDatabase.CreateAsset(profile,"Assets/Ocean/DWT/OceanQuality.asset");
                }
                var block=new MaterialPropertyBlock();
                adapter.GetComponent<Renderer>().GetPropertyBlock(block);
                Vector4 origin=block.HasProperty("_OceanOrigin") ? block.GetVector("_OceanOrigin") : adapter.WaveMaterial.GetVector("_OceanOrigin");
                var owner=new GameObject("Ocean Wave Field");
                Undo.RegisterCreatedObjectUndo(owner,"Create shared Wave Field");
                field=owner.AddComponent<DwtWaveField>();
                field.Configure(adapter.WaveMaterial,adapter.ContactShader,adapter.transform.position.y,
                    new Vector2(origin.x,origin.z),profile);
                EditorUtility.SetDirty(field);
            }
            if(!field.QualityProfile) throw new InvalidOperationException("Shared Wave Field needs a quality profile.");
            foreach(var region in regions)
            {
                if(region.WaveField && region.WaveField!=field)
                    throw new InvalidOperationException("Region already belongs to a different field.");
            }
            Undo.RecordObject(adapter,"Bind legacy Ocean adapter");
            adapter.ConfigureWaveField(field);
            EditorUtility.SetDirty(adapter);
            foreach(var region in regions)
            {
                Undo.RecordObject(region,"Bind Ocean region");
                region.ConfigureWaveField(field);
                EditorUtility.SetDirty(region);
            }
            foreach(var platform in roots.SelectMany(root=>root.GetComponentsInChildren<OceanMovingPlatform>(true)))
            {
                Undo.RecordObject(platform,"Bind ship surface queries");
                var contact=platform.GetComponent<WaterInteractor>();
                Undo.RecordObject(contact,"Bind ship contact field");
                platform.ConfigureWaveField(field);
                EditorUtility.SetDirty(platform);
                EditorUtility.SetDirty(contact);
            }
            foreach(var actor in roots.SelectMany(root=>root.GetComponentsInChildren<WaterInteractor>(true)))
                if(!actor.WaveField)
                {
                    Undo.RecordObject(actor,"Bind water contact field");
                    actor.SetWaveField(field); EditorUtility.SetDirty(actor);
                }
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
            return "Shared renderer-free Wave Field configured; legacy references preserved; regions and ship queries share one clock, history and Compute owner.";
        }

        [MenuItem("Great Voyage/Ocean/Create linked adjacent region")]
        public static void CreateAdjacent()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Use Edit Mode.");
            var selected=Selection.activeGameObject;
            var source=selected ? selected.GetComponent<DwtOceanRegion>() : null;
            if(!source || !source.WaveField || !source.WaveField.QualityProfile)
                throw new InvalidOperationException("Select an Ocean region with a shared Wave Field/profile.");
            var scene=source.gameObject.scene;
            Vector3 desired=source.transform.position+Vector3.right*source.Width;
            foreach(var existing in scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<DwtOceanRegion>(true)))
            {
                if(existing.WaveField!=source.WaveField) continue;
                Vector3 difference=existing.transform.position-desired;
                if(Mathf.Abs(difference.x)<(existing.Width+source.Width)*.5f-.001f &&
                    Mathf.Abs(difference.z)<(existing.Depth+source.Depth)*.5f-.001f)
                    throw new InvalidOperationException("The adjacent area already contains an Ocean region.");
            }
            var owner=new GameObject("Linked Ocean Region");
            Undo.RegisterCreatedObjectUndo(owner,"Create linked Ocean region");
            SceneManager.MoveGameObjectToScene(owner,scene);
            owner.layer=source.gameObject.layer;
            owner.transform.SetParent(source.transform,false);
            owner.transform.localPosition=new Vector3(source.Width,0,0);
            owner.AddComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
            var renderer=owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=source.WaveField.WaveMaterial;
            var region=owner.AddComponent<DwtOceanRegion>();
            EditorUtility.CopySerialized(source,region);
            var data=new SerializedObject(region);
            data.FindProperty("waveSource").objectReferenceValue=null;
            data.ApplyModifiedPropertiesWithoutUndo();
            region.ConfigureWaveField(source.WaveField);
            // Proxy-only binding for the reversible MeshRenderer fallback.
            // With an explicit field it owns no clock, history or GPU buffers.
            var binding=owner.AddComponent<DwtWaterInteractions>();
            binding.ConfigureWaveField(source.WaveField);
            renderer.enabled=false;
            if(!source.ValidateConnection(region,out var reason))
            {
                Undo.DestroyObjectImmediate(owner);
                throw new InvalidOperationException(reason);
            }
            // Join the existing Zone renderer gates so indoors hides all regions.
            foreach(var gate in scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<ZoneEnvironmentVisibility>(true)))
            {
                var serialized=new SerializedObject(gate);
                var list=serialized.FindProperty("exteriorRenderers");
                int next=list.arraySize;
                list.arraySize++;
                list.GetArrayElementAtIndex(next).objectReferenceValue=renderer;
                serialized.ApplyModifiedProperties();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject=owner;
            Debug.Log("Linked region created: "+reason+" Save the scene to retain it.");
        }
    }
}
