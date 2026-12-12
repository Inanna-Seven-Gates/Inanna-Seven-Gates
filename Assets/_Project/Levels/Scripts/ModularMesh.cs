using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Inanna.Levels
{
    /// <summary>
    /// Builds one mesh out of a grid of copies of a model piece. Shared by <see cref="ModularWall"/> and
    /// <see cref="ModularFloor"/>. Results are cached by piece and size and never saved with the scene.
    /// </summary>
    public static class ModularMesh
    {
        static readonly Dictionary<(GameObject, Vector3Int, bool), (Mesh, Material[])> Cache = new();
        static readonly Dictionary<(GameObject, Vector3Int, bool), Mesh> FlatCache = new();

        /// <summary>
        /// Fills a box of <paramref name="size"/> centred on the origin. Vertical: pieces tile X and Y and are
        /// stretched to the Z thickness. Horizontal: pieces tile X and Z and keep their own height, with the top
        /// at y = 0.
        /// </summary>
        public static (Mesh mesh, Material[] materials) Get(GameObject piece, Vector3 size, bool horizontal)
        {
            var key = (piece, Vector3Int.RoundToInt(size * 100f), horizontal);
            if (Cache.TryGetValue(key, out var built) && built.Item1) return built;
            built = Build(piece, size, horizontal);
            Cache[key] = built;
            return built;
        }

        /// <summary>
        /// Light version of <see cref="Get"/> for a material baked from the piece: a plain box (vertical) or a
        /// top quad at y = 0 (horizontal), with UVs repeating once per piece so the texture lines up like the
        /// real tiles would.
        /// </summary>
        public static Mesh GetFlat(GameObject piece, Vector3 size, bool horizontal)
        {
            var key = (piece, Vector3Int.RoundToInt(size * 100f), horizontal);
            if (FlatCache.TryGetValue(key, out var built) && built) return built;
            built = BuildFlat(PieceBounds(piece).size, size, horizontal);
            built.name = $"{piece.name} flat {size.x:F1}x{size.y:F1}x{size.z:F1}";
            FlatCache[key] = built;
            return built;
        }

        static Mesh BuildFlat(Vector3 piece, Vector3 size, bool horizontal)
        {
            // World size of one texture repeat along each axis (whole pieces, as in Build).
            float Tile(float span, float pieceSpan) => span / Mathf.Max(1, Mathf.RoundToInt(span / pieceSpan));
            float tileX = Tile(size.x, piece.x);
            float tileY = horizontal ? 1f : Tile(size.y, piece.y);
            float tileZ = horizontal ? Tile(size.z, piece.z) : tileX;

            var vertices = new List<Vector3>(); var normals = new List<Vector3>();
            var uvs = new List<Vector2>(); var triangles = new List<int>();
            // right/up are as seen from outside the face, so the baked normal map is not mirrored.
            void Face(Vector3 normal, Vector3 right, Vector3 up, float width, float height, float depth, float tileU, float tileV)
            {
                int start = vertices.Count;
                var centre = normal * depth / 2f;
                for (int k = 0; k < 4; k++)
                {
                    float u = k == 1 || k == 2 ? 1f : -1f, v = k >= 2 ? 1f : -1f;
                    vertices.Add(centre + right * (u * width / 2f) + up * (v * height / 2f));
                    normals.Add(normal);
                    uvs.Add(new Vector2((u + 1f) * width / 2f / tileU, (v + 1f) * height / 2f / tileV));
                }
                triangles.AddRange(new[] { start, start + 3, start + 2, start, start + 2, start + 1 });
            }

            if (horizontal)
                Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z, 0f, tileX, tileZ);
            else
            {
                Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y, size.z, tileX, tileY);
                Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y, size.z, tileX, tileY);
                Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y, size.x, tileZ, tileY);
                Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y, size.x, tileZ, tileY);
                Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z, size.y, tileX, tileZ);
            }

            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Bounds PieceBounds(GameObject piece)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var filter in piece.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = TransformBounds(filter.sharedMesh.bounds, filter.transform.localToWorldMatrix);
                if (first) { bounds = b; first = false; } else bounds.Encapsulate(b);
            }
            return bounds;
        }

        static (Mesh, Material[]) Build(GameObject piece, Vector3 size, bool horizontal)
        {
            var parts = new List<(Mesh mesh, Material[] materials, Matrix4x4 matrix)>();
            var bounds = new Bounds();
            bool first = true;
            foreach (var filter in piece.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix = filter.transform.localToWorldMatrix;
                parts.Add((filter.sharedMesh, filter.GetComponent<MeshRenderer>().sharedMaterials, matrix));
                var b = TransformBounds(filter.sharedMesh.bounds, matrix);
                if (first) { bounds = b; first = false; } else bounds.Encapsulate(b);
            }

            // Whole pieces along the two tiled axes, stretched slightly so they fill the size exactly.
            float spanA = size.x, spanB = horizontal ? size.z : size.y;
            float pieceA = bounds.size.x, pieceB = horizontal ? bounds.size.z : bounds.size.y;
            int countA = Mathf.Max(1, Mathf.RoundToInt(spanA / pieceA));
            int countB = Mathf.Max(1, Mathf.RoundToInt(spanB / pieceB));
            var scale = horizontal
                ? new Vector3(spanA / countA / pieceA, 1f, spanB / countB / pieceB)
                : new Vector3(spanA / countA / pieceA, spanB / countB / pieceB, size.z / bounds.size.z);

            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            for (int i = 0; i < countA; i++)
            for (int j = 0; j < countB; j++)
            {
                float a = -spanA / 2f + (i + 0.5f) * spanA / countA;
                float b = -spanB / 2f + (j + 0.5f) * spanB / countB;
                var position = horizontal ? new Vector3(a, -bounds.size.y / 2f, b) : new Vector3(a, b, 0f);
                var place = Matrix4x4.Translate(position) * Matrix4x4.Scale(scale) * Matrix4x4.Translate(-bounds.center);
                foreach (var (mesh, materials, matrix) in parts)
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var material = materials[Mathf.Min(s, materials.Length - 1)];
                        if (!byMaterial.TryGetValue(material, out var list)) byMaterial[material] = list = new List<CombineInstance>();
                        list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = place * matrix });
                    }
            }

            var subMeshes = new List<CombineInstance>();
            var result = new List<Material>();
            foreach (var pair in byMaterial)
            {
                var sub = new Mesh { indexFormat = IndexFormat.UInt32 };
                sub.CombineMeshes(pair.Value.ToArray(), true, true);
                subMeshes.Add(new CombineInstance { mesh = sub, transform = Matrix4x4.identity });
                result.Add(pair.Key);
            }
            var combined = new Mesh { name = $"{piece.name} {size.x:F1}x{size.y:F1}x{size.z:F1}", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            combined.CombineMeshes(subMeshes.ToArray(), false, false);
            combined.RecalculateBounds();
            foreach (var sub in subMeshes) Object.DestroyImmediate(sub.mesh);
            return (combined, result.ToArray());
        }

        static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            var result = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                result.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one)));
            return result;
        }
    }
}
