using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>
    /// Neti, segundo encontro (P4): guarda e contra-ataque. A Postura de Guarda avança devagar contra a Inanna
    /// bloqueando tudo que vem pela frente; golpe bloqueado vira contragolpe imediato (duplo a partir da fase 2).
    /// Pune quem fica nas costas com o giro, quem foge com a muralha de lanças e quem hesita a meia distância
    /// com o anel de explosões. Chama guerreiros e arqueiros conforme perde vida.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class NetiGuardianAI : NetiBossBase
    {
        [Header("Postura de Guarda")]
        [SerializeField] float guardDuration = 2f;
        [SerializeField] float guardDurationLate = 1.3f;
        [SerializeField] float guardWalkSpeed = 1.6f;
        [SerializeField] float riposteAngle = 140f;
        [SerializeField] float riposteRange = 2.3f;
        [SerializeField] float riposteTelegraph = 0.28f;
        [SerializeField] float riposteDamage = 16f;
        [SerializeField] float reactiveGuardCooldown = 2.5f;

        [Header("Combo de Cajado")]
        [SerializeField] float comboAngle = 120f;
        [SerializeField] float comboRange = 2.2f;
        [SerializeField] float comboFirstTelegraph = 0.45f;
        [Tooltip("Deve passar da invulnerabilidade da Inanna (0,6 s) para os dois golpes acertarem.")]
        [SerializeField] float comboSecondTelegraph = 0.62f;
        [SerializeField] float comboDamage = 14f;

        [Header("Giro")]
        [SerializeField] float spinRange = 2.6f;
        [SerializeField] float spinTelegraph = 0.6f;
        [SerializeField] float spinDamage = 16f;
        [SerializeField] float spinKnockback = 6f;

        [Header("Estocada Longa")]
        [SerializeField] float thrustLength = 1.8f;
        [SerializeField] float thrustWidth = 0.9f;
        [SerializeField] float thrustLunge = 3f;
        [SerializeField] float thrustTelegraph = 0.55f;
        [SerializeField] float thrustDamage = 17f;

        [Header("Lanças")]
        [SerializeField] int wallCount = 7;
        [SerializeField] float wallSpacing = 1.3f;
        [SerializeField] float wallRadius = 1.1f;
        [SerializeField] float wallDelay = 0.7f;
        [SerializeField] float wallStep = 0.09f;
        [SerializeField] int ringCount = 8;
        [SerializeField] float ringRadius = 3.6f;
        [SerializeField] float ringBurstRadius = 1.4f;
        [SerializeField] float ringDelay = 0.9f;
        [SerializeField] float burstDamage = 14f;
        [SerializeField] float spearSpeed = 12f;
        [SerializeField] float spearDamage = 11f;

        [Header("Ritmo")]
        [SerializeField] float preferredDistance = 2.8f;
        [SerializeField] float knockback = 3f;
        [SerializeField] Vector2 repositionTime = new(0.45f, 0.9f);
        [SerializeField] float lateTelegraphScale = 0.82f;

        float _guardUntil;
        float _nextReactiveGuard;
        bool _riposteQueued;

        bool Guarding => Time.time < _guardUntil;
        float Tempo => Phase >= 2 ? lateTelegraphScale : 1f;

        protected override void Awake()
        {
            base.Awake();
            if (health)
            {
                health.DamageReceivedModifier = ModifyIncomingDamage;
                health.DamageBlocked = OnDamageBlocked;
            }
        }

        protected override void Think()
        {
            FacePlayer();
            if (Time.time >= _nextReactiveGuard && PlayerAttackingTowardMe(3.2f, 50f) && PlayerInFront(70f))
            {
                _nextReactiveGuard = Time.time + reactiveGuardCooldown;
                RunAction(Guard());
                return;
            }

            float distance = PlayerDistance;
            float guard = distance <= 4.5f ? 1f : 0.3f;
            float combo = distance <= comboRange + 0.3f ? 1.2f : 0f;
            float spin = distance <= spinRange ? (PlayerBehind() ? 3f : 0.3f) : 0f;
            float thrust = distance > 2f && distance <= thrustLength + thrustLunge ? 1.1f : 0f;
            float wall = distance >= 4f ? 1.3f : 0.2f;
            float ring = distance >= 2.2f && distance <= 5f ? 0.8f : 0f;
            float fan = distance >= 5f ? 0.9f : 0f;
            switch (ChooseWeighted(guard, combo, spin, thrust, wall, ring, fan))
            {
                case 0: RunAction(Guard()); break;
                case 1: RunAction(Combo()); break;
                case 2: RunAction(SpinAttack()); break;
                case 3: RunAction(Thrust()); break;
                case 4: RunAction(Wall()); break;
                case 5: RunAction(Ring()); break;
                case 6: RunAction(Fan()); break;
                default: SetDestination(player.position); break;
            }
        }

        float ModifyIncomingDamage(DamageInfo info)
        {
            if (!Guarding) return 1f;
            Vector3 direction = info.SourcePosition - transform.position;
            direction.y = 0f;
            bool front = direction.sqrMagnitude < 0.001f || Vector3.Dot(transform.forward, direction.normalized) >= 0.25f;
            return front ? 0f : 1f;
        }

        void OnDamageBlocked(DamageInfo info)
        {
            if (!Guarding) return;
            if (info.IsMelee && PlayerMelee) PlayerMelee.CancelAttack();
            _riposteQueued = true;
        }

        IEnumerator Guard()
        {
            _riposteQueued = false;
            _guardUntil = Time.time + (Phase >= 2 ? guardDurationLate : guardDuration);
            AttackTelegraph t = Telegraph;
            t?.ShowSector(150f, 1.5f, guardColor, 1f);
            if (agent) agent.speed = guardWalkSpeed;
            while (Guarding && !_riposteQueued)
            {
                FacePlayer(260f);
                if (PlayerDistance > 1.6f) SetDestination(player.position);
                else StopAgent(false);
                yield return null;
            }
            if (agent) agent.speed = moveSpeed * SpeedVariance;
            _guardUntil = 0f;
            t?.Hide();
            if (!_riposteQueued)
            {
                yield return Reposition(0.3f, preferredDistance);
                yield break;
            }
            _riposteQueued = false;
            yield return SectorStrike(riposteAngle, riposteRange, riposteTelegraph, riposteDamage, knockback * 1.4f, 0.9f, 0.5f);
            if (Phase >= 2 && !ActionInterrupted)
                yield return SectorStrike(riposteAngle, riposteRange + 0.3f, 0.62f, riposteDamage, knockback * 1.8f, 0.7f, 0.6f);
            yield return AfterAttack();
        }

        IEnumerator Combo()
        {
            yield return SectorStrike(comboAngle, comboRange, comboFirstTelegraph * Tempo, comboDamage, knockback, 0.6f, 0.4f);
            if (ActionInterrupted) yield break;
            yield return SectorStrike(comboAngle, comboRange, comboSecondTelegraph, comboDamage, knockback * 1.5f, 0.5f, 0.4f);
            if (Phase >= 3 && !ActionInterrupted)
                yield return Spin(spinRange, 0.62f, spinDamage, spinKnockback);
            yield return AfterAttack();
        }

        IEnumerator SpinAttack()
        {
            yield return Spin(spinRange, spinTelegraph * Tempo, spinDamage, spinKnockback);
            yield return AfterAttack();
        }

        IEnumerator Thrust()
        {
            yield return LungeStrike(thrustLength, thrustWidth, thrustLunge, 0.22f, thrustTelegraph * Tempo, thrustDamage, knockback);
            yield return AfterAttack();
        }

        IEnumerator Wall()
        {
            StopAgent();
            yield return Recover(0.25f);
            Vector3 direction = DirectionToPlayer();
            SpearWall(direction, wallCount, wallSpacing, wallDelay * Tempo, wallStep, wallRadius, burstDamage, knockback);
            if (Phase >= 2)
            {
                SpearWall(Quaternion.Euler(0f, 25f, 0f) * direction, wallCount, wallSpacing, wallDelay * Tempo + 0.3f, wallStep, wallRadius, burstDamage, knockback);
                SpearWall(Quaternion.Euler(0f, -25f, 0f) * direction, wallCount, wallSpacing, wallDelay * Tempo + 0.3f, wallStep, wallRadius, burstDamage, knockback);
            }
            yield return Recover(0.4f);
            yield return AfterAttack();
        }

        IEnumerator Ring()
        {
            StopAgent();
            yield return Recover(0.2f);
            SpearRing(transform.position, ringCount, ringRadius, ringBurstRadius, ringDelay * Tempo, burstDamage, knockback * 1.5f);
            if (Phase >= 3) SpearRing(transform.position, ringCount + 4, ringRadius + 2.4f, ringBurstRadius, ringDelay * Tempo + 0.45f, burstDamage, knockback);
            yield return Recover(0.5f);
            yield return AfterAttack();
        }

        IEnumerator Fan()
        {
            yield return SpearFan(Phase >= 2 ? 5 : 3, 40f, 0.5f * Tempo, spearSpeed, spearDamage, Phase >= 3 ? 2 : 1);
            yield return AfterAttack();
        }

        IEnumerator AfterAttack()
        {
            if (Random.value < 0.3f) yield return Backstep(1.6f);
            yield return Reposition(Random.Range(repositionTime.x, repositionTime.y) * (Phase >= 2 ? 0.7f : 1f), preferredDistance);
        }

        protected override void OnActionFinished()
        {
            base.OnActionFinished();
            _guardUntil = 0f;
            _riposteQueued = false;
            if (agent) agent.speed = moveSpeed * SpeedVariance;
        }

        protected override void OnDeath()
        {
            base.OnDeath();
            if (!health) return;
            health.DamageReceivedModifier = null;
            health.DamageBlocked = null;
        }
    }
}
