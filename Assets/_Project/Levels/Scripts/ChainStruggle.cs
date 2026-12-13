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

        float _lastPlay = float.NegativeInfinity;

        void Update()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool pressed = keyboard != null && (keyboard.wKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame ||
                                                keyboard.sKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame ||
                                                keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame ||
                                                keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame);
            bool held = keyboard != null && (keyboard.wKey.isPressed || keyboard.aKey.isPressed || keyboard.sKey.isPressed ||
                                             keyboard.dKey.isPressed || keyboard.upArrowKey.isPressed || keyboard.downArrowKey.isPressed ||
                                             keyboard.leftArrowKey.isPressed || keyboard.rightArrowKey.isPressed)
                        || gamepad != null && gamepad.leftStick.ReadValue().sqrMagnitude >= 0.25f;
            if (!held) return;

            float now = Time.unscaledTime;
            float wait = pressed ? minInterval : repeatInterval;
            if (now - _lastPlay < wait) return;

            _lastPlay = now;
            struggleSound.Play(soundOrigin ? soundOrigin.position : transform.position);
        }
    }
}
