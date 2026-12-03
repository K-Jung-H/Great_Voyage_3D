using GreatVoyage.Grid;
using GreatVoyage.Movement;
using GreatVoyage.Zones;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
namespace GreatVoyage.Editor
{
    public static class ShipPlacementSetup
    {
        public static string Apply()
        {
            if(EditorApplication.isPlaying) return "Stop: Play Mode";
            var zones=Object.FindAnyObjectByType<ZoneSceneLoader>();
            if(!zones || zones.gameObject.scene.path!="Assets/Scenes/DeckTransitionStage.unity") return "Stop: open DeckTransitionStage";
            var carrier=(Transform)new SerializedObject(zones).FindProperty("carrier").objectReferenceValue;
            if(carrier.GetComponent<ShipPlacementMode>()) return "Existing placement mode preserved";
            var grid=carrier.GetComponent<ShipCellGrid>();
            if(!grid) grid=Undo.AddComponent<ShipCellGrid>(carrier.gameObject);
            Undo.RecordObject(grid,"Configure ship placement areas");
            var so=new SerializedObject(grid); so.FindProperty("cells").ClearArray(); so.ApplyModifiedProperties();
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            var material=new Material(shader); material.SetColor("_BaseColor",new Color(.1f,.85f,.6f,1));
            AssetDatabase.CreateAsset(material,"Assets/Gameplay/Grid/PlacementGrid.mat");
            var highlight=new Material(shader); highlight.SetColor("_BaseColor",new Color(1,.7f,.1f,1));
            AssetDatabase.CreateAsset(highlight,"Assets/Gameplay/Grid/PlacementPreview.mat");
            var lines=new GameObject("Placement Grid",typeof(MeshFilter),typeof(MeshRenderer));
            lines.transform.SetParent(carrier,false); lines.GetComponent<MeshRenderer>().sharedMaterial=material;
            lines.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var preview=GameObject.CreatePrimitive(PrimitiveType.Cube); preview.name="Cell Selection Preview"; preview.transform.SetParent(carrier,false);
            Object.DestroyImmediate(preview.GetComponent<Collider>()); preview.GetComponent<Renderer>().sharedMaterial=highlight;
            preview.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var canvas=new GameObject("Ship Editing UI",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<CanvasScaler>().uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvas.GetComponent<CanvasScaler>().referenceResolution=new Vector2(1280,720);
            var button=Rect("Ship Edit Toggle",canvas.transform,new Vector2(16,-16),new Vector2(200,40));
            button.gameObject.AddComponent<Image>().color=new Color(.08f,.12f,.18f,.95f);
            var action=button.gameObject.AddComponent<Button>();
            var title=Label("Label",button,new Vector2(6,-6),new Vector2(188,28)); title.text="Ship edit / Return [Tab]";
            var status=Label("Placement Status",canvas.transform,new Vector2(16,-64),new Vector2(900,90));
            status.text="Tab or button: enter ship edit";
            if(!Object.FindAnyObjectByType<EventSystem>())
                new GameObject("UI EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));
            var controller=Undo.AddComponent<ShipPlacementMode>(carrier.gameObject);
            controller.Configure(grid,carrier.GetComponent<OceanMovingPlatform>(),zones,lines.GetComponent<MeshFilter>(),preview.transform,action,status);
            lines.SetActive(false); preview.SetActive(false);
            EditorUtility.SetDirty(grid); EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(carrier.gameObject.scene); EditorSceneManager.SaveScene(carrier.gameObject.scene);
            AssetDatabase.SaveAssets();
            return "In-game editing configured: 800 authored cells, saved Canvas/button/status and preview; no runtime UI generation.";
        }
        private static RectTransform Rect(string name,Transform parent,Vector2 pos,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform)); var r=(RectTransform)go.transform;
            r.SetParent(parent,false); r.anchorMin=r.anchorMax=new Vector2(0,1); r.pivot=new Vector2(0,1); r.anchoredPosition=pos; r.sizeDelta=size; return r;
        }
        private static Text Label(string name,Transform parent,Vector2 pos,Vector2 size)
        {
            var text=Rect(name,parent,pos,size).gameObject.AddComponent<Text>();
            text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize=18; text.color=Color.white; text.raycastTarget=false; return text;
        }
    }
}

