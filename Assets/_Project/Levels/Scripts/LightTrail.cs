using System.Collections;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Trilha de luz que mostra o caminho (ex.: na P3, do fim de um encontro até o próximo). Os filhos são os pontos
    /// da trilha, em ordem; quando acionada, eles acendem um por um, como uma onda indo para o destino.
    /// Qualquer gatilho aciona pelo <see cref="IActivatable"/> (ex.: onCleared de uma CombatRoom).
    /// </summary>
    public class LightTrail : MonoBehaviour, IActivatable
    {
        [Tooltip("Tempo entre um ponto e o próximo acender.")]
        [SerializeField, Min(0f)] float stepDelay = 0.06f;

        Coroutine _lighting;

        public bool IsActivated { get; private set; }

        void Awake() => Apply(IsActivated);

        public void Activate()
        {
            if (IsActivated) return;
            IsActivated = true;
            if (!isActiveAndEnabled)
            {
                Apply(true);
                return;
            }
            _lighting = StartCoroutine(LightInOrder());
        }

        /// <summary>Apaga a trilha (ex.: quando o jogador já chegou e a próxima trilha acende).</summary>
        public void Deactivate() => SetActivatedImmediate(false);

        public void SetActivatedImmediate(bool activated)
        {
            if (_lighting != null) StopCoroutine(_lighting);
            _lighting = null;
            IsActivated = activated;
            Apply(activated);
        }

        IEnumerator LightInOrder()
        {
            var wait = new WaitForSeconds(stepDelay);
            foreach (Transform point in transform)
            {
                point.gameObject.SetActive(true);
                yield return wait;
            }
            _lighting = null;
        }

        // Corrotina interrompida: termina de acender na hora, para a trilha não ficar pela metade.
        void OnDisable()
        {
            if (_lighting == null) return;
            _lighting = null;
            Apply(IsActivated);
        }

        void Apply(bool lit)
        {
            foreach (Transform point in transform) point.gameObject.SetActive(lit);
        }
    }
}
