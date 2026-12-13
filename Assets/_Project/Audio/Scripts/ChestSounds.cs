using Inanna.Levels;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>Som do baú abrindo (<see cref="Chest"/> do mesmo objeto). O baú não avisa, então compara o estado.</summary>
    [RequireComponent(typeof(Chest))]
    public class ChestSounds : MonoBehaviour
    {
        [SerializeField] SoundEffect opened = new SoundEffect();

        Chest _chest;
        bool _wasOpened;

        void Awake() => _chest = GetComponent<Chest>();

        void Start() => _wasOpened = _chest.Opened;

        void Update()
        {
            if (_wasOpened || !_chest.Opened) return;
            _wasOpened = true;
            opened.Play(transform.position);
        }
    }
}
