using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Mostra na tela o progresso de um <see cref="SwitchGate"/>: a cada interruptor ligado ("Braseiro aceso (1/3).
    /// Faltam: a ala esquerda e a Sala do Meio") e quando a porta abre ("O santuário se abriu"). Só lê o portão.
    /// </summary>
    public class SwitchGateMessages : MonoBehaviour
    {
        [SerializeField] SwitchGate gate;
        [SerializeField] ScreenMessage screen;
        [Tooltip("{0} = quantos estão ligados, {1} = quantos precisa, {2} = o que falta (pelos nomes abaixo).")]
        [SerializeField] string progressFormat = "Braseiro aceso ({0}/{1}). Faltam: {2}";
        [Tooltip("Nome de cada interruptor do portão, na mesma ordem (ex.: \"a ala direita\"). Vazio: não lista o que falta.")]
        [SerializeField] string[] switchLabels = new string[0];
        [SerializeField] string openedText = "O santuário se abriu";

        void OnEnable()
        {
            if (!gate) return;
            foreach (var item in gate.Switches) item.StateChanged += OnSwitchChanged;
        }

        void OnDisable()
        {
            if (!gate) return;
            foreach (var item in gate.Switches) item.StateChanged -= OnSwitchChanged;
        }

        void OnSwitchChanged(bool activated)
        {
            if (!activated || !screen) return;
            var switches = gate.Switches.ToList();
            int count = switches.Count(item => item.IsActivated);
            if (count >= gate.RequiredCount)
            {
                screen.Show(openedText);
                return;
            }

            var missing = new List<string>();
            for (int i = 0; i < switches.Count && i < switchLabels.Length; i++)
                if (!switches[i].IsActivated && !string.IsNullOrEmpty(switchLabels[i])) missing.Add(switchLabels[i]);

            string text = string.Format(progressFormat, count, gate.RequiredCount, JoinPortuguese(missing));
            // Sem nomes, corta o "Faltam:" que ficaria vazio.
            if (missing.Count == 0) text = text.Split('.')[0] + ".";
            screen.Show(text);
        }

        /// <summary>"a", "a e b", "a, b e c".</summary>
        static string JoinPortuguese(List<string> items)
        {
            if (items.Count <= 1) return items.Count == 1 ? items[0] : "";
            return string.Join(", ", items.Take(items.Count - 1)) + " e " + items[items.Count - 1];
        }
    }
}
