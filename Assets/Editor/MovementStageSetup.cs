using System.IO;
using GreatVoyage.Movement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GreatVoyage.Editor
{
    public static class MovementStageSetup
    {
        public const string ScenePath = "Assets/Scenes/MovementStage.unity";
        [MenuItem("Great Voyage/Open Movement Stage")]
        public static void OpenForReview()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            // The ocean project's explicit Play start scene otherwise bypasses this scene.
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }
        public static string Create()
        {
            if (File.Exists(ScenePath)) return "Existing scene preserved: " + ScenePath;
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var floorMaterial = Material("Floor", new Color(.25f,.35f,.4f));
            var wallMaterial = Material("Wall", new Color(.5f,.25f,.2f));
            Box("Floor", new Vector3(0,-.25f,0), new Vector3(12,.5f,12), floorMaterial);
            Box("Wall", new Vector3(-3,1,0), new Vector3(.5f,2,4), wallMaterial);
            var ramp = Box("Ramp", new Vector3(3,.45f,0), new Vector3(2,.3f,4), floorMaterial);
            ramp.transform.rotation = Quaternion.Euler(-15,0,0);
            var camera = new GameObject("Movement Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 1 << 30;
            camera.nearClipPlane = .1f;
            var light = new GameObject("Movement Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.cullingMask = 1 << 30;
            light.transform.rotation = Quaternion.Euler(50,-30,0);
            var player = new GameObject("Player");
            var actor = player.AddComponent<PlanarActor>();
            actor.TerrainMask = 1 << 30;
            var controller = player.AddComponent<PlayerCameraMovement>();
            controller.Configure(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions"),camera);
            var visual = new GameObject("Temporary Sprite");
            visual.transform.SetParent(player.transform,false);
            visual.transform.localPosition = Vector3.up * .8f;
            visual.transform.localScale = Vector3.one * 1.5f;
            visual.layer = 30;
            var renderer = visual.AddComponent<SpriteRenderer>();
            var frames = Frames();
            renderer.sprite = frames[0];
            visual.AddComponent<ActorSpriteView>().Configure(actor,camera,renderer,frames);
            camera.transform.SetPositionAndRotation(new Vector3(-6,8,-6),Quaternion.Euler(45,45,0));
            EditorSceneManager.SaveScene(scene,ScenePath);
            SceneManager.SetActiveScene(previous);
            return "Created " + ScenePath + " additively; Ocean scene unchanged.";
        }
        private static Material Material(string name, Color color)
        {
            string path = "Assets/Gameplay/Movement/" + name + ".mat";
            var result = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (result) return result;
            result = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            result.color = color;
            AssetDatabase.CreateAsset(result,path);
            return result;
        }
        private static GameObject Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var item = GameObject.CreatePrimitive(PrimitiveType.Cube);
            item.name = name;
            item.layer = 30;
            item.transform.position = position;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = material;
            return item;
        }
        private static Sprite[] Frames()
        {
            var sprites = new Sprite[8];
            for (int i = 0; i < 8; i++)
            {
                string path = "Assets/Gameplay/Movement/Direction" + i + ".asset";
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprites[i]) continue;
                var texture = new Texture2D(32,32,TextureFormat.RGBA32,false);
                texture.filterMode = FilterMode.Point;
                var pixels = new Color[1024];
                float a = i * Mathf.PI / 4;
                Vector2 direction = new(Mathf.Sin(a),Mathf.Cos(a));
                for (int y=0;y<32;y++) for(int x=0;x<32;x++)
                {
                    Vector2 p = new Vector2(x-15.5f,y-15.5f);
                    float along = Vector2.Dot(p,direction);
                    float side = Mathf.Abs(p.x*direction.y-p.y*direction.x);
                    bool arrow = (along>-10 && along<4 && side<2) || (along>=0 && along<12 && side<(12-along)*.65f);
                    pixels[y*32+x] = arrow ? Color.white : Color.clear;
                }
                texture.SetPixels(pixels); texture.Apply();
                AssetDatabase.CreateAsset(texture,"Assets/Gameplay/Movement/DirectionTexture"+i+".asset");
                sprites[i] = Sprite.Create(texture,new Rect(0,0,32,32),new Vector2(.5f,.5f),32);
                AssetDatabase.CreateAsset(sprites[i],path);
            }
            return sprites;
        }
    }
}
