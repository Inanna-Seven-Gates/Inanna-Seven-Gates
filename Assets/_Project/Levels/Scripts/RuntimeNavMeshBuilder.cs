using UnityEngine;
using Unity.AI.Navigation;

namespace Inanna.Levels
{
    /// <summary>Constrói a malha de navegação das primeiras fases ao iniciar a cena.</summary>
    [DefaultExecutionOrder(-300)]
    [RequireComponent(typeof(NavMeshSurface))]
    public class RuntimeNavMeshBuilder : MonoBehaviour
    {
        [SerializeField] NavMeshSurface surface;

        void Start()
        {
            if (!surface) surface = GetComponent<NavMeshSurface>();
            if (surface) surface.BuildNavMesh();
        }
    }
}
