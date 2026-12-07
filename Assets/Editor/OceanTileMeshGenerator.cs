using UnityEditor;
using UnityEngine;

namespace GreatVoyage.Editor
{
    public static class OceanTileMeshGenerator
    {
        public static Mesh CreateMissingFineTile()
        {
            return CreateMissing("Assets/Ocean/DWT/OceanTile16.asset", 32, "Ocean Tile 16m (0.5m grid)");
        }

        public static Mesh CreateMissingPatchTile()
        {
            return CreateMissing("Assets/Ocean/DWT/OceanTilePatches16.asset", 4, "Ocean Tile Patches 16m (4m base)");
        }

        private static Mesh CreateMissing(string path, int cellsPerSide, string name)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh)
            {
                return mesh;
            }

            const float width = 16f;
            int side = cellsPerSide + 1;
            float step = width / cellsPerSide;
            var vertices = new Vector3[side * side];
            var spacing = new Vector2[vertices.Length];
            var triangles = new int[cellsPerSide * cellsPerSide * 6];
            for (int z = 0; z < side; z++)
            {
                for (int x = 0; x < side; x++)
                {
                    int vertex = z * side + x;
                    vertices[vertex] = new Vector3(x * step - width * .5f, 0, z * step - width * .5f);
                    spacing[vertex] = new Vector2(step, step);
                    if (x == cellsPerSide || z == cellsPerSide)
                    {
                        continue;
                    }

                    int triangle = (z * cellsPerSide + x) * 6;
                    triangles[triangle] = vertex;
                    triangles[triangle + 1] = vertex + side;
                    triangles[triangle + 2] = vertex + 1;
                    triangles[triangle + 3] = vertex + 1;
                    triangles[triangle + 4] = vertex + side;
                    triangles[triangle + 5] = vertex + side + 1;
                }
            }

            mesh = new Mesh
            {
                name = name,
                vertices = vertices,
                uv2 = spacing,
                triangles = triangles,
                // Preserve asset bounds; runtime culling uses wave bounds separately.
                bounds = new Bounds(Vector3.zero, new Vector3(width, 32, width))
            };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
