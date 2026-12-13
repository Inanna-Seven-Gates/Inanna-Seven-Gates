using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Toca efeitos curtos com um grupo fixo de AudioSources (sem criar objeto a cada som).
    /// Os sons no mundo são meio posicionais: perto da câmera soam cheios, longe somem.
    /// </summary>
    public static class SfxPlayer
    {
        const int Voices = 24;
        /// <summary>Volume geral dos efeitos (multiplica o volume de cada som).</summary>
        const float MasterVolume = 0.5f;
        const float SpatialBlend = 0.5f;
        const float FullVolumeDistance = 18f;
        const float SilentDistance = 50f;

        static AudioSource[] _sources;
        static int _next;

        // Com "Enter Play Mode" sem recarregar o domínio, campos estáticos sobrevivem entre sessões.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _sources = null;
            _next = 0;
        }

        public static void Play(SoundEffect sound, Vector3 position, bool spatial)
        {
            if (sound == null || !Application.isPlaying || !sound.TryPick(out var clip, out float volume, out float pitch)) return;

            var source = NextSource();
            source.transform.position = position;
            source.spatialBlend = spatial ? SpatialBlend : 0f;
            source.clip = clip;
            source.volume = volume * MasterVolume;
            source.pitch = pitch;
            source.Play();
        }

        static AudioSource NextSource()
        {
            if (_sources == null || !_sources[0]) CreateSources();

            // Uma voz livre; se todas estão tocando, reaproveita a mais antiga.
            for (int i = 0; i < Voices; i++)
            {
                var candidate = _sources[(_next + i) % Voices];
                if (candidate.isPlaying) continue;
                _next = (_next + i + 1) % Voices;
                return candidate;
            }
            var oldest = _sources[_next];
            _next = (_next + 1) % Voices;
            return oldest;
        }

        static void CreateSources()
        {
            var root = new GameObject("SfxPlayer");
            Object.DontDestroyOnLoad(root);
            _sources = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var voice = new GameObject($"Voz_{i:00}");
                voice.transform.SetParent(root.transform, false);
                var source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = FullVolumeDistance;
                source.maxDistance = SilentDistance;
                source.dopplerLevel = 0f;
                _sources[i] = source;
            }
            _next = 0;
        }
    }
}
