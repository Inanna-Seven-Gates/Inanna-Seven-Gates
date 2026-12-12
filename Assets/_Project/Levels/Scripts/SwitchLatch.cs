using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Switch that stays on once <see cref="requiredCount"/> of its switches are on at the same time,
    /// even if they turn off later. Use it as an input of a <see cref="SwitchGate"/>.
    /// </summary>
    public class SwitchLatch : MonoBehaviour, ISwitch
    {
        [SerializeField] MonoBehaviour[] switches = Array.Empty<MonoBehaviour>();
        [SerializeField, Min(1)] int requiredCount = 1;

        bool _latched;

        public event Action<bool> StateChanged;

        public IEnumerable<ISwitch> Switches => switches.Where(s => s).OfType<ISwitch>();
        int ActiveCount => Switches.Count(item => item.IsActivated);

        // Also true without latching, because the route validator turns every switch on at once.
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
                Debug.LogWarning($"{name}: {switches[i].GetType().Name} does not implement ISwitch and was removed.", this);
                switches[i] = null;
            }
        }
    }
}
