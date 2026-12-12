using UnityEngine;

namespace Inanna.Player
{
    public enum PotionType
    {
        None,
        Flask,     // Água da Vida Enfraquecida (frasco)
        Remnant    // Restos de Água da Vida
    }

    /// <summary>
    /// Estado do jogador que PASSA de um portão (cena) para o outro: frascos, restos, item selecionado e portão atual.
    /// É estático, então sobrevive ao SceneManager.LoadScene. Zera ao iniciar o Play e deve ser zerado
    /// no Novo Jogo / Continuar (MainMenu). A vida NÃO fica aqui: ela volta cheia a cada portão (PlayerProgress).
    /// </summary>
    public static class PlayerSession
    {
        public static bool Initialized;
        public static int Flasks;
        public static int Remnants;
        public static PotionType Selected = PotionType.None;
        public static int CurrentGate;

        public static void Reset()
        {
            Initialized = false;
            Flasks = 0;
            Remnants = 0;
            Selected = PotionType.None;
            CurrentGate = 0;
        }

        // Garante que o estado estático não "vaza" entre execuções no editor (Enter Play Mode sem domain reload).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Reset();
    }
}
