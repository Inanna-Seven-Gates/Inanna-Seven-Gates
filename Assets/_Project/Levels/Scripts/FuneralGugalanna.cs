using UnityEngine;
using Inanna.Player;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Funeral de Gugalanna (P6). Conta a história quando a Inanna chega ao pátio, mostra o objetivo da vez, avisa na
    /// porta trancada e pede confirmação antes de tomar a chave (tomar a chave profana o funeral e começa o
    /// <see cref="LamentRaid"/>). Anima a chave flutuando, o feixe e o fogo dos braseiros (objetos em Funeral_Visual).
    /// </summary>
    public class FuneralGugalanna : MonoBehaviour
    {
        [Header("Cena")]
        [Tooltip("O bloco do esquife (colisão e ponto de interação).")]
        [SerializeField] Transform bier;
        [SerializeField] KeyPickup key;
        [SerializeField] LamentRaid lament;
        [Tooltip("Porta do palácio (k'): perto dela, sem a chave, aparece a dica.")]
        [SerializeField] Transform palaceDoor;

        [Header("Chegada ao pátio")]
        [SerializeField] Vector3 arrivalCenter = new(3f, 1f, -4f);
        [SerializeField] Vector3 arrivalSize = new(50f, 6f, 10f);
        [SerializeField] DialogueLine[] arrivalLines =
        {
            new("", "Do pátio do palácio Ganzer sobe um lamento. A corte de Ereshkigal chora diante de um esquife coberto de ouro e lápis-lazúli."),
            new("Inanna", "Gugalanna... o Touro do Céu. O marido de minha irmã."),
            new("Inanna", "Fui eu que o soltei sobre Uruk. Gilgamesh e Enkidu o abateram, e agora todo o Arali o pranteia."),
            new("", "Sobre o esquife repousa uma chave de lápis-lazúli. A porta do palácio, no alto da rampa, traz a mesma marca."),
            new("Inanna", "Se é este funeral que guarda o caminho até minha irmã, que assim seja."),
        };

        [Header("Chave")]
        [SerializeField] float interactRadius = 3.2f;
        [SerializeField] DialogueLine[] takeLines =
        {
            new("", "A chave repousa sobre o peito do Touro do Céu. Tomá-la é profanar o funeral diante de toda a corte de Ereshkigal."),
        };
        [SerializeField] string takeChoice = "Tomar a chave";
        [SerializeField] string desecratedText = "O funeral foi profanado! Resista até o lamento acabar.";
        [SerializeField] string doorHint = "A porta do Ganzer está selada. A chave está sobre o esquife de Gugalanna, no círculo do funeral.";
        [SerializeField] string lamentOverText = "O lamento cessou. A chave abre a porta do palácio.";

        [Header("Objetivo na tela")]
        [SerializeField] string objectiveFind = "Tome a chave sobre o esquife de Gugalanna";
        [SerializeField] string objectiveSurvive = "Sobreviva ao lamento";
        [SerializeField] string objectiveDoor = "Abra a porta do palácio Ganzer";

        [Header("Visual")]
        [Tooltip("A chave que flutua e gira sobre o esquife. Some quando a chave é pega.")]
        [SerializeField] Transform keyModel;
        [SerializeField] Light keyLight;
        [Tooltip("Feixe de luz sobre o esquife, visível de longe. Some quando a chave é pega.")]
        [SerializeField] Renderer beam;
        [Tooltip("Luzes das velas e dos braseiros (tremulam).")]
        [SerializeField] Light[] flames = System.Array.Empty<Light>();

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Transform _player;
        PlayerInputReader _input;
        ScreenMessage _screen;
        MaterialPropertyBlock _beamBlock;
        bool _arrived;
        bool _lamentOver;
        float _nextDoorHint;
        GUIStyle _promptStyle;
        GUIStyle _objectiveStyle;

        void Start()
        {
            _screen = gameObject.AddComponent<ScreenMessage>();
        }

        void Update()
        {
            AnimateKey();
            foreach (Light flame in flames)
                if (flame) flame.intensity = 2.2f + Mathf.PerlinNoise(Time.time * 3f, flame.GetInstanceID() * 0.1f) * 1.2f;

            if (!FindPlayer()) return;
            if (!_arrived && new Bounds(arrivalCenter, arrivalSize).Contains(_player.position) && !DialogueBox.IsOpen)
            {
                _arrived = true;
                DialogueBox.Show(arrivalLines, null, null);
            }

            bool taken = key && key.IsActivated;
            if (!taken && palaceDoor && Time.time >= _nextDoorHint && Vector3.Distance(_player.position, palaceDoor.position) < 4f)
            {
                _nextDoorHint = Time.time + 8f;
                _screen.Show(doorHint);
            }
            if (taken && !_lamentOver && lament && lament.IsFinished)
            {
                _lamentOver = true;
                _screen.Show(lamentOverText);
            }

            if (!taken && InKeyRange() && _input && _input.InteractPressed && !PauseState.ChangedThisFrame && !DialogueBox.IsOpen)
                DialogueBox.Show(takeLines, new[] { takeChoice, "Ainda não" }, OnTakeChoice);
        }

        void OnTakeChoice(int choice)
        {
            if (choice != 0 || !key || key.IsActivated) return;
            key.Collect();
            _screen.Show(desecratedText);
        }

        bool InKeyRange()
        {
            if (!_player || !bier) return false;
            Vector3 offset = _player.position - bier.position;
            return Mathf.Abs(offset.y) < 2.5f && new Vector2(offset.x, offset.z).magnitude <= interactRadius + bier.lossyScale.x * 0.35f;
        }

        bool FindPlayer()
        {
            if (_player) return true;
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (!found) return false;
            _player = found.transform;
            _input = found.GetComponent<PlayerInputReader>();
            return true;
        }

        void OnGUI()
        {
            if (PauseState.IsPaused || DialogueBox.IsOpen || CutsceneDirector.IsPlaying) return;
            string objective = Objective();
            if (!string.IsNullOrEmpty(objective))
            {
                _objectiveStyle ??= new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    fontSize = Mathf.RoundToInt(Screen.height * 0.022f)
                };
                var rect = new Rect(Screen.width * 0.02f, Screen.height * 0.2f, Screen.width * 0.4f, Screen.height * 0.05f);
                string text = "◆  " + objective;
                _objectiveStyle.normal.textColor = Color.black;
                GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, _objectiveStyle);
                _objectiveStyle.normal.textColor = new Color(1f, 0.85f, 0.5f, 1f);
                GUI.Label(rect, text, _objectiveStyle);
            }

            if (key && !key.IsActivated && InKeyRange()) Prompt(bier.position + Vector3.up * 2.6f, "E  —  Tomar a chave do esquife");
        }

        string Objective()
        {
            if (!_arrived || !key) return null;
            if (!key.IsActivated) return objectiveFind;
            if (lament && !lament.IsFinished) return objectiveSurvive;
            if (palaceDoor && _player && _player.position.z < palaceDoor.position.z + 1f) return objectiveDoor;
            return null;
        }

        void Prompt(Vector3 world, string text)
        {
            Camera cam = Camera.main;
            if (!cam) return;
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;
            _promptStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(Screen.height * 0.022f)
            };
            var rect = new Rect(screen.x - 240f, Screen.height - screen.y - 18f, 480f, 36f);
            _promptStyle.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, _promptStyle);
            _promptStyle.normal.textColor = new Color(1f, 0.9f, 0.6f, 1f);
            GUI.Label(rect, text, _promptStyle);
        }

        void AnimateKey()
        {
            if (!keyModel || !keyModel.gameObject.activeSelf) return;
            if (key && key.IsActivated)
            {
                keyModel.gameObject.SetActive(false);
                if (beam) beam.gameObject.SetActive(false);
                return;
            }
            keyModel.Rotate(0f, 70f * Time.deltaTime, 0f, Space.World);
            keyModel.position += Vector3.up * (Mathf.Cos(Time.time * 2f) * 0.25f * Time.deltaTime);
            if (keyLight) keyLight.intensity = 2.6f + Mathf.Sin(Time.time * 3f) * 0.6f;
            if (!beam) return;
            _beamBlock ??= new MaterialPropertyBlock();
            _beamBlock.SetColor(BaseColor, new Color(1f, 0.82f, 0.45f, 0.12f + Mathf.Sin(Time.time * 2f) * 0.05f));
            beam.SetPropertyBlock(_beamBlock);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireCube(arrivalCenter, arrivalSize);
        }
    }
}
