using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class WaveDetailTextureSetup
    {
        private static float Hash(int x, int y, int period)
        {
            x = (x % period + period) % period;
            y = (y % period + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + 7129);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        private static float Noise(float x, float y, int period)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float u = x - ix, v = y - iy;
            u = u * u * u * (u * (u * 6 - 15) + 10);
            v = v * v * v * (v * (v * 6 - 15) + 10);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, period), Hash(ix + 1, iy, period), u),
                Mathf.Lerp(Hash(ix, iy + 1, period), Hash(ix + 1, iy + 1, period), u), v);
        }

        private static float Height(float u, float v)
        {
            float wx = (Noise(u * 3, v * 3, 3) - .5f) * .12f;
            float wy = (Noise(u * 3 + 17, v * 3 + 31, 3) - .5f) * .12f;
            u += wx;
            v += wy;
            return Noise(u * 7, v * 7, 7) * .5f + Noise(u * 17, v * 17, 17) * .25f + Noise(u * 37, v * 37, 37) * .125f;
        }

        [MenuItem("Great Voyage/Ocean/Rebuild organic detail texture")]
        public static void Apply()
        {
            const int size = 256;
            const string path = "Assets/Ocean/DWT/WaveDetailNormal.asset";
            var colors = new Color[size * size];
            float step = 1f / size;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x * step, v = y * step;
                    float sx = (Height(u + step, v) - Height(u - step, v)) / (2 * step);
                    float sy = (Height(u, v + step) - Height(u, v - step)) / (2 * step);
                    var normal = new Vector3(-sx * .13f, -sy * .13f, 1).normalized;
                    colors[y * size + x] = new Color(normal.x * .5f + .5f, normal.y * .5f + .5f, normal.z * .5f + .5f, Noise(u * 3 + 9, v * 3 + 11, 3));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "WaveDetailNormal" };
            texture.SetPixels(colors);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.Apply(true, false);
            DwtAuthoringAssets.SaveTexture(texture, path);
            SceneView.RepaintAll();
        }
    }
}
