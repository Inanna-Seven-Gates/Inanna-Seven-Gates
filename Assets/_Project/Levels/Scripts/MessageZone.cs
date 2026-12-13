using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Mostra um aviso quando a Inanna entra na área (ex.: "Vença os 3 encontros para abrir o santuário").
    /// Com um <see cref="SwitchGate"/>, o texto aceita {0} = ligados, {1} = exigidos, {2} = faltam, e o aviso para
    /// de aparecer quando a porta abre.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class MessageZone : MonoBehaviour
    {
        [SerializeField] ScreenMessage screen;
        [TextArea] [SerializeField] string message = "Vença os 3 encontros para acender os braseiros";
        [Tooltip("Opcional: conta os interruptores no texto e cala o aviso quando a porta abre.")]
        [SerializeField] SwitchGate gate;
        [Tooltip("Ligado: só avisa na primeira vez. Desligado: avisa a cada entrada, respeitando o intervalo.")]
        [SerializeField] bool onlyOnce = true;
        [SerializeField, Min(0f)] float repeatCooldown = 8f;
        [SerializeField] LayerMask playerMask;

        bool _shown;
        float _nextAllowedTime;

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
            playerMask = LayerMask.GetMask("Player");
        }

        void Awake() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (!isActiveAndEnabled || !screen || (playerMask.value & (1 << other.gameObject.layer)) == 0) return;
            if ((onlyOnce && _shown) || Time.time < _nextAllowedTime) return;
            if (gate && gate.IsOpen) return;

            _shown = true;
            _nextAllowedTime = Time.time + repeatCooldown;
            screen.Show(Format());
        }

        string Format()
        {
            if (!gate) return message;
            int lit = 0;
            foreach (var item in gate.Switches) if (item.IsActivated) lit++;
            return string.Format(message, lit, gate.RequiredCount, Mathf.Max(0, gate.RequiredCount - lit));
        }
    }
}
