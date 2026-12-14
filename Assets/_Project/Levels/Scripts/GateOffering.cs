using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Inanna.CameraSystem;
using Inanna.Combat;
using Inanna.Player;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Pedestal ao lado de um dos sete portões. Com a tecla de interação (E) abre o diálogo da entrega do me;
    /// ao aceitar, o me é perdido, o portão desce e a <see cref="LevelExit"/> passa a deixar a Inanna seguir.
    /// Fica travado enquanto houver inimigos vivos por perto (chefes e raids).
    /// </summary>
    public class GateOffering : MonoBehaviour
    {
        [SerializeField, Range(1, 7)] int gateNumber = 1;
        [Tooltip("Portão físico que bloqueia a passagem até a entrega (desce para dentro do chão).")]
        [SerializeField] Transform gate;
        [SerializeField] LevelExit exit;
        [SerializeField, Min(0.5f)] float interactRadius = 2.4f;
        [Tooltip("Inimigos vivos dentro deste raio travam o pedestal.")]
        [SerializeField] float guardRadius = 18f;
        [SerializeField] LayerMask enemyMask = 1 << 11;
        [SerializeField] float gateSinkDuration = 1.6f;
        [SerializeField] Color glowColor = new(1f, 0.82f, 0.45f, 1f);
        [Tooltip("Interruptores (ISwitch) que precisam estar ligados para o pedestal aceitar a entrega (ex.: a orbe da P3).")]
        [SerializeField] MonoBehaviour[] requiredSwitches = System.Array.Empty<MonoBehaviour>();
        [SerializeField] string lockedText = "O pedestal não responde. Falta algo no santuário.";
        [Tooltip("Falas próprias. Vazio usa o texto padrão do portão.")]
        [SerializeField] DialogueLine[] customLines;

        static readonly string[] MeNames = { "a Coroa", "o Colar", "o Anel", "o Peitoral", "o Bracelete", "o Cetro", "o Manto" };

        Transform _player;
        PlayerInputReader _input;
        PlayerProgress _progress;
        Health _playerHealth;
        bool _inRange;
        bool _guarded;
        bool _locked;
        bool _offered;
        float _nextGuardCheck;
        GUIStyle _style;
        Transform _offeringVisual;
        Light _light;
        readonly Collider[] _buffer = new Collider[32];

        DivineMe Me => (DivineMe)(1 << (gateNumber - 1));

        void Start()
        {
            BuildPlaceholder();
            if (!PlayerSession.HasMe(Me)) OpenImmediately();
        }

        void Update()
        {
            if (_offered || !FindPlayer())
            {
                _inRange = false;
                return;
            }

            Vector3 offset = _player.position - transform.position;
            _inRange = Mathf.Abs(offset.y) <= 2f && new Vector2(offset.x, offset.z).magnitude <= interactRadius && !_playerHealth.IsDead;
            if (Time.time >= _nextGuardCheck)
            {
                _nextGuardCheck = Time.time + 0.3f;
                _locked = !SwitchesReady();
                _guarded = !_locked && EnemiesNearby();
            }
            if (_offeringVisual) _offeringVisual.Rotate(0f, 40f * Time.deltaTime, 0f, Space.World);

            if (_inRange && !_guarded && !_locked && _input && _input.InteractPressed && !PauseState.ChangedThisFrame && !DialogueBox.IsOpen)
                DialogueBox.Show(BuildLines(), new[] { $"Deixar {MeNames[gateNumber - 1]}", "Ainda não" }, OnChoice);
        }

        bool SwitchesReady()
        {
            foreach (MonoBehaviour item in requiredSwitches)
                if (item is ISwitch sw && !sw.IsActivated) return false;
            return true;
        }

        bool EnemiesNearby()
        {
            int count = Physics.OverlapSphereNonAlloc(transform.position, guardRadius, _buffer, enemyMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Health health = _buffer[i].GetComponentInParent<Health>();
                if (health && !health.IsDead && health.GetComponent<GidimAIBase>()) return true;
            }
            return false;
        }

        void OnChoice(int choice)
        {
            if (choice != 0) return;
            _offered = true;
            if (_progress) _progress.LoseMeAtGate(gateNumber);
            else PlayerSession.LoseMe(Me);
            StartCoroutine(OfferingCutscene());
        }

        IEnumerator OfferingCutscene()
        {
            CutsceneDirector.Begin();
            yield return CutsceneDirector.CameraTo(transform.position, 0.9f, 0.6f);
            SpectralRemnantFx.Spawn(_player.position + Vector3.up, transform, glowColor);
            yield return new WaitForSeconds(0.9f);
            if (_offeringVisual) _offeringVisual.gameObject.SetActive(true);
            if (_light) _light.intensity = 3f;
            yield return new WaitForSeconds(0.9f);
            if (gate)
            {
                yield return CutsceneDirector.CameraTo(gate.position, 1f, 0.85f);
                yield return OpenGate();
                yield return new WaitForSeconds(0.6f);
            }
            yield return CutsceneDirector.CameraBack(0.9f);
            CutsceneDirector.End();
            if (exit) exit.OpenPassage();
        }

        IEnumerator OpenGate()
        {
            Camera cam = Camera.main;
            IsometricCameraFollow follow = cam ? cam.GetComponent<IsometricCameraFollow>() : null;
            if (gate)
            {
                Vector3 start = gate.position;
                Vector3 end = start + Vector3.down * (gate.lossyScale.y + 0.3f);
                for (float t = 0f; t < gateSinkDuration; t += Time.deltaTime)
                {
                    gate.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / gateSinkDuration));
                    if (follow) follow.Shake(0.05f, 0.1f);
                    yield return null;
                }
                SetGateOpen();
            }
        }

        void OpenImmediately()
        {
            _offered = true;
            if (_offeringVisual) _offeringVisual.gameObject.SetActive(true);
            if (_light) _light.intensity = 3f;
            SetGateOpen();
            if (exit) exit.OpenPassage();
        }

        void SetGateOpen()
        {
            if (!gate) return;
            foreach (Collider c in gate.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (Renderer r in gate.GetComponentsInChildren<Renderer>()) r.enabled = false;
        }

        List<DialogueLine> BuildLines()
        {
            if (customLines != null && customLines.Length > 0) return new List<DialogueLine>(customLines);
            const string neti = "Neti";
            const string inanna = "Inanna";
            return gateNumber switch
            {
                1 => new List<DialogueLine>
                {
                    new("", "Uma pedra fria diante do primeiro portão. Na sua face, o contorno gasto de uma coroa."),
                    new(neti, "Para que o primeiro portão se abra, deixa aqui a coroa da planície."),
                    new(inanna, "Ela pesou em minha fronte desde que Uruk me chamou de rainha."),
                    new(neti, "Aqui embaixo ninguém reina. O vigor que ela te emprestava ficará com a pedra."),
                },
                2 => new List<DialogueLine>
                {
                    new("", "O segundo altar está úmido, como se ainda guardasse a água dos templos."),
                    new(neti, "As contas de lápis-lazúli. Tira-as do pescoço."),
                    new(inanna, "Elas lavam as feridas antes que o corpo as perceba."),
                    new(neti, "Então que as feridas, daqui em diante, fiquem contigo."),
                },
                3 => new List<DialogueLine>
                {
                    new("", "No terceiro altar há um sulco circular, do tamanho exato de um anel."),
                    new(neti, "O anel sagrado. Os mortos sem rosto já se curvaram demais diante dele."),
                    new(inanna, "Com ele, até o silêncio me obedecia."),
                    new(neti, "Do outro lado deste portão, o silêncio não obedece a ninguém."),
                },
                4 => new List<DialogueLine>
                {
                    new("", "O quarto portão exala o frio do fundo da terra. O altar parece esperar algo pesado."),
                    new(neti, "A pedra azul que guarda o teu peito."),
                    new(inanna, "É o último muro entre mim e a lâmina."),
                    new(neti, "Muros não atravessam portões. Os golpes encontrarão o teu coração mais depressa."),
                },
                5 => new List<DialogueLine>
                {
                    new("", "Marcas de dedos cobrem o quinto altar, como se muitos tivessem hesitado aqui."),
                    new(neti, "O bracelete da Senhora das Batalhas."),
                    new(inanna, "Meu braço ainda lembra a guerra."),
                    new(neti, "Lembrará. Mas a lembrança não pesa tanto quanto o ouro."),
                },
                6 => new List<DialogueLine>
                {
                    new("", "Neti aguarda junto ao sexto altar, as mãos já estendidas."),
                    new(neti, "O cetro de medir. Não há mais nada a medir para onde vais."),
                    new(inanna, "Com ele medi tributos, fronteiras e destinos."),
                    new(neti, "Agora outros medirão o teu."),
                },
                _ => new List<DialogueLine>
                {
                    new("", "O último altar. Além dele, a escada sobe para o trono de Ereshkigal."),
                    new(neti, "O manto real. É a última coisa que te cobre."),
                    new(inanna, "Sem ele, todos os olhos do Arali me encontrarão."),
                    new(neti, "Assim é a lei. Nua e curvada se entra diante da rainha dos mortos."),
                },
            };
        }

        bool FindPlayer()
        {
            if (_player) return true;
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (!found) return false;
            _player = found.transform;
            _input = found.GetComponent<PlayerInputReader>();
            _progress = found.GetComponent<PlayerProgress>();
            _playerHealth = found.GetComponent<Health>();
            return _playerHealth;
        }

        /// <summary>Placeholder de greybox: coluna, tampo e a joia que aparece depois da entrega.</summary>
        void BuildPlaceholder()
        {
            if (GetComponentInChildren<Renderer>()) return;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material stone = new(shader) { color = new Color(0.42f, 0.38f, 0.33f) };
            Material gem = new(shader) { color = glowColor };
            gem.EnableKeyword("_EMISSION");
            gem.SetColor("_EmissionColor", glowColor * 2.5f);

            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.15f, 0f), new Vector3(1.1f, 0.15f, 1.1f), stone, true);
            Part(PrimitiveType.Cylinder, new Vector3(0f, 0.65f, 0f), new Vector3(0.55f, 0.4f, 0.55f), stone, false);
            Part(PrimitiveType.Cube, new Vector3(0f, 1.1f, 0f), new Vector3(0.95f, 0.12f, 0.95f), stone, false);
            _offeringVisual = Part(PrimitiveType.Cube, new Vector3(0f, 1.5f, 0f), new Vector3(0.3f, 0.3f, 0.3f), gem, false);
            _offeringVisual.localRotation = Quaternion.Euler(45f, 0f, 45f);
            _offeringVisual.gameObject.SetActive(false);

            var lightObject = new GameObject("Brilho");
            lightObject.transform.SetParent(transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            _light = lightObject.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = glowColor;
            _light.range = 4f;
            _light.intensity = 0.8f;
        }

        Transform Part(PrimitiveType type, Vector3 position, Vector3 scale, Material material, bool keepCollider)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.transform.SetParent(transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            Collider c = part.GetComponent<Collider>();
            if (!keepCollider) Destroy(c);
            return part.transform;
        }

        void OnGUI()
        {
            if (!_inRange || PauseState.IsPaused || DialogueBox.IsOpen) return;
            Camera cam = Camera.main;
            if (!cam) return;
            Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 2.1f);
            if (screen.z <= 0f) return;

            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(Screen.height * 0.022f)
            };
            string text = _locked ? lockedText : _guarded ? "Os mortos ainda vigiam este portão" : $"E  —  Deixar {MeNames[gateNumber - 1]}";
            var rect = new Rect(screen.x - 220f, Screen.height - screen.y - 18f, 440f, 36f);
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, _style);
            _style.normal.textColor = _guarded || _locked ? new Color(0.75f, 0.75f, 0.8f, 1f) : new Color(1f, 0.9f, 0.6f, 1f);
            GUI.Label(rect, text, _style);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = glowColor;
            Gizmos.DrawWireSphere(transform.position, interactRadius);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, guardRadius);
        }
    }
}
