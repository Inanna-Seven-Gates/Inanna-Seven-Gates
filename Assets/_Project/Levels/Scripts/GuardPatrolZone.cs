using System.Collections.Generic;
using UnityEngine;
using Inanna.Combat;

namespace Inanna.Levels
{
    /// <summary>
    /// Área de patrulha: ao começar a fase, todo Gidim dentro da caixa vira guarda (<see cref="GuardVision"/>), com
    /// patrulha, cone de visão no chão e, se marcado, lanterna. Chefes ficam de fora. Serve para o caminho do Manto
    /// (P5) e para o andar escuro do palácio (P7) sem mexer em cada inimigo da cena.
    /// </summary>
    public class GuardPatrolZone : MonoBehaviour
    {
        [SerializeField] Vector3 size = new(20f, 6f, 20f);
        [SerializeField] LayerMask enemyMask = 1 << 11;

        [Header("Guardas")]
        [SerializeField] float viewDistance = 8f;
        [Range(10f, 180f)] [SerializeField] float viewAngle = 80f;
        [SerializeField] float patrolLength = 7f;
        [Tooltip("Direção da patrulha (zero = para onde cada guarda está virado).")]
        [SerializeField] Vector3 patrolAxis;
        [SerializeField] bool lanterns;

        readonly Collider[] _buffer = new Collider[64];

        void Start()
        {
            var found = new HashSet<GidimAIBase>();
            int count = Physics.OverlapBoxNonAlloc(transform.position, size * 0.5f, _buffer, transform.rotation, enemyMask,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                GidimAIBase ai = _buffer[i].GetComponentInParent<GidimAIBase>();
                if (!ai || ai is NetiBossBase || !found.Add(ai) || ai.GetComponent<GuardVision>()) continue;
                ai.gameObject.AddComponent<GuardVision>().Configure(viewDistance, viewAngle, patrolLength, patrolAxis, lanterns);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = lanterns ? new Color(1f, 0.8f, 0.4f, 0.6f) : new Color(1f, 0.9f, 0.3f, 0.6f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, size);
        }
    }
}
