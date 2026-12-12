using UnityEngine;
using UnityEngine.SceneManagement;

namespace Inanna.Levels
{
    /// <summary>
    /// End-of-level gate. Pauses the game, shows which me Inanna gives up and loads the next scene.
    /// The ability loss itself is not implemented yet; this only shows the message.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class LevelExit : MonoBehaviour
    {
        [SerializeField, Min(1)] int gateNumber = 1;
        [SerializeField] string lostItem = "Coroa";
        [Tooltip("Must be in Build Settings. Leave empty on the last level to show endMessage instead.")]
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
            _message = $"{gateNumber}º Portão\nInanna entrega: {lostItem}";
            Time.timeScale = 0f;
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
                // An old F5 save from the next level would teleport Inanna away from its start.
                SaveSystem.DeleteSave();
                Time.timeScale = 1f;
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
                Time.timeScale = 1f;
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
            if (_triggered) Time.timeScale = 1f;
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.35f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
        }
    }
}
