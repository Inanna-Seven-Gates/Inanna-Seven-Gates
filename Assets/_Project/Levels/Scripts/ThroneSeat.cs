using UnityEngine;
using UnityEngine.Events;
using Inanna.Combat;
using Inanna.Player;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Trono: com E, pergunta se a Inanna senta. Se sim, ela vai para o assento, o controle trava e
    /// <see cref="onSeated"/> dispara (ex.: a sequência do fim).
    /// </summary>
    public class ThroneSeat : MonoBehaviour
    {
        [Tooltip("Onde a Inanna fica sentada (posição e direção).")]
        [SerializeField] Transform seat;
        [SerializeField, Min(0.5f)] float interactRadius = 2.4f;
        [SerializeField] DialogueLine[] questionLines;
        [SerializeField] string sitChoice = "Sentar no trono";
        [SerializeField] string leaveChoice = "Ainda não";
        [Tooltip("Bool do Animator da Inanna ligado ao sentar.")]
        [SerializeField] string seatedParameter = "Seated";
        [SerializeField] UnityEvent onSeated = new UnityEvent();

        Transform _player;
        PlayerInputReader _input;
        Health _playerHealth;
        bool _inRange;
        bool _seated;
        GUIStyle _style;

        void Update()
        {
            if (_seated || !FindPlayer())
            {
                _inRange = false;
                return;
            }

            Vector3 offset = _player.position - transform.position;
            _inRange = Mathf.Abs(offset.y) <= 2f && new Vector2(offset.x, offset.z).magnitude <= interactRadius && !_playerHealth.IsDead;
            if (_inRange && _input.InteractPressed && !PauseState.ChangedThisFrame && !DialogueBox.IsOpen)
                DialogueBox.Show(questionLines, new[] { sitChoice, leaveChoice }, OnChoice);
        }

        void OnChoice(int choice)
        {
            if (choice != 0 || _seated) return;
            SitImmediate();
            onSeated.Invoke();
        }

        public void SitImmediate()
        {
            if (!FindPlayer()) return;
            _seated = true;
            _input.enabled = false;
            var controller = _player.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;
            Transform target = seat ? seat : transform;
            _player.SetPositionAndRotation(target.position, target.rotation);
            var animator = _player.GetComponentInChildren<Animator>();
            if (animator && !string.IsNullOrEmpty(seatedParameter)) animator.SetBool(seatedParameter, true);
        }

        bool FindPlayer()
        {
            if (_player) return true;
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (!found) return false;
            _player = found.transform;
            _input = found.GetComponent<PlayerInputReader>();
            _playerHealth = found.GetComponent<Health>();
            return _input && _playerHealth;
        }

        void OnGUI()
        {
            if (!_inRange || PauseState.IsPaused || DialogueBox.IsOpen) return;
            Camera cam = Camera.main;
            if (!cam) return;
            Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 3f);
            if (screen.z <= 0f) return;

            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(Screen.height * 0.022f)
            };
            var rect = new Rect(screen.x - 220f, Screen.height - screen.y - 18f, 440f, 36f);
            string text = $"E  —  {sitChoice}";
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, _style);
            _style.normal.textColor = UIFactory.Gold;
            GUI.Label(rect, text, _style);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.2f, 0.8f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}
