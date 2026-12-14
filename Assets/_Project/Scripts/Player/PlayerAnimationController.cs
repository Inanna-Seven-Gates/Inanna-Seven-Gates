using UnityEngine;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>Repassa ao Animator do modelo da Inanna o que o player está fazendo (andar, dash, golpe, stun, arremesso, poção, dano, morte).</summary>
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public class PlayerAnimationController : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int ScepterId = Animator.StringToHash("Scepter");
        static readonly int StunId = Animator.StringToHash("Stun");
        static readonly int ThrowId = Animator.StringToHash("Throw");
        static readonly int DashingId = Animator.StringToHash("Dashing");
        static readonly int DrinkingId = Animator.StringToHash("Drinking");
        static readonly int HitId = Animator.StringToHash("Hit");
        static readonly int DeadId = Animator.StringToHash("Dead");

        [SerializeField] Animator animator;

        CharacterController _controller;
        Health _health;
        PlayerMelee _melee;
        GiharLoadout _gihar;
        PlayerDash _dash;
        PotionUser _potions;
        bool _wasAttacking;
        float _lastStunCooldown;
        GiharHandState _lastHand;

        void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _health = GetComponent<Health>();
            _melee = GetComponent<PlayerMelee>();
            _gihar = GetComponent<GiharLoadout>();
            _dash = GetComponent<PlayerDash>();
            _potions = GetComponent<PotionUser>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (_gihar) _lastHand = _gihar.State;
        }

        void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            if (_gihar) _gihar.StateChanged += OnGiharChanged;
        }

        void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
            if (_gihar) _gihar.StateChanged -= OnGiharChanged;
        }

        void Update()
        {
            if (!animator || _health.IsDead) return;

            Vector3 velocity = _controller.velocity;
            velocity.y = 0f;
            animator.SetFloat(SpeedId, velocity.magnitude);
            animator.SetBool(DashingId, _dash && _dash.IsDashing);
            animator.SetBool(DrinkingId, _potions && _potions.IsDrinking);
            if (!_melee) return;

            animator.SetBool(ScepterId, _melee.UsingScepter);
            float stunCooldown = _melee.StunCooldownRemaining;
            bool stunStarted = stunCooldown > _lastStunCooldown + 0.01f;
            _lastStunCooldown = stunCooldown;

            bool attacking = _melee.IsAttacking;
            if (stunStarted) animator.SetTrigger(StunId);
            else if (attacking && !_wasAttacking) animator.SetTrigger(AttackId);
            _wasAttacking = attacking;
        }

        void OnGiharChanged(GiharHandState state)
        {
            if (animator && state > _lastHand) animator.SetTrigger(ThrowId);
            _lastHand = state;
        }

        void OnDamaged(DamageInfo info)
        {
            if (animator && _health.Current > 0f) animator.SetTrigger(HitId);
        }

        void OnDied()
        {
            if (animator) animator.SetBool(DeadId, true);
        }
    }
}
