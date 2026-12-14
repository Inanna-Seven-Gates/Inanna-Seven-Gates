using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Inanna.Player;

namespace Inanna.Combat
{
    /// <summary>Percepção, navegação, ações com aviso no chão e respostas comuns dos espectros Gidim.</summary>
    /// <summary>Patrulha e visão de guarda ligadas a um <see cref="GidimAIBase"/> (ex.: <see cref="GuardVision"/>).</summary>
    public interface IGuardBehaviour
    {
        /// <summary>True quando o guarda já notou a Inanna e pode partir para a luta.</summary>
        bool CanSpot();
        /// <summary>Chamado a cada quadro em que o inimigo não está lutando.</summary>
        void TickPatrol();
    }

    public abstract class GidimAIBase : MonoBehaviour, IStunnable
    {
        protected const float PlayerRadius = 0.35f;

        [Header("Referências")]
        [SerializeField] protected Transform player;
        [SerializeField] protected NavMeshAgent agent;
        [SerializeField] protected Health health;
        [SerializeField] protected EnemyHitFeedback hitFeedback;

        [Header("Percepção")]
        [SerializeField] protected float detectionRange = 10f;
        [SerializeField] protected float loseInterestRange = 14f;
        [SerializeField] protected float floorHeightTolerance = 1.1f;
        [SerializeField] protected LayerMask obstructionMask = (1 << 0) | (1 << 8) | (1 << 9);

        [Header("Aviso de ataque")]
        [SerializeField] protected bool showAttackTelegraph = true;
        [SerializeField] protected Material attackAreaMaterial;
        [SerializeField] protected Color telegraphColor = new(1f, 0.65f, 0.05f, 0.45f);
        [SerializeField] protected Color activeAttackColor = new(1f, 0.15f, 0.15f, 0.65f);
        [SerializeField] protected float groundOffset = 0.04f;

        protected Health PlayerHealth { get; private set; }
        protected PlayerProgress PlayerProgress { get; private set; }
        protected PlayerMelee PlayerMelee { get; private set; }
        protected PlayerMotor PlayerMotor { get; private set; }
        protected Vector3 SpawnPosition { get; private set; }
        /// <summary>Variação individual de velocidade, para o grupo não andar em sincronia.</summary>
        protected float SpeedVariance { get; private set; } = 1f;
        protected float StunUntil { get; private set; }
        protected bool Dead { get; private set; }
        protected float PlayerDistance => player ? FlatDistance(transform.position, player.position) : float.MaxValue;
        protected bool PlayerAlive => PlayerHealth && !PlayerHealth.IsDead;
        protected bool PlayerHidden => PlayerProgress && PlayerProgress.IsInvisible;
        protected bool IsHitStunned => hitFeedback && hitFeedback.IsHitStunned;
        protected bool IsStunned => Time.time < StunUntil || IsHitStunned;
        /// <summary>Se true, levar dano durante a preparação cancela o golpe.</summary>
        protected virtual bool InterruptedByHits => false;
        protected bool Busy => _action != null;
        protected bool ActionInterrupted { get; private set; }
        /// <summary>Comportamento de guarda (patrulha e cone de visão). Sem ele, o inimigo vê em todas as direções.</summary>
        public IGuardBehaviour Guard { get; set; }
        public bool HasTarget => _hasTarget;
        public float DetectionRange => detectionRange;

        protected bool CanTrackPlayer
        {
            get
            {
                if (!player || !PlayerAlive || PlayerHidden || !IsSameFloor() || PlayerDistance > loseInterestRange)
                {
                    _hasTarget = false;
                    return false;
                }

                if (!_hasTarget && PlayerDistance <= detectionRange && HasLineOfSight() && (Guard == null || Guard.CanSpot()))
                    _hasTarget = true;

                return _hasTarget;
            }
        }
        protected bool CanSeePlayer => CanTrackPlayer && PlayerDistance <= detectionRange && HasLineOfSight();

        protected AttackTelegraph Telegraph
        {
            get
            {
                if (_telegraph == null && showAttackTelegraph)
                {
                    float footOffset = 0f;
                    Collider body = GetComponent<Collider>();
                    if (body) footOffset = body.bounds.min.y - transform.position.y;
                    _telegraph = new AttackTelegraph(transform, footOffset + groundOffset, attackAreaMaterial);
                }
                return _telegraph;
            }
        }

        bool _hasTarget;
        Coroutine _action;
        AttackTelegraph _telegraph;
        Collider _ownCollider;
        Collider _playerCollider;

        protected void InitializeBase(float speed, float stoppingDistance)
        {
            if (!agent) agent = GetComponent<NavMeshAgent>();
            if (!health) health = GetComponent<Health>();
            if (!hitFeedback) hitFeedback = GetComponent<EnemyHitFeedback>();
            _ownCollider = GetComponent<Collider>();
            if (!player)
            {
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject) player = playerObject.transform;
            }
            SpawnPosition = transform.position;
            _baseSpeed = speed;
            SpeedVariance = Random.Range(0.92f, 1.08f);
            if (agent)
            {
                agent.speed = speed * SpeedVariance;
                agent.stoppingDistance = stoppingDistance;
                agent.updateRotation = false;
            }
            RefreshPlayerReferences();
            if (health) health.Died += HandleDeath;
        }

        protected virtual void OnDestroy()
        {
            if (health) health.Died -= HandleDeath;
            _telegraph?.Destroy();
        }

        /// <summary>Etapas comuns do Update. Retorna false quando o inimigo não deve agir neste frame.</summary>
        protected bool PrepareTick()
        {
            if (Dead) return false;
            if (!player && !FindPlayer()) return false;
            if (!EnsureAgentOnNavMesh()) return false;
            if (Time.time < StunUntil)
            {
                CancelAction();
                StopAgent();
                return false;
            }
            if (IsHitStunned) return false;
            if (!CanTrackPlayer)
            {
                CancelAction();
                if (Guard != null) Guard.TickPatrol();
                else ReturnToSpawn();
                return false;
            }
            return true;
        }

        protected void RefreshPlayerReferences()
        {
            if (!player) return;
            PlayerHealth = player.GetComponent<Health>();
            if (!PlayerHealth) PlayerHealth = player.GetComponentInChildren<Health>(true);
            PlayerProgress = player.GetComponent<PlayerProgress>();
            PlayerMelee = player.GetComponent<PlayerMelee>();
            PlayerMotor = player.GetComponent<PlayerMotor>();
            _playerCollider = player.GetComponent<Collider>();
        }

        protected bool FindPlayer()
        {
            if (player) return true;
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (!playerObject) return false;
            player = playerObject.transform;
            RefreshPlayerReferences();
            return true;
        }

        protected bool IsSameFloor()
        {
            if (!player) return false;
            Vector3 ownCenter = _ownCollider ? _ownCollider.bounds.center : transform.position + Vector3.up;
            Vector3 playerCenter = _playerCollider && _playerCollider.enabled ? _playerCollider.bounds.center : player.position + Vector3.up;
            return Mathf.Abs(ownCenter.y - playerCenter.y) <= floorHeightTolerance;
        }

        protected bool HasLineOfSight()
        {
            if (!player) return false;
            Vector3 from = _ownCollider ? _ownCollider.bounds.center : transform.position + Vector3.up;
            Vector3 to = _playerCollider && _playerCollider.enabled ? _playerCollider.bounds.center : player.position + Vector3.up;
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            return distance <= 0.1f || !Physics.Raycast(from, delta / distance, distance, obstructionMask, QueryTriggerInteraction.Ignore);
        }

        protected bool EnsureAgentOnNavMesh()
        {
            if (!agent || !agent.enabled) return false;
            if (agent.isOnNavMesh) return true;
            if (!NavMesh.SamplePosition(FootPosition, out NavMeshHit hit, 2.5f, agent.areaMask)) return false;
            if (Mathf.Abs(hit.position.y - FootPosition.y) > floorHeightTolerance) return false;
            return agent.Warp(hit.position);
        }

        protected bool SetDestination(Vector3 destination, float sampleDistance = 2.5f)
        {
            if (!agent || !agent.enabled || !agent.isOnNavMesh) return false;
            if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, sampleDistance, agent.areaMask)) return false;
            if (Mathf.Abs(hit.position.y - FootPosition.y) > floorHeightTolerance) return false;
            agent.isStopped = false;
            agent.SetDestination(hit.position);
            return true;
        }

        /// <summary>Posição dos pés: o agente fica baseOffset (escalado) acima da NavMesh.</summary>
        protected Vector3 FootPosition =>
            agent ? transform.position - Vector3.up * (agent.baseOffset * transform.lossyScale.y) : transform.position;

        float _baseSpeed;

        /// <summary>Usado pela patrulha: anda até o ponto numa fração da velocidade normal.</summary>
        /// <summary>Passa a perseguir a Inanna na hora, mesmo de longe (ex.: enlutados quando o funeral é profanado).</summary>
        public void Alert(float minimumInterestRange = 0f)
        {
            if (minimumInterestRange > 0f) loseInterestRange = Mathf.Max(loseInterestRange, minimumInterestRange);
            if (player || FindPlayer()) _hasTarget = true;
        }

        public bool GuardMoveTo(Vector3 destination, float speedMultiplier)
        {
            if (agent) agent.speed = _baseSpeed * SpeedVariance * speedMultiplier;
            return SetDestination(destination);
        }

        public void GuardStop() => StopAgent();

        public void GuardFace(Vector3 direction) => FaceDirection(direction, 360f);

        protected void StopAgent(bool clearPath = true)
        {
            if (!agent || !agent.enabled || !agent.isOnNavMesh) return;
            agent.isStopped = true;
            if (clearPath) agent.ResetPath();
        }

        protected Vector3 DirectionToPlayer()
        {
            if (!player) return transform.forward;
            Vector3 direction = player.position - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
        }

        protected void FacePlayer(float turnSpeed = 720f) => FaceDirection(DirectionToPlayer(), turnSpeed);

        protected void FaceDirection(Vector3 direction, float turnSpeed = 720f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }

        protected bool PlayerInFront(float halfAngle)
        {
            if (!player) return false;
            Vector3 direction = player.position - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.001f && Vector3.Angle(transform.forward, direction) <= halfAngle;
        }

        /// <summary>Inanna dentro do setor à frente (meio-ângulo em graus), considerando o raio do corpo dela.</summary>
        protected bool PlayerInSector(float range, float halfAngle)
        {
            if (!player) return false;
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > range + PlayerRadius) return false;
            if (distance < 0.5f) return true;
            float tolerance = Mathf.Atan2(PlayerRadius, distance) * Mathf.Rad2Deg;
            return Vector3.Angle(transform.forward, to) <= halfAngle + tolerance;
        }

        /// <summary>Inanna dentro do retângulo à frente, considerando o raio do corpo dela.</summary>
        protected bool PlayerInRect(float length, float halfWidth, float startOffset = 0f)
        {
            if (!player) return false;
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            float forward = Vector3.Dot(transform.forward, to);
            float side = Mathf.Abs(Vector3.Dot(transform.right, to));
            return forward >= startOffset - PlayerRadius && forward <= startOffset + length + PlayerRadius && side <= halfWidth + PlayerRadius;
        }

        /// <summary>Inanna começou um ataque corpo a corpo virada para este inimigo.</summary>
        protected bool PlayerAttackingTowardMe(float maxDistance, float halfAngle)
        {
            if (!PlayerMelee || !PlayerMelee.IsAttacking || PlayerDistance > maxDistance) return false;
            Vector3 toMe = transform.position - player.position;
            toMe.y = 0f;
            return toMe.sqrMagnitude > 0.001f && Vector3.Angle(player.forward, toMe) <= halfAngle;
        }

        protected void DamagePlayer(float amount, float knockback, Vector3 directionOverride = default)
        {
            if (!PlayerAlive || PlayerHidden || !IsSameFloor() || !HasLineOfSight()) return;
            Vector3 direction = directionOverride;
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = player.position - transform.position;
                direction.y = 0f;
            }
            direction = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            PlayerHealth.TakeDamage(new DamageInfo(amount, transform.position, direction, knockback, gameObject));
        }

        protected void ReturnToSpawn()
        {
            if (FlatDistance(transform.position, SpawnPosition) <= 0.35f)
            {
                StopAgent();
                return;
            }
            SetDestination(SpawnPosition);
        }

        protected static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // ---------------- Ações ----------------
        protected void RunAction(IEnumerator routine)
        {
            CancelAction();
            ActionInterrupted = false;
            _action = StartCoroutine(ActionWrapper(routine));
        }

        // As sub-rotinas são executadas aqui dentro (e não com yield return direto) para que cancelar a ação
        // pare tudo: o StopCoroutine do Unity não interrompe corrotinas aninhadas.
        IEnumerator ActionWrapper(IEnumerator routine)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                IEnumerator current = stack.Peek();
                if (!current.MoveNext())
                {
                    stack.Pop();
                    continue;
                }
                if (current.Current is IEnumerator nested)
                {
                    stack.Push(nested);
                    continue;
                }
                yield return current.Current;
            }
            _action = null;
            _telegraph?.Hide();
            OnActionFinished();
        }

        protected void CancelAction()
        {
            if (_action == null) return;
            StopCoroutine(_action);
            _action = null;
            _telegraph?.Hide();
            OnActionFinished();
        }

        /// <summary>Chamado ao fim de cada ação, concluída ou cancelada.</summary>
        protected virtual void OnActionFinished() { }

        /// <summary>
        /// Preparação do golpe: acompanha Inanna durante a fração inicial e depois trava a direção.
        /// Ao terminar, ActionInterrupted indica se o golpe deve ser abortado.
        /// </summary>
        protected IEnumerator Windup(float duration, float trackingFraction, System.Action<float> onProgress, float turnSpeed = 720f)
        {
            float start = Time.time;
            duration = Mathf.Max(0.01f, duration);
            while (Time.time - start < duration)
            {
                if (Time.time < StunUntil || (InterruptedByHits && IsHitStunned) || !CanTrackPlayer)
                {
                    ActionInterrupted = true;
                    yield break;
                }
                float t = (Time.time - start) / duration;
                if (t < trackingFraction) FacePlayer(turnSpeed);
                onProgress?.Invoke(t);
                yield return null;
            }
            onProgress?.Invoke(1f);
        }

        /// <summary>Desloca o inimigo pela NavMesh (sem atravessar paredes) e chama onStep a cada frame.</summary>
        protected IEnumerator Dash(Vector3 direction, float distance, float duration, System.Action onStep = null)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) yield break;
            direction.Normalize();
            StopAgent();
            float speed = distance / Mathf.Max(0.01f, duration);
            float end = Time.time + duration;
            while (Time.time < end)
            {
                if (Time.time < StunUntil) yield break;
                if (agent && agent.enabled && agent.isOnNavMesh) agent.Move(direction * (speed * Time.deltaTime));
                onStep?.Invoke();
                yield return null;
            }
        }

        /// <summary>Salto curto (recuo ou passo lateral) que respeita a NavMesh.</summary>
        protected IEnumerator Hop(Vector3 direction, float distance, float duration = 0.16f)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) yield break;
            if (agent && agent.enabled && agent.isOnNavMesh &&
                NavMesh.Raycast(transform.position, transform.position + direction.normalized * distance, out NavMeshHit hit, agent.areaMask))
                distance = Mathf.Max(0f, hit.distance - 0.2f);
            if (distance > 0.2f) yield return Dash(direction, distance, duration);
        }

        protected Vector3 SideDirection(int side) => Vector3.Cross(Vector3.up, DirectionToPlayer()) * side;

        public virtual void Stun(float duration)
        {
            if (duration <= 0f || health && health.IsDead) return;
            StunUntil = Mathf.Max(StunUntil, Time.time + duration);
            StunFx.Attach(transform, StunUntil - Time.time);
            CancelAction();
            StopAgent();
        }

        void HandleDeath()
        {
            Dead = true;
            CancelAction();
            StopAgent();
            if (agent) agent.enabled = false;
            OnDeath();
            enabled = false;
        }

        protected virtual void OnDeath() { }
    }
}
