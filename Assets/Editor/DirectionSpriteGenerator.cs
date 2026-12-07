using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    // Generates the existing temporary direction sprites without creating a scene.
    public static class DirectionSpriteGenerator
    {
        public static Sprite[] CreateMissing()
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
