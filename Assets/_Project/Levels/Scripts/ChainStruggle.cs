using UnityEngine;
using UnityEngine.InputSystem;
using Inanna.Audio;

namespace Inanna.Levels
{
    /// <summary>Com a Inanna acorrentada, tentar andar só faz as correntes chacoalharem.</summary>
    public class ChainStruggle : MonoBehaviour
    {
        [SerializeField] Transform soundOrigin;
        [SerializeField] SoundEffect struggleSound = new SoundEffect();
        [Tooltip("Segurando a direção, repete o som nesse intervalo (s).")]
        [SerializeField, Min(0.1f)] float repeatInterval = 0.7f;
        [SerializeField, Min(0f)] float minInterval = 0.25f;

        InputAction _move;
        float _lastPlay = float.NegativeInfinity;

        void Awake()
        {
            _move = new InputAction("Struggle", InputActionType.Value, expectedControlType: "Vector2");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.AddBinding("<Gamepad>/leftStick");
        }

        void OnEnable() => _move.Enable();
        void OnDisable() => _move.Disable();
        void OnDestroy() => _move.Dispose();

        void Update()
        {
            if (_move.ReadValue<Vector2>().sqrMagnitude < 0.25f) return;

            float now = Time.unscaledTime;
            float wait = _move.WasPressedThisFrame() ? minInterval : repeatInterval;
            if (now - _lastPlay < wait) return;

            _lastPlay = now;
            struggleSound.Play(soundOrigin ? soundOrigin.position : transform.position);
        }
    }
}
