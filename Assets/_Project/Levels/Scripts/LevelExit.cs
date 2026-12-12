using UnityEngine;
using UnityEngine.SceneManagement;
using Inanna.Player;

namespace Inanna.Levels
{
    /// <summary>Registra a entrega do me e conduz Inanna para a próxima fase.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class LevelExit : MonoBehaviour
    {
        [SerializeField, Min(1)] int gateNumber = 1;
        [SerializeField] string lostItem = "Coroa";
        [SerializeField] string nextScene = "";
        [SerializeField] string endMessage = "Fim do greybox do Capítulo 1.";
        [SerializeField, Min(0f)] float messageDuration = 2.5f;
        [SerializeField] LayerMask playerMask;

        enum Step { Idle, ShowingLoss, ShowingEnd, Done }

        bool _triggered;
        Step _step = Step.Idle;
        float _timer;
        string _message;
        GUIStyle _style;

        void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            playerMask = LayerMask.GetMask("Player");
        }

        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (_triggered || (playerMask.value & (1 << other.gameObject.layer)) == 0) return;
            _triggered = true;

            PlayerProgress progress = other.GetComponentInParent<PlayerProgress>();
            if (progress)
                progress.LoseMeAtGate(gateNumber);
            else if (PlayerSession.TryGetMeForGate(gateNumber, out DivineMe me))
                PlayerSession.LoseMe(me);

            _message = $"{gateNumber}º Portão\nInanna entrega: {lostItem}";
            PauseState.Pause(this);
            _timer = 0f;
            _step = Step.ShowingLoss;
        }

        void Update()
        {
            if (_step == Step.Idle || _step == Step.Done) return;
            // Unscaled: the game is paused while the message is on screen.
            _timer += Time.unscaledDeltaTime;
            if (_timer < messageDuration) return;
            _timer = 0f;

            if (_step == Step.ShowingLoss && !string.IsNullOrEmpty(nextScene))
            {
                _step = Step.Done;
                PauseState.Resume(this);
                SceneManager.LoadScene(nextScene);
            }
            else if (_step == Step.ShowingLoss)
            {
                _step = Step.ShowingEnd;
                _message = endMessage;
            }
            else
            {
                _step = Step.Done;
                _message = null;
                PauseState.Resume(this);
            }
        }

        void OnGUI()
        {
            if (string.IsNullOrEmpty(_message)) return;
            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(Screen.height * 0.05f),
                normal = { textColor = Color.white },
            };
            GUI.color = new Color(0f, 0f, 0f, 0.75f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), _message, _style);
        }

        void OnDisable()
        {
            PauseState.Resume(this);
        }

        void OnDrawGizmos()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
