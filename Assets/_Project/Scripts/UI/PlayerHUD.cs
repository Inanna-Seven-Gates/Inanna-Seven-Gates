using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Inanna.Combat;
using Inanna.Player;

namespace Inanna.UI
{
    /// <summary>
    /// HUD da Inanna: orbe de vida e quatro espaços (1 arma, 2 poção/R, Q Manto, botão direito ação da arma).
    /// Espaços em recarga ficam cinza e se enchem até ficarem prontos. A tecla I abre o inventário.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class PlayerHUD : MonoBehaviour
    {
        [SerializeField] PlayerInputReader input;
        [SerializeField] PlayerMelee melee;
        [SerializeField] PlayerProgress progress;
        [SerializeField] PotionInventory inventory;
        [SerializeField] GiharThrow thrower;

        [Header("Layout")]
        [SerializeField] float orbSize = 200f;
        [SerializeField] float slotSize = 104f;
        [SerializeField] float slotGap = 14f;
        [SerializeField] float screenMargin = 28f;

        [Header("Cores")]
        [SerializeField] Color healthColor = new(0.78f, 0.06f, 0.08f, 1f);
        [SerializeField] Color healthTrailColor = new(1f, 0.82f, 0.7f, 0.6f);
        [SerializeField] Color orbBackColor = new(0.09f, 0.02f, 0.025f, 0.92f);

        const float TrailDelay = 0.35f;
        const float TrailSpeed = 0.7f;

        static readonly string[] MeNames = { "Coroa", "Colar", "Anel", "Peitoral de Lápis-Lazúli", "Bracelete", "Cetro de Medição", "Manto" };
        static readonly string[] MeDescriptions =
        {
            "Diadema dourado da Rainha de Uruk, símbolo de soberania diante dos mortais.",
            "Contas de lápis-lazúli banhadas nas águas puras dos templos, que afastam a mácula da morte.",
            "Aro sagrado que, unido ao Cetro, dobra até mesmo os mortos sem rosto ao silêncio.",
            "Talhado em pedra azul profunda para resguardar o coração da deusa.",
            "Forjado para o pulso da Senhora das Batalhas, onde amor e fúria compartilham o mesmo compasso.",
            "Vara de medir sagrada dos reis de Uruk, forjada para pesar tributos, fronteiras e destinos.",
            "Véu cerimonial que envolve a essência de uma imortal, ocultando seus passos dos olhos comuns."
        };
        static readonly DivineMe[] MeValues =
        {
            DivineMe.Crown, DivineMe.Necklace, DivineMe.Ring, DivineMe.Breastplate,
            DivineMe.Bracelet, DivineMe.Scepter, DivineMe.Mantle
        };

        class Slot
        {
            public Image Background;
            public Outline Border;
            public Image Recharge;
            public TextMeshProUGUI Key;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Detail;
            public TextMeshProUGUI Timer;
        }

        enum SlotState { Ready, Active, Cooldown, Unavailable }

        Health _health;
        PotionUser _potionUser;
        GiharLoadout _loadout;
        Canvas _canvas;
        Image _orbFill;
        Image _orbTrail;
        TextMeshProUGUI _orbText;
        float _healthTarget = 1f;
        float _trailTimer;
        Slot _weaponSlot, _potionSlot, _mantleSlot, _actionSlot;

        GameObject _inventoryPanel;
        TextMeshProUGUI _flaskCount, _remnantCount;
        readonly TextMeshProUGUI[] _meStatuses = new TextMeshProUGUI[7];
        readonly Image[] _meRows = new Image[7];

        public bool InventoryOpen { get; private set; }

        void Awake()
        {
            if (!input) input = GetComponent<PlayerInputReader>();
            if (!melee) melee = GetComponent<PlayerMelee>();
            if (!progress) progress = GetComponent<PlayerProgress>();
            if (!inventory) inventory = GetComponent<PotionInventory>();
            if (!thrower) thrower = GetComponent<GiharThrow>();
            _health = GetComponent<Health>();
            _potionUser = GetComponent<PotionUser>();
            _loadout = GetComponent<GiharLoadout>();

            _canvas = UIFactory.CreateCanvas("PlayerHUD", -1);
            BuildOrb(_canvas.transform);
            BuildSlots(_canvas.transform);
            BuildInventory(_canvas.transform);
        }

        void OnEnable()
        {
            if (_health) _health.Changed += OnHealthChanged;
        }

        void Start()
        {
            foreach (HealthBarUI bar in FindObjectsByType<HealthBarUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                bar.gameObject.SetActive(false);
            if (_health) OnHealthChanged(_health.Current, _health.Max);
            if (_orbTrail) _orbTrail.fillAmount = _healthTarget;
        }

        void OnDisable()
        {
            if (_health) _health.Changed -= OnHealthChanged;
            if (InventoryOpen) SetInventory(false);
        }

        void OnDestroy()
        {
            if (_canvas) Destroy(_canvas.gameObject);
        }

        void Update()
        {
            HandleInventoryInput();
            UpdateOrbTrail();
            UpdateSlots();
            if (InventoryOpen) UpdateInventory();
        }

        void HandleInventoryInput()
        {
            bool dead = _health && _health.IsDead;
            bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            if (InventoryOpen)
            {
                if (dead || escape || (input && input.InventoryPressed)) SetInventory(false);
                return;
            }
            if (!dead && input && input.InventoryPressed && !PauseState.IsPaused && !PauseState.ChangedThisFrame)
                SetInventory(true);
        }

        void SetInventory(bool open)
        {
            InventoryOpen = open;
            if (_inventoryPanel) _inventoryPanel.SetActive(open);
            if (open)
            {
                if (thrower) thrower.CancelAim();
                UpdateInventory();
                PauseState.Pause(this);
            }
            else PauseState.Resume(this);
        }

        // ---------------- Vida ----------------
        void BuildOrb(Transform parent)
        {
            RectTransform orb = UIFactory.Rect("HealthOrb", parent, Vector2.zero, Vector2.zero,
                new Vector2(screenMargin, screenMargin), new Vector2(orbSize, orbSize));
            UIFactory.Image(UIFactory.Stretch("Back", orb), orbBackColor, UIFactory.Circle);
            _orbTrail = UIFactory.FilledImage(UIFactory.Stretch("Trail", orb, 6f), healthTrailColor, UIFactory.Circle,
                Image.FillMethod.Vertical, (int)Image.OriginVertical.Bottom);
            _orbFill = UIFactory.FilledImage(UIFactory.Stretch("Fill", orb, 6f), healthColor, UIFactory.Circle,
                Image.FillMethod.Vertical, (int)Image.OriginVertical.Bottom);
            RectTransform shine = UIFactory.Rect("Shine", orb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-orbSize * 0.16f, orbSize * 0.2f), new Vector2(orbSize * 0.3f, orbSize * 0.2f));
            UIFactory.Image(shine, new Color(1f, 1f, 1f, 0.12f), UIFactory.Circle);
            UIFactory.Image(UIFactory.Stretch("Ring", orb), UIFactory.Gold, UIFactory.Ring(0.06f));
            _orbText = UIFactory.Text(UIFactory.Stretch("Value", orb), "", 32f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
        }

        void OnHealthChanged(float current, float max)
        {
            _healthTarget = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (_orbFill) _orbFill.fillAmount = _healthTarget;
            if (_orbTrail && _orbTrail.fillAmount > _healthTarget) _trailTimer = TrailDelay;
            if (_orbText) _orbText.text = $"{Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }

        void UpdateOrbTrail()
        {
            if (!_orbTrail) return;
            if (_orbTrail.fillAmount <= _healthTarget)
            {
                _orbTrail.fillAmount = _healthTarget;
                return;
            }
            if (_trailTimer > 0f) _trailTimer -= Time.unscaledDeltaTime;
            else _orbTrail.fillAmount = Mathf.MoveTowards(_orbTrail.fillAmount, _healthTarget, TrailSpeed * Time.unscaledDeltaTime);
        }

        // ---------------- Espaços ----------------
        void BuildSlots(Transform parent)
        {
            float width = slotSize * 4f + slotGap * 3f;
            RectTransform bar = UIFactory.Rect("Slots", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, screenMargin), new Vector2(width, slotSize));
            _weaponSlot = BuildSlot(bar, 0, "1");
            _potionSlot = BuildSlot(bar, 1, "2");
            _mantleSlot = BuildSlot(bar, 2, "Q");
            _actionSlot = BuildSlot(bar, 3, "RMB");
        }

        Slot BuildSlot(RectTransform parent, int index, string key)
        {
            RectTransform tile = UIFactory.Rect("Slot_" + key, parent, Vector2.zero, Vector2.zero,
                new Vector2(index * (slotSize + slotGap), 0f), new Vector2(slotSize, slotSize));
            var slot = new Slot { Background = UIFactory.Image(tile, UIFactory.Panel) };
            slot.Border = tile.gameObject.AddComponent<Outline>();
            slot.Border.effectDistance = new Vector2(2f, -2f);
            slot.Recharge = UIFactory.FilledImage(UIFactory.Stretch("Recharge", tile, 3f), new Color(0.55f, 0.55f, 0.6f, 0.35f),
                UIFactory.WhiteSprite, Image.FillMethod.Vertical, (int)Image.OriginVertical.Bottom);
            slot.Key = UIFactory.Text(UIFactory.Rect("Key", tile, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(8f, -4f), new Vector2(slotSize - 16f, 24f)), key, 18f, UIFactory.Gold,
                TextAlignmentOptions.TopLeft, FontStyles.Bold);
            slot.Name = UIFactory.Text(UIFactory.Rect("Name", tile, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 2f), new Vector2(slotSize - 8f, 30f)), "", 20f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            slot.Detail = UIFactory.Text(UIFactory.Rect("Detail", tile, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(slotSize - 10f, 24f)), "", 16f, UIFactory.MutedText,
                TextAlignmentOptions.Bottom);
            slot.Timer = UIFactory.Text(UIFactory.Stretch("Timer", tile), "", 34f, Color.white,
                TextAlignmentOptions.Center, FontStyles.Bold);
            return slot;
        }

        void UpdateSlots()
        {
            if (!melee || !progress || !inventory) return;

            bool hasScepter = progress.HasScepter;
            SetSlot(_weaponSlot, SlotState.Ready, melee.WeaponLabel,
                hasScepter ? (melee.UsingGihar ? "Cetro" : "Gihar") : "");

            PotionType selected = inventory.Selected;
            string potionName = selected == PotionType.Flask ? "Água" : selected == PotionType.Remnant ? "Restos" : "Vazio";
            string potionDetail = selected == PotionType.None ? "" : $"x{inventory.Count(selected)}   R";
            if (_potionUser && _potionUser.IsDrinking)
                SetSlot(_potionSlot, SlotState.Active, potionName, "bebendo", _potionUser.DrinkProgress);
            else
                SetSlot(_potionSlot, selected == PotionType.None ? SlotState.Unavailable : SlotState.Ready, potionName, potionDetail);

            if (!progress.HasMantle)
                SetSlot(_mantleSlot, SlotState.Unavailable, "Manto", "Entregue");
            else if (progress.IsInvisible)
                SetSlot(_mantleSlot, SlotState.Active, "Manto", $"{progress.InvisibilityRemaining:0.0}s",
                    progress.InvisibilityRemaining / Mathf.Max(0.01f, progress.MantleDuration));
            else if (progress.MantleCooldownRemaining > 0f)
                SetCooldown(_mantleSlot, "Manto", progress.MantleCooldownRemaining, progress.MantleCooldownDuration);
            else
                SetSlot(_mantleSlot, SlotState.Ready, "Manto", "");

            if (melee.UsingGihar)
            {
                int inHand = _loadout ? _loadout.InHand : 1;
                string detail = _loadout ? $"{_loadout.InHand}/{_loadout.Max}" : "";
                SlotState state = thrower && thrower.IsAiming ? SlotState.Active : inHand > 0 ? SlotState.Ready : SlotState.Unavailable;
                SetSlot(_actionSlot, state, "Arremesso", detail);
            }
            else if (!melee.CanUseAreaStun)
                SetSlot(_actionSlot, SlotState.Unavailable, "Stun", "Sem Anel");
            else if (melee.StunCooldownRemaining > 0f)
                SetCooldown(_actionSlot, "Stun", melee.StunCooldownRemaining, melee.StunCooldownDuration);
            else
                SetSlot(_actionSlot, SlotState.Ready, "Stun", "");
        }

        void SetCooldown(Slot slot, string name, float remaining, float duration)
        {
            float progressAmount = 1f - remaining / Mathf.Max(0.01f, duration);
            SetSlot(slot, SlotState.Cooldown, name, "", progressAmount);
            slot.Timer.text = remaining >= 1f ? Mathf.CeilToInt(remaining).ToString() : remaining.ToString("0.0");
        }

        static void SetSlot(Slot slot, SlotState state, string name, string detail, float fill = 0f)
        {
            bool gray = state == SlotState.Cooldown || state == SlotState.Unavailable;
            slot.Name.text = name;
            slot.Detail.text = detail;
            slot.Timer.text = "";
            slot.Name.color = gray ? new Color(0.5f, 0.5f, 0.53f, state == SlotState.Cooldown ? 0.45f : 1f) : Color.white;
            slot.Key.color = gray ? new Color(0.5f, 0.5f, 0.53f, 1f) : UIFactory.Gold;
            slot.Background.color = gray ? new Color(0.03f, 0.032f, 0.04f, 0.94f) : UIFactory.Panel;
            slot.Border.effectColor = state switch
            {
                SlotState.Active => new Color(1f, 0.9f, 0.55f, 1f),
                SlotState.Ready => new Color(0.68f, 0.58f, 0.37f, 0.95f),
                _ => new Color(0.25f, 0.25f, 0.28f, 1f)
            };
            bool showFill = state == SlotState.Cooldown || state == SlotState.Active;
            slot.Recharge.enabled = showFill;
            slot.Recharge.fillAmount = Mathf.Clamp01(fill);
            slot.Recharge.color = state == SlotState.Active ? new Color(1f, 0.85f, 0.45f, 0.25f) : new Color(0.55f, 0.55f, 0.6f, 0.35f);
        }

        // ---------------- Inventário ----------------
        void BuildInventory(Transform parent)
        {
            RectTransform root = UIFactory.Stretch("InventoryPanel", parent);
            _inventoryPanel = root.gameObject;
            UIFactory.Image(root, new Color(0.015f, 0.02f, 0.035f, 0.84f));

            RectTransform panel = UIFactory.Rect("Inventory", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1160f, 760f));
            UIFactory.Image(panel, new Color(0.055f, 0.065f, 0.09f, 0.98f));
            Outline border = panel.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(0.5f, 0.43f, 0.32f, 1f);
            border.effectDistance = new Vector2(2f, -2f);

            UIFactory.Text(UIFactory.Rect("Title", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(1000f, 48f)), "INANNA  /  INVENTÁRIO", 34f, UIFactory.Gold,
                TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Text(UIFactory.Rect("Subtitle", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -72f), new Vector2(1000f, 28f)), "INSÍGNIAS DIVINAS E VESTÍGIOS DE VIDA", 16f,
                UIFactory.MutedText);

            UIFactory.Text(UIFactory.Rect("MesTitle", panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -116f), new Vector2(520f, 30f)), "OS SETE ME'S", 20f, UIFactory.Gold,
                TextAlignmentOptions.Left, FontStyles.Bold);
            for (int i = 0; i < MeNames.Length; i++)
            {
                RectTransform row = UIFactory.Rect("Me_" + i, panel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(36f, -154f - i * 76f), new Vector2(540f, 68f));
                _meRows[i] = UIFactory.Image(row, new Color(0.09f, 0.105f, 0.14f, 0.92f));
                UIFactory.Text(UIFactory.Rect("Name", row, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(14f, -6f), new Vector2(380f, 26f)), MeNames[i], 18f, Color.white,
                    TextAlignmentOptions.Left, FontStyles.Bold);
                UIFactory.Text(UIFactory.Rect("Description", row, new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(14f, 4f), new Vector2(512f, 34f)), MeDescriptions[i], 13f, UIFactory.MutedText,
                    TextAlignmentOptions.BottomLeft);
                _meStatuses[i] = UIFactory.Text(UIFactory.Rect("Status", row, new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-12f, -6f), new Vector2(140f, 26f)), "", 14f, UIFactory.Gold,
                    TextAlignmentOptions.Right, FontStyles.Bold);
            }

            UIFactory.Text(UIFactory.Rect("ItemsTitle", panel, new Vector2(0.5f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -116f), new Vector2(520f, 30f)), "CONSUMÍVEIS", 20f, UIFactory.Gold,
                TextAlignmentOptions.Left, FontStyles.Bold);
            _flaskCount = BuildItemCard(panel, "Flask", "Água da Vida Enfraquecida",
                "Vestígios dispersos reunidos em um frasco improvisado. Ainda carregam memória suficiente da vida para manter de pé quem ousa caminhar por Arali.",
                -154f);
            _remnantCount = BuildItemCard(panel, "Remnant", "Restos de Água da Vida",
                "Gotas turvas recolhidas entre o pó e o barro de Arali. Ainda são capazes de adiar o fim por mais um instante.",
                -394f);

            UIFactory.Text(UIFactory.Rect("CloseHint", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(500f, 28f)), "I  /  FECHAR INVENTÁRIO", 15f, UIFactory.MutedText,
                TextAlignmentOptions.Center, FontStyles.Bold);

            _inventoryPanel.SetActive(false);
        }

        TextMeshProUGUI BuildItemCard(RectTransform panel, string objectName, string title, string description, float top)
        {
            RectTransform card = UIFactory.Rect(objectName, panel, new Vector2(0.5f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, top), new Vector2(530f, 220f));
            UIFactory.Image(card, new Color(0.09f, 0.105f, 0.14f, 0.92f));
            UIFactory.Text(UIFactory.Rect("ItemTitle", card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -14f), new Vector2(490f, 32f)), title, 22f, Color.white,
                TextAlignmentOptions.Left, FontStyles.Bold);
            TextMeshProUGUI count = UIFactory.Text(UIFactory.Rect("Count", card, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -52f), new Vector2(220f, 28f)), "", 18f, UIFactory.Gold,
                TextAlignmentOptions.Right, FontStyles.Bold);
            UIFactory.Text(UIFactory.Rect("Description", card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(18f, -88f), new Vector2(494f, 120f)), description, 16f, UIFactory.MutedText,
                TextAlignmentOptions.TopLeft);
            return count;
        }

        void UpdateInventory()
        {
            for (int i = 0; i < MeValues.Length; i++)
            {
                bool owned = PlayerSession.HasMe(MeValues[i]);
                _meStatuses[i].text = owned ? "EM POSSE" : "ENTREGUE";
                _meStatuses[i].color = owned ? UIFactory.Gold : new Color(0.36f, 0.38f, 0.42f, 1f);
                _meRows[i].color = owned ? new Color(0.09f, 0.105f, 0.14f, 0.92f) : new Color(0.035f, 0.04f, 0.055f, 0.9f);
            }
            if (!inventory) return;
            _flaskCount.text = $"Quantidade: {inventory.Flasks} / {inventory.MaxFlasks}";
            _remnantCount.text = $"Quantidade: {inventory.Remnants} / {inventory.MaxRemnants}";
        }
    }
}
