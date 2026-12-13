using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Inanna.Player
{
    /// <summary>
    /// Única fonte do Time.timeScale do jogo. Cada sistema pausa em seu próprio nome (menu de pausa, inventário,
    /// mensagem de portão, tela de morte) e o jogo só volta a correr quando ninguém mais segura a pausa.
    /// </summary>
    public static class PauseState
    {
        static readonly HashSet<object> Owners = new();

        public static bool IsPaused => Owners.Count > 0;
        /// <summary>Frame da última mudança, para que uma mesma tecla não feche uma pausa e abra outra.</summary>
        public static int LastChangeFrame { get; private set; } = -1;
        public static bool ChangedThisFrame => LastChangeFrame == Time.frameCount;

        public static bool IsPausedBy(object owner) => owner != null && Owners.Contains(owner);
        public static bool IsPausedByOthers(object owner) => Owners.Count > (IsPausedBy(owner) ? 1 : 0);

        public static void Pause(object owner)
        {
            if (owner == null || !Owners.Add(owner)) return;
            LastChangeFrame = Time.frameCount;
            RefreshTimeScale();
        }

        public static void Resume(object owner)
        {
            if (owner == null || !Owners.Remove(owner)) return;
            LastChangeFrame = Time.frameCount;
            RefreshTimeScale();
        }

        /// <summary>Solta todas as pausas (troca de cena, voltar ao checkpoint).</summary>
        public static void Clear()
        {
            Owners.Clear();
            InputLock.Clear();
            HitStop.Cancel();
            RefreshTimeScale();
        }

        internal static void RefreshTimeScale() => Time.timeScale = IsPaused ? 0f : HitStop.CurrentScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Owners.Clear();
            InputLock.Clear();
            LastChangeFrame = -1;
            HitStop.Cancel();
            Time.timeScale = 1f;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) Clear();
        }
    }

    /// <summary>Tira o controle da Inanna sem pausar o tempo (ex.: cutscenes). Mesma ideia de donos do PauseState.</summary>
    public static class InputLock
    {
        static readonly HashSet<object> Owners = new();

        public static bool IsLocked => Owners.Count > 0;

        public static void Lock(object owner)
        {
            if (owner != null) Owners.Add(owner);
        }

        public static void Unlock(object owner)
        {
            if (owner != null) Owners.Remove(owner);
        }

        internal static void Clear() => Owners.Clear();
    }

    /// <summary>Congelamento curto de impacto. Ignorado enquanto o jogo está pausado.</summary>
    public static class HitStop
    {
        static float _until;
        static float _scale = 1f;
        static Runner _runner;

        public static bool Active => _until > Time.unscaledTime;
        internal static float CurrentScale => Active ? _scale : 1f;

        public static void Play(float duration, float timeScale = 0.05f)
        {
            if (duration <= 0f || PauseState.IsPaused) return;
            _scale = Active ? Mathf.Min(_scale, timeScale) : Mathf.Clamp01(timeScale);
            _until = Mathf.Max(_until, Time.unscaledTime + duration);
            EnsureRunner();
            PauseState.RefreshTimeScale();
        }

        internal static void Cancel()
        {
            _until = 0f;
            _scale = 1f;
        }

        static void EnsureRunner()
        {
            if (_runner) return;
            var go = new GameObject("HitStop") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        sealed class Runner : MonoBehaviour
        {
            void Update()
            {
                if (_until <= 0f || Active) return;
                Cancel();
                PauseState.RefreshTimeScale();
            }
        }
    }
}
