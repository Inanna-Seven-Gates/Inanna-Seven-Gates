using UnityEngine;
using UnityEngine.AI;
using Inanna.Player;

namespace Inanna.Combat
{
    /// <summary>
    /// Ao morrer, o inimigo tem 'remnantDropChance' (20%) de soltar um Resto de Água da Vida.
    /// Se soltar, o resto já é adicionado ao inventário da Inanna na hora (+1) e a flag DroppedRemnant fica true.
    /// A flag (e o evento DropResolved) servem para a animação: aqui já sai um espectro que voa até ela.
    /// Se a Inanna já estiver no teto de restos (3), não há drop.
    /// Funciona em qualquer objeto com Health: basta adicionar o componente (já vem nos prefabs de inimigos).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class DropOnDeath : MonoBehaviour
    {
        [Header("Animação de morte")]
        [SerializeField, Min(0f)]
        float deathAnimationDuration = 0f;
        [Range(0f, 1f)] [SerializeField] float remnantDropChance = 1f;

        [Header("Efeito (provisório)")]
        [SerializeField] bool spawnSpectralFx = true;
        [SerializeField] Color fxColor = new Color(0.45f, 1f, 0.8f, 1f);
        [SerializeField] float fxHeight = 1f;

        [Tooltip("Mantém o corpo na cena (derrotado, não morto): só desliga movimento, colisão e barras.")]
        [SerializeField] bool keepBody;

        /// <summary>True se ESTA morte soltou um resto.</summary>
        public bool DroppedRemnant { get; private set; }

        /// <summary>Disparado a cada morte com o resultado do sorteio (true = dropou).</summary>
        public event System.Action<bool> DropResolved;

        Health _health;

        void Awake() => _health = GetComponent<Health>();

        void OnEnable() => _health.Died += OnDied;
        void OnDisable() => _health.Died -= OnDied;

        void OnDied()
        {
            DroppedRemnant = false;

            if (UnityEngine.Random.value < remnantDropChance)
            {
                PotionInventory inv = FindInventory();
                if (inv != null && inv.AddRemnant())
                {
                    DroppedRemnant = true;
                    if (spawnSpectralFx)
                        SpectralRemnantFx.Spawn(transform.position + Vector3.up * fxHeight, inv.transform, fxColor);
                }
            }

            DropResolved?.Invoke(DroppedRemnant);
            RemoveFromWorld();
        }

        void RemoveFromWorld()
        {
            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            if (agent)
            {
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
                agent.enabled = false;
            }

            foreach (Collider body in GetComponentsInChildren<Collider>(true))
                if (body) body.enabled = false;

            foreach (Canvas canvas in GetComponentsInChildren<Canvas>(true))
                if (canvas) canvas.enabled = false;

            if (keepBody) return;

            if (deathAnimationDuration > 0f)
            {
                Destroy(gameObject, deathAnimationDuration);
                return;
            }

            foreach (Renderer visual in GetComponentsInChildren<Renderer>(true))
                if (visual) visual.enabled = false;

            Destroy(gameObject, 0.2f);
        }

        static PotionInventory FindInventory()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            return player != null ? player.GetComponent<PotionInventory>() : null;
        }
    }
}
