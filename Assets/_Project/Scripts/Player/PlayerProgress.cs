using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>
    /// Aplica a curva de vida máxima por portão e entrega a Inanna com a vida CHEIA ao começar a cena.
    ///   Portão 1: 75 | 2: 85 | 3: 100 | 4: 115 | 5: 130 | 6: 150 | 7: 170
    /// </summary>
    public class PlayerProgress : MonoBehaviour
    {
        [SerializeField] Health health;

        [Tooltip("Portão desta cena (1 a 7). 0 = descobrir pelo nome da cena.")]
        [SerializeField] int gateNumber = 0;

        [Tooltip("Vida máxima do portão 1 ao 7.")]
        [SerializeField] float[] maxHealthByGate = { 75f, 85f, 100f, 115f, 130f, 150f, 170f };

        public int Gate { get; private set; }

        void Awake()
        {
            if (!health) health = GetComponent<Health>();

            Gate = ResolveGate();
            PlayerSession.CurrentGate = Gate;

            if (health && maxHealthByGate != null && maxHealthByGate.Length > 0)
            {
                int i = Mathf.Clamp(Gate - 1, 0, maxHealthByGate.Length - 1);
                health.SetMaxHealth(maxHealthByGate[i], fillToMax: true);
            }
        }

        int ResolveGate()
        {
            int max = (maxHealthByGate != null && maxHealthByGate.Length > 0) ? maxHealthByGate.Length : 7;

            if (gateNumber > 0) return Mathf.Clamp(gateNumber, 1, max);

            string sceneName = SceneManager.GetActiveScene().name;
            Match m = Regex.Match(sceneName, @"\d+");
            if (m.Success && int.TryParse(m.Value, out int n) && n > 0)
                return Mathf.Clamp(n, 1, max);

            Debug.LogWarning($"[PlayerProgress] Não achei o número do portão no nome da cena '{sceneName}'. " +
                             "Preencha 'Gate Number' na Inanna desta cena.", this);
            return Mathf.Clamp(PlayerSession.CurrentGate, 1, max);
        }
    }
}
