using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Inanna.CameraSystem;
using Inanna.Combat;
using Inanna.Player;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Cutscene montada no Inspector: uma lista de passos que roda em ordem (câmera, esperar, andar a Inanna, fade,
    /// diálogo, evento). Toca pelo <see cref="Play"/> (de qualquer UnityEvent) ou ao a Inanna entrar no trigger,
    /// se o objeto tiver um. Durante a cutscene a Inanna não recebe comandos nem dano.
    /// </summary>
    public class Cutscene : MonoBehaviour
    {
        public enum StepKind { CameraTo, CameraBack, Wait, WalkPlayerTo, FadeOut, FadeIn, Dialogue, Event, ShakeCamera }

        [Serializable]
        public class Step
        {
            public StepKind kind;
            [Tooltip("CameraTo: o que a câmera mostra. WalkPlayerTo: para onde a Inanna anda.")]
            public Transform target;
            [Min(0f)] public float duration = 1f;
            [Tooltip("CameraTo: menor que 1 aproxima a câmera.")]
            [Range(0.3f, 1.5f)] public float zoom = 1f;
            public DialogueLine[] lines = Array.Empty<DialogueLine>();
            public UnityEvent onStep = new();
        }

        [SerializeField] bool playOnce = true;
        [SerializeField] bool letterbox = true;
        [Tooltip("Com um Collider trigger no objeto, toca quando a Inanna entra.")]
        [SerializeField] LayerMask playerMask = 1 << 10;
        [SerializeField] Step[] steps = Array.Empty<Step>();
        [SerializeField] UnityEvent onFinished = new();

        bool _played;

        public bool IsPlaying { get; private set; }

        void OnTriggerEnter(Collider other)
        {
            if ((playerMask.value & (1 << other.gameObject.layer)) != 0) Play();
        }

        public void Play()
        {
            if (IsPlaying || (playOnce && _played) || CutsceneDirector.IsPlaying || !isActiveAndEnabled) return;
            _played = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            IsPlaying = true;
            CutsceneDirector.Begin(letterbox);
            foreach (Step step in steps)
            {
                switch (step.kind)
                {
                    case StepKind.CameraTo:
                        if (step.target) yield return CutsceneDirector.CameraTo(step.target.position, step.duration, step.zoom);
                        break;
                    case StepKind.CameraBack:
                        yield return CutsceneDirector.CameraBack(step.duration);
                        break;
                    case StepKind.Wait:
                        yield return new WaitForSeconds(step.duration);
                        break;
                    case StepKind.WalkPlayerTo:
                        if (step.target) yield return CutsceneDirector.WalkPlayer(step.target.position, timeout: Mathf.Max(step.duration, 0.5f));
                        break;
                    case StepKind.FadeOut:
                        yield return CutsceneDirector.Fade(1f, step.duration);
                        break;
                    case StepKind.FadeIn:
                        yield return CutsceneDirector.Fade(0f, step.duration);
                        break;
                    case StepKind.Dialogue:
                        yield return CutsceneDirector.Dialogue(step.lines);
                        break;
                    case StepKind.Event:
                        step.onStep.Invoke();
                        break;
                    case StepKind.ShakeCamera:
                        CutsceneDirector.Shake(step.duration);
                        break;
                }
            }
            CutsceneDirector.End();
            IsPlaying = false;
            onFinished.Invoke();
        }

        void OnDisable()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            CutsceneDirector.End();
        }
    }

    /// <summary>
    /// Peças das cutscenes, usadas pelo <see cref="Cutscene"/> e por código (entrega do me, passagem do portão).
    /// Tira o controle da Inanna, esconde a interface, desliga o seguir da câmera quando ela é movida e desenha as
    /// faixas pretas e o fade.
    /// </summary>
    public static class CutsceneDirector
    {
        static readonly object Owner = new();

        static Transform _camera;
        static IsometricCameraFollow _follow;
        static Vector3 _offset;
        static Transform _player;
        static PlayerMotor _motor;
        static Health _health;
        static Overlay _overlay;
        static readonly List<Canvas> HiddenCanvases = new();

        public static bool IsPlaying { get; private set; }

        public static void Begin(bool letterbox = true)
        {
            IsPlaying = true;
            InputLock.Lock(Owner);
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            _player = found ? found.transform : null;
            _motor = found ? found.GetComponent<PlayerMotor>() : null;
            _health = found ? found.GetComponent<Health>() : null;
            if (_health) _health.Invulnerable = true;
            Camera cam = Camera.main;
            _camera = cam ? cam.transform : null;
            _follow = cam ? cam.GetComponent<IsometricCameraFollow>() : null;
            if (_camera && _player) _offset = _camera.position - _player.position;
            EnsureOverlay().Bars = letterbox ? 1f : 0f;
            HideInterface();
        }

        public static void End()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            InputLock.Unlock(Owner);
            if (_motor) _motor.EndDash();
            if (_health) _health.Invulnerable = false;
            if (_follow) _follow.enabled = true;
            if (_overlay) _overlay.Bars = 0f;
            ShowInterface();
        }

        static void HideInterface()
        {
            HiddenCanvases.Clear();
            foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas || !canvas.enabled || canvas.GetComponent<DialogueBox>()) continue;
                canvas.enabled = false;
                HiddenCanvases.Add(canvas);
            }
        }

        static void ShowInterface()
        {
            foreach (Canvas canvas in HiddenCanvases)
                if (canvas) canvas.enabled = true;
            HiddenCanvases.Clear();
        }

        public static IEnumerator CameraTo(Vector3 focus, float seconds, float zoom = 1f)
        {
            if (!_camera) yield break;
            if (_follow) _follow.enabled = false;
            yield return MoveCamera(focus + _offset * zoom, seconds);
        }

        public static IEnumerator CameraBack(float seconds)
        {
            if (!_camera || !_player) yield break;
            yield return MoveCamera(_player.position + _offset, seconds);
            if (_follow)
            {
                _follow.enabled = true;
                _follow.SnapToTarget();
            }
        }

        static IEnumerator MoveCamera(Vector3 to, float seconds)
        {
            Vector3 from = _camera.position;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                _camera.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            _camera.position = to;
        }

        /// <summary>A Inanna anda sozinha até o ponto (ou até o tempo acabar, se algo bloquear).</summary>
        public static IEnumerator WalkPlayer(Vector3 destination, float speed = 3.4f, float timeout = 4f)
        {
            if (!_player || !_motor) yield break;
            for (float t = 0f; t < timeout; t += Time.deltaTime)
            {
                Vector3 offset = destination - _player.position;
                offset.y = 0f;
                if (offset.magnitude < 0.2f) break;
                _motor.SetDashVelocity(offset.normalized * speed);
                _motor.FaceDirectionThisFrame(offset);
                yield return null;
            }
            _motor.EndDash();
        }

        public static IEnumerator Fade(float to, float seconds)
        {
            Overlay overlay = EnsureOverlay();
            float from = overlay.Black;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                overlay.Black = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            overlay.Black = to;
        }

        public static IEnumerator Dialogue(DialogueLine[] lines)
        {
            if (lines == null || lines.Length == 0) yield break;
            bool done = false;
            float bars = _overlay ? _overlay.Bars : 0f;
            if (_overlay) _overlay.Bars = 0f;
            DialogueBox.Show(lines, null, _ => done = true);
            while (!done) yield return null;
            if (_overlay) _overlay.Bars = bars;
        }

        public static void Shake(float seconds)
        {
            Camera cam = Camera.main;
            IsometricCameraFollow follow = cam ? cam.GetComponent<IsometricCameraFollow>() : null;
            if (follow) follow.Shake(0.12f, seconds);
        }

        /// <summary>Troca de cena pelo preto: a tela já deve estar escura; a próxima cena começa clareando.</summary>
        public static void LoadScene(string sceneName)
        {
            End();
            Overlay overlay = EnsureOverlay();
            overlay.Black = 1f;
            overlay.FadeInAfterLoad = true;
            SceneManager.LoadScene(sceneName);
        }

        static Overlay EnsureOverlay()
        {
            if (_overlay) return _overlay;
            var go = new GameObject("CutsceneOverlay");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _overlay = go.AddComponent<Overlay>();
            return _overlay;
        }

        sealed class Overlay : MonoBehaviour
        {
            public float Bars;
            public float Black;
            public bool FadeInAfterLoad;
            float _shownBars;

            void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
            void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

            void OnSceneLoaded(Scene scene, LoadSceneMode mode)
            {
                IsPlaying = false;
                ShowInterface();
                Bars = 0f;
                _shownBars = 0f;
                if (!FadeInAfterLoad)
                {
                    Black = 0f;
                    return;
                }
                FadeInAfterLoad = false;
                StartCoroutine(Fade(0f, 0.9f));
            }

            void Update() => _shownBars = Mathf.MoveTowards(_shownBars, Bars, Time.unscaledDeltaTime * 2.5f);

            void OnGUI()
            {
                if (_shownBars <= 0.001f && Black <= 0.001f) return;
                GUI.depth = -1000;
                GUI.color = Color.black;
                float bar = Screen.height * 0.11f * _shownBars;
                if (bar > 0f)
                {
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, bar), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(0f, Screen.height - bar, Screen.width, bar), Texture2D.whiteTexture);
                }
                if (Black > 0.001f)
                {
                    GUI.color = new Color(0f, 0f, 0f, Black);
                    GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
            }
        }
    }
}
