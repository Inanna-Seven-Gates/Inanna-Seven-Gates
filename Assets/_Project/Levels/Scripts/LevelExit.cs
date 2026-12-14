using System.Collections;
using UnityEngine;
using Inanna.Player;

namespace Inanna.Levels
{
    /// <summary>
    /// Conduz Inanna para a próxima fase. Com um <see cref="GateOffering"/> na fase, só deixa passar depois da
    /// entrega do me no pedestal, quando a Inanna entra no vão do portão aberto. A passagem é uma cutscene: ela
    /// atravessa o portão sozinha, a tela escurece e a próxima fase carrega.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class LevelExit : MonoBehaviour
    {
        [SerializeField, Min(1)] int gateNumber = 1;
        [SerializeField] string nextScene = "";
        [SerializeField] string endMessage = "Fim do greybox do Capítulo 1.";
        [SerializeField, Min(0f)] float messageDuration = 2.5f;
        [SerializeField] LayerMask playerMask;
        [Tooltip("Distância (no plano) do centro do portão em que a Inanna precisa chegar depois que ele abre.")]
        [SerializeField, Min(0.5f)] float passDistance = 1.8f;
        [Tooltip("Quanto a Inanna anda além do portão na cutscene.")]
        [SerializeField, Min(0f)] float walkThrough = 4f;

        enum Step { Idle, ShowingEnd, Done }

        bool _triggered;
        bool _requiresOffering;
        bool _passageOpen;
        Step _step = Step.Idle;
        float _timer;
        string _message;
        GUIStyle _style;

        void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            playerMask = LayerMask.GetMask("Player");
        }

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            _requiresOffering = FindObjectsByType<GateOffering>(FindObjectsSortMode.None).Length > 0;
        }

        /// <summary>Chamado pelo pedestal depois da entrega: a partir daqui a Inanna pode atravessar.</summary>
        public void OpenPassage() => _passageOpen = true;

        void OnTriggerEnter(Collider other) => TryPass(other);

        void OnTriggerStay(Collider other) => TryPass(other);

        void TryPass(Collider other)
        {
            if (_triggered || (playerMask.value & (1 << other.gameObject.layer)) == 0) return;
            if (_requiresOffering)
            {
                if (!_passageOpen) return;
                Vector3 offset = other.transform.position - transform.position;
                if (new Vector2(offset.x, offset.z).magnitude > passDistance) return;
            }
            _triggered = true;

            if (PlayerSession.TryGetMeForGate(gateNumber, out DivineMe me) && PlayerSession.HasMe(me))
            {
                PlayerProgress progress = other.GetComponentInParent<PlayerProgress>();
                if (progress) progress.LoseMeAtGate(gateNumber);
                else PlayerSession.LoseMe(me);
            }
            StartCoroutine(PassThrough(other.transform));
        }

        IEnumerator PassThrough(Transform player)
        {
            CutsceneDirector.Begin();
            Vector3 direction = transform.position - player.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) direction = player.forward;
            Vector3 beyond = new Vector3(transform.position.x, player.position.y, transform.position.z) + direction.normalized * walkThrough;

            yield return CutsceneDirector.WalkPlayer(new Vector3(transform.position.x, player.position.y, transform.position.z), 2.8f, 2f);
            StartCoroutine(CutsceneDirector.Fade(1f, 1.1f));
            yield return CutsceneDirector.WalkPlayer(beyond, 2.8f, 1.3f);
            yield return new WaitForSeconds(0.3f);

            if (!string.IsNullOrEmpty(nextScene))
            {
                _step = Step.Done;
                CutsceneDirector.LoadScene(nextScene);
                yield break;
            }
            CutsceneDirector.End();
            StartCoroutine(CutsceneDirector.Fade(0f, 0.6f));
            _message = endMessage;
            PauseState.Pause(this);
            _timer = 0f;
            _step = Step.ShowingEnd;
        }

        void Update()
        {
            if (_step != Step.ShowingEnd) return;
            // Unscaled: o jogo fica pausado com a mensagem na tela.
            _timer += Time.unscaledDeltaTime;
            if (_timer < messageDuration) return;
            _step = Step.Done;
            _message = null;
            PauseState.Resume(this);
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
