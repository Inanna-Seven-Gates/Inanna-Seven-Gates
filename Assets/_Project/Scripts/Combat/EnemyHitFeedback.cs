using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    /// <summary>Aplica hitstun e piscada branca quando o inimigo recebe dano.</summary>
    [RequireComponent(typeof(Health))]
    public class EnemyHitFeedback : MonoBehaviour
    {
        [SerializeField] float hitstunDuration = 0.14f;
        [SerializeField] float flashDuration = 0.09f;

        public bool IsHitStunned => Time.time < _hitstunUntil;

        Health _health;
        NavMeshAgent _agent;
        Renderer[] _renderers;
        MaterialPropertyBlock[] _originalBlocks;
        float _hitstunUntil;
        float _flashUntil;
        bool _restoreAgent;

        void Awake()
        {
            _health = GetComponent<Health>();
            _agent = GetComponent<NavMeshAgent>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _originalBlocks = new MaterialPropertyBlock[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                _originalBlocks[i] = new MaterialPropertyBlock();
                _renderers[i].GetPropertyBlock(_originalBlocks[i]);
            }
        }

        void OnEnable()
        {
            if (_health) _health.Damaged += OnDamaged;
        }

        void OnDisable()
        {
            if (_health) _health.Damaged -= OnDamaged;
            RestoreFlash();
        }

        void OnDamaged(DamageInfo info)
        {
            _hitstunUntil = Mathf.Max(_hitstunUntil, Time.time + hitstunDuration);
            _flashUntil = Time.time + flashDuration;
            if (_agent && _agent.enabled && _agent.isOnNavMesh)
            {
                _restoreAgent |= !_agent.isStopped;
                _agent.isStopped = true;
            }
            SetFlash(Color.white);
        }

        void Update()
        {
            if (_flashUntil > 0f && Time.time >= _flashUntil) RestoreFlash();
            if (!IsHitStunned && _restoreAgent && _agent && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _restoreAgent = false;
            }
        }

        void SetFlash(Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            foreach (Renderer renderer in _renderers)
                if (renderer) renderer.SetPropertyBlock(block);
        }

        void RestoreFlash()
        {
            _flashUntil = 0f;
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i]) _renderers[i].SetPropertyBlock(_originalBlocks[i]);
        }
    }
}
