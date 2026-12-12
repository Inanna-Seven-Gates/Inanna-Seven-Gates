using System;
using System.Collections;
using System.Linq;
using Inanna.Combat;
using UnityEngine;
using UnityEngine.Events;

namespace Inanna.Levels
{
    /// <summary>
    /// Timed survival raid (P6 lament). Locks its lockables, releases enemy waves and unlocks when time runs out.
    /// </summary>
    public class LamentRaid : MonoBehaviour, IActivatable
    {
        [Serializable]
        struct Wave
        {
            [Tooltip("Inactive group of enemies.")]
            public GameObject group;
            [Tooltip("Seconds after the raid starts. Ignored when advanceWhenCleared is on.")]
            [Min(0f)] public float startTime;
        }

        [SerializeField, Min(1f)] float duration = 75f;
        [SerializeField] Wave[] waves = Array.Empty<Wave>();
        [Tooltip("The next wave comes when the current one dies (plus clearedDelay) or after maxWaveInterval, " +
                 "whichever is first. Groups are used as templates and cycle until the raid ends.")]
        [SerializeField] bool advanceWhenCleared;
        [SerializeField, Min(1f)] float maxWaveInterval = 12f;
        [SerializeField, Min(0f)] float clearedDelay = 1.5f;
        [Tooltip("ILockable components (e.g. RoomGate), locked while the raid runs.")]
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
            // Never leave the level locked if the raid is interrupted.
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
            Finish(animate: false);
        }

        public void Activate()
        {
            if (IsActivated) return;
            IsActivated = true;
            foreach (var lockable in Lockables) lockable.Lock();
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
                    wave.name = $"{template.name} (copy {index})";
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
            foreach (var lockable in Lockables)
            {
                if (animate) lockable.Unlock();
                else lockable.SetLockedImmediate(false);
            }
            if (animate) onFinished.Invoke();
        }

        /// <summary>Applies the state instantly, without waves or events (save and route validator). Activated = finished.</summary>
        public void SetActivatedImmediate(bool activated)
        {
            IsActivated = activated;
            IsFinished = activated;
            // Not started: leave the lockables alone. The same door may also belong to a SwitchGate
            // (P6's k' opens with the key; the raid only holds it shut while it runs).
            if (!activated) return;
            foreach (var lockable in Lockables) lockable.SetLockedImmediate(false);
        }

        System.Collections.Generic.IEnumerable<ILockable> Lockables => lockables.Where(l => l).OfType<ILockable>();

        [ContextMenu("Start raid (test)")]
        void ActivateFromContextMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning($"{name}: enter Play mode to start the raid.", this);
                return;
            }
            Activate();
        }

        void OnValidate()
        {
            for (int i = 0; i < lockables.Length; i++)
            {
                if (lockables[i] == null || lockables[i] is ILockable) continue;
                Debug.LogWarning($"{name}: {lockables[i].GetType().Name} does not implement ILockable and was removed.", this);
                lockables[i] = null;
            }
        }
    }
}
