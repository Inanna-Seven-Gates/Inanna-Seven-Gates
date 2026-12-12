using System.Collections;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Turns a <see cref="DamageSwitch"/> off after a delay. The optional light fades out as time runs down.
    /// </summary>
    [RequireComponent(typeof(DamageSwitch))]
    public class SwitchTimeout : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] float activeDuration = 15f;
        [SerializeField] Light countdownLight;
        [SerializeField, Min(0f)] float lightIntensity = 3f;

        DamageSwitch _switch;
        Coroutine _countdown;

        public float ActiveDuration => activeDuration;

        void Awake()
        {
            _switch = GetComponent<DamageSwitch>();
            SetLight(0f);
        }

        void OnEnable() => _switch.StateChanged += OnStateChanged;

        void OnDisable()
        {
            _switch.StateChanged -= OnStateChanged;
            // Don't leave the switch on forever if the countdown is interrupted.
            if (_countdown != null)
            {
                StopCoroutine(_countdown);
                _countdown = null;
                _switch.SetActivatedImmediate(false);
            }
            SetLight(0f);
        }

        void OnStateChanged(bool activated)
        {
            if (!activated)
            {
                SetLight(0f);
                return;
            }
            // The route validator and save system switch it on outside Play mode: no countdown there.
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            if (_countdown != null) StopCoroutine(_countdown);
            _countdown = StartCoroutine(Countdown());
        }

        IEnumerator Countdown()
        {
            float remaining = activeDuration;
            while (remaining > 0f)
            {
                SetLight(lightIntensity * remaining / activeDuration);
                remaining -= Time.deltaTime;
                yield return null;
            }
            _countdown = null;
            _switch.SetActivatedImmediate(false);
        }

        void SetLight(float intensity)
        {
            if (!countdownLight) return;
            countdownLight.enabled = intensity > 0f;
            countdownLight.intensity = intensity;
        }
    }
}
