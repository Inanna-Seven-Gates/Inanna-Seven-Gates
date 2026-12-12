using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Inanna.Levels
{
    /// <summary>
    /// P5 false gate: once triggered, locks its lockables and moves along a path at constant speed.
    /// Damage on contact comes from a child <see cref="TrapZone"/>, enabled through onStarted.
    /// </summary>
    public class GateChaser : MonoBehaviour, IActivatable, ITriggerable
    {
        [SerializeField] Transform[] path = Array.Empty<Transform>();
        [SerializeField, Min(0.1f)] float speed = 2.5f;
        [Tooltip("Pause between locking and moving, so the player understands what happened.")]
        [SerializeField, Min(0f)] float startDelay = 1.5f;
        [Tooltip("ILockable components (e.g. RoomGate), locked when the chase starts.")]
        [SerializeField] MonoBehaviour[] lockables = Array.Empty<MonoBehaviour>();
        [SerializeField] UnityEvent onStarted = new UnityEvent();
        [SerializeField] UnityEvent onReachedEnd = new UnityEvent();

        Vector3 _home;
        bool _hasHome;
        int _next;
        float _moveAt;
        bool _finished;

        public bool IsActivated { get; private set; }
        public float Speed => speed;

        void Awake() => RememberHome();

        void RememberHome()
        {
            if (_hasHome) return;
            _home = transform.position;
            _hasHome = true;
        }

        public void Trigger() => Activate();

        public void Activate()
        {
            if (IsActivated) return;
            RememberHome();
            IsActivated = true;
            _finished = false;
            _next = 0;
            _moveAt = Time.time + startDelay;
            foreach (var lockable in Lockables) lockable.Lock();
            onStarted.Invoke();
        }

        void Update()
        {
            if (!IsActivated || _finished || Time.time < _moveAt) return;
            var points = path.Where(p => p).ToArray();
            if (_next >= points.Length)
            {
                _finished = true;
                onReachedEnd.Invoke();
                return;
            }
            var target = points[_next].position;
            transform.position = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
            if ((transform.position - target).sqrMagnitude < 0.0001f) _next++;
        }

        /// <summary>Applies the state instantly (save, route validator, checkpoint). Off = back home and unlocked.</summary>
        public void SetActivatedImmediate(bool activated)
        {
            IsActivated = activated;
            _finished = activated;
            if (!activated && _hasHome) transform.position = _home;
            foreach (var lockable in Lockables) lockable.SetLockedImmediate(activated);
        }

        System.Collections.Generic.IEnumerable<ILockable> Lockables => lockables.Where(l => l).OfType<ILockable>();

        [ContextMenu("Start chase (test)")]
        void ActivateFromContextMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning($"{name}: enter Play mode to start the chase.", this);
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

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.55f, 0f);
            var previous = transform.position;
            foreach (var point in path.Where(p => p))
            {
                Gizmos.DrawLine(previous, point.position);
                previous = point.position;
            }
        }
    }
}
