using System;
using System.Collections.Generic;
using UnityEngine;
using Inanna.CameraSystem;
using Inanna.Player;

namespace Inanna.Combat
{
    public class PlayerMelee : MonoBehaviour
    {
        [SerializeField] PlayerInputReader input;
        [SerializeField] PlayerMotor motor;
        [SerializeField] PlayerAim aim;
        [SerializeField] GiharLoadout loadout;
        [SerializeField] GiharThrow thrower;
        [SerializeField] PlayerProgress progress;
        [SerializeField] IsometricCameraFollow cameraFollow;
        [SerializeField] LayerMask targetMask;
        [SerializeField] LayerMask obstructionMask = (1 << 0) | (1 << 8) | (1 << 9);
        [SerializeField] float floorHeightTolerance = 1.1f;

        [Header("Gihar")]
        [SerializeField] float range = 2.5f;
        [SerializeField] float damage = 12f;
        [SerializeField] float giharAttacksPerSecond = 1.6f;

        [Header("Cetro de Medição")]
        [SerializeField] float scepterRange = 4f;
        [SerializeField] float scepterDamage = 18f;
        [SerializeField] float scepterAttacksPerSecond = 0.9f;

        [Header("Bracelete")]
        [SerializeField] float braceletDamageMultiplier = 1.5f;
        [SerializeField] float braceletAttackSpeedMultiplier = 1.25f;

        [Header("Stun em área")]
        [SerializeField] float stunRadius = 4.5f;
        [SerializeField] float stunDuration = 3.5f;
        [SerializeField] float stunCooldown = 8f;

        [Header("Manto")]
        [Tooltip("Por quanto tempo depois de sair do Manto o bônus de dano ainda vale, se o primeiro golpe não ferir ninguém.")]
        [SerializeField] float ambushGraceTime = 2f;

        [Header("Golpe")]
        [Range(30f, 360f)] [SerializeField] float arcAngle = 120f;
        [SerializeField] float knockback = 6f;
        [SerializeField] float windup = 0.08f;
        [SerializeField] float active = 0.12f;
        [SerializeField] float recovery = 0.18f;
        [SerializeField] float inputBuffer = 0.2f;
        [Range(0f, 1f)] [SerializeField] float moveSpeedDuringAttack = 0.35f;

        [Header("Feedback")]
        [SerializeField] float hitStopDuration = 0.05f;
        [SerializeField] float shakeAmplitude = 0.08f;
        [SerializeField] float shakeDuration = 0.1f;
        [SerializeField] Material swingMaterial;
        [SerializeField] float swingVisualYOffset = -0.9f;

        public bool IsAttacking => _state != State.Idle;
        public bool UsingGihar => _weapon == Weapon.Gihar;
        public bool UsingScepter => _weapon == Weapon.Scepter;
        public string WeaponLabel => UsingGihar ? "Gihar" : "Cetro";
        public float StunCooldownDuration => stunCooldown;
        public float StunCooldownRemaining => Mathf.Max(0f, _stunReadyAt - Time.time);
        public bool CanUseAreaStun => UsingScepter && progress && progress.HasScepter && progress.HasRing;
        public float GiharDamageMultiplier => progress && progress.HasBracelet ? braceletDamageMultiplier : 1f;
        public event Action<bool> WeaponChanged;

        enum State { Idle, Windup, Active, Recovery }
        enum Weapon { Gihar, Scepter }

        State _state = State.Idle;
        Weapon _weapon = Weapon.Gihar;
        float _stateEnd;
        float _bufferedUntil = -1f;
        float _stunReadyAt;
        float _currentRange;
        float _currentDamage;
        float _currentWindup;
        float _currentActive;
        float _currentRecovery;
        Vector3 _swingDir = Vector3.forward;
        bool _shookThisSwing;
        float _ambushMultiplier = 1f;
        float _ambushUntil;
        bool _ambushLanded;

        readonly HashSet<IDamageable> _hitThisSwing = new();
        readonly HashSet<IStunnable> _stunnedThisCast = new();
        readonly Collider[] _buffer = new Collider[64];
        GameObject _visual;
        PotionUser _potions;
        CharacterController _controller;

        void Awake()
        {
            if (!input) input = GetComponent<PlayerInputReader>();
            if (!motor) motor = GetComponent<PlayerMotor>();
            if (!aim) aim = GetComponent<PlayerAim>();
            if (!loadout) loadout = GetComponent<GiharLoadout>();
            if (!thrower) thrower = GetComponent<GiharThrow>();
            if (!progress) progress = GetComponent<PlayerProgress>();
            _potions = GetComponent<PotionUser>();
            _controller = GetComponent<CharacterController>();
            if (!cameraFollow && Camera.main) cameraFollow = Camera.main.GetComponent<IsometricCameraFollow>();
            BuildVisual();
        }

        bool Blocked => (thrower && thrower.IsAiming) || (_potions && _potions.IsDrinking);
        bool CanMelee => UsingScepter ? progress && progress.HasScepter : !loadout || loadout.CanMelee;

        void Update()
        {
            HandleWeaponSelection();

            if (input.ThrowPressed && CanUseAreaStun && Time.time >= _stunReadyAt && _state == State.Idle && !Blocked)
            {
                _bufferedUntil = -1f;
                StartAreaStun();
                return;
            }

            if (input.AttackPressed && !Blocked) _bufferedUntil = Time.time + inputBuffer;

            switch (_state)
            {
                case State.Idle:
                    if (Time.time < _bufferedUntil && CanMelee && !Blocked) StartSwing();
                    break;
                case State.Windup:
                    KeepFacing();
                    if (Time.time >= _stateEnd) EnterActive();
                    break;
                case State.Active:
                    KeepFacing();
                    DoHitCheck();
                    if (Time.time >= _stateEnd) EnterRecovery();
                    break;
                case State.Recovery:
                    if (Time.time >= _stateEnd) EnterIdle();
                    break;
            }

            if (UsingScepter && (!progress || !progress.HasScepter)) SetWeapon(Weapon.Gihar);
        }

        void HandleWeaponSelection()
        {
            if (Blocked || _state != State.Idle || !input.SelectWeaponPressed) return;
            if (!progress || !progress.HasScepter)
            {
                SetWeapon(Weapon.Gihar);
                return;
            }
            SetWeapon(UsingGihar ? Weapon.Scepter : Weapon.Gihar);
        }

        void SetWeapon(Weapon weapon)
        {
            if (weapon == Weapon.Scepter && (!progress || !progress.HasScepter)) weapon = Weapon.Gihar;
            if (_weapon == weapon) return;
            _weapon = weapon;
            WeaponChanged?.Invoke(UsingScepter);
        }

        public void CancelAttack()
        {
            if (_state == State.Idle) return;
            ShowVisual(false);
            _bufferedUntil = -1f;
            EnterIdle();
        }

        void StartSwing()
        {
            _bufferedUntil = -1f;
            _swingDir = aim.AimDirection;

            float attackSpeed = UsingScepter ? scepterAttacksPerSecond : giharAttacksPerSecond;
            bool hasBracelet = progress && progress.HasBracelet;
            if (hasBracelet) attackSpeed *= braceletAttackSpeedMultiplier;

            float cycleDuration = 1f / Mathf.Max(0.01f, attackSpeed);
            float phaseScale = cycleDuration / Mathf.Max(0.01f, windup + active + recovery);
            _currentWindup = windup * phaseScale;
            _currentActive = active * phaseScale;
            _currentRecovery = recovery * phaseScale;
            _currentRange = UsingScepter ? scepterRange : range;
            _currentDamage = UsingScepter ? scepterDamage : damage;
            if (hasBracelet) _currentDamage *= braceletDamageMultiplier;
            if (progress)
            {
                float ambush = progress.ConsumeMantleAmbushDamageMultiplier();
                if (ambush > 1f)
                {
                    _ambushMultiplier = ambush;
                    _ambushUntil = Time.time + ambushGraceTime;
                }
            }

            _state = State.Windup;
            _stateEnd = Time.time + _currentWindup;
            _shookThisSwing = false;
            motor.SpeedMultiplier = moveSpeedDuringAttack;
            KeepFacing();
        }

        void StartAreaStun()
        {
            _stunReadyAt = Time.time + stunCooldown;
            _state = State.Recovery;
            float attackSpeed = scepterAttacksPerSecond;
            if (progress && progress.HasBracelet) attackSpeed *= braceletAttackSpeedMultiplier;
            _stateEnd = Time.time + Mathf.Min(0.45f, 1f / Mathf.Max(0.01f, attackSpeed));
            motor.SpeedMultiplier = moveSpeedDuringAttack;
            motor.FaceDirectionThisFrame(aim.AimDirection);

            _stunnedThisCast.Clear();
            Vector3 feet = transform.position;
            if (_controller) feet.y = _controller.bounds.min.y;
            int count = Physics.OverlapSphereNonAlloc(transform.position, stunRadius, _buffer, targetMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider collider = _buffer[i];
                if (!CanReachTarget(collider)) continue;
                IStunnable target = collider.GetComponentInParent<IStunnable>();
                if (target != null && _stunnedThisCast.Add(target)) target.Stun(stunDuration);
            }
            StunFx.Shockwave(feet, stunRadius);

            if (cameraFollow) cameraFollow.Shake(shakeAmplitude, shakeDuration);
        }

        void EnterActive()
        {
            _state = State.Active;
            _stateEnd = Time.time + _currentActive;
            _hitThisSwing.Clear();
            ShowVisual(true);
        }

        void EnterRecovery()
        {
            _state = State.Recovery;
            _stateEnd = Time.time + _currentRecovery;
            ShowVisual(false);
            if (_ambushLanded) _ambushMultiplier = 1f;
            _ambushLanded = false;
        }

        void EnterIdle()
        {
            _state = State.Idle;
            motor.SpeedMultiplier = 1f;
        }

        void KeepFacing() => motor.FaceDirectionThisFrame(_swingDir);

        void DoHitCheck()
        {
            Vector3 origin = transform.position;
            int count = Physics.OverlapSphereNonAlloc(origin, _currentRange, _buffer, targetMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider collider = _buffer[i];
                if (!CanReachTarget(collider)) continue;
                IDamageable target = collider.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead || !_hitThisSwing.Add(target)) continue;

                Vector3 to = collider.bounds.center - origin;
                to.y = 0f;
                float distance = to.magnitude;
                Vector3 direction = distance > 0.001f ? to / distance : _swingDir;
                if (distance > 0.6f && Vector3.Angle(_swingDir, direction) > arcAngle * 0.5f + 10f)
                {
                    _hitThisSwing.Remove(target);
                    continue;
                }

                float amount = _currentDamage;
                // O bônus do Manto só é gasto num golpe que de fato fere (escudo do Neti não conta).
                if (_ambushMultiplier > 1f && Time.time <= _ambushUntil && !(target is Health { Invulnerable: true }))
                {
                    amount *= _ambushMultiplier;
                    _ambushLanded = true;
                }
                target.TakeDamage(new DamageInfo(amount, origin, direction, knockback, gameObject, true));
                OnHitLanded();
            }
        }

        bool CanReachTarget(Collider collider)
        {
            if (!collider) return false;
            Vector3 playerCenter = _controller ? _controller.bounds.center : transform.position + Vector3.up;
            Vector3 targetCenter = collider.bounds.center;
            if (Mathf.Abs(targetCenter.y - playerCenter.y) > floorHeightTolerance) return false;
            Vector3 origin = playerCenter;
            Vector3 direction = targetCenter - origin;
            float distance = direction.magnitude;
            if (distance <= 0.1f) return true;
            return !Physics.Raycast(origin, direction / distance, distance, obstructionMask, QueryTriggerInteraction.Ignore);
        }

        void OnHitLanded()
        {
            if (_shookThisSwing) return;
            _shookThisSwing = true;
            if (cameraFollow) cameraFollow.Shake(shakeAmplitude, shakeDuration);
            HitStop.Play(hitStopDuration);
        }

        void OnDisable()
        {
            if (motor) motor.SpeedMultiplier = 1f;
        }

        void BuildVisual()
        {
            if (!swingMaterial) return;
            _visual = new GameObject("SwingVisual");
            _visual.transform.SetParent(transform, false);
            PlayerOverlayVisual.Mark(_visual);
            _visual.transform.localPosition = new Vector3(0f, swingVisualYOffset, 0f);
            const int segments = 20;
            var vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            float half = arcAngle * 0.5f * Mathf.Deg2Rad;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(-half, half, i / (float)segments);
                vertices[i + 1] = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            }
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            var mesh = new Mesh { name = "SwingFan" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            _visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = _visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = swingMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _visual.SetActive(false);
        }

        void ShowVisual(bool show)
        {
            if (!_visual) return;
            if (show)
            {
                _visual.transform.rotation = Quaternion.LookRotation(_swingDir, Vector3.up);
                _visual.transform.localScale = new Vector3(_currentRange, 1f, _currentRange);
            }
            _visual.SetActive(show);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.9f);
            Vector3 forward = Application.isPlaying ? _swingDir : transform.forward;
            Vector3 position = transform.position;
            Quaternion left = Quaternion.AngleAxis(-arcAngle * 0.5f, Vector3.up);
            Quaternion right = Quaternion.AngleAxis(arcAngle * 0.5f, Vector3.up);
            Gizmos.DrawLine(position, position + left * forward * range);
            Gizmos.DrawLine(position, position + right * forward * range);
            Gizmos.DrawWireSphere(position, range);
            Gizmos.DrawWireSphere(position, stunRadius);
        }
    }
}
