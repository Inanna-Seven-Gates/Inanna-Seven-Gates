using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>
    /// Neti, último encontro (P7): agressivo e variado. Encadeia investidas, combo de três golpes, leque de
    /// lanças, chuva de explosões, muralhas e anéis de lanças, e some para reaparecer nas costas da Inanna.
    /// Entre os golpes circula e, quando ela foge, recua e atira. Mesmo com o Manto, bombardeia a última posição
    /// vista. Cada fase fica mais rápida; na última, explosões caem sobre ela sem parar.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class NetiWardenAI : NetiBossBase
    {
        [Header("Investida Espectral")]
        [SerializeField] float dashLength = 5f;
        [SerializeField] float dashWidth = 1f;
        [SerializeField] float dashTelegraph = 0.48f;
        [SerializeField] float dashDuration = 0.24f;
        [SerializeField] float dashDamage = 17f;
        [SerializeField] int[] dashChainByPhase = { 2, 3, 4 };

        [Header("Combo Triplo")]
        [SerializeField] float comboAngle = 130f;
        [SerializeField] float comboRange = 2.2f;
        [SerializeField] float comboFirstTelegraph = 0.42f;
        [Tooltip("Preparações seguintes; devem passar da invulnerabilidade da Inanna (0,6 s).")]
        [SerializeField] float comboNextTelegraph = 0.62f;
        [SerializeField] float comboDamage = 14f;
        [SerializeField] float finisherAngle = 220f;
        [SerializeField] float finisherRange = 2.8f;
        [SerializeField] float finisherDamage = 20f;

        [Header("Lanças")]
        [SerializeField] int[] fanCountByPhase = { 5, 7, 9 };
        [SerializeField] float fanSpread = 56f;
        [SerializeField] float fanTelegraph = 0.5f;
        [SerializeField] float spearSpeed = 13f;
        [SerializeField] float spearDamage = 11f;
        [SerializeField] int[] rainCountByPhase = { 3, 5, 6 };
        [SerializeField] float burstRadius = 1.4f;
        [SerializeField] float burstDelay = 0.85f;
        [SerializeField] float burstInterval = 0.32f;
        [SerializeField] float burstDamage = 15f;
        [SerializeField] float hiddenBurstInterval = 1.4f;
        [SerializeField] float lastPhaseRainInterval = 3f;

        [Header("Teleporte")]
        [SerializeField] float blinkWarning = 0.4f;
        [SerializeField] float blinkStrikeTelegraph = 0.5f;

        [Header("Giro")]
        [SerializeField] float spinRange = 2.7f;
        [SerializeField] float spinTelegraph = 0.55f;
        [SerializeField] float spinDamage = 16f;

        [Header("Ritmo")]
        [SerializeField] float preferredDistance = 3.2f;
        [SerializeField] float kiteDistance = 6.5f;
        [SerializeField] float knockback = 3f;
        [SerializeField] float[] tempoByPhase = { 1f, 0.85f, 0.72f };
        [SerializeField] float[] speedByPhase = { 1f, 1.2f, 1.35f };
        [SerializeField] Vector2 repositionTime = new(0.35f, 0.75f);

        float _nextHiddenBurst;
        float _nextPassiveRain;

        int PhaseIndex => Mathf.Clamp(Phase - 1, 0, 2);
        float Tempo => tempoByPhase[Mathf.Min(PhaseIndex, tempoByPhase.Length - 1)];
        int ByPhase(int[] values) => values[Mathf.Min(PhaseIndex, values.Length - 1)];

        protected override void Update()
        {
            base.Update();
            if (Phase >= 3 && Activated && !Dead && !IsStunned && PlayerAlive && !PlayerHidden && Time.time >= _nextPassiveRain)
            {
                _nextPassiveRain = Time.time + lastPhaseRainInterval;
                SpawnBurst(player.position, burstRadius, burstDelay, burstDamage, knockback);
            }
        }

        protected override void Think()
        {
            FacePlayer();
            float distance = PlayerDistance;

            float dash = distance >= 2.5f && distance <= dashLength + 1.5f ? 1.2f : 0f;
            float combo = distance <= comboRange + 0.4f ? 1.3f : 0f;
            float fan = distance >= 3.5f ? 1f : 0f;
            float rain = distance >= 2f ? 0.9f : 0.3f;
            float spin = distance <= spinRange ? (PlayerBehind() ? 3f : 0.4f) : 0f;
            float blink = distance >= 3f ? 0.8f + 0.2f * Phase : 0.3f;
            float ring = distance <= 4.5f ? 0.7f : 0f;
            float wall = distance >= 4f ? 0.9f : 0f;
            switch (ChooseWeighted(dash, combo, fan, rain, spin, blink, ring, wall))
            {
                case 0: RunAction(DashChain()); break;
                case 1: RunAction(TripleCombo()); break;
                case 2: RunAction(Fan()); break;
                case 3: RunAction(Rain()); break;
                case 4: RunAction(SpinAttack()); break;
                case 5: RunAction(BlinkStrike()); break;
                case 6: RunAction(Ring()); break;
                case 7: RunAction(Wall()); break;
                default: SetDestination(player.position); break;
            }
        }

        protected override IEnumerator OnPhaseChanged(int phase)
        {
            if (agent) agent.speed = moveSpeed * SpeedVariance * speedByPhase[Mathf.Min(phase - 1, speedByPhase.Length - 1)];
            _nextPassiveRain = Time.time + 2f;
            yield return Roar();
            SpearRing(transform.position, 10, 4.5f, 1.3f, 0.8f, burstDamage, knockback);
            yield return Rain();
        }

        protected override void WhilePlayerHidden()
        {
            base.WhilePlayerHidden();
            if (Time.time < _nextHiddenBurst) return;
            _nextHiddenBurst = Time.time + hiddenBurstInterval;
            Vector2 jitter = Random.insideUnitCircle * 1.5f;
            SpawnBurst(LastKnownPlayerPosition + new Vector3(jitter.x, 0f, jitter.y), burstRadius, burstDelay, burstDamage, knockback);
        }

        IEnumerator DashChain()
        {
            int count = ByPhase(dashChainByPhase);
            for (int i = 0; i < count; i++)
            {
                yield return LungeStrike(0.6f, dashWidth, dashLength, dashDuration, dashTelegraph * Tempo, dashDamage, knockback * 1.3f, 0.75f);
                if (ActionInterrupted) yield break;
                if (i < count - 1) yield return Recover(0.18f);
            }
            yield return AfterAttack();
        }

        IEnumerator TripleCombo()
        {
            yield return SectorStrike(comboAngle, comboRange, comboFirstTelegraph * Tempo, comboDamage, knockback, 0.6f, 0.45f);
            if (ActionInterrupted) yield break;
            yield return SectorStrike(comboAngle, comboRange, comboNextTelegraph, comboDamage, knockback, 0.6f, 0.45f);
            if (ActionInterrupted) yield break;
            yield return SectorStrike(finisherAngle, finisherRange, comboNextTelegraph + 0.08f, finisherDamage, knockback * 1.8f, 0.5f, 0.55f);
            if (Phase >= 2 && !ActionInterrupted)
                SpearRing(transform.position, 8, 3.4f, 1.2f, 0.75f * Tempo, burstDamage, knockback);
            yield return AfterAttack();
        }

        IEnumerator Fan()
        {
            if (PlayerDistance < 4f) yield return Backstep(2.4f);
            yield return SpearFan(ByPhase(fanCountByPhase), fanSpread, fanTelegraph * Tempo, spearSpeed, spearDamage, Phase >= 2 ? 2 : 1);
            yield return AfterAttack();
        }

        IEnumerator Rain()
        {
            yield return SpearRain(ByPhase(rainCountByPhase), burstRadius, burstDelay * Tempo, burstInterval, burstDamage, knockback);
            yield return AfterAttack();
        }

        IEnumerator SpinAttack()
        {
            yield return Spin(spinRange, spinTelegraph * Tempo, spinDamage, knockback * 1.6f);
            yield return AfterAttack();
        }

        IEnumerator BlinkStrike()
        {
            yield return Blink(PointBehindPlayer(1.6f), blinkWarning * Tempo);
            if (Random.value < 0.5f)
                yield return SectorStrike(160f, comboRange + 0.2f, blinkStrikeTelegraph * Tempo, comboDamage + 2f, knockback * 1.5f, 0.8f, 0.3f);
            else
                yield return Spin(spinRange, blinkStrikeTelegraph * Tempo + 0.05f, spinDamage, knockback * 1.6f);
            yield return AfterAttack();
        }

        IEnumerator Ring()
        {
            StopAgent();
            yield return Recover(0.15f);
            SpearRing(transform.position, 8, 2.8f, 1.3f, 0.8f * Tempo, burstDamage, knockback * 1.4f);
            SpearRing(transform.position, 12, 5.2f, 1.3f, 0.8f * Tempo + 0.4f, burstDamage, knockback);
            yield return Backstep(1.5f);
            yield return AfterAttack();
        }

        IEnumerator Wall()
        {
            StopAgent();
            yield return Recover(0.2f);
            Vector3 direction = DirectionToPlayer();
            int walls = Phase >= 2 ? 3 : 2;
            for (int i = 0; i < walls; i++)
            {
                float angle = walls == 1 ? 0f : Mathf.Lerp(-30f, 30f, i / (float)(walls - 1));
                SpearWall(Quaternion.Euler(0f, angle, 0f) * direction, 8, 1.3f, 0.6f * Tempo, 0.08f, 1.1f, burstDamage, knockback);
            }
            yield return Recover(0.3f);
            yield return AfterAttack();
        }

        IEnumerator AfterAttack()
        {
            float time = Random.Range(repositionTime.x, repositionTime.y) * Tempo;
            if (PlayerDistance > 6f && Random.value < 0.5f)
            {
                yield return Reposition(time, kiteDistance, 1.5f);
                yield return SpearFan(3, 24f, 0.4f * Tempo, spearSpeed, spearDamage);
                yield break;
            }
            if (Random.value < 0.3f) yield return Backstep(1.8f);
            yield return Reposition(time, preferredDistance);
        }
    }
}
