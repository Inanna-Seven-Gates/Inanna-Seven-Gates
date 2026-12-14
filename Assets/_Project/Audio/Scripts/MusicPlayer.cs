using System.Collections;
using UnityEngine;

namespace Inanna.Audio
{
    public enum MusicTrack { Explore, Combat, Boss }

    /// <summary>
    /// Música da fase: uma faixa de exploração, uma de combate e uma da Neti, com transição suave.
    /// Um por cena. Quem decide a troca são outros componentes (sala de combate, zona da Neti),
    /// pelos métodos <see cref="PlayExplore"/>, <see cref="PlayCombat"/> e <see cref="PlayBoss"/>.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        [SerializeField] AudioClip explore;
        [SerializeField] AudioClip combat;
        [Tooltip("Luta com a Neti. Vazio: usa a de combate.")]
        [SerializeField] AudioClip boss;
        [Range(0f, 1f)]
        [SerializeField] float volume = 0.3f;
        [Tooltip("Duração da transição entre faixas, em segundos.")]
        [SerializeField] float fadeSeconds = 1.5f;

        AudioSource[] _sources;
        int _current;
        MusicTrack? _track;
        Coroutine _fade;

        void Awake()
        {
            _sources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                _sources[i] = source;
            }
        }

        void Start()
        {
            // A exploração segue o GDC: perde instrumentos a cada me entregue.
            var layered = GdcAudio.BuildExploreMusic();
            if (layered) explore = layered;
            Play(MusicTrack.Explore);
        }

        // Corrotina morre ao desativar: deixa a faixa atual no volume final, sem ficar pela metade.
        void OnDisable()
        {
            if (_fade == null) return;
            StopCoroutine(_fade);
            _fade = null;
            _sources[_current].volume = volume;
            var other = _sources[1 - _current];
            other.Stop();
            other.volume = 0f;
        }

        public void PlayExplore() => Play(MusicTrack.Explore);
        public void PlayCombat() => Play(MusicTrack.Combat);
        public void PlayBoss() => Play(MusicTrack.Boss);

        public void Play(MusicTrack track)
        {
            if (_track == track) return;
            var clip = ClipFor(track);
            if (!clip) return;
            _track = track;

            if (_fade != null) StopCoroutine(_fade);
            var from = _sources[_current];
            _current = 1 - _current;
            var to = _sources[_current];
            to.clip = clip;
            to.volume = 0f;
            to.Play();
            _fade = StartCoroutine(Crossfade(from, to));
        }

        AudioClip ClipFor(MusicTrack track)
        {
            switch (track)
            {
                case MusicTrack.Combat: return combat;
                case MusicTrack.Boss: return boss ? boss : combat;
                default: return explore;
            }
        }

        IEnumerator Crossfade(AudioSource from, AudioSource to)
        {
            float startFrom = from.volume;
            float startTo = to.volume;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                float k = t / fadeSeconds;
                from.volume = Mathf.Lerp(startFrom, 0f, k);
                to.volume = Mathf.Lerp(startTo, volume, k);
                yield return null;
            }
            from.Stop();
            from.volume = 0f;
            to.volume = volume;
            _fade = null;
        }
    }
}
