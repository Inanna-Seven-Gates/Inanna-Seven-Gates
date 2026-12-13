using Inanna.Levels;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Som de uma passagem que tranca e destranca (<see cref="ILockable"/> do mesmo objeto, ex.: RoomGate).
    /// O ILockable não avisa a mudança, então este componente compara o estado a cada quadro.
    /// </summary>
    public class LockSounds : MonoBehaviour
    {
        [SerializeField] SoundEffect locked = new SoundEffect();
        [SerializeField] SoundEffect unlocked = new SoundEffect();

        ILockable _lockable;
        bool _wasLocked;

        void Awake() => _lockable = GetComponent<ILockable>();

        // O estado de começo (aplicado no Awake da passagem) não soa.
        void Start()
        {
            if (_lockable != null) _wasLocked = _lockable.IsLocked;
        }

        void Update()
        {
            if (_lockable == null) return;
            bool isLocked = _lockable.IsLocked;
            if (isLocked == _wasLocked) return;
            _wasLocked = isLocked;
            if (isLocked) locked.Play(transform.position);
            else unlocked.Play(transform.position);
        }
    }
}
