using Inanna.Combat;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Som de levar dano e de morrer, pelos eventos do <see cref="Health"/> do mesmo objeto.
    /// Serve para a Inanna e para os inimigos (cada prefab com os seus sons).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class HealthSounds : MonoBehaviour
    {
        [SerializeField] SoundEffect damaged = new SoundEffect();
        [SerializeField] SoundEffect died = new SoundEffect();

        Health _health;

        void Awake() => _health = GetComponent<Health>();

        void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
        }

        void OnDamaged(DamageInfo _) => damaged.Play(transform.position);

        void OnDied() => died.Play(transform.position);
    }
}
