using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>
    /// Errante: cerca Inanna em grupo, cada um em um lado. Poucos atacam ao mesmo tempo enquanto os outros
    /// rodeiam à espera. Alterna a Punhalada Reta (estocada com avanço curto) e o Corte Vertical.
    /// </summary>
    [RequireComponent(typeof(Health), typeof(NavMeshAgent))]
    public class GidimErranteAI : GidimAIBase
    {
        [SerializeField] float moveSpeed = 4.1f;
        [SerializeField] float damage = 8f;
        [SerializeField] float knockback = 0.5f;
        [SerializeField] float stabRange = 1.1f;
        [SerializeField] float stabTelegraph = 0.45f;
        [SerializeField] float verticalRange = 1.2f;
        [SerializeField] float verticalTelegraph = 0.55f;
        [SerializeField] float attackCooldown = 1.2f;
        [SerializeField] float hitboxDuration = 0.15f;
        [Tooltip("Distância ao redor da Inanna de onde os Errantes que vão atacar se aproximam.")]
        [SerializeField] float flankRadius = 0.9f;
        [Tooltip("Meio-ângulo do Corte Vertical.")]
        [SerializeField] float attackAngle = 75f;

        [Header("Punhalada Reta")]
        [SerializeField] float stabWidth = 0.55f;
        [SerializeField] float stabLunge = 0.6f;

        [Header("Grupo")]
        [SerializeField, Min(1)] int maxSimultaneousAttackers = 2;
        [Tooltip("Distância em que os Errantes sem vez de atacar ficam rodeando.")]
        [SerializeField] float waitRadius = 2.6f;
        [SerializeField] float groupRadius = 9f;
        [Tooltip("Tempo máximo para alcançar a Inanna depois de ganhar a vez de atacar.")]
        [SerializeField] float engageTimeout = 3f;

        static readonly List<GidimErranteAI> Active = new();
        static readonly HashSet<GidimErranteAI> Attackers = new();
        static readonly List<GidimErranteAI> Group = new();

        float _nextAttack;
        float _engagedUntil;
        float _slotAngle;
        float _nextSlotUpdate;

        protected override bool InterruptedByHits => true;

        void Awake()
        {
            InitializeBase(moveSpeed, 0.15f);
            loseInterestRange = Mathf.Max(loseInterestRange, detectionRange);
            _nextAttack = Time.time + Random.Range(0.2f, 0.8f);
            Active.Add(this);
        }

        protected override void OnDestroy()
        {
            Active.Remove(this);
            Attackers.Remove(this);
            base.OnDestroy();
        }

        void Update()
        {
            if (!PrepareTick())
            {
                Attackers.Remove(this);
                return;
            }
            if (Busy) return;

            FacePlayer();
            float distance = PlayerDistance;
            bool engaged = UpdateEngagement(distance);

            if (engaged && distance <= Mathf.Max(verticalRange, stabRange + stabLunge))
            {
                bool stab = distance > verticalRange || Random.value < 0.5f;
                RunAction(stab ? Stab() : VerticalCut());
                return;
            }

            Vector3 slot = SlotPosition(engaged ? flankRadius : waitRadius);
            if (FlatDistance(transform.position, slot) <= 0.3f) StopAgent(false);
            else if (!SetDestination(slot, 1.5f)) SetDestination(player.position);
        }

        bool UpdateEngagement(float distance)
        {
            bool engaged = Attackers.Contains(this);
            if (engaged && Time.time > _engagedUntil)
            {
                Attackers.Remove(this);
                _nextAttack = Time.time + 0.5f;
                return false;
            }
            if (!engaged && Time.time >= _nextAttack && distance <= waitRadius + 2f)
            {
                Attackers.RemoveWhere(attacker => !attacker || attacker.Dead);
                if (Attackers.Count < maxSimultaneousAttackers)
                {
                    Attackers.Add(this);
                    _engagedUntil = Time.time + engageTimeout;
                    return true;
                }
            }
            return engaged;
        }

        Vector3 SlotPosition(float radius)
        {
            if (Time.time >= _nextSlotUpdate)
            {
                _nextSlotUpdate = Time.time + 0.25f;
                _slotAngle = ComputeSlotAngle();
            }
            return player.position + Quaternion.Euler(0f, _slotAngle, 0f) * Vector3.forward * radius;
        }

        /// <summary>Divide o círculo ao redor da Inanna entre o grupo, mantendo cada um perto do lado onde já está.</summary>
        float ComputeSlotAngle()
        {
            Group.Clear();
            foreach (GidimErranteAI other in Active)
            {
                if (!other || other.Dead || !other.isActiveAndEnabled || other.player != player) continue;
                if (FlatDistance(other.transform.position, player.position) > groupRadius || !other.IsSameFloor()) continue;
                Group.Add(other);
            }
            if (!Group.Contains(this)) Group.Add(this);

            Vector3 center = player.position;
            Group.Sort((a, b) => AngleAround(center, a.transform.position).CompareTo(AngleAround(center, b.transform.position)));

            int count = Group.Count;
            float step = 360f / count;
            float sumX = 0f, sumY = 0f;
            for (int i = 0; i < count; i++)
            {
                float radians = (AngleAround(center, Group[i].transform.position) - i * step) * Mathf.Deg2Rad;
                sumX += Mathf.Sin(radians);
                sumY += Mathf.Cos(radians);
            }
            float start = Mathf.Atan2(sumX, sumY) * Mathf.Rad2Deg;
            return start + Group.IndexOf(this) * step;
        }

        static float AngleAround(Vector3 center, Vector3 position) =>
            Mathf.Atan2(position.x - center.x, position.z - center.z) * Mathf.Rad2Deg;

        IEnumerator Stab()
        {
            StopAgent();
            AttackTelegraph telegraph = Telegraph;
            telegraph?.ShowRect(stabRange + stabLunge, stabWidth, telegraphColor);
            yield return Windup(stabTelegraph, 0.7f, t => telegraph?.SetProgress(t));
            if (ActionInterrupted) yield break;

            telegraph?.SetColor(activeAttackColor);
            bool hit = false;
            void TryHit()
            {
                if (hit || !PlayerInRect(stabRange, stabWidth * 0.5f)) return;
                hit = true;
                DamagePlayer(damage, knockback, transform.forward);
            }
            yield return Dash(transform.forward, stabLunge, 0.1f, TryHit);
            TryHit();
            yield return new WaitForSeconds(hitboxDuration);
            telegraph?.Hide();
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator VerticalCut()
        {
            StopAgent();
            AttackTelegraph telegraph = Telegraph;
            telegraph?.ShowSector(attackAngle * 2f, verticalRange, telegraphColor);
            yield return Windup(verticalTelegraph, 0.6f, t => telegraph?.SetProgress(t));
            if (ActionInterrupted) yield break;

            telegraph?.SetColor(activeAttackColor);
            if (PlayerInSector(verticalRange, attackAngle)) DamagePlayer(damage, knockback);
            yield return new WaitForSeconds(hitboxDuration);
            telegraph?.Hide();
            yield return new WaitForSeconds(0.3f);
        }

        protected override void OnActionFinished()
        {
            Attackers.Remove(this);
            _nextAttack = Time.time + attackCooldown * Random.Range(0.85f, 1.25f);
        }

        protected override void OnDeath() => Attackers.Remove(this);
    }
}
