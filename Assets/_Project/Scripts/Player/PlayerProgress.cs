using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>Aplica os efeitos dos me's e registra os sacrifícios feitos nos portões.</summary>
    public class PlayerProgress : MonoBehaviour
    {
        [Header("Referências")]
        [SerializeField] Health health;
        [SerializeField] PlayerInputReader input;

        [Header("Coroa")]
        [SerializeField] float initialMaxHealth = 100f;
        [SerializeField] float maxHealthAfterCrown = 75f;
        [Tooltip("Crescimento da vida máxima a cada me entregue depois da Coroa.")]
        [Range(0f, 1f)] [SerializeField] float healthGrowthPerGate = 0.15f;
        [Tooltip("A vida máxima é arredondada para múltiplos deste valor.")]
        [SerializeField] float healthRoundingStep = 5f;

        [Header("Peitoral")]
        [Range(0.1f, 1f)] [SerializeField] float chestplateDamageMultiplier = 0.8f;

        [Header("Colar")]
        [SerializeField] float regenerationDelay = 4f;
        [SerializeField] float regenerationPerSecond = 2f;
        [Range(0f, 1f)] [SerializeField] float regenerationHealthLimit = 0.5f;

        [Header("Manto")]
        [SerializeField] float mantleDuration = 6f;
        [SerializeField] float mantleCooldown = 18f;
        [SerializeField] float mantleAmbushDamageMultiplier = 1.5f;
        [Tooltip("Opacidade do corpo da Inanna enquanto o Manto está ativo.")]
        [Range(0.05f, 1f)] [SerializeField] float mantleOpacity = 0.35f;

        [Header("Visual dos me's")]
        [SerializeField] GameObject crownVisual;
        [SerializeField] GameObject necklaceVisual;
        [SerializeField] GameObject ringVisual;
        [SerializeField] GameObject breastplateVisual;
        [SerializeField] GameObject braceletVisual;
        [SerializeField] GameObject scepterVisual;
        [SerializeField] GameObject mantleVisual;

        [Tooltip("Portão desta cena (1 a 7). 0 = descobrir pelo nome da cena.")]
        [SerializeField] int gateNumber;

        public int Gate { get; private set; }
        public bool HasCrown => PlayerSession.HasMe(DivineMe.Crown);
        public bool HasNecklace => PlayerSession.HasMe(DivineMe.Necklace);
        public bool HasRing => PlayerSession.HasMe(DivineMe.Ring);
        public bool HasBreastplate => PlayerSession.HasMe(DivineMe.Breastplate);
        public bool HasBracelet => PlayerSession.HasMe(DivineMe.Bracelet);
        public bool HasScepter => PlayerSession.HasMe(DivineMe.Scepter);
        public bool HasMantle => PlayerSession.HasMe(DivineMe.Mantle);
        public bool IsInvisible { get; private set; }
        public float MantleDuration => mantleDuration;
        public float InvisibilityRemaining => IsInvisible ? Mathf.Max(0f, _invisibleUntil - Time.time) : 0f;
        public float MantleCooldownDuration => mantleCooldown;
        public float MantleCooldownRemaining => Mathf.Max(0f, _mantleReadyAt - Time.time);
        public bool CanActivateMantle => HasMantle && !IsInvisible && MantleCooldownRemaining <= 0f;

        public event Action<DivineMe> MeLost;

        Renderer[] _body;
        Material[][] _originalMaterials;
        Material[][] _mantleMaterials;
        float _lastDamageTime;
        float _invisibleUntil;
        float _mantleReadyAt;

        void Awake()
        {
            if (!health) health = GetComponent<Health>();
            if (!input) input = GetComponent<PlayerInputReader>();

            Gate = ResolveGate();
            PlayerSession.CurrentGate = Gate;
            if (!PlayerSession.MesInitialized)
                PlayerSession.InitializeMes(PlayerSession.MesMaskAtGate(Gate));

            _lastDamageTime = Time.time;
            if (health)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
        }

        void Start()
        {
            _body = PlayerBody.GetRenderers(transform);
            _originalMaterials = new Material[_body.Length][];
            _mantleMaterials = new Material[_body.Length][];
            for (int i = 0; i < _body.Length; i++)
                _originalMaterials[i] = _body[i].sharedMaterials;

            ApplyHealthState(fillToMax: true);
            ApplyMeVisuals();
        }

        void Update()
        {
            if (HasNecklace && health && !health.IsDead && Time.time - _lastDamageTime >= regenerationDelay)
            {
                float limit = Mathf.RoundToInt(health.Max * regenerationHealthLimit);
                if (health.Current < limit)
                    health.Heal(Mathf.Min(regenerationPerSecond * Time.deltaTime, limit - health.Current));
            }

            if (IsInvisible && Time.time >= _invisibleUntil)
                SetInvisible(false);

            if (HasMantle && input && input.MantlePressed && !IsInvisible)
                ActivateMantle();
        }

        /// <summary>Vida máxima para a quantidade de me's já entregues.</summary>
        public float MaxHealthFor(int lostMes)
        {
            if (lostMes <= 0) return initialMaxHealth;
            float value = maxHealthAfterCrown;
            float step = Mathf.Max(1f, healthRoundingStep);
            // Mathf.Round arredonda x,5 para o par: 172,5 vira 170, como na tabela da spec (75, 85, 100, 115, 130, 150, 170).
            for (int i = 1; i < lostMes; i++)
                value = Mathf.Round(value * (1f + healthGrowthPerGate) / step) * step;
            return value;
        }

        /// <summary>Remove o me correspondente ao portão e aplica sua consequência.</summary>
        public bool LoseMeAtGate(int gate)
        {
            if (!PlayerSession.TryGetMeForGate(gate, out DivineMe me) || !PlayerSession.LoseMe(me))
                return false;

            SetMeVisual(me, false);
            ApplyHealthState(fillToMax: false);
            if (me == DivineMe.Mantle) SetInvisible(false);

            MeLost?.Invoke(me);
            return true;
        }

        /// <summary>Ativa a imperceptibilidade concedida pelo Manto.</summary>
        public bool ActivateMantle()
        {
            if (!CanActivateMantle) return false;
            _invisibleUntil = Time.time + mantleDuration;
            _mantleReadyAt = Time.time + mantleCooldown;
            SetInvisible(true);
            return true;
        }

        /// <summary>Encerra o Manto ao atacar e retorna o bônus do primeiro golpe.</summary>
        public float ConsumeMantleAmbushDamageMultiplier()
        {
            if (!IsInvisible) return 1f;
            SetInvisible(false);
            return mantleAmbushDamageMultiplier;
        }

        void ApplyHealthState(bool fillToMax)
        {
            if (!health) return;
            health.SetMaxHealth(HasCrown ? initialMaxHealth : MaxHealthFor(PlayerSession.LostMesCount), fillToMax);
            health.DamageReceivedMultiplier = HasBreastplate ? chestplateDamageMultiplier : 1f;
        }

        void ApplyMeVisuals()
        {
            SetMeVisual(DivineMe.Crown, HasCrown);
            SetMeVisual(DivineMe.Necklace, HasNecklace);
            SetMeVisual(DivineMe.Ring, HasRing);
            SetMeVisual(DivineMe.Breastplate, HasBreastplate);
            SetMeVisual(DivineMe.Bracelet, HasBracelet);
            SetMeVisual(DivineMe.Scepter, HasScepter);
            SetMeVisual(DivineMe.Mantle, HasMantle);
        }

        void SetMeVisual(DivineMe me, bool visible)
        {
            GameObject visual = me switch
            {
                DivineMe.Crown => crownVisual,
                DivineMe.Necklace => necklaceVisual,
                DivineMe.Ring => ringVisual,
                DivineMe.Breastplate => breastplateVisual,
                DivineMe.Bracelet => braceletVisual,
                DivineMe.Scepter => scepterVisual,
                DivineMe.Mantle => mantleVisual,
                _ => null
            };

            if (visual) visual.SetActive(visible);
        }

        void SetInvisible(bool invisible)
        {
            IsInvisible = invisible;
            if (_body == null) return;

            for (int i = 0; i < _body.Length; i++)
            {
                if (!_body[i]) continue;
                _body[i].sharedMaterials = invisible ? MantleMaterials(i) : _originalMaterials[i];
            }
        }

        Material[] MantleMaterials(int index)
        {
            if (_mantleMaterials[index] != null) return _mantleMaterials[index];
            Material[] source = _originalMaterials[index];
            var result = new Material[source.Length];
            for (int i = 0; i < source.Length; i++)
                result[i] = CreateTranslucent(source[i], mantleOpacity);
            return _mantleMaterials[index] = result;
        }

        static Material CreateTranslucent(Material source, float opacity)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            Color color = Color.white;
            if (source && source.HasProperty("_BaseColor")) color = source.GetColor("_BaseColor");
            else if (source && source.HasProperty("_Color")) color = source.GetColor("_Color");
            color.a = opacity;

            var material = new Material(shader) { name = (source ? source.name : "Inanna") + "_Manto" };
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        void OnDamaged(DamageInfo info) => _lastDamageTime = Time.time;

        void OnDied() => SetInvisible(false);

        int ResolveGate()
        {
            if (gateNumber > 0) return Mathf.Clamp(gateNumber, 1, 7);

            Match match = Regex.Match(SceneManager.GetActiveScene().name, @"\d+");
            if (match.Success && int.TryParse(match.Value, out int number) && number > 0)
                return Mathf.Clamp(number, 1, 7);

            return Mathf.Clamp(PlayerSession.CurrentGate, 1, 7);
        }

        void OnDestroy()
        {
            if (health)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }

            if (_mantleMaterials == null) return;
            foreach (Material[] set in _mantleMaterials)
            {
                if (set == null) continue;
                foreach (Material material in set)
                    if (material) Destroy(material);
            }
        }
    }
}
