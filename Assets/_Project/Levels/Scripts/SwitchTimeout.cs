using System.Collections;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Faz um <see cref="DamageSwitch"/> desligar sozinho depois de um tempo (alavancas da P6: ficam ativas 15 s).
    /// A luz opcional acende quando a alavanca liga e vai apagando até o tempo acabar.
    /// Só cuida do tempo: quem decide o que abrir é o <see cref="SwitchLatch"/>/<see cref="SwitchGate"/>.
    /// </summary>
    [RequireComponent(typeof(DamageSwitch))]
    public class SwitchTimeout : MonoBehaviour
    {
        [Tooltip("Quanto tempo a alavanca fica ligada depois de acertada (s).")]
        [SerializeField, Min(0.1f)] float activeDuration = 15f;
        [Tooltip("Luz que acende ao ligar e vai apagando conforme o tempo acaba (opcional).")]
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
            // Corrotina interrompida: termina a ação para não deixar a alavanca ligada para sempre.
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
            // O validador e o save ligam pelo SetActivatedImmediate fora do Play mode: aí não tem contagem.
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
