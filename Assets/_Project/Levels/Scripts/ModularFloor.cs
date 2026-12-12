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
            if (!piece || !block || !block.TryGetComponent(out MeshFilter blockFilter) || !blockFilter.sharedMesh) return;

            // Undo the block's scale so the tiles keep their real size.
            var local = blockFilter.sharedMesh.bounds;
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
    }
}
