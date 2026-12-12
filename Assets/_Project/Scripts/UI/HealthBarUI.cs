using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Inanna.Combat;
using Inanna.Player;

namespace Inanna.UI
{
    /// <summary>Barra de vida do jogador. Só escuta o evento Health.Changed, não toca na lógica de vida.</summary>
    public class HealthBarUI : MonoBehaviour
    {
        [SerializeField] Health health;
        [SerializeField] Image fill;
        [Tooltip("Opcional: barra de rastro que esvazia com atraso após levar dano.")]
        [SerializeField] Image trailFill;
        [Tooltip("Opcional: texto 'atual/máximo'.")]
        [SerializeField] TMP_Text label;

        [Header("Rastro")]
        [SerializeField] float trailDelay = 0.4f;
        [SerializeField] float trailSpeed = 0.6f; 

        float _target = 1f;
        float _trailTimer;

        void Awake()
        {
            if (!health)
            {
                var reader = FindFirstObjectByType<PlayerInputReader>();
                if (reader) health = reader.GetComponent<Health>();
            }
        }

        void OnEnable()
        {
            if (health) health.Changed += OnChanged;
        }

        void OnDisable()
        {
            if (health) health.Changed -= OnChanged;
        }

        void Start()
        {
            if (!health)
            {
                Debug.LogError("HealthBarUI: arraste o Health da Inanna no campo 'Health'.", this);
                return;
            }
            // Start roda depois de todos os Awake, então Health.Current já está inicializado.
            OnChanged(health.Current, health.Max);
            if (trailFill) trailFill.fillAmount = _target;
        }

        void OnChanged(float current, float max)
        {
            _target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            fill.fillAmount = _target;

            if (trailFill && trailFill.fillAmount > _target)
                _trailTimer = trailDelay;

            if (label)
                label.text = $"{Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }

        void Update()
        {
            if (!trailFill) return;

            if (trailFill.fillAmount > _target)
            {
                if (_trailTimer > 0f) _trailTimer -= Time.unscaledDeltaTime;
                else trailFill.fillAmount = Mathf.MoveTowards(
                         trailFill.fillAmount, _target, trailSpeed * Time.unscaledDeltaTime);
            }
            else
            {
                trailFill.fillAmount = _target; 
            }
        }

        // Teste rápido: botão direito no título do componente (em Play) → "Testar dano".
        [ContextMenu("Testar dano")]
        void TestDamage() =>
            health.TakeDamage(new DamageInfo(1f, transform.position, Vector3.forward, 0f, gameObject));

        [ContextMenu("Testar cura")]
        void TestHeal() => health.Heal(1f);
    }
}