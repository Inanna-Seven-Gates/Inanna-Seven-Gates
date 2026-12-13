using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Inanna.Audio;
using Inanna.Player;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Espírito da orbe (P3). Aparece quando a sala de entrada é vencida e guia a Inanna pelas trilhas de luz até cada
    /// encontro. Os inimigos de cada encontro ficam escondidos até ela entrar na sala; então o espírito os invoca e
    /// fica rondando enquanto ela luta. Cada sala vencida carrega a orbe. No fim ele larga a orbe, a Inanna pega com E
    /// e entrega no altar da orbe, que desperta a raid do santuário. Como <see cref="ISwitch"/>, liga quando a orbe é
    /// colocada no altar (o <see cref="GateOffering"/> espera por isso).
    /// </summary>
    public class OrbBearer : MonoBehaviour, ISwitch
    {
        [Serializable]
        public class Stage
        {
            [Tooltip("Trilha que o espírito percorre até a sala (os filhos são os pontos).")]
            public LightTrail path;
            public CombatRoom room;
        }

        enum Phase { Hidden, Guiding, Dropped, Carried, Placed }

        [Tooltip("Quando esta sala é vencida, o espírito aparece.")]
        [SerializeField] CombatRoom entranceRoom;
        [SerializeField] Stage[] stages = Array.Empty<Stage>();
        [Tooltip("Altar onde a orbe é entregue (com E).")]
        [SerializeField] Transform altar;
        [SerializeField, Min(0.5f)] float altarRadius = 2.2f;
        [Tooltip("Raid que começa quando a orbe é entregue. Os inimigos dela ficam escondidos até lá.")]
        [SerializeField] CombatRoom raidRoom;
        [SerializeField] DialogueLine[] emptyAltarLines =
        {
            new("", "Um altar de pedra escura. No topo, uma concavidade vazia, do tamanho exato de uma orbe."),
            new("", "Algo luminoso deveria repousar aqui."),
        };
        [SerializeField] DialogueLine[] offerLines =
        {
            new("", "A orbe pulsa mais forte perto do altar, como se reconhecesse o lugar."),
        };
        [SerializeField] string raidText = "A orbe desperta os mortos do santuário!";
        [SerializeField] LayerMask enemyMask = 1 << 11;
        [SerializeField] ScreenMessage message;
        [SerializeField] string appearText = "Um espírito carrega uma orbe apagada. Siga-o.";
        [SerializeField] string dropText = "O espírito deixou a orbe. Leve-a ao pedestal do santuário.";

        [Header("Movimento")]
        [SerializeField] float speed = 5f;
        [SerializeField] float hoverHeight = 1.8f;
        [Tooltip("Se a Inanna ficar mais longe que isso, o espírito espera por ela.")]
        [SerializeField] float leadDistance = 7f;
        [SerializeField] float orbitRadius = 3.5f;
        [SerializeField] float pickupRadius = 2.2f;

        [Header("Visual")]
        [SerializeField] Color ghostColor = new(0.7f, 0.95f, 0.9f, 0.35f);
        [SerializeField] Color orbColor = new(0.45f, 1f, 0.6f, 1f);

        [Header("Sons")]
        [SerializeField] SoundEffect appearSound;
        [SerializeField] SoundEffect summonSound;
        [SerializeField] SoundEffect chargeSound;
        [SerializeField] SoundEffect pickupSound;
        [SerializeField] SoundEffect placeSound;

        public event Action<bool> StateChanged;
        public bool IsActivated { get; private set; }

        readonly Collider[] _buffer = new Collider[64];
        List<GameObject>[] _hidden;
        List<GameObject> _raidHidden;
        bool[] _summoned;
        Phase _phase = Phase.Hidden;
        int _charge;
        float _orbit;

        Transform _body, _orb;
        Material _bodyMat, _orbMat, _fxMat;
        Light _light;

        Transform _player;
        PlayerInputReader _input;
        GUIStyle _style;

        void Start()
        {
            BuildVisual();
            SetGhostAlpha(0f);
            _body.gameObject.SetActive(false);
            _orb.gameObject.SetActive(false);

            _hidden = new List<GameObject>[stages.Length];
            _summoned = new bool[stages.Length];
            for (int i = 0; i < stages.Length; i++)
            {
                _hidden[i] = HideEnemies(stages[i].room);
                int index = i;
                if (stages[i].room) stages[i].room.PlayerEntered += () => Summon(index);
            }
            _raidHidden = HideEnemies(raidRoom);
            StartCoroutine(Run());
        }

        List<GameObject> HideEnemies(CombatRoom room)
        {
            var list = new List<GameObject>();
            if (!room) return list;
            Bounds b = room.RoomBounds;
            int count = Physics.OverlapBoxNonAlloc(b.center, b.extents, _buffer, Quaternion.identity, enemyMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                var health = _buffer[i].GetComponentInParent<Inanna.Combat.Health>();
                if (!health || list.Contains(health.gameObject)) continue;
                list.Add(health.gameObject);
            }
            foreach (var go in list) go.SetActive(false);
            return list;
        }

        void Summon(int index)
        {
            if (_summoned[index]) return;
            _summoned[index] = true;
            Reveal(_hidden[index]);
        }

        void Reveal(List<GameObject> enemies)
        {
            foreach (var go in enemies)
            {
                if (!go) continue;
                go.SetActive(true);
                StartCoroutine(SummonBurst(go.transform.position));
            }
            if (enemies.Count > 0) summonSound?.Play(enemies[0].transform.position);
        }

        IEnumerator Run()
        {
            while (entranceRoom && !entranceRoom.IsCleared) yield return null;
            while (!FindPlayer()) yield return null;
            yield return new WaitForSeconds(1f);

            Vector3 start = stages.Length > 0 && stages[0].path && stages[0].path.transform.childCount > 0
                ? stages[0].path.transform.GetChild(0).position
                : _player.position;
            transform.position = start + Vector3.up * hoverHeight;
            _body.gameObject.SetActive(true);
            _orb.gameObject.SetActive(true);
            _phase = Phase.Guiding;
            UpdateOrbGlow();
            appearSound?.Play(transform.position);
            if (message) message.Show(appearText);
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                SetGhostAlpha(t);
                yield return null;
            }
            SetGhostAlpha(1f);

            for (int i = 0; i < stages.Length; i++)
            {
                Stage stage = stages[i];
                if (!stage.room) continue;
                if (!stage.room.IsCleared) yield return Lead(stage, i);
                while (!stage.room.IsCleared)
                {
                    Orbit();
                    yield return null;
                }
                _charge++;
                UpdateOrbGlow();
                chargeSound?.Play(transform.position);
                yield return new WaitForSeconds(0.6f);
            }

            yield return Drop();
        }

        IEnumerator Lead(Stage stage, int index)
        {
            var points = new List<Vector3>();
            if (stage.path)
                foreach (Transform point in stage.path.transform)
                    points.Add(point.position + Vector3.up * hoverHeight);
            Bounds room = stage.room.RoomBounds;
            points.Add(new Vector3(room.center.x, room.min.y + hoverHeight, room.center.z));

            foreach (Vector3 target in points)
            {
                while ((transform.position - target).sqrMagnitude > 0.04f)
                {
                    if (_summoned[index]) yield break;
                    if (Flat(_player.position - transform.position).magnitude <= leadDistance)
                        MoveTowards(target, speed);
                    else
                        Face(_player.position - transform.position);
                    yield return null;
                }
            }
            while (!_summoned[index])
            {
                Face(_player.position - transform.position);
                yield return null;
            }
        }

        void Orbit()
        {
            _orbit += speed / Mathf.Max(0.5f, orbitRadius) * 0.6f * Time.deltaTime;
            Vector3 target = _player.position + new Vector3(Mathf.Cos(_orbit), 0f, Mathf.Sin(_orbit)) * orbitRadius
                             + Vector3.up * (hoverHeight + 0.6f);
            Vector3 before = transform.position;
            transform.position = Vector3.Lerp(before, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
            Face(transform.position - before);
        }

        IEnumerator Drop()
        {
            Stage last = stages.Length > 0 ? stages[^1] : null;
            Vector3 spot = transform.position;
            if (last != null && last.room)
            {
                Bounds room = last.room.RoomBounds;
                spot = new Vector3(room.center.x, room.min.y + hoverHeight, room.center.z);
                while ((transform.position - spot).sqrMagnitude > 0.04f)
                {
                    MoveTowards(spot, speed);
                    yield return null;
                }
            }

            _orb.SetParent(null, true);
            Vector3 ground = spot - Vector3.up * (hoverHeight - 1f);
            for (float t = 0f; t < 1f; t += Time.deltaTime * 1.5f)
            {
                _orb.position = Vector3.Lerp(_orb.position, ground, t);
                SetGhostAlpha(1f - t);
                yield return null;
            }
            _body.gameObject.SetActive(false);
            _phase = Phase.Dropped;
            if (message) message.Show(dropText);
        }

        void Update()
        {
            if (_phase == Phase.Hidden) return;
            float bob = Mathf.Sin(Time.time * 2.2f) * 0.12f;
            if (_body) _body.localPosition = new Vector3(0f, bob, 0f);

            switch (_phase)
            {
                case Phase.Dropped:
                    _orb.position += Vector3.up * (bob - _lastBob);
                    if (FindPlayer() && InPickupRange() && _input && _input.InteractPressed
                        && !PauseState.ChangedThisFrame && !DialogueBox.IsOpen)
                    {
                        _phase = Phase.Carried;
                        pickupSound?.Play(_orb.position);
                    }
                    break;
                case Phase.Carried:
                    if (!FindPlayer()) break;
                    Vector3 carry = _player.position + _player.right * 0.7f + Vector3.up * (1.9f + bob);
                    _orb.position = Vector3.Lerp(_orb.position, carry, 1f - Mathf.Exp(-8f * Time.deltaTime));
                    break;
                case Phase.Placed:
                    Vector3 top = altar.position + Vector3.up * (1.6f + bob);
                    _orb.position = Vector3.Lerp(_orb.position, top, 1f - Mathf.Exp(-5f * Time.deltaTime));
                    break;
            }
            _lastBob = bob;

            if (_phase != Phase.Placed && NearAltar() && _input && _input.InteractPressed
                && !PauseState.ChangedThisFrame && !DialogueBox.IsOpen)
            {
                if (_phase == Phase.Carried)
                    DialogueBox.Show(offerLines, new[] { "Colocar a orbe", "Ainda não" }, OnOfferChoice);
                else
                    DialogueBox.Show(emptyAltarLines, null, null);
            }
        }

        void OnOfferChoice(int choice)
        {
            if (choice != 0 || _phase != Phase.Carried) return;
            _phase = Phase.Placed;
            placeSound?.Play(altar.position);
            SetActivatedImmediate(true);
            StartCoroutine(AwakenRaid());
        }

        IEnumerator AwakenRaid()
        {
            yield return new WaitForSeconds(0.8f);
            if (message) message.Show(raidText);
            Reveal(_raidHidden);
            if (raidRoom) raidRoom.BeginEncounter();
        }

        bool NearAltar()
        {
            if (!altar || !FindPlayer()) return false;
            Vector3 offset = _player.position - altar.position;
            return Mathf.Abs(offset.y) <= 2.5f && Flat(offset).magnitude <= altarRadius;
        }

        float _lastBob;

        bool InPickupRange() => _player && Flat(_player.position - _orb.position).magnitude <= pickupRadius
                                         && Mathf.Abs(_player.position.y - _orb.position.y) < 3f;

        void OnGUI()
        {
            if (PauseState.IsPaused || DialogueBox.IsOpen) return;
            if (_phase == Phase.Dropped && InPickupRange()) Prompt(_orb.position + Vector3.up * 0.8f, "E  —  Pegar a orbe");
            else if (_phase != Phase.Placed && NearAltar()) Prompt(altar.position + Vector3.up * 2.4f, "E  —  Altar da orbe");
        }

        void Prompt(Vector3 world, string text)
        {
            Camera cam = Camera.main;
            if (!cam) return;
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f) return;

            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(Screen.height * 0.022f)
            };
            var rect = new Rect(screen.x - 220f, Screen.height - screen.y - 18f, 440f, 36f);
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, _style);
            _style.normal.textColor = new Color(0.75f, 1f, 0.8f, 1f);
            GUI.Label(rect, text, _style);
        }

        public void SetActivatedImmediate(bool activated)
        {
            if (IsActivated == activated) return;
            IsActivated = activated;
            StateChanged?.Invoke(activated);
        }

        void MoveTowards(Vector3 target, float moveSpeed)
        {
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, target, moveSpeed * Time.deltaTime);
            Face(transform.position - before);
        }

        void Face(Vector3 direction)
        {
            direction = Flat(direction);
            if (direction.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction),
                1f - Mathf.Exp(-6f * Time.deltaTime));
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        bool FindPlayer()
        {
            if (_player) return true;
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (!found) return false;
            _player = found.transform;
            _input = found.GetComponent<PlayerInputReader>();
            return true;
        }

        void UpdateOrbGlow()
        {
            float fill = stages.Length > 0 ? (float)_charge / stages.Length : 1f;
            _orb.localScale = Vector3.one * Mathf.Lerp(0.22f, 0.42f, fill);
            _orbMat.color = Color.Lerp(new Color(0.35f, 0.45f, 0.4f, 0.9f), orbColor, 0.25f + fill * 0.75f);
            _light.intensity = Mathf.Lerp(0.6f, 3.5f, fill);
            _light.range = Mathf.Lerp(3f, 8f, fill);
        }

        void SetGhostAlpha(float alpha)
        {
            Color c = ghostColor;
            c.a *= Mathf.Clamp01(alpha);
            _bodyMat.color = c;
        }

        // Placeholder de greybox: corpo translúcido, a orbe na frente e a luz dela.
        void BuildVisual()
        {
            Shader shader = Shader.Find("Sprites/Default");
            _bodyMat = new Material(shader);
            _orbMat = new Material(shader);
            _fxMat = new Material(shader);

            _body = Primitive(PrimitiveType.Capsule, transform, Vector3.zero, new Vector3(0.6f, 0.7f, 0.6f), _bodyMat).transform;
            Primitive(PrimitiveType.Sphere, _body, new Vector3(0f, 1.15f, 0f), Vector3.one * 0.75f, _bodyMat);

            _orb = Primitive(PrimitiveType.Sphere, transform, new Vector3(0f, 0.15f, 0.55f), Vector3.one * 0.22f, _orbMat).transform;
            _orb.name = "Orbe";
            var lightGo = new GameObject("Luz");
            lightGo.transform.SetParent(_orb, false);
            _light = lightGo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = orbColor;
            _light.shadows = LightShadows.None;
        }

        static GameObject Primitive(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        IEnumerator SummonBurst(Vector3 position)
        {
            GameObject burst = Primitive(PrimitiveType.Sphere, null, position + Vector3.up, Vector3.zero, null);
            var mat = new Material(_fxMat);
            burst.GetComponent<Renderer>().sharedMaterial = mat;
            for (float t = 0f; t < 1f; t += Time.deltaTime * 2.5f)
            {
                burst.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 2.4f, t);
                Color c = orbColor;
                c.a = (1f - t) * 0.6f;
                mat.color = c;
                yield return null;
            }
            Destroy(burst);
            Destroy(mat);
        }

        void OnDestroy()
        {
            if (_bodyMat) Destroy(_bodyMat);
            if (_orbMat) Destroy(_orbMat);
            if (_fxMat) Destroy(_fxMat);
            if (_orb && _orb.parent != transform) Destroy(_orb.gameObject);
        }
    }
}
