using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>
    /// Baluarte: escudo frontal que reduz o dano e gira devagar, então flanquear compensa.
    /// Pancada Frontal (avança e empurra), Impacto Sísmico (faixa à frente que fere e deixa lenta)
    /// e Postura Fincada (bloqueia golpes corpo a corpo frontais, interrompe e devolve dano).
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class GidimBaluarteAI : GidimAIBase
    {
        [SerializeField] float moveSpeed = 2.5f;
        [SerializeField] float bashDamage = 16f;
        [SerializeField] float quakeDamage = 14f;
        [SerializeField] float blockedMeleeDamage = 5f;
        [SerializeField] float shieldReduction = 0.35f;
        [SerializeField] float bashTelegraph = 0.65f;
        [SerializeField] float bashAdvance = 1.8f;
        [SerializeField] float quakeTelegraph = 0.85f;
        [SerializeField] float quakeRange = 3.5f;
        [SerializeField] float quakeHalfWidth = 0.6f;
        [SerializeField] float plantedDuration = 1.5f;
        [SerializeField] float postureCooldown = 6f;

        [Header("Movimento")]
        [Tooltip("Velocidade de giro em graus por segundo. Baixa de propósito para que flanquear funcione.")]
        [SerializeField] float turnSpeed = 150f;

        [Header("Pancada Frontal")]
        [SerializeField] float bashWidth = 1.2f;
        [SerializeField] float bashReach = 1.2f;
        [SerializeField] float bashDuration = 0.25f;
        [SerializeField] float bashKnockback = 6f;
        [SerializeField] float bashCooldown = 1.7f;

        [Header("Impacto Sísmico")]
        [Range(0.1f, 1f)] [SerializeField] float quakeSlowMultiplier = 0.6f;
        [SerializeField] float quakeSlowDuration = 2f;
        [SerializeField] float quakeCooldown = 2.2f;

        [Header("Postura Fincada")]
        [SerializeField] float blockedKnockback = 3f;
        [SerializeField] Color plantedColor = new(0.3f, 0.6f, 1f, 0.5f);

        [Header("Investida de Escudo")]
        [SerializeField] float chargeMinRange = 4f;
        [SerializeField] float chargeMaxRange = 8f;
        [SerializeField] float chargeDistance = 5.5f;
        [SerializeField] float chargeTelegraph = 0.8f;
        [SerializeField] float chargeDuration = 0.45f;
        [SerializeField] float chargeRecovery = 0.9f;

        [Header("Escolha de golpe")]
        [SerializeField] float bashWeight = 1f;
        [SerializeField] float quakeWeight = 0.9f;
        [SerializeField] float plantWeight = 0.6f;
        [SerializeField] float chargeWeight = 1.2f;

        enum Move { None, Bash, Quake, Plant, Charge }

        Transform _shield;
        Move _lastMove;
        float _nextAttack;
        float _nextPosture;
        float _plantedUntil;
        bool _hitLanded;

        public bool IsPlanted => Time.time < _plantedUntil;

        void Awake()
        {
            InitializeBase(moveSpeed, 1.0f);
            _shield = transform.Find("ShieldGreybox");
            if (health)
            {
                health.DamageReceivedModifier = ModifyIncomingDamage;
                health.DamageBlocked = OnDamageBlocked;
            }
        }

        void Update()
        {
            if (!PrepareTick()) return;
            if (_shield) _shield.rotation = Quaternion.LookRotation(transform.forward, Vector3.up);
            if (Busy) return;

            FacePlayer(turnSpeed);
            float distance = PlayerDistance;
            bool ready = Time.time >= _nextAttack;

            if (Time.time >= _nextPosture && PlayerAttackingTowardMe(3f, 50f) && PlayerInFront(60f))
            {
                _lastMove = Move.Plant;
                RunAction(PlantShield(false));
                return;
            }

            if (ready && PlayerInFront(40f))
            {
                Move move = ChooseMove(distance);
                if (move != Move.None)
                {
                    _lastMove = move;
                    RunAction(move switch
                    {
                        Move.Bash => ShieldBash(),
                        Move.Quake => Earthquake(),
                        Move.Charge => ShieldCharge(),
                        _ => PlantShield(true),
                    });
                    return;
                }
            }

            if (distance > 1.8f) SetDestination(player.position);
            else StopAgent(false);
        }

        Move ChooseMove(float distance)
        {
            float bashRange = bashAdvance + bashReach - 0.2f;
            float bash = distance <= bashRange ? bashWeight : 0f;
            float quake = distance <= quakeRange ? quakeWeight * (distance > bashRange ? 2f : 1f) : 0f;
            float plant = distance <= bashRange && Time.time >= _nextPosture ? plantWeight : 0f;
            float charge = distance >= chargeMinRange && distance <= chargeMaxRange ? chargeWeight : 0f;
            switch (_lastMove)
            {
                case Move.Bash: bash *= 0.35f; break;
                case Move.Quake: quake = distance > bashRange ? 0f : quake * 0.35f; break;
                case Move.Plant: plant = 0f; break;
                case Move.Charge: charge *= 0.3f; break;
            }
            float total = bash + quake + plant + charge;
            if (total <= 0f) return Move.None;
            float roll = Random.value * total;
            if (roll < bash) return Move.Bash;
            if (roll < bash + quake) return Move.Quake;
            if (roll < bash + quake + charge) return Move.Charge;
            return Move.Plant;
        }

        float ModifyIncomingDamage(DamageInfo info)
        {
            if (!IsAttackerInFront(info.SourcePosition)) return 1f;
            if (IsPlanted && info.IsMelee) return 0f;
            return 1f - shieldReduction;
        }

        void OnDamageBlocked(DamageInfo info)
        {
            if (!IsPlanted || !info.IsMelee || !IsAttackerInFront(info.SourcePosition)) return;
            if (!PlayerHealth || PlayerHealth.IsDead) return;

            Vector3 direction = info.SourcePosition - transform.position;
            direction.y = 0f;
            Vector3 knockbackDirection = direction.sqrMagnitude > 0.001f ? direction.normalized : transform.forward;
            if (PlayerMelee) PlayerMelee.CancelAttack();
            PlayerHealth.TakeDamage(new DamageInfo(blockedMeleeDamage, transform.position, knockbackDirection, blockedKnockback, gameObject));
        }

        bool IsAttackerInFront(Vector3 sourcePosition)
        {
            Vector3 direction = sourcePosition - transform.position;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.001f && Vector3.Dot(transform.forward, direction.normalized) >= 0.35f;
        }

        IEnumerator ShieldBash()
        {
            StopAgent();
            AttackTelegraph telegraph = Telegraph;
            telegraph?.ShowRect(bashAdvance + bashReach, bashWidth, telegraphColor);
            yield return Windup(bashTelegraph, 0.5f, t => telegraph?.SetProgress(t), turnSpeed);
            if (ActionInterrupted) yield break;

            telegraph?.SetColor(activeAttackColor);
            _hitLanded = false;
            yield return Dash(transform.forward, bashAdvance, bashDuration, TryBashHit);
            TryBashHit();
            yield return new WaitForSeconds(0.15f);
            telegraph?.Hide();
            _nextAttack = Time.time + bashCooldown;
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator ShieldCharge()
        {
            StopAgent();
            AttackTelegraph telegraph = Telegraph;
            telegraph?.ShowRect(chargeDistance + bashReach, bashWidth, telegraphColor);
            yield return Windup(chargeTelegraph, 0.6f, t => telegraph?.SetProgress(t), turnSpeed);
            if (ActionInterrupted) yield break;

            telegraph?.SetColor(activeAttackColor);
            _hitLanded = false;
            yield return Dash(transform.forward, chargeDistance, chargeDuration, TryBashHit);
            TryBashHit();
            yield return new WaitForSeconds(0.15f);
            telegraph?.Hide();
            _nextAttack = Time.time + bashCooldown;
            yield return new WaitForSeconds(chargeRecovery);
        }

        void TryBashHit()
        {
            if (_hitLanded || !PlayerInRect(bashReach, bashWidth * 0.5f)) return;
            _hitLanded = true;
            DamagePlayer(bashDamage, bashKnockback, transform.forward);
        }

        IEnumerator Earthquake()
        {
            StopAgent();
            AttackTelegraph telegraph = Telegraph;
            telegraph?.ShowRect(quakeRange, quakeHalfWidth * 2f, telegraphColor);
            yield return Windup(quakeTelegraph, 0.4f, t => telegraph?.SetProgress(t), turnSpeed);
            if (ActionInterrupted) yield break;

            telegraph?.SetColor(activeAttackColor);
            if (PlayerInRect(quakeRange, quakeHalfWidth) && PlayerAlive && !PlayerHidden && IsSameFloor())
            {
                DamagePlayer(quakeDamage, 2f);
                if (PlayerMotor) PlayerMotor.ApplySlow(quakeSlowMultiplier, quakeSlowDuration);
            }
            yield return new WaitForSeconds(0.2f);
            telegraph?.Hide();
            _nextAttack = Time.time + quakeCooldown;
            yield return new WaitForSeconds(0.8f);
        }

        IEnumerator PlantShield(bool followWithBash)
        {
            StopAgent();
            _plantedUntil = Time.time + plantedDuration;
            _nextPosture = Time.time + postureCooldown;
            Telegraph?.ShowSector(120f, 1.4f, plantedColor, 1f);
            while (IsPlanted) yield return null;
            _plantedUntil = 0f;
            if (followWithBash && PlayerDistance <= bashAdvance + bashReach && PlayerInFront(50f))
            {
                _lastMove = Move.Bash;
                yield return ShieldBash();
            }
        }

        protected override void OnActionFinished()
        {
            _plantedUntil = 0f;
            if (_nextAttack < Time.time) _nextAttack = Time.time + 0.5f;
        }

        protected override void OnDeath()
        {
            if (!health) return;
            health.DamageReceivedModifier = null;
            health.DamageBlocked = null;
        }
    }
}
