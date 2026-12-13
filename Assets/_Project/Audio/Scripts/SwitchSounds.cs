using Inanna.Levels;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Som de um <see cref="ISwitch"/> do mesmo objeto ao ligar (alavanca, placa, braseiro, chave pega).
    /// Só toca na mudança durante o jogo; estado aplicado na carga (SetActivatedImmediate antes do Start) não soa.
    /// </summary>
    public class SwitchSounds : MonoBehaviour
    {
        [SerializeField] SoundEffect activated = new SoundEffect();
        [SerializeField] SoundEffect deactivated = new SoundEffect();

        ISwitch _switch;
        bool _ready;

        void Awake() => _switch = GetComponent<ISwitch>();

        void OnEnable()
        {
            if (_switch != null) _switch.StateChanged += OnChanged;
        }

        void OnDisable()
        {
            if (_switch != null) _switch.StateChanged -= OnChanged;
        }

        void Start() => _ready = true;

        void OnChanged(bool on)
        {
            if (!_ready) return;
            if (on) activated.Play(transform.position);
            else deactivated.Play(transform.position);
        }
    }
}
