using System;
using UnityEngine;

namespace Inanna.Player
{
    /// <summary>
    /// Inventário de poções da Inanna (só a LÓGICA, sem HUD).
    ///
    /// Itens:
    ///  - Água da Vida Enfraquecida (Flask): até 3 frascos, restaura 36 de vida.
    ///  - Restos de Água da Vida (Remnant): até 3, restaura 9 de vida.
    ///
    /// Regras:
    ///  - 3 restos viram 1 frasco automaticamente, desde que haja menos de 3 frascos.
    ///  - Com 3 frascos, os restos acumulam até 3 e esperam; ao gastar um frasco, os 3 restos viram frasco.
    ///  - Item selecionado acabou → troca para o outro, se houver. Se os dois acabarem, Selected = None (HUD vazia).
    ///  - Tudo é espelhado em PlayerSession, então passa de um portão para o outro.
    ///
    /// Para a HUD: use os eventos Changed e SelectionChanged e as propriedades Flasks/Remnants/Selected.
    /// </summary>
    public class PotionInventory : MonoBehaviour
    {
        [Header("Limites")]
        [SerializeField] int maxFlasks = 3;
        [SerializeField] int maxRemnants = 3;
        [Tooltip("Quantos restos juntos viram 1 frasco.")]
        [SerializeField] int remnantsPerFlask = 3;

        [Header("Cura")]
        [SerializeField] float flaskHeal = 36f;
        [SerializeField] float remnantHeal = 9f;

        [Header("Início (só no primeiro portão do Novo Jogo / testes)")]
        [SerializeField] int startFlasks = 0;
        [SerializeField] int startRemnants = 0;

        public int Flasks { get; private set; }
        public int Remnants { get; private set; }
        public PotionType Selected { get; private set; } = PotionType.None;

        public int MaxFlasks => maxFlasks;
        public int MaxRemnants => maxRemnants;
        public bool CanAddRemnant => Remnants < maxRemnants;

        /// <summary>Qualquer quantidade mudou.</summary>
        public event Action Changed;
        /// <summary>O item selecionado mudou (inclui None).</summary>
        public event Action<PotionType> SelectionChanged;

        void Awake()
        {
            if (PlayerSession.Initialized)
            {
                // veio de outro portão
                Flasks = PlayerSession.Flasks;
                Remnants = PlayerSession.Remnants;
                Selected = PlayerSession.Selected;
            }
            else if (SaveSystem.HasSave() && SaveSystem.HasPotionData())
            {
                // "Continuar" no menu
                Flasks = SaveSystem.LoadFlasks();
                Remnants = SaveSystem.LoadRemnants();
                Selected = PotionType.None;
            }
            else
            {
                Flasks = startFlasks;
                Remnants = startRemnants;
                Selected = PotionType.None;
            }

            Flasks = Mathf.Clamp(Flasks, 0, maxFlasks);
            Remnants = Mathf.Clamp(Remnants, 0, maxRemnants);

            ConvertRemnants();
            EnsureValidSelection(notify: false);
            Persist();
        }

        public int Count(PotionType type) => type switch
        {
            PotionType.Flask => Flasks,
            PotionType.Remnant => Remnants,
            _ => 0
        };

        public float HealAmount(PotionType type) => type switch
        {
            PotionType.Flask => flaskHeal,
            PotionType.Remnant => remnantHeal,
            _ => 0f
        };

        /// <summary>+1 resto. False se já estiver no teto (3).</summary>
        public bool AddRemnant()
        {
            if (!CanAddRemnant) return false;
            Remnants++;
            ConvertRemnants();
            EnsureValidSelection(notify: true);
            Changed?.Invoke();
            Persist();
            return true;
        }

        /// <summary>Gasta 1 item do tipo. Chame só quando a poção foi realmente bebida.</summary>
        public bool TryConsume(PotionType type)
        {
            if (Count(type) <= 0) return false;

            if (type == PotionType.Flask) Flasks--;
            else if (type == PotionType.Remnant) Remnants--;

            ConvertRemnants();                       // gastou um frasco: restos guardados podem virar frasco
            EnsureValidSelection(notify: true);      // acabou? troca para o outro / fica vazio
            Changed?.Invoke();
            Persist();
            return true;
        }

        /// <summary>Tecla 2: alterna entre frasco e resto (só se o outro existir).</summary>
        public void CycleSelection()
        {
            PotionType other = Selected == PotionType.Flask ? PotionType.Remnant
                             : Selected == PotionType.Remnant ? PotionType.Flask
                             : PotionType.None;

            if (other == PotionType.None || Count(other) <= 0) return;

            Selected = other;
            SelectionChanged?.Invoke(Selected);
            Persist();
        }

        // ---------------- internos ----------------
        void ConvertRemnants()
        {
            while (Remnants >= remnantsPerFlask && Flasks < maxFlasks)
            {
                Remnants -= remnantsPerFlask;
                Flasks++;
            }
        }

        void EnsureValidSelection(bool notify)
        {
            PotionType old = Selected;

            if (Count(Selected) <= 0)
            {
                if (Flasks > 0) Selected = PotionType.Flask;
                else if (Remnants > 0) Selected = PotionType.Remnant;
                else Selected = PotionType.None;
            }

            if (notify && old != Selected) SelectionChanged?.Invoke(Selected);
        }

        void Persist()
        {
            PlayerSession.Initialized = true;
            PlayerSession.Flasks = Flasks;
            PlayerSession.Remnants = Remnants;
            PlayerSession.Selected = Selected;
        }
    }
}
