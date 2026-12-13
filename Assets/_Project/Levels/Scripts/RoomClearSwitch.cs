using System;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Interruptor que liga quando uma <see cref="CombatRoom"/> é vencida (ex.: os braseiros da P3, um por encontro).
    /// Como <see cref="ISwitch"/>, abre portas pelo <see cref="SwitchGate"/>. O visual fica em outro componente
    /// (ex.: <see cref="BrazierFeedback"/>).
    /// </summary>
    public class RoomClearSwitch : MonoBehaviour, ISwitch
    {
        [Tooltip("Sala que, quando vencida, liga este interruptor.")]
        [SerializeField] CombatRoom room;

        public event Action<bool> StateChanged;

        public bool IsActivated { get; private set; }
        public CombatRoom Room => room;

        void OnEnable()
        {
            if (!room) return;
            room.Cleared += OnRoomCleared;
            // A sala pode ter sido vencida com este objeto desligado.
            if (room.IsCleared) OnRoomCleared();
        }

        void OnDisable()
        {
            if (room) room.Cleared -= OnRoomCleared;
        }

        void OnRoomCleared() => SetActivatedImmediate(true);

        public void SetActivatedImmediate(bool activated)
        {
            if (IsActivated == activated) return;
            IsActivated = activated;
            StateChanged?.Invoke(activated);
        }
    }
}
