using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Interruptor que liga de vez quando pelo menos <see cref="requiredCount"/> dos interruptores filhos estão
    /// ligados ao mesmo tempo. Exemplo: as 5 alavancas com tempo da P6 abrem a porta L' e ela não fecha mais
    /// quando as alavancas apagam. Use como interruptor de um <see cref="SwitchGate"/>.
    /// </summary>
    public class SwitchLatch : MonoBehaviour, ISwitch
    {
        [Tooltip("Componentes que implementam ISwitch (ex.: DamageSwitch com SwitchTimeout).")]
        [SerializeField] MonoBehaviour[] switches = Array.Empty<MonoBehaviour>();
        [SerializeField, Min(1)] int requiredCount = 1;

        bool _latched;

        public event Action<bool> StateChanged;

        public IEnumerable<ISwitch> Switches => switches.Where(s => s).OfType<ISwitch>();
        int ActiveCount => Switches.Count(item => item.IsActivated);

        /// <summary>Travado, ou com interruptores suficientes ligados agora (o validador liga todos de uma vez).</summary>
        public bool IsActivated => _latched || ActiveCount >= requiredCount;

        void OnEnable()
        {
            foreach (var item in Switches) item.StateChanged += OnSwitchChanged;
        }

        void OnDisable()
        {
            foreach (var item in Switches) item.StateChanged -= OnSwitchChanged;
        }

        void OnSwitchChanged(bool _)
        {
            if (_latched || ActiveCount < requiredCount) return;
            _latched = true;
            StateChanged?.Invoke(true);
        }

        public void SetActivatedImmediate(bool activated)
        {
            if (_latched == activated) return;
            _latched = activated;
            StateChanged?.Invoke(activated);
        }

        void OnValidate()
        {
            for (int i = 0; i < switches.Length; i++)
            {
                if (switches[i] == null || switches[i] is ISwitch) continue;
                Debug.LogWarning($"{name}: {switches[i].GetType().Name} não implementa ISwitch e foi removido.", this);
                switches[i] = null;
            }
        }
    }
}
