using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Covers the top of the parent floor block with modular floor tiles. Goes on a child of the block, so the
    /// block keeps its collider, layer and side faces. The mesh is built on load and never saved.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ModularFloor : MonoBehaviour
    {
        [Tooltip("Model of one floor tile (the FBX needs Read/Write enabled for builds).")]
        [SerializeField] GameObject piece;
        [Tooltip("Material baked from the piece. When set, a plain textured quad replaces the 3D copies (far lighter).")]
        [SerializeField] Material baked;
        [Tooltip("How far the tiles sit above the block's top, to avoid flickering.")]
        [SerializeField] float lift = 0.02f;

        void OnEnable() => Build();

        public void Build()
        {
            var block = transform.parent;
            if (!piece || !block || !TryGetBlockBounds(block, out var local)) return;

            // Undo the block's scale so the tiles keep their real size.
            var scale = block.lossyScale;
            transform.localRotation = Quaternion.identity;
            transform.localPosition = new Vector3(local.center.x, local.max.y + lift / scale.y, local.center.z);
            transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);

            var size = Vector3.Scale(local.size, scale);
            if (baked)
            {
                GetComponent<MeshFilter>().sharedMesh = ModularMesh.GetFlat(piece, size, horizontal: true);
                GetComponent<MeshRenderer>().sharedMaterials = new[] { baked };
                return;
            }
            var (mesh, materials) = ModularMesh.Get(piece, size, horizontal: true);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().sharedMaterials = materials;
        }

        /// <summary>
        /// Medidas do bloco no espaço local dele. Usa o BoxCollider primeiro: no Play e na build o static batching
        /// troca a malha do bloco por uma "Combined Mesh" da cena inteira, e as medidas dela jogam o piso para o alto.
        /// </summary>
        static bool TryGetBlockBounds(Transform block, out Bounds local)
        {
            if (block.TryGetComponent(out BoxCollider box))
            {
                local = new Bounds(box.center, box.size);
                return true;
            }
            if (block.TryGetComponent(out MeshFilter filter) && filter.sharedMesh && !filter.sharedMesh.name.StartsWith("Combined Mesh"))
            {
                local = filter.sharedMesh.bounds;
                return true;
            }
            local = default;
            return false;
        }
    }
}
