using Inanna.Player;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Direção sonora do GDC: os impactos vão de metálicos a secos e a música de exploração perde
    /// camadas a cada me entregue. Carrega tudo de Resources, sem precisar ligar nada no Inspector.
    /// </summary>
    public static class GdcAudio
    {
        /// <summary>Desligue para voltar à música de exploração anterior.</summary>
        static readonly bool LayeredMusic = true;

        static readonly string[] Layers = { "1_percussao", "2_drone", "3_lira", "4_flauta" };

        public static void Impact(Vector3 position)
        {
            bool dry = Random.value < PlayerSession.LostMesCount / 6f;
            PlayRandom(dry ? "Audio/ImpactoSeco" : "Audio/ImpactoMetal", position, 0.3f);
        }

        public static void MeLost() => PlayRandom("Audio/MePerdido", Vector3.zero, 0.5f, spatial: false);

        public static void Mantle(Vector3 position) => PlayRandom("Audio/Manto", position, 0.5f);

        static void PlayRandom(string folder, Vector3 position, float volume, bool spatial = true)
        {
            var clips = Resources.LoadAll<AudioClip>(folder);
            if (clips.Length == 0) return;
            var clip = clips[Random.Range(0, clips.Length)];
            SfxPlayer.Play(new SoundEffect(clip, volume), position, spatial);
        }

        /// <summary>
        /// Mistura as camadas conforme os me's perdidos: flauta some nas perdas 1 e 2, lira nas 3 e 4,
        /// drone nas 5 e 6. Sobra a percussão. Devolve null se desligado ou se faltar arquivo.
        /// </summary>
        public static AudioClip BuildExploreMusic()
        {
            if (!LayeredMusic) return null;
            int lost = PlayerSession.LostMesCount;
            float[] mix = null;
            int frequency = 0, channels = 1;

            for (int i = 0; i < Layers.Length; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/Camadas/" + Layers[i]);
                if (!clip) return null;
                var data = new float[clip.samples * clip.channels];
                if (!clip.GetData(data, 0)) return null;
                if (mix == null)
                {
                    mix = new float[data.Length];
                    frequency = clip.frequency;
                    channels = clip.channels;
                }
                float weight = i == 0 ? 1f : Mathf.Clamp01(1f - (lost - (3 - i) * 2) * 0.5f);
                for (int s = 0; s < mix.Length && s < data.Length; s++)
                    mix[s] = Mathf.Clamp(mix[s] + data[s] * weight * 0.7f, -1f, 1f);
            }

            var result = AudioClip.Create("Exploracao_Camadas", mix.Length / channels, channels, frequency, false);
            result.SetData(mix, 0);
            return result;
        }
    }
}
