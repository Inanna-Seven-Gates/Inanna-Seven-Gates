using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>
    /// Neti, primeiro encontro (P1). Ensina a luta: invoca duas levas e fica protegido enquanto elas vivem,
    /// atacando de longe sem parar de se mover (é a hora de usar o Anel com o Cetro). Sem escudo, alterna
    /// varredura, estocada, investida, leque de lanças e explosões, sempre circulando a Inanna entre os golpes.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class NetiTutorialAI : NetiBossBase
    {
        [SerializeField] string ringHint = "Empunhe o Cetro e use o Anel (botão direito) para atordoar os inimigos ao redor.";

        [Header("Distâncias")]
        [SerializeField] float preferredDistance = 3.6f;
        [SerializeField] float shieldedDistance = 6.5f;
        [SerializeField] float shieldedAttackInterval = 2.2f;

        [Header("Varredura")]
        [SerializeField] float sweepAngle = 150f;
        [SerializeField] float sweepRange = 2.4f;
        [SerializeField] float sweepTelegraph = 0.6f;
        [SerializeField] float sweepDamage = 12f;

        [Header("Estocada do Cajado")]
        [SerializeField] float thrustLength = 1.6f;
        [SerializeField] float thrustWidth = 0.8f;
        [SerializeField] float thrustLunge = 2f;
        [SerializeField] float thrustTelegraph = 0.55f;
        [SerializeField] float thrustDamage = 14f;

        [Header("Investida")]
        [SerializeField] float dashLength = 4.5f;
        [SerializeField] float dashTelegraph = 0.6f;
        [SerializeField] float dashDamage = 14f;

        [Header("Lanças")]
        [SerializeField] int fanCount = 3;
        [SerializeField] int fanCountPhase2 = 5;
        [SerializeField] float fanSpread = 36f;
        [SerializeField] float fanTelegraph = 0.5f;
        [SerializeField] float spearSpeed = 10f;
        [SerializeField] float spearDamage = 9f;
        [SerializeField] float burstRadius = 1.3f;
        [SerializeField] float burstDelay = 1f;
        [SerializeField] float burstDamage = 11f;

        [Header("Ritmo")]
        [SerializeField] float knockback = 2.5f;
        [SerializeField] Vector2 repositionTime = new(0.6f, 1.1f);
        [SerializeField] float phase2TelegraphScale = 0.85f;

        float _nextShieldedAttack;
        bool _shieldedFan;

        float Tempo => Phase >= 2 ? phase2TelegraphScale : 1f;

        protected override void Think()
        {
            if (Shielded)
            {
                ThinkShielded();
                return;
            }

            FacePlayer();
            float distance = PlayerDistance;
            float sweep = distance <= sweepRange + 0.3f ? 1.2f : 0f;
            float thrust = distance <= thrustLength + thrustLunge ? 1f : 0f;
            float dash = distance >= 3f && distance <= dashLength + 1f ? 0.9f : 0f;
            float fan = distance >= 3.5f ? 0.9f : 0.2f;
            float rain = distance >= 2.5f ? 0.7f : 0.2f;
            switch (ChooseWeighted(sweep, thrust, dash, fan, rain))
            {
                case 0: RunAction(Sweep()); break;
                case 1: RunAction(StaffThrust()); break;
                case 2: RunAction(DashStrike()); break;
                case 3: RunAction(Fan()); break;
                case 4: RunAction(Rain()); break;
                default: SetDestination(player.position); break;
            }
        }

        void ThinkShielded()
        {
            if (Time.time >= _nextShieldedAttack && HasLineOfSight())
            {
                _nextShieldedAttack = Time.time + shieldedAttackInterval;
                _shieldedFan = !_shieldedFan;
                RunAction(_shieldedFan ? Fan() : Rain());
                return;
            }
            RunAction(Reposition(0.5f, shieldedDistance, 1.5f));
        }

        protected override void OnWaveSummoned(SummonWave wave)
        {
            _nextShieldedAttack = Time.time + 1.5f;
            if (PlayerProgress && PlayerProgress.HasRing && PlayerProgress.HasScepter) ShowHint(ringHint, 0f);
        }

        IEnumerator Sweep()
        {
            yield return SectorStrike(sweepAngle, sweepRange, sweepTelegraph * Tempo, sweepDamage, knockback, 0.6f, 0.3f);
            yield return AfterAttack();
        }

        IEnumerator StaffThrust()
        {
            yield return LungeStrike(thrustLength, thrustWidth, thrustLunge, 0.18f, thrustTelegraph * Tempo, thrustDamage, knockback);
            yield return AfterAttack();
        }

        IEnumerator DashStrike()
        {
            yield return LungeStrike(0.6f, 1f, dashLength, 0.28f, dashTelegraph * Tempo, dashDamage, knockback * 1.4f, 0.75f);
            yield return AfterAttack();
        }

        IEnumerator Fan()
        {
            if (PlayerDistance < 2.5f) yield return Backstep(2.2f);
            yield return SpearFan(Phase >= 2 ? fanCountPhase2 : fanCount, fanSpread, fanTelegraph * Tempo, spearSpeed, spearDamage);
            if (!Shielded) yield return AfterAttack();
        }

        IEnumerator Rain()
        {
            yield return SpearRain(Phase >= 2 ? 3 : 2, burstRadius, burstDelay * Tempo, 0.45f, burstDamage, knockback);
            if (!Shielded) yield return AfterAttack();
        }

        IEnumerator AfterAttack()
        {
            if (Random.value < 0.35f) yield return Backstep(1.8f);
            yield return Reposition(Random.Range(repositionTime.x, repositionTime.y), preferredDistance);
        }
    }
}
