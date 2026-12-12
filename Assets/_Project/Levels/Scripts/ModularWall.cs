using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Fills the wall's BoxCollider with copies of a modular wall piece, merged into one mesh on this object.
    /// The mesh is built on load instead of being saved, so the scene stays small, and the wall keeps its own
    /// MeshRenderer so <c>CameraOcclusionFader</c> can still hide it.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider))]
    public class ModularWall : MonoBehaviour
    {
        [Tooltip("Model of one wall piece (the FBX needs Read/Write enabled for builds).")]
        [SerializeField] GameObject piece;
        [Tooltip("Material baked from the piece. When set, a plain textured box replaces the 3D copies (far lighter).")]
        [SerializeField] Material baked;

        void OnEnable() => Build();

        public void Build()
        {
            if (!piece) return;
            if (baked)
            {
                GetComponent<MeshFilter>().sharedMesh = ModularMesh.GetFlat(piece, GetComponent<BoxCollider>().size, horizontal: false);
                GetComponent<MeshRenderer>().sharedMaterials = new[] { baked };
                return;
            }
            var (mesh, materials) = ModularMesh.Get(piece, GetComponent<BoxCollider>().size, horizontal: false);
            GetComponent<MeshFilter>().sharedMesh = mesh;
            GetComponent<MeshRenderer>().sharedMaterials = materials;
        }
    }
}
