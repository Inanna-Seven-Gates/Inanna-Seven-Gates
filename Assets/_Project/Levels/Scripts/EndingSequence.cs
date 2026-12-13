using System;
using System.Collections;
using UnityEngine;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Fim do capítulo: tranca as grades, apaga as luzes em ordem, mostra as falas da prisão e chama os créditos.
    /// </summary>
    public class EndingSequence : MonoBehaviour
    {
        [Tooltip("Componentes que implementam ILockable (ex.: RoomGate) que fecham na prisão.")]
        [SerializeField] MonoBehaviour[] gates = Array.Empty<MonoBehaviour>();
        [SerializeField, Min(0f)] float delayAfterGates = 1.2f;
        [SerializeField] ChainBind chains;
        [Tooltip("Apagados um por um, nessa ordem.")]
        [SerializeField] GameObject[] lightsOut = Array.Empty<GameObject>();
        [SerializeField, Min(0f)] float lightInterval = 0.45f;
        [SerializeField] DialogueLine[] prisonLines;
        [SerializeField] CreditsRoll credits;

        bool _played;

        public void Play()
        {
            if (_played) return;
            _played = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            foreach (var gate in gates)
                if (gate && gate is ILockable lockable) lockable.Lock();
            if (chains) yield return chains.Bind();
            yield return new WaitForSeconds(delayAfterGates);

            foreach (var light in lightsOut)
            {
                if (light) light.SetActive(false);
                yield return new WaitForSeconds(lightInterval);
            }

            bool done = prisonLines == null || prisonLines.Length == 0;
            if (!done) DialogueBox.Show(prisonLines, null, _ => done = true);
            while (!done) yield return null;

            if (credits) credits.Roll();
        }

        void OnValidate()
        {
            for (int i = 0; i < gates.Length; i++)
                if (gates[i] != null && !(gates[i] is ILockable)) gates[i] = null;
        }
    }
}
