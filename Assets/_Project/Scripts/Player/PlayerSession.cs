using UnityEngine;

namespace Inanna.Player
{
    public enum PotionType
    {
        None,
        Flask,
        Remnant
    }

    [System.Flags]
    public enum DivineMe
    {
        Crown = 1 << 0,
        Necklace = 1 << 1,
        Ring = 1 << 2,
        Breastplate = 1 << 3,
        Bracelet = 1 << 4,
        Scepter = 1 << 5,
        Mantle = 1 << 6
    }

    /// <summary>Estado de Inanna mantido durante a troca de cenas.</summary>
    public static class PlayerSession
    {
        public const int AllMesMask = (1 << 7) - 1;

        public static bool Initialized;
        public static int Flasks;
        public static int Remnants;
        public static PotionType Selected = PotionType.None;
        public static int CurrentGate;
        public static int RemainingMesMask { get; private set; } = AllMesMask;
        public static bool MesInitialized { get; private set; }

        public static bool HasMe(DivineMe me) => (RemainingMesMask & (int)me) != 0;

        public static bool LoseMe(DivineMe me)
        {
            if (!HasMe(me)) return false;
            RemainingMesMask &= ~(int)me;
            return true;
        }

        public static void InitializeMes(int mask)
        {
            RemainingMesMask = mask & AllMesMask;
            MesInitialized = true;
        }

        /// <summary>Me's que Inanna ainda tem ao chegar ao portão informado.</summary>
        public static int MesMaskAtGate(int gate)
        {
            int mask = AllMesMask;
            for (int g = 1; g < gate; g++)
                if (TryGetMeForGate(g, out DivineMe me)) mask &= ~(int)me;
            return mask;
        }

        public static int LostMesCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < 7; i++)
                    if ((RemainingMesMask & (1 << i)) == 0) count++;
                return count;
            }
        }

        public static bool TryGetMeForGate(int gate, out DivineMe me)
        {
            me = gate switch
            {
                1 => DivineMe.Crown,
                2 => DivineMe.Necklace,
                3 => DivineMe.Ring,
                4 => DivineMe.Breastplate,
                5 => DivineMe.Bracelet,
                6 => DivineMe.Scepter,
                7 => DivineMe.Mantle,
                _ => (DivineMe)0
            };

            return me != (DivineMe)0;
        }

        public static void Reset()
        {
            Initialized = false;
            Flasks = 0;
            Remnants = 0;
            Selected = PotionType.None;
            CurrentGate = 0;
            RemainingMesMask = AllMesMask;
            MesInitialized = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Reset();
    }
}
