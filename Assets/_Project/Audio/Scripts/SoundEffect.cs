using System;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Um som do jogo: sorteia uma das variações e varia um pouco o tom, para não soar repetido.
    /// Vai como campo nos componentes de som.
    /// </summary>
    [Serializable]
    public class SoundEffect
    {
        [Tooltip("Variações do mesmo som; uma é sorteada a cada vez.")]
        [SerializeField] AudioClip[] clips = Array.Empty<AudioClip>();
        [SerializeField, Range(0f, 1f)] float volume = 0.8f;
        [Tooltip("Faixa do tom (1 = original).")]
        [SerializeField] Vector2 pitch = new Vector2(0.94f, 1.06f);

        public SoundEffect() { }

        internal SoundEffect(AudioClip clip, float volume)
        {
            clips = new[] { clip };
            this.volume = volume;
        }

        public bool IsEmpty => clips == null || clips.Length == 0;

        /// <summary>Toca no ponto do mundo (some com a distância da câmera).</summary>
        public void Play(Vector3 position) => SfxPlayer.Play(this, position, spatial: true);

        /// <summary>Toca igual em qualquer lugar (avisos, interface).</summary>
        public void Play2D() => SfxPlayer.Play(this, Vector3.zero, spatial: false);

        internal bool TryPick(out AudioClip clip, out float pickedVolume, out float pickedPitch)
        {
            clip = null;
            pickedVolume = volume;
            pickedPitch = UnityEngine.Random.Range(pitch.x, pitch.y);
            if (IsEmpty) return false;
            clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            return clip;
        }
    }
}
