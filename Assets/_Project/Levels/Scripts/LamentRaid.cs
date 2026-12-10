using System;
using System.Collections;
using System.Linq;
using Inanna.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace Inanna.Levels
{
    /// <summary>
    /// Raid de sobrevivência por tempo (lamento do funeral da P6). Ao ser acionada, tranca as passagens,
    /// solta as ondas (grupos de inimigos desativados na cena) nos tempos marcados e, quando o lamento acaba,
    /// destranca tudo. Como <see cref="IActivatable"/>, pode ser acionada pela chave (KeyPickup.onCollected).
    /// </summary>
    public class LamentRaid : MonoBehaviour, IActivatable
    {
        [Serializable]
        struct Wave
        {
            [Tooltip("Grupo de inimigos, desativado na cena. É ativado quando a onda começa.")]
            public GameObject group;
            [Tooltip("Segundos depois do início do lamento.")]
            [Min(0f)] public float startTime;
        }

        [Tooltip("Duração do lamento (s). A raid acaba quando ele termina.")]
        [SerializeField, Min(1f)] float duration = 75f;
        [SerializeField] Wave[] waves = Array.Empty<Wave>();
        [Tooltip("Ligado: ignora o startTime. A próxima onda vem quando a anterior morre (depois de clearedDelay) " +
                 "ou quando passa maxWaveInterval, o que vier primeiro. Os grupos viram modelos: cada onda é uma cópia, " +
                 "e a lista recomeça do início se o jogador limpar todas antes do fim do lamento.")]
        [SerializeField] bool advanceWhenCleared;
        [SerializeField, Min(1f)] float maxWaveInterval = 12f;
        [SerializeField, Min(0f)] float clearedDelay = 1.5f;
        [Tooltip("Componentes que implementam ILockable (ex.: RoomGate). Trancam durante o lamento.")]
        [SerializeField] MonoBehaviour[] lockables = Array.Empty<MonoBehaviour>();
        [SerializeField] UnityEvent onStarted = new UnityEvent();
        [SerializeField] UnityEvent onFinished = new UnityEvent();

        Coroutine _routine;

        public bool IsActivated { get; private set; }
        public bool IsFinished { get; private set; }
        public float Duration => duration;

        void Awake()
        {
            foreach (var wave in waves)
                if (wave.group) wave.group.SetActive(false);
        }

        void OnDisable()
        {
            // Corrotina interrompida: não deixa a fase trancada para sempre.
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
            Finish(animate: false);
        }

        public void Activate()
        {
            if (IsActivated) return;
            IsActivated = true;
            foreach (var lockable in lockables.Where(l => l).OfType<ILockable>()) lockable.Lock();
            onStarted.Invoke();
            _routine = StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            if (advanceWhenCleared) yield return RunUntilCleared();
            else yield return RunTimed();
            _routine = null;
            Finish(animate: true);
        }

        IEnumerator RunUntilCleared()
        {
            var templates = waves.Where(w => w.group).Select(w => w.group).ToArray();
            float elapsed = 0f;
            int index = 0;
            while (elapsed < duration)
            {
                Health[] current = Array.Empty<Health>();
                if (templates.Length > 0)
                {
                    var template = templates[index++ % templates.Length];
                    var wave = Instantiate(template, template.transform.parent);
                    wave.name = $"{template.name} (cópia {index})";
                    wave.SetActive(true);
                    current = wave.GetComponentsInChildren<Health>();
                }

                float sinceSpawn = 0f, sinceCleared = -1f;
                while (elapsed < duration && sinceSpawn < maxWaveInterval)
                {
                    if (sinceCleared < 0f && current.All(h => !h || h.IsDead)) sinceCleared = 0f;
                    if (sinceCleared >= clearedDelay) break;
                    yield return null;
                    elapsed += Time.deltaTime;
                    sinceSpawn += Time.deltaTime;
                    if (sinceCleared >= 0f) sinceCleared += Time.deltaTime;
                }
            }
        }

        IEnumerator RunTimed()
        {
            float elapsed = 0f;
            var pending = waves.OrderBy(w => w.startTime).ToList();
            while (elapsed < duration)
            {
                while (pending.Count > 0 && pending[0].startTime <= elapsed)
                {
                    if (pending[0].group) pending[0].group.SetActive(true);
                    pending.RemoveAt(0);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        void Finish(bool animate)
        {
            IsFinished = true;
            foreach (var lockable in lockables.Where(l => l).OfType<ILockable>())
            {
                if (animate) lockable.Unlock();
                else lockable.SetLockedImmediate(false);
            }
            if (animate) onFinished.Invoke();
        }

        /// <summary>Estado na hora, sem ondas nem eventos (save e validador). Ativado = lamento já terminou.</summary>
        public void SetActivatedImmediate(bool activated)
        {
            IsActivated = activated;
            IsFinished = activated;
            // Lamento não começado: as passagens ficam como estão (a mesma porta pode ser de um SwitchGate,
            // ex.: a k' da P6 abre com a chave e o lamento só a segura fechada enquanto dura).
            if (!activated) return;
            foreach (var lockable in lockables.Where(l => l).OfType<ILockable>()) lockable.SetLockedImmediate(false);
        }

        [ContextMenu("Começar o lamento (teste)")]
        void ActivateFromContextMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning($"{name}: entre no Play mode para começar.", this);
                return;
            }
            Activate();
        }

        void OnValidate()
        {
            for (int i = 0; i < lockables.Length; i++)
            {
                if (lockables[i] == null || lockables[i] is ILockable) continue;
                Debug.LogWarning($"{name}: {lockables[i].GetType().Name} não implementa ILockable e foi removido.", this);
                lockables[i] = null;
            }
        }
    }
}
