using System.Collections.Generic;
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

        static readonly string[] MeShortNames = { "Coroa", "Colar", "Anel", "Peitoral", "Bracelete", "Cetro", "Manto" };
        static readonly string[] MeNames = { "Coroa", "Colar", "Anel", "Peitoral de Lápis-Lazúli", "Bracelete", "Cetro de Medição", "Manto" };
        static readonly string[] MeDescriptions =
        {
            "Diadema dourado da Rainha de Uruk, moldado para lembrar aos mortais que o céu observa e governa a terra. No limiar escuro de Arali, seu brilho não intimida os mortos — ela pesa apenas como uma lembrança de que nenhuma rainha governa além dos portões da morte.",
            "Contas de lápis-lazúli, banhadas nas águas puras dos templos da superfície para afastar a mácula da morte. Enquanto repousam sobre o busto de Inanna, o sopro estéril do submundo hesita em consumir sua vitalidade, preservando uma centelha da luz que ela deixou para trás.",
            "Aro sagrado que simboliza a autoridade concedida pelos céus diante dos homens e dos espíritos. Unido ao cetro, seu impacto ecoa como um decreto irrevogável, dobrando até mesmo os mortos sem rosto ao silêncio",
            "Talhado na pedra azul profunda como o céu noturno, criado para resguardar o coração da deusa da fertilidade. Na superfície, os campos secam à espera de seu retorno; aqui embaixo, cada golpe aparado por esta pedra parece o preço necessário para devolver a vida à Suméria.",
            "Forjado para o pulso da Senhora das Batalhas, onde o amor e a fúria compartilham o mesmo compasso. Cada golpe desferido carrega a determinação implacável de quem atravessaria o próprio fim do mundo para alcançar sua justiça.",
            "Vara de medir sagrada dos reis de Uruk, forjada para pesar tributos, fronteiras e destinos. Inanna a empunha com a serenidade de uma juíza celeste, certa de que nem mesmo as profundezas de Arali devem escapar ao peso daquilo que ela considera justo.",
            "Véu cerimonial que envolve a essência de uma imortal, ocultando seus passos dos olhos comuns e distinguindo a deusa do pó da terra. Sem este manto, não resta rainha nem deusa — apenas um corpo abastado do céu."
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

        enum SlotKind { Weapon, Potion, Me }

        class InventorySlot
        {
            public int Page;
            public SlotKind Kind;
            public RectTransform Rect;
            public Image Disc;
            public Image Frame;
            public Image Crack;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Tag;
            public string Title;
            public string Description;
            public string Extra;
            public DivineMe Me;
            public int Gate;
            public PotionType Potion;
            public bool Permanent;
        }

        const float InventorySlotSize = 136f;
        static readonly string[] PageTitles = { "ARMAS E ITENS", "ME'S DIVINOS" };

        const string GiharDescription = "Duas hastes de medida forjadas nos tempos antigos de Uruk, símbolo do equilíbrio que une o céu e a terra. Nas mãos de Inanna, a Estrela da Manhã e da Tarde, o mesmo instrumento que traça os limites do céu obedece à sua vontade — perseguindo seus inimigos no ar como uma sentença inevitável antes de retornar à palma daquela que dita a ordem.";
        const string ScepterDescription = "Vara de medir sagrada dos reis de Uruk, forjada para pesar tributos, fronteiras e destinos. Inanna a empunha com a serenidade de uma juíza celeste, certa de que nem mesmo as profundezas de Arali devem escapar ao peso daquilo que ela considera justo.";

        GameObject _inventoryPanel;
        readonly List<InventorySlot> _inventorySlots = new();
        readonly List<GameObject> _pages = new();
        readonly List<(Image Back, TextMeshProUGUI Text, RectTransform Rect)> _tabs = new();
        int _page;
        int _selectedSlot;
        RectTransform _cursor;
        Image _cursorImage;
        TextMeshProUGUI _descriptionTitle, _descriptionStatus, _descriptionBody, _descriptionExtra;
        bool _stickHeld;
        Vector2 _lastMouse;
        static Sprite _crackSprite;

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
                else NavigateInventory();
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
                if (Mouse.current != null) _lastMouse = Mouse.current.position.ReadValue();
                UpdateInventory();
                if (_cursor) _cursor.anchoredPosition = _inventorySlots[_selectedSlot].Rect.anchoredPosition;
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
            slot.Name.textWrappingMode = TextWrappingModes.NoWrap;
            slot.Name.enableAutoSizing = true;
            slot.Name.fontSizeMin = 13f;
            slot.Name.fontSizeMax = 20f;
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
            UIFactory.Image(root, new Color(0.01f, 0.012f, 0.02f, 0.93f));
            RectTransform content = UIFactory.Rect("Inventory", root, Center, Center, Vector2.zero, new Vector2(1760f, 920f));

            Color line = new(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.55f);
            UIFactory.Text(UIFactory.Rect("Title", content, Center, Center, new Vector2(0f, 420f), new Vector2(600f, 50f)),
                "INVENTÁRIO", 40f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Image(UIFactory.Rect("TitleLineL", content, Center, Center, new Vector2(-480f, 420f), new Vector2(560f, 2f)), line);
            UIFactory.Image(UIFactory.Rect("TitleLineR", content, Center, Center, new Vector2(480f, 420f), new Vector2(560f, 2f)), line);
            Diamond(content, new Vector2(-200f, 420f), 12f, UIFactory.Gold);
            Diamond(content, new Vector2(200f, 420f), 12f, UIFactory.Gold);

            for (int i = 0; i < PageTitles.Length; i++)
            {
                RectTransform tab = UIFactory.Rect("Tab_" + i, content, Center, Center, new Vector2((i - 0.5f) * 330f, 350f), new Vector2(310f, 50f));
                Image back = UIFactory.Image(tab, UIFactory.Panel);
                TextMeshProUGUI label = UIFactory.Text(UIFactory.Stretch("Label", tab), PageTitles[i], 22f, UIFactory.Gold,
                    TextAlignmentOptions.Center, FontStyles.Bold);
                _tabs.Add((back, label, tab));
            }
            UIFactory.Text(UIFactory.Rect("PrevHint", content, Center, Center, new Vector2(-380f, 350f), new Vector2(80f, 50f)),
                "◂ Q", 20f, UIFactory.MutedText, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Text(UIFactory.Rect("NextHint", content, Center, Center, new Vector2(380f, 350f), new Vector2(80f, 50f)),
                "E ▸", 20f, UIFactory.MutedText, TextAlignmentOptions.Center, FontStyles.Bold);

            RectTransform items = UIFactory.Stretch("Page_Itens", content);
            _pages.Add(items.gameObject);
            SectionHeader(items, "ARMAS", new Vector2(-560f, 270f));
            InventorySlot gihar = BuildInventorySlot(items, 0, SlotKind.Weapon, "Gihar", new Vector2(-660f, 130f), "Gihar");
            gihar.Title = "Gihar";
            gihar.Description = GiharDescription;
            gihar.Extra = "Botão esquerdo: golpe   ·   Botão direito: arremesso";
            gihar.Permanent = true;
            InventorySlot scepter = BuildInventorySlot(items, 0, SlotKind.Weapon, "Cetro", new Vector2(-460f, 130f), "Cetro");
            scepter.Title = "Cetro de Medição";
            scepter.Description = ScepterDescription;
            scepter.Extra = "Golpe pesado de maior alcance   ·   com o Anel: stun em área";
            scepter.Me = DivineMe.Scepter;
            scepter.Gate = 6;

            SectionHeader(items, "POÇÕES", new Vector2(-560f, -10f));
            InventorySlot flask = BuildInventorySlot(items, 0, SlotKind.Potion, "Flask", new Vector2(-660f, -150f), "Água da Vida");
            flask.Title = "Água da Vida Enfraquecida";
            flask.Description = "Vestígios dispersos reunidos em um único frasco improvisado. Longe das nascentes sagradas da superfície, sua luz já não possui o vigor eterno dos deuses... Ainda assim, carrega memória suficiente da vida para manter de pé quem ousa caminhar pela terra sem retorno.";
            flask.Potion = PotionType.Flask;
            InventorySlot remnant = BuildInventorySlot(items, 0, SlotKind.Potion, "Remnant", new Vector2(-460f, -150f), "Restos de Água");
            remnant.Title = "Restos de Água da Vida";
            remnant.Description = "Gotas turvas recolhidas entre o pó e o barro de Arali, onde os mortos não conhecem pão nem água fresca. São vestígios da Água da Vida que escorreram das fendas do mundo superior — frágeis e contaminados pelo silêncio do submundo, mas ainda capazes de adiar o fim por mais um instante.";
            remnant.Potion = PotionType.Remnant;

            RectTransform mes = UIFactory.Stretch("Page_Mes", content);
            _pages.Add(mes.gameObject);
            SectionHeader(mes, "OS SETE ME'S", new Vector2(-560f, 270f));
            for (int i = 0; i < MeValues.Length; i++)
            {
                bool firstRow = i < 4;
                float x = firstRow ? -560f + (i - 1.5f) * 175f : -560f + (i - 5f) * 175f;
                float y = firstRow ? 120f : -110f;
                InventorySlot slot = BuildInventorySlot(mes, 1, SlotKind.Me, "Me_" + i, new Vector2(x, y), MeShortNames[i]);
                slot.Title = MeNames[i];
                slot.Description = MeDescriptions[i];
                slot.Me = MeValues[i];
                slot.Gate = i + 1;
            }

            Divider(content, 120f, line);

            RectTransform description = UIFactory.Rect("Description", content, Center, new Vector2(0.5f, 1f),
                new Vector2(500f, 300f), new Vector2(640f, 620f));
            _descriptionTitle = UIFactory.Text(UIFactory.Rect("Name", description, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(640f, 90f)), "", 34f, UIFactory.Gold, TextAlignmentOptions.Bottom, FontStyles.Bold);
            UIFactory.Image(UIFactory.Rect("Line", description, new Vector2(0.5f, 1f), Center, new Vector2(0f, -108f), new Vector2(460f, 2f)), line);
            Diamond(description, new Vector2(0f, -108f), 10f, UIFactory.Gold, new Vector2(0.5f, 1f));
            _descriptionStatus = UIFactory.Text(UIFactory.Rect("Status", description, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -126f), new Vector2(640f, 32f)), "", 19f, UIFactory.MutedText, TextAlignmentOptions.Center, FontStyles.Bold);
            _descriptionBody = UIFactory.Text(UIFactory.Rect("Body", description, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -176f), new Vector2(600f, 330f)), "", 21f, new Color(0.88f, 0.88f, 0.9f, 1f), TextAlignmentOptions.Top);
            _descriptionBody.lineSpacing = 10f;
            _descriptionExtra = UIFactory.Text(UIFactory.Rect("Extra", description, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -530f), new Vector2(600f, 60f)), "", 18f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Italic);

            _cursor = UIFactory.Rect("Cursor", content, Center, Center, Vector2.zero, Vector2.one * (InventorySlotSize + 26f));
            _cursorImage = UIFactory.Image(_cursor, UIFactory.Gold, UIFactory.Ring(0.05f));
            _cursor.SetAsLastSibling();

            ShowPage(0);
            _inventoryPanel.SetActive(false);
        }

        static readonly Vector2 Center = new(0.5f, 0.5f);

        static void SectionHeader(RectTransform parent, string text, Vector2 position)
        {
            UIFactory.Text(UIFactory.Rect("Header_" + text, parent, Center, Center, position, new Vector2(400f, 36f)),
                text, 22f, UIFactory.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Image(UIFactory.Rect("HeaderLine", parent, Center, Center, position + new Vector2(0f, -26f), new Vector2(180f, 1f)),
                new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.4f));
        }

        static void Divider(RectTransform parent, float x, Color color)
        {
            UIFactory.Image(UIFactory.Rect("Divider", parent, Center, Center, new Vector2(x, 0f), new Vector2(2f, 600f)), color);
            Diamond(parent, new Vector2(x, 300f), 10f, color);
            Diamond(parent, new Vector2(x, 20f), 16f, UIFactory.Gold);
            Diamond(parent, new Vector2(x, -300f), 10f, color);
        }

        static void Diamond(RectTransform parent, Vector2 position, float size, Color color, Vector2? anchor = null)
        {
            Vector2 a = anchor ?? Center;
            RectTransform rect = UIFactory.Rect("Diamond", parent, a, Center, position, new Vector2(size, size));
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            UIFactory.Image(rect, color);
        }

        InventorySlot BuildInventorySlot(RectTransform parent, int page, SlotKind kind, string objectName, Vector2 position, string label)
        {
            RectTransform rect = UIFactory.Rect(objectName, parent, Center, Center, position, Vector2.one * InventorySlotSize);
            var slot = new InventorySlot
            {
                Page = page,
                Kind = kind,
                Rect = rect,
                Disc = UIFactory.Image(UIFactory.Stretch("Disc", rect, 6f), new Color(0.07f, 0.08f, 0.11f, 1f), UIFactory.Circle),
                Frame = UIFactory.Image(UIFactory.Stretch("Frame", rect), new Color(0.6f, 0.52f, 0.36f, 1f), UIFactory.Ring(0.04f))
            };
            slot.Crack = UIFactory.Image(UIFactory.Stretch("Crack", rect, 2f), new Color(0.62f, 0.55f, 0.42f, 0.9f), CrackSprite);
            slot.Crack.enabled = false;
            slot.Label = UIFactory.Text(UIFactory.Stretch("Label", rect, 16f), label, 19f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            slot.Tag = UIFactory.Text(UIFactory.Rect("Tag", rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -8f),
                new Vector2(190f, 28f)), "", 15f, UIFactory.MutedText, TextAlignmentOptions.Center, FontStyles.Bold);
            _inventorySlots.Add(slot);
            return slot;
        }

        /// <summary>Rachaduras irregulares saindo de um ponto de impacto, recortadas no círculo do espaço.</summary>
        static Sprite CrackSprite
        {
            get
            {
                if (_crackSprite) return _crackSprite;
                const int size = 256;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Runtime_Crack", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                var random = new System.Random(7);
                Vector2 impact = new(size * 0.42f, size * 0.58f);

                void Line(Vector2 a, Vector2 b, float width)
                {
                    int steps = Mathf.CeilToInt(Vector2.Distance(a, b));
                    int r = Mathf.CeilToInt(width);
                    for (int i = 0; i <= steps; i++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, steps == 0 ? 0f : (float)i / steps);
                        for (int dx = -r; dx <= r; dx++)
                        for (int dy = -r; dy <= r; dy++)
                        {
                            int x = Mathf.RoundToInt(p.x) + dx, y = Mathf.RoundToInt(p.y) + dy;
                            if (x < 0 || y < 0 || x >= size || y >= size) continue;
                            float d = new Vector2(dx, dy).magnitude;
                            if (d > width) continue;
                            if (new Vector2(x - size * 0.5f, y - size * 0.5f).magnitude > size * 0.47f) continue;
                            byte alpha = (byte)Mathf.Clamp(255f * (1.2f - d / Mathf.Max(1f, width)), 0f, 255f);
                            int index = y * size + x;
                            if (pixels[index].a < alpha) pixels[index] = new Color32(255, 255, 255, alpha);
                        }
                    }
                }

                void Stroke(Vector2 from, float angle, float length, float width, int depth)
                {
                    Vector2 point = from;
                    float travelled = 0f;
                    while (travelled < length)
                    {
                        angle += (float)(random.NextDouble() - 0.5) * 0.9f;
                        float step = 6f + (float)random.NextDouble() * 8f;
                        Vector2 next = point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
                        Line(point, next, width);
                        point = next;
                        travelled += step;
                        width = Mathf.Max(1f, width * 0.93f);
                        if (depth < 2 && random.NextDouble() < 0.12)
                            Stroke(point, angle + (random.NextDouble() < 0.5 ? -1f : 1f) * (0.5f + (float)random.NextDouble() * 0.6f),
                                length * 0.45f, width * 0.75f, depth + 1);
                    }
                }

                const int branches = 7;
                for (int i = 0; i < branches; i++)
                {
                    float angle = i * Mathf.PI * 2f / branches + (float)(random.NextDouble() - 0.5) * 0.7f;
                    Stroke(impact, angle, 90f + (float)random.NextDouble() * 70f, 3.2f, 0);
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return _crackSprite = Sprite.Create(texture, new UnityEngine.Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            }
        }

        void ShowPage(int page)
        {
            _page = Mathf.Clamp(page, 0, _pages.Count - 1);
            for (int i = 0; i < _pages.Count; i++) _pages[i].SetActive(i == _page);
            for (int i = 0; i < _tabs.Count; i++)
            {
                bool active = i == _page;
                _tabs[i].Back.color = active ? new Color(0.2f, 0.16f, 0.09f, 0.95f) : new Color(0.04f, 0.045f, 0.06f, 0.9f);
                _tabs[i].Text.color = active ? UIFactory.Gold : UIFactory.MutedText;
            }
            if (_inventorySlots.Count == 0 || _inventorySlots[_selectedSlot].Page == _page) return;
            _selectedSlot = _inventorySlots.FindIndex(slot => slot.Page == _page);
            if (_cursor) _cursor.anchoredPosition = _inventorySlots[_selectedSlot].Rect.anchoredPosition;
        }

        void NavigateInventory()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            if ((keyboard != null && keyboard.qKey.wasPressedThisFrame) || (gamepad != null && gamepad.leftShoulder.wasPressedThisFrame))
                ShowPage((_page + _pages.Count - 1) % _pages.Count);
            if ((keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.tabKey.wasPressedThisFrame)) ||
                (gamepad != null && gamepad.rightShoulder.wasPressedThisFrame))
                ShowPage((_page + 1) % _pages.Count);

            Vector2 direction = ReadNavigation();
            if (direction != Vector2.zero) MoveSelection(direction);

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 position = mouse.position.ReadValue();
                if ((position - _lastMouse).sqrMagnitude > 1f)
                {
                    _lastMouse = position;
                    for (int i = 0; i < _inventorySlots.Count; i++)
                        if (_inventorySlots[i].Page == _page &&
                            RectTransformUtility.RectangleContainsScreenPoint(_inventorySlots[i].Rect, position, null)) _selectedSlot = i;
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    for (int i = 0; i < _tabs.Count; i++)
                        if (RectTransformUtility.RectangleContainsScreenPoint(_tabs[i].Rect, position, null)) ShowPage(i);
                    if (RectTransformUtility.RectangleContainsScreenPoint(_inventorySlots[_selectedSlot].Rect, position, null))
                        ConfirmSelection();
                }
            }

            if ((keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) ||
                (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame))
                ConfirmSelection();
        }

        Vector2 ReadNavigation()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) return Vector2.up;
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) return Vector2.down;
                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) return Vector2.left;
                if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) return Vector2.right;
            }
            Gamepad gamepad = Gamepad.current;
            if (gamepad == null) return Vector2.zero;
            if (gamepad.dpad.up.wasPressedThisFrame) return Vector2.up;
            if (gamepad.dpad.down.wasPressedThisFrame) return Vector2.down;
            if (gamepad.dpad.left.wasPressedThisFrame) return Vector2.left;
            if (gamepad.dpad.right.wasPressedThisFrame) return Vector2.right;
            Vector2 stick = gamepad.leftStick.ReadValue();
            if (stick.magnitude < 0.6f)
            {
                _stickHeld = false;
                return Vector2.zero;
            }
            if (_stickHeld) return Vector2.zero;
            _stickHeld = true;
            return Mathf.Abs(stick.x) > Mathf.Abs(stick.y) ? new Vector2(Mathf.Sign(stick.x), 0f) : new Vector2(0f, Mathf.Sign(stick.y));
        }

        /// <summary>Escolhe o espaço mais próximo na direção pedida, dentro da página aberta.</summary>
        void MoveSelection(Vector2 direction)
        {
            Vector2 from = _inventorySlots[_selectedSlot].Rect.anchoredPosition;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _inventorySlots.Count; i++)
            {
                if (i == _selectedSlot || _inventorySlots[i].Page != _page) continue;
                Vector2 offset = _inventorySlots[i].Rect.anchoredPosition - from;
                float along = Vector2.Dot(offset, direction);
                if (along <= 1f) continue;
                float across = Mathf.Abs(offset.x * direction.y - offset.y * direction.x);
                float score = along + across * 2.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }
            if (best >= 0) _selectedSlot = best;
        }

        void ConfirmSelection()
        {
            InventorySlot slot = _inventorySlots[_selectedSlot];
            if (slot.Kind != SlotKind.Potion || !inventory || inventory.Count(slot.Potion) <= 0) return;
            inventory.Select(slot.Potion);
        }

        bool IsAvailable(InventorySlot slot) => slot.Kind == SlotKind.Potion
            ? inventory && inventory.Count(slot.Potion) > 0
            : slot.Permanent || PlayerSession.HasMe(slot.Me);

        static bool IsGivenUp(InventorySlot slot) => slot.Kind != SlotKind.Potion && !slot.Permanent && !PlayerSession.HasMe(slot.Me);

        void UpdateInventory()
        {
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
            for (int i = 0; i < _inventorySlots.Count; i++)
            {
                InventorySlot slot = _inventorySlots[i];
                if (slot.Page != _page) continue;
                bool selected = i == _selectedSlot;
                bool available = IsAvailable(slot);
                bool givenUp = IsGivenUp(slot);
                if (slot.Kind == SlotKind.Potion)
                {
                    int count = inventory ? inventory.Count(slot.Potion) : 0;
                    int max = inventory ? (slot.Potion == PotionType.Flask ? inventory.MaxFlasks : inventory.MaxRemnants) : 0;
                    bool active = inventory && inventory.Selected == slot.Potion && available;
                    slot.Tag.text = active ? $"{count} / {max}   ·   ATIVA" : $"{count} / {max}";
                    slot.Tag.color = active ? UIFactory.Gold : UIFactory.MutedText;
                }
                else
                {
                    slot.Tag.text = slot.Permanent ? "PRINCIPAL" : "";
                    slot.Tag.color = UIFactory.MutedText;
                }

                // Me entregue: a caixa fica escura e rachada.
                slot.Crack.enabled = givenUp;
                slot.Disc.color = givenUp ? new Color(0.025f, 0.027f, 0.034f, 1f)
                    : available ? new Color(0.09f, 0.1f, 0.14f, 1f) : new Color(0.05f, 0.055f, 0.07f, 1f);
                slot.Label.color = givenUp ? new Color(0.36f, 0.33f, 0.3f, 1f)
                    : available ? Color.white : new Color(0.45f, 0.47f, 0.51f, 1f);
                Color frame = givenUp ? new Color(0.3f, 0.27f, 0.22f, 1f)
                    : available ? new Color(0.6f, 0.52f, 0.36f, 1f) : new Color(0.3f, 0.3f, 0.33f, 1f);
                if (selected) frame = Color.Lerp(frame, new Color(1f, 0.92f, 0.65f, 1f), 0.6f);
                slot.Frame.color = frame;
                float scale = Mathf.MoveTowards(slot.Rect.localScale.x, selected ? 1.08f : 1f, Time.unscaledDeltaTime * 1.5f);
                slot.Rect.localScale = Vector3.one * scale;
            }

            InventorySlot current = _inventorySlots[_selectedSlot];
            if (_cursor)
            {
                _cursor.anchoredPosition = Vector2.Lerp(_cursor.anchoredPosition, current.Rect.anchoredPosition,
                    1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                Color cursorColor = UIFactory.Gold;
                cursorColor.a = pulse;
                _cursorImage.color = cursorColor;
            }
            UpdateDescription(current);
        }

        void UpdateDescription(InventorySlot slot)
        {
            _descriptionTitle.text = slot.Title;
            _descriptionBody.text = slot.Description;
            if (slot.Kind == SlotKind.Potion)
            {
                int count = inventory ? inventory.Count(slot.Potion) : 0;
                int max = inventory ? (slot.Potion == PotionType.Flask ? inventory.MaxFlasks : inventory.MaxRemnants) : 0;
                bool active = inventory && inventory.Selected == slot.Potion && count > 0;
                _descriptionStatus.text = active ? $"QUANTIDADE  {count} / {max}   ·   POÇÃO ATIVA" : $"QUANTIDADE  {count} / {max}";
                _descriptionStatus.color = count > 0 ? UIFactory.Gold : UIFactory.MutedText;
                float heal = inventory ? inventory.HealAmount(slot.Potion) : 0f;
                _descriptionExtra.text = heal > 0f ? $"Restaura {Mathf.RoundToInt(heal)} de vida." : "";
                return;
            }

            bool givenUp = IsGivenUp(slot);
            _descriptionStatus.text = slot.Permanent ? "ARMA PRINCIPAL" : givenUp ? $"ENTREGUE NO {slot.Gate}º PORTÃO" : "EM POSSE";
            _descriptionStatus.color = givenUp ? new Color(0.55f, 0.57f, 0.62f, 1f) : UIFactory.Gold;
            _descriptionExtra.text = givenUp ? "" : slot.Extra ?? "";
        }
    }
}
