using UnityEngine;
using Inanna.Combat;
using Inanna.Player;

namespace Inanna.Levels
{
    /// <summary>Baú que entrega um Resto de Água da Vida. Abre com a tecla de interação (C) quando Inanna está perto.</summary>
    public class Chest : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] float interactRadius = 2f;
        [SerializeField] Color openedColor = new(0.25f, 0.22f, 0.2f, 1f);
        [SerializeField] Color remnantFxColor = new(0.45f, 1f, 0.8f, 1f);
        [SerializeField] string openPrompt = "C  —  Abrir baú";
        [SerializeField] string fullPrompt = "Restos de Água cheios";

        public bool Opened { get; private set; }

        Transform _player;
        PlayerInputReader _input;
        PotionInventory _inventory;
        Health _health;
        Collider _collider;
        bool _inRange;
        GUIStyle _style;

        void Awake() => _collider = GetComponentInChildren<Collider>();

        void Update()
        {
            if (Opened || !FindPlayer()) { _inRange = false; return; }

            Vector3 closest = _collider ? _collider.ClosestPoint(_player.position) : transform.position;
            Vector3 offset = closest - _player.position;
            _inRange = Mathf.Abs(offset.y) <= 1.5f && new Vector2(offset.x, offset.z).magnitude <= interactRadius
                       && !(_health && _health.IsDead);

            if (_inRange && _input && _input.InteractPressed) Open();
        }

        void Open()
        {
            if (!_inventory || !_inventory.AddRemnant()) return;
            Opened = true;
            _inRange = false;
            SpectralRemnantFx.Spawn(transform.position + Vector3.up, _inventory.transform, remnantFxColor);

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", openedColor);
            block.SetColor("_Color", openedColor);
            foreach (Renderer visual in GetComponentsInChildren<Renderer>())
                visual.SetPropertyBlock(block);
        }

        bool FindPlayer()
        {
            if (_player) return true;
            GameObject found = GameObject.FindGameObjectWithTag("Player");
            if (!found) return false;
            _player = found.transform;
            _input = found.GetComponent<PlayerInputReader>();
            _inventory = found.GetComponent<PotionInventory>();
            _health = found.GetComponent<Health>();
            return true;
        }

        void OnGUI()
        {
            if (!_inRange || PauseState.IsPaused) return;
            Camera cam = Camera.main;
            if (!cam) return;
            Vector3 screen = cam.WorldToScreenPoint(transform.position + Vector3.up * 1.6f);
            if (screen.z <= 0f) return;

            _style ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(Screen.height * 0.022f)
            };
            string text = _inventory && !_inventory.CanAddRemnant ? fullPrompt : openPrompt;
            var rect = new Rect(screen.x - 160f, Screen.height - screen.y - 18f, 320f, 36f);
            _style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, _style);
            _style.normal.textColor = new Color(1f, 0.9f, 0.6f, 1f);
            GUI.Label(rect, text, _style);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.45f, 1f, 0.8f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}
