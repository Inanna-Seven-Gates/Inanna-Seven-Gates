using System;
using UnityEngine;

namespace Inanna.Combat
{
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Vector3 SourcePosition;
        public readonly Vector3 Direction;
        public readonly float Knockback;
        public readonly GameObject Source;
        public readonly bool IsMelee;

        public DamageInfo(float amount, Vector3 sourcePosition, Vector3 direction, float knockback, GameObject source, bool isMelee = false)
        {
            Amount = amount;
            SourcePosition = sourcePosition;
            Direction = direction;
            Knockback = knockback;
            Source = source;
            IsMelee = isMelee;
        }
    }

    public interface IDamageable
    {
        bool IsDead { get; }
        void TakeDamage(DamageInfo info);
    }

    public interface IStunnable
    {
        void Stun(float duration);
    }

    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] float maxHealth = 3f;
        [SerializeField] float invulnerabilityTime;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public bool IsDead { get; private set; }
        public bool Invulnerable { get; set; }
        public float DamageReceivedMultiplier { get; set; } = 1f;
        public Func<DamageInfo, float> DamageReceivedModifier { get; set; }
        public Action<DamageInfo> DamageBlocked { get; set; }

        public event Action<DamageInfo> Damaged;
        public event Action Died;
        public event Action<float, float> Changed;

        float _invulnerableUntil;

        void Awake() => Current = maxHealth;

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || Invulnerable || Time.time < _invulnerableUntil) return;

            float modifier = DamageReceivedModifier != null ? Mathf.Max(0f, DamageReceivedModifier(info)) : 1f;
            float amount = Mathf.Max(0f, info.Amount * DamageReceivedMultiplier * modifier);
            if (amount <= 0f)
            {
                DamageBlocked?.Invoke(info);
                return;
            }

            Current = Mathf.Max(0f, Current - amount);
            _invulnerableUntil = Time.time + invulnerabilityTime;

            DamageInfo appliedInfo = new DamageInfo(amount, info.SourcePosition, info.Direction, info.Knockback, info.Source, info.IsMelee);
            Damaged?.Invoke(appliedInfo);
            Changed?.Invoke(Current, maxHealth);

            if (Current <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }

        /// <summary>Morte direta, ignorando invulnerabilidade e redução de dano (ex.: cair no abismo).</summary>
        public void Kill(DamageInfo info)
        {
            if (IsDead) return;
            float amount = Current;
            Current = 0f;
            Damaged?.Invoke(new DamageInfo(amount, info.SourcePosition, info.Direction, 0f, info.Source, false));
            Changed?.Invoke(Current, maxHealth);
            IsDead = true;
            Died?.Invoke();
        }

        public void SetMaxHealth(float value, bool fillToMax)
        {
            maxHealth = Mathf.Max(1f, value);
            Current = fillToMax ? maxHealth : Mathf.Min(Current, maxHealth);
            Changed?.Invoke(Current, maxHealth);
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            Changed?.Invoke(Current, maxHealth);
        }

        public void ResetHealth()
        {
            IsDead = false;
            Current = maxHealth;
            Changed?.Invoke(Current, maxHealth);
        }
    }
}
