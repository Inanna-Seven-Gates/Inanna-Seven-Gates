using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace Inanna.Levels
{
    /// <summary>
    /// Portão falso da P5: quando acionado (placa de pressão ou evento), tranca as passagens de trás e persegue
    /// a Inanna por uma sequência de pontos, a velocidade constante, até o último ponto.
    /// O dano ao alcançar fica num <see cref="TrapZone"/> filho (gatilho), para o mesmo código de dano servir
    /// para o abismo e para o portão. Como <see cref="ITriggerable"/>, a <see cref="PressurePlate"/> pode acioná-lo.
    /// </summary>
    public class GateChaser : MonoBehaviour, IActivatable, ITriggerable
    {
        [Tooltip("Pontos do caminho, em ordem. O portão sai de onde está e passa por todos.")]
        [SerializeField] Transform[] path = Array.Empty<Transform>();
        [Tooltip("Velocidade (m/s). A Inanna anda a 4,5 m/s; começar com 2,5 e ajustar nos testes.")]
        [SerializeField, Min(0.1f)] float speed = 2.5f;
        [Tooltip("Espera (s) entre fechar e começar a andar, para o jogador entender o que aconteceu.")]
        [SerializeField, Min(0f)] float startDelay = 1.5f;
        [Tooltip("Componentes que implementam ILockable (ex.: RoomGate). Trancam quando a perseguição começa.")]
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

        /// <summary>Estado na hora (save, validador e volta ao checkpoint): desligado volta para o começo e destranca.</summary>
        public void SetActivatedImmediate(bool activated)
        {
            IsActivated = activated;
            _finished = activated;
            if (!activated && _hasHome) transform.position = _home;
            foreach (var lockable in Lockables) lockable.SetLockedImmediate(activated);
        }

        System.Collections.Generic.IEnumerable<ILockable> Lockables => lockables.Where(l => l).OfType<ILockable>();

        [ContextMenu("Começar a perseguição (teste)")]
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
