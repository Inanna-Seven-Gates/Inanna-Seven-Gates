using UnityEngine;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>Piscada branca e congelamento leve quando a Inanna recebe dano. Ao morrer, o corpo fica cinza.</summary>
    [RequireComponent(typeof(Health))]
    public class PlayerHitFeedback : MonoBehaviour
    {
        [SerializeField] Color flashColor = new(1f, 0.92f, 0.92f, 1f);
        [SerializeField] float flashDuration = 0.1f;
        [SerializeField] float freezeDuration = 0.06f;
        [Range(0f, 1f)] [SerializeField] float freezeTimeScale = 0.1f;
        [SerializeField] Color deathColor = new(0.35f, 0.35f, 0.38f, 1f);

        Health _health;
        Renderer[] _body;
        MaterialPropertyBlock _block;
        float _flashUntil;
        bool _dead;

        void Awake()
        {
            _health = GetComponent<Health>();
            _block = new MaterialPropertyBlock();
        }

        void Start() => _body = PlayerBody.GetRenderers(transform);

        void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
            if (!_dead) SetColor(null);
        }

        void Update()
        {
            if (_flashUntil > 0f && Time.unscaledTime >= _flashUntil)
            {
                _flashUntil = 0f;
                if (!_dead) SetColor(null);
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (_dead) return;
            _flashUntil = Time.unscaledTime + flashDuration;
            SetColor(flashColor);
            HitStop.Play(freezeDuration, freezeTimeScale);
        }

        void OnDied()
        {
            _dead = true;
            SetColor(deathColor);
        }

        void SetColor(Color? color)
        {
            if (_body == null) return;
            _block.Clear();
            if (color.HasValue)
            {
                _block.SetColor("_BaseColor", color.Value);
                _block.SetColor("_Color", color.Value);
            }
            foreach (Renderer renderer in _body)
                if (renderer) renderer.SetPropertyBlock(_block);
        }
    }
}
