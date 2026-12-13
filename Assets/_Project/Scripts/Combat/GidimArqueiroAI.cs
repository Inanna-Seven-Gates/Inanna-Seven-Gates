using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>Arqueiro: mantém distância e dispara uma flecha espectral depois de mirar (o arco brilha durante a mira).</summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class GidimArqueiroAI : GidimAIBase
    {
        [SerializeField] float moveSpeed = 3.2f;
        [SerializeField] float minPreferredDistance = 5.5f;
        [SerializeField] float maxPreferredDistance = 7.5f;
        [SerializeField] float retreatDistance = 2.5f;
        [SerializeField] float attackRange = 8f;
        [SerializeField] float projectileSpeed = 11f;
        [SerializeField] float damage = 10f;
        [SerializeField] float telegraphDuration = 0.9f;
        [SerializeField] float attackCooldown = 2.1f;

        [Header("Flecha")]
        [Tooltip("Distância que a flecha percorre antes de sumir.")]
        [SerializeField] float arrowTravelDistance = 16f;
        [SerializeField] float arrowHitRadius = 0.25f;
        [SerializeField] Color arrowColor = new(0.7f, 0.95f, 1f, 1f);
        [SerializeField] Color bowGlowColor = new(0.55f, 0.9f, 1f, 1f);

        float _nextAttack;
        Renderer _bow;
        MaterialPropertyBlock _bowBlock;
        Color _bowBaseColor = Color.white;

        protected override bool InterruptedByHits => true;
        private EnemyAnimationController animationController;

        void Awake()
        {
            animationController = GetComponent<EnemyAnimationController>();
            InitializeBase(moveSpeed, 0.2f);
            Transform bow = transform.Find("BowGreybox");
            if (bow) _bow = bow.GetComponent<Renderer>();
            if (_bow && _bow.sharedMaterial)
            {
                Material material = _bow.sharedMaterial;
                if (material.HasProperty("_BaseColor")) _bowBaseColor = material.GetColor("_BaseColor");
                else if (material.HasProperty("_Color")) _bowBaseColor = material.GetColor("_Color");
            }
            _bowBlock = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (!PrepareTick()) return;
            if (Busy) return;

            FacePlayer();
            float distance = PlayerDistance;

            if (distance < retreatDistance)
            {
                Vector3 away = transform.position - player.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f) SetDestination(transform.position + away.normalized * 2f);
                return;
            }

            if (distance > maxPreferredDistance)
            {
                SetDestination(player.position - DirectionToPlayer() * (minPreferredDistance + maxPreferredDistance) * 0.5f);
                return;
            }

            if (distance >= minPreferredDistance)
                StopAgent(false);
            else
            {
                Vector3 away = transform.position - player.position;
                away.y = 0f;
                SetDestination(transform.position + away.normalized * 1.4f);
            }

            if (distance <= attackRange && Time.time >= _nextAttack && HasLineOfSight())
                RunAction(Shoot());
        }

        IEnumerator Shoot()
        {
            StopAgent(false);

            animationController?.PlayBowDraw();

            yield return Windup(
                telegraphDuration, 1f, SetBowGlow
            );

            SetBowGlow(0f);

            if (ActionInterrupted || !HasLineOfSight()
                || PlayerDistance > attackRange + 1f)
                yield break;

            animationController?.PlayBowRelease();

            Vector3 origin = transform.position
                + Vector3.up * 0.65f
                + transform.forward * 0.4f;

            Vector3 target = player.position
                + Vector3.up * 0.8f;

            GidimArrowProjectile.Spawn(
                origin,
                target - origin,
                projectileSpeed,
                damage,
                arrowTravelDistance,
                arrowHitRadius,
                arrowColor
            );

            _nextAttack = Time.time + attackCooldown;

            yield return new WaitForSeconds(0.25f);
        }

        void SetBowGlow(float amount)
        {
            if (!_bow) return;
            if (amount <= 0f)
            {
                _bow.SetPropertyBlock(null);
                return;
            }
            Color color = Color.Lerp(_bowBaseColor, bowGlowColor * 1.6f, amount);
            _bowBlock.SetColor("_BaseColor", color);
            _bowBlock.SetColor("_Color", color);
            _bow.SetPropertyBlock(_bowBlock);
        }

        protected override void OnActionFinished()
        {
            animationController?.EndBowAttack();

            SetBowGlow(0f);

            if (_nextAttack < Time.time)
                _nextAttack = Time.time + 0.5f;
        }
    }
}
