using System.Collections.Generic;
using UnityEngine;
using Inanna.Combat;

namespace Inanna.Player
{
    [DefaultExecutionOrder(-5)]
    public class PlayerDash : MonoBehaviour
    {
        [SerializeField] PlayerInputReader input;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerMelee melee;
        [SerializeField] float distance = 4.5f;
        [SerializeField] float duration = 0.18f;
        [SerializeField] float cooldown = 1f;
        [SerializeField] LayerMask enemyMask = 1 << 11;
        [SerializeField] PlayerGhostTrail ghostTrail;
        [Tooltip("Invulnerável durante o dash inteiro.")]
        [SerializeField] bool iFrames = true;

        public bool IsDashing { get; private set; }
        public float CooldownRemaining => Mathf.Max(0f, _readyAt - Time.time);

        struct IgnoredPair
        {
            public Collider Player;
            public Collider Enemy;
        }

        readonly List<IgnoredPair> _ignoredPairs = new();
        readonly HashSet<Collider> _ignoredEnemies = new();
        readonly Collider[] _nearby = new Collider[32];
        Collider[] _playerColliders;
        CharacterController _controller;
        PlayerProgress _progress;
        PotionUser _potions;
        Health _health;
        Vector3 _direction;
        float _elapsed;
        float _readyAt;
        float _dashDistance;

        void Awake()
        {
            if (!input) input = GetComponent<PlayerInputReader>();
            if (!motor) motor = GetComponent<PlayerMotor>();
            if (!melee) melee = GetComponent<PlayerMelee>();
            if (!ghostTrail) ghostTrail = GetComponent<PlayerGhostTrail>();
            _controller = GetComponent<CharacterController>();
            _playerColliders = GetComponentsInChildren<Collider>(true);
            _progress = GetComponent<PlayerProgress>();
            _potions = GetComponent<PotionUser>();
            _health = GetComponent<Health>();
        }

        void Update()
        {
            if (IsDashing)
            {
                _elapsed += Time.deltaTime;
                PhaseNearbyEnemies();
                if (_elapsed >= duration)
                {
                    EndDash();
                    return;
                }

                motor.SetDashVelocity(_direction * (_dashDistance / duration));
                motor.FaceDirectionThisFrame(_direction);
                return;
            }

            if (input.DodgePressed && Time.time >= _readyAt && !(_potions && _potions.IsDrinking))
                BeginDash();
        }

        void BeginDash()
        {
            Vector3 direction = motor.MoveDirection;
            if (direction.sqrMagnitude < 0.01f) direction = transform.forward;
            direction.y = 0f;
            _direction = direction.normalized;

            if (melee) melee.CancelAttack();

            IsDashing = true;
            _elapsed = 0f;
            _dashDistance = distance * (_progress && _progress.HasMantle ? 1.12f : 1f);
            motor.SetDashVelocity(_direction * (_dashDistance / duration));
            if (ghostTrail) ghostTrail.Play(duration);
            if (iFrames && _health) _health.Invulnerable = true;
            PhaseNearbyEnemies();
        }

        void PhaseNearbyEnemies()
        {
            Vector3 center = _controller ? _controller.bounds.center : transform.position + Vector3.up;
            float radius = _controller ? _controller.radius + 0.8f : 1.3f;
            int count = Physics.OverlapSphereNonAlloc(center, radius, _nearby, enemyMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider enemy = _nearby[i];
                if (!enemy || enemy.transform.IsChildOf(transform) || Mathf.Abs(enemy.bounds.center.y - center.y) > 1.1f || !_ignoredEnemies.Add(enemy)) continue;
                for (int j = 0; j < _playerColliders.Length; j++)
                {
                    Collider playerCollider = _playerColliders[j];
                    if (!playerCollider || playerCollider == enemy) continue;
                    Physics.IgnoreCollision(playerCollider, enemy, true);
                    _ignoredPairs.Add(new IgnoredPair { Player = playerCollider, Enemy = enemy });
                }
            }
        }

        void EndDash()
        {
            IsDashing = false;
            if (_health) _health.Invulnerable = false;
            motor.EndDash();
            RestoreCollisions();
            _readyAt = Time.time + cooldown;
        }

        void RestoreCollisions()
        {
            for (int i = 0; i < _ignoredPairs.Count; i++)
            {
                IgnoredPair pair = _ignoredPairs[i];
                if (pair.Player && pair.Enemy)
                    Physics.IgnoreCollision(pair.Player, pair.Enemy, false);
            }
            _ignoredPairs.Clear();
            _ignoredEnemies.Clear();
        }

        void OnDisable()
        {
            if (IsDashing) EndDash();
            else RestoreCollisions();
            if (motor) motor.EndDash();
        }
    }
}
