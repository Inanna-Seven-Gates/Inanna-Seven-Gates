using System.Collections;
using Inanna.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace Inanna.Levels
{
    /// <summary>
    /// Onda de inimigos que surge com o círculo de invocação do Neti. Os filhos ficam escondidos até <see cref="Summon"/>.
    /// Quando todos surgem, dispara <see cref="onSummoned"/> (ex.: CombatRoom.BeginEncounter, que conta os inimigos).
    /// </summary>
    public class EnemyWaveSummoner : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] float summonDelay = 0.9f;
        [Tooltip("Intervalo entre o começo de cada círculo.")]
        [SerializeField, Min(0f)] float stagger = 0.15f;
        [SerializeField, Min(0.1f)] float circleRadius = 0.8f;
        [SerializeField] Color circleColor = new(0.65f, 0.4f, 1f, 0.5f);
        [SerializeField] Material circleMaterial;
        [SerializeField] float groundOffset = 0.04f;
        [SerializeField] LayerMask groundMask;
        [SerializeField] UnityEvent onSummoned = new();

        bool _started;
        bool _finished;

        void Reset() => groundMask = LayerMask.GetMask("Ground");

        void Awake()
        {
            foreach (Transform child in transform) child.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            if (_started && !_finished) SummonImmediate();
        }

        public void Summon()
        {
            if (_started) return;
            _started = true;
            StartCoroutine(Run());
        }

        /// <summary>Mostra todos de uma vez, sem círculo (save, Editor ou fase interrompida).</summary>
        public void SummonImmediate()
        {
            _started = true;
            foreach (Transform child in transform) child.gameObject.SetActive(true);
            Finish();
        }

        IEnumerator Run()
        {
            int count = transform.childCount;
            for (int i = 0; i < count; i++)
            {
                StartCoroutine(SummonOne(transform.GetChild(i).gameObject));
                if (stagger > 0f) yield return new WaitForSeconds(stagger);
            }
            yield return new WaitForSeconds(summonDelay);
            yield return new WaitForFixedUpdate();
            Finish();
        }

        IEnumerator SummonOne(GameObject enemy)
        {
            Vector3 position = enemy.transform.position;
            Vector3 feet = Physics.Raycast(position, Vector3.down, out RaycastHit hit, 3f, groundMask, QueryTriggerInteraction.Ignore)
                ? hit.point
                : position + Vector3.down;
            var anchor = new GameObject("Circulo_Invocacao").transform;
            anchor.position = feet;
            var telegraph = new AttackTelegraph(anchor, groundOffset, circleMaterial);
            telegraph.ShowSector(360f, circleRadius, circleColor);
            for (float t = 0f; t < summonDelay; t += Time.deltaTime)
            {
                telegraph.SetProgress(t / summonDelay);
                yield return null;
            }
            telegraph.SetProgress(1f);
            enemy.SetActive(true);
            yield return new WaitForSeconds(0.2f);
            Destroy(anchor.gameObject);
        }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            onSummoned.Invoke();
        }
    }
}
