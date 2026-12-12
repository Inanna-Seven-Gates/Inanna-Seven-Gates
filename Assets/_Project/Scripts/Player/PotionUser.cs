using System;
using UnityEngine;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>
    /// Usar poções.
    ///  - Tecla 2 (SelectPotionPressed): alterna entre frasco e resto.
    ///  - Tecla R (UsePotionPressed): bebe o item selecionado.
    ///
    /// Beber:
    ///  - Dura 'drinkDuration' (1s). A Inanna anda a 50% da velocidade e NÃO pode atacar, arremessar nem dar dash.
    ///  - A cura entra ao FIM do tempo e só aí o item é gasto.
    ///  - Se ela levar dano antes do fim, cancela e o item NÃO é gasto.
    ///  - Sem animação por enquanto: aparece o texto "bebendo..." sobre a Inanna.
    /// </summary>
    [DefaultExecutionOrder(-8)]
    public class PotionUser : MonoBehaviour
    {
        [Header("Referências (auto-preenchidas se vazias)")]
        [SerializeField] PlayerInputReader input;
        [SerializeField] PlayerMotor motor;
        [SerializeField] Health health;
        [SerializeField] PotionInventory inventory;
        [SerializeField] PlayerMelee melee;
        [SerializeField] GiharThrow thrower;
        [SerializeField] PlayerDash dash;

        [Header("Beber")]
        [SerializeField] float drinkDuration = 1f;
        [Range(0f, 1f)] [SerializeField] float moveSpeedWhileDrinking = 0.5f;
        [Tooltip("Se desligado, não deixa beber com a vida cheia (evita desperdício).")]
        [SerializeField] bool allowAtFullHealth = false;

        [Header("Texto sobre a Inanna (provisório, até ter animação)")]
        [SerializeField] string drinkLabel = "bebendo...";
        [SerializeField] float labelHeight = 2.6f;
        [SerializeField] int labelFontSize = 22;

        public bool IsDrinking { get; private set; }
        /// <summary>0 a 1 enquanto bebe (para uma futura barra/animação).</summary>
        public float DrinkProgress => IsDrinking ? Mathf.Clamp01(1f - (_end - Time.time) / drinkDuration) : 0f;
        public PotionType Drinking => IsDrinking ? _type : PotionType.None;

        public event Action<PotionType> DrinkStarted;
        public event Action<PotionType> DrinkCompleted;
        public event Action<PotionType> DrinkCancelled;

        PotionType _type;
        float _end;
        Camera _cam;
        GUIStyle _style, _shadow;

        void Awake()
        {
            if (!input) input = GetComponent<PlayerInputReader>();
            if (!motor) motor = GetComponent<PlayerMotor>();
            if (!health) health = GetComponent<Health>();
            if (!inventory) inventory = GetComponent<PotionInventory>();
            if (!melee) melee = GetComponent<PlayerMelee>();
            if (!thrower) thrower = GetComponent<GiharThrow>();
            if (!dash) dash = GetComponent<PlayerDash>();
            _cam = Camera.main;
        }

        void OnEnable()
        {
            if (health)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
        }

        void OnDisable()
        {
            if (health)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
            CancelDrink();
        }

        void Update()
        {
            if (health && health.IsDead) return;

            if (IsDrinking)
            {
                if (Time.time >= _end) CompleteDrink();
                return;
            }

            if (input.SelectPotionPressed) inventory.CycleSelection();
            if (input.UsePotionPressed) TryBeginDrink();
        }

        // ---------------- Beber ----------------
        void TryBeginDrink()
        {
            PotionType type = inventory.Selected;
            if (type == PotionType.None || inventory.Count(type) <= 0) return;

            if (melee && melee.IsAttacking) return;
            if (thrower && thrower.IsAiming) return;
            if (dash && dash.IsDashing) return;
            if (!allowAtFullHealth && health && health.Current >= health.Max) return;

            _type = type;
            _end = Time.time + drinkDuration;
            IsDrinking = true;
            motor.SpeedMultiplier = moveSpeedWhileDrinking;
            DrinkStarted?.Invoke(_type);
        }

        void CompleteDrink()
        {
            PotionType type = _type;
            IsDrinking = false;
            motor.SpeedMultiplier = 1f;

            if (inventory.TryConsume(type))
                health.Heal(inventory.HealAmount(type));

            DrinkCompleted?.Invoke(type);
        }

        /// <summary>Interrompe a bebida sem gastar o item.</summary>
        public void CancelDrink()
        {
            if (!IsDrinking) return;
            IsDrinking = false;
            if (motor) motor.SpeedMultiplier = 1f;
            DrinkCancelled?.Invoke(_type);
        }

        void OnDamaged(DamageInfo info) => CancelDrink();

        void OnDied()
        {
            CancelDrink();
            enabled = false;
        }

        // ---------------- Texto provisório ----------------
        void OnGUI()
        {
            if (!IsDrinking) return;
            if (!_cam) _cam = Camera.main;
            if (!_cam) return;

            Vector3 sp = _cam.WorldToScreenPoint(transform.position + Vector3.up * labelHeight);
            if (sp.z <= 0f) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                    fontSize = labelFontSize
                };
                _style.normal.textColor = Color.white;

                _shadow = new GUIStyle(_style);
                _shadow.normal.textColor = Color.black;
            }

            var rect = new Rect(sp.x - 120f, Screen.height - sp.y - 16f, 240f, 32f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), drinkLabel, _shadow);
            GUI.Label(rect, drinkLabel, _style);
        }
    }
}
