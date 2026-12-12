using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Inanna.Combat;
using Inanna.Player;

namespace Inanna.UI
{
    /// <summary>Menu de pausa (Esc). Não abre por cima de outra pausa, como o inventário ou a tela de morte.</summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused => _instance && PauseState.IsPausedBy(_instance);
        static PauseMenu _instance;

        [Header("Opcionais: se vazios, são achados pelo nome")]
        [SerializeField] GameObject pausePanel;
        [SerializeField] Button btnResume;
        [SerializeField] Button btnMainMenu;
        [SerializeField] Button btnExit;
        [SerializeField] string mainMenuScene = "MainMenu";

        Health _playerHealth;
        InputAction _pause;

        void Awake()
        {
            if (_instance && _instance != this) { Destroy(this); return; }
            _instance = this;

            AutoWire();

            if (!pausePanel)
            {
                Debug.LogError("PauseMenu: não achei o objeto 'PausePanel'.", this);
                return;
            }
            pausePanel.SetActive(false);

            Hook(btnResume, Resume);
            Hook(btnMainMenu, ReturnToMainMenu);
            Hook(btnExit, QuitGame);

            UIFactory.EnsureEventSystem();

            _pause = new InputAction("Pause", InputActionType.Button);
            _pause.AddBinding("<Keyboard>/escape");
            _pause.AddBinding("<Gamepad>/start");
            _pause.Enable();
        }

        void Start()
        {
            var reader = FindFirstObjectByType<PlayerInputReader>();
            if (reader) _playerHealth = reader.GetComponent<Health>();
        }

        void OnEnable() => _pause?.Enable();
        void OnDisable() => _pause?.Disable();

        void OnDestroy()
        {
            if (_instance != this) return;
            PauseState.Resume(this);
            _instance = null;
            _pause?.Dispose();
        }

        void Update()
        {
            if (_pause == null || !_pause.WasPressedThisFrame() || PauseState.ChangedThisFrame) return;
            if (_playerHealth && _playerHealth.IsDead) return;
            if (PauseState.IsPausedBy(this)) Resume();
            else if (!PauseState.IsPaused) Pause();
        }

        public void Pause()
        {
            if (!pausePanel) return;
            pausePanel.SetActive(true);
            PauseState.Pause(this);
        }

        public void Resume()
        {
            if (pausePanel) pausePanel.SetActive(false);
            PauseState.Resume(this);
        }

        public void ReturnToMainMenu()
        {
            PauseState.Clear();
            SceneManager.LoadScene(mainMenuScene);
        }

        public void QuitGame()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void AutoWire()
        {
            Transform root = transform.root;
            if (!pausePanel) { var t = FindDeep(root, "PausePanel"); if (t) pausePanel = t.gameObject; }
            if (!btnResume) btnResume = FindButton(root, "BtnResume");
            if (!btnMainMenu) btnMainMenu = FindButton(root, "BtnMainMenu");
            if (!btnExit) btnExit = FindButton(root, "BtnExit");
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
    }
}
