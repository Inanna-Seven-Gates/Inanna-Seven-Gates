using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Inanna.Combat;
using Inanna.Player;

namespace Inanna.UI
{
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }
        static PauseMenu _instance;

        [Header("Opcionais: se vazios, são achados pelo nome")]
        [SerializeField] GameObject pausePanel;   // "PausePanel"
        [SerializeField] Button btnResume;        // "BtnResume"
        [SerializeField] Button btnSave;          // "BtnSave"
        [SerializeField] Button btnMainMenu;      // "BtnMainMenu"
        [SerializeField] Button btnExit;          // "BtnExit"
        [SerializeField] string mainMenuScene = "MainMenu";

        Health _playerHealth;
        PlayerInputReader _playerInput;
        GameLoader _gameLoader;
        InputAction _pause;

        void Awake()
        {
            if (_instance && _instance != this) { Destroy(this); return; }
            _instance = this;

            IsPaused = false;
            Time.timeScale = 1f;

            AutoWire();

            if (!pausePanel)
            {
                Debug.LogError("PauseMenu: não achei o objeto 'PausePanel'.", this);
                return;
            }
            pausePanel.SetActive(false); // sempre começa escondido

            Hook(btnResume, Resume);
            Hook(btnSave, SaveGame);
            Hook(btnMainMenu, ReturnToMainMenu);
            Hook(btnExit, QuitGame);

            EnsureEventSystem();

            _pause = new InputAction("Pause", InputActionType.Button);
            _pause.AddBinding("<Keyboard>/escape");
            _pause.AddBinding("<Gamepad>/start");
            _pause.Enable();

            Debug.Log("PauseMenu pronto.", this);
        }

        void Start()
        {
            _playerInput = FindFirstObjectByType<PlayerInputReader>();
            if (_playerInput) _playerHealth = _playerInput.GetComponent<Health>();
            _gameLoader = FindFirstObjectByType<GameLoader>();
        }

        void OnEnable()  => _pause?.Enable();
        void OnDisable() => _pause?.Disable();

        void OnDestroy()
        {
            if (_instance != this) return;
            _instance = null;
            _pause?.Dispose();
            IsPaused = false;
            Time.timeScale = 1f;
        }

        void Update()
        {
            if (_pause == null || !_pause.WasPressedThisFrame()) return;
            if (_playerHealth && _playerHealth.IsDead) return;
            if (IsPaused) Resume(); else Pause();
        }

        public void Pause()
        {
            IsPaused = true;
            Time.timeScale = 0f;
            pausePanel.SetActive(true);
            if (_playerInput) _playerInput.enabled = false;
        }

        public void Resume()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            pausePanel.SetActive(false);
            if (_playerInput) _playerInput.enabled = true;
        }

        public void SaveGame() { if (_gameLoader) _gameLoader.SaveGame(); }

        public void ReturnToMainMenu()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuScene);
        }

        public void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        // ---------- Auto-ligação ----------
        void AutoWire()
        {
            Transform root = transform.root;
            if (!pausePanel) { var t = FindDeep(root, "PausePanel"); if (t) pausePanel = t.gameObject; }
            if (!btnResume)   btnResume   = FindButton(root, "BtnResume");
            if (!btnSave)     btnSave     = FindButton(root, "BtnSave");
            if (!btnMainMenu) btnMainMenu = FindButton(root, "BtnMainMenu");
            if (!btnExit)     btnExit     = FindButton(root, "BtnExit");
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static Button FindButton(Transform root, string name)
        {
            var t = FindDeep(root, name);
            return t ? t.GetComponent<Button>() : null;
        }

        static void Hook(Button b, UnityEngine.Events.UnityAction action)
        {
            if (!b) return;
            b.onClick.RemoveListener(action);
            b.onClick.AddListener(action);
        }

        static void EnsureEventSystem()
        {
            var es = FindFirstObjectByType<EventSystem>();
            if (!es)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                return;
            }
            // Módulo antigo (Standalone) não funciona com o Input System novo.
            if (!es.GetComponent<InputSystemUIInputModule>())
            {
                var old = es.GetComponent<BaseInputModule>();
                if (old) Destroy(old);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
    }
}