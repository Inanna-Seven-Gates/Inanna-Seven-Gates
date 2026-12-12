using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>
    /// Guerreiro: desvia para o lado quando Inanna começa um ataque de frente e responde com a Estocada de Resposta.
    /// Ataca com o Corte Cruzado (dois cortes seguidos) e circula a Inanna enquanto se recupera.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class GidimGuerreiroAI : GidimAIBase
    {
        [SerializeField] float moveSpeed = 3.8f;
        [SerializeField] float damage = 14f;
        [SerializeField] float attackRange = 1.4f;
        [SerializeField] float counterRange = 1.7f;
        [SerializeField] float attackTelegraph = 0.55f;
        [SerializeField] float counterTelegraph = 0.5f;
        [SerializeField] float dodgeDistance = 1.5f;
        [SerializeField] float dodgeCooldown = 3f;
        [SerializeField] float attackCooldown = 1.5f;
        [SerializeField] float knockback = 1.8f;

        [Header("Corte Cruzado")]
        [SerializeField] float crossCutAngle = 140f;
        [Tooltip("Preparação do segundo corte. Somada aos 0,1 s do primeiro, deve passar da invulnerabilidade da Inanna (0,6 s) para os dois cortes acertarem.")]
        [SerializeField] float secondCutTelegraph = 0.55f;

        [Header("Esquiva e Estocada de Resposta")]
        [SerializeField] float dodgeTriggerDistance = 3.2f;
        [SerializeField] float dodgeDuration = 0.2f;
        [SerializeField] float counterWidth = 0.7f;
        [SerializeField] float counterLunge = 0.8f;

        [Header("Movimento")]
        [SerializeField] float strafeDistance = 2.4f;

        float _nextDodge;
        float _nextAttack;
        bool _previousPlayerAttack;
        bool _committed;
        bool _hitLanded;
        int _strafeSide = 1;
        float _nextStrafeSwitch;

        void Awake() => InitializeBase(moveSpeed, 0.1f);

        void Update()
        {
            bool playerAttacking = PlayerMelee && PlayerMelee.IsAttacking;
            bool attackStarted = playerAttacking && !_previousPlayerAttack;
            _previousPlayerAttack = playerAttacking;
            if (!PrepareTick()) return;

            if (attackStarted && !_committed && Time.time >= _nextDodge && PlayerAttackingTowardMe(dodgeTriggerDistance, 60f))
            {
                RunAction(DodgeAndCounter());
                return;
            }

            if (Busy) return;
            FacePlayer();

            if (Time.time >= _nextAttack)
            {
                if (PlayerDistance <= attackRange + 0.1f) RunAction(CrossCut());
                else SetDestination(player.position);
                return;
            }
            Strafe();
        }

        void Strafe()
        {
            if (Time.time >= _nextStrafeSwitch)
            {
                _strafeSide = Random.value < 0.5f ? -1 : 1;
                _nextStrafeSwitch = Time.time + Random.Range(1f, 2f);
            }
            Vector3 fromPlayer = transform.position - player.position;
            fromPlayer.y = 0f;
            if (fromPlayer.sqrMagnitude < 0.01f) fromPlayer = -transform.forward;
            Vector3 offset = Quaternion.Euler(0f, 30f * _strafeSide, 0f) * fromPlayer.normalized * strafeDistance;
            if (!SetDestination(player.position + offset, 1.5f)) _strafeSide = -_strafeSide;
        }

        IEnumerator DodgeAndCounter()
        {
            _nextDodge = Time.time + dodgeCooldown;
            Vector3 toPlayer = DirectionToPlayer();
            Vector3 side = Vector3.Cross(Vector3.up, toPlayer) * (Random.value < 0.5f ? 1f : -1f);
            if (!HasRoom(side))
                side = HasRoom(-side) ? -side : -toPlayer;
            yield return Dash(side, dodgeDistance, dodgeDuration);
            yield return CounterThrust();
        }

        bool HasRoom(Vector3 direction) =>
            agent && agent.enabled && agent.isOnNavMesh &&
            !NavMesh.Raycast(transform.position, transform.position + direction * dodgeDistance, out _, agent.areaMask);

        IEnumerator CounterThrust()
        {
            if (!CanTrackPlayer) yield break;
            AttackTelegraph telegraph = Telegraph;
            telegraph?.ShowRect(counterRange + counterLunge, counterWidth, telegraphColor);
            yield return Windup(counterTelegraph, 0.6f, t => telegraph?.SetProgress(t));
            if (ActionInterrupted) yield break;

            _committed = true;
            _hitLanded = false;
            telegraph?.SetColor(activeAttackColor);
            yield return Dash(transform.forward, counterLunge, 0.12f, TryCounterHit);
            TryCounterHit();
            yield return new WaitForSeconds(0.15f);
            telegraph?.Hide();
            _committed = false;
            yield return new WaitForSeconds(0.35f);
        }

        void TryCounterHit()
        {
            if (_hitLanded || !PlayerInRect(counterRange, counterWidth * 0.5f)) return;
            _hitLanded = true;
            DamagePlayer(damage, knockback, transform.forward);
        }

        IEnumerator CrossCut()
        {
            StopAgent();
            AttackTelegraph telegraph = Telegraph;
            float halfAngle = crossCutAngle * 0.5f;

            telegraph?.ShowSector(crossCutAngle, attackRange, telegraphColor);
            yield return Windup(attackTelegraph, 0.6f, t => telegraph?.SetProgress(t));
            if (ActionInterrupted) yield break;
            _committed = true;
            telegraph?.SetColor(activeAttackColor);
            if (PlayerInSector(attackRange, halfAngle)) DamagePlayer(damage, knockback);
            yield return new WaitForSeconds(0.1f);

            telegraph?.ShowSector(crossCutAngle, attackRange, telegraphColor);
            yield return Windup(secondCutTelegraph, 0.5f, t => telegraph?.SetProgress(t));
            if (ActionInterrupted) yield break;
            telegraph?.SetColor(activeAttackColor);
            if (PlayerInSector(attackRange, halfAngle)) DamagePlayer(damage, knockback);
            yield return new WaitForSeconds(0.12f);
            telegraph?.Hide();
            _committed = false;
            yield return new WaitForSeconds(0.35f);
        }

        protected override void OnActionFinished()
        {
            _committed = false;
            _nextAttack = Time.time + attackCooldown;
        }
    }
}
