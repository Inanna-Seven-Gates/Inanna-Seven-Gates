using Inanna.Combat;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Toca a música da Neti quando a Inanna entra na área da luta e volta para a de exploração
    /// quando a Neti morre. Para lutas fora de sala de combate (na sala, a própria sala troca a música).
    /// Precisa de um Collider marcado como trigger no mesmo objeto.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class BossMusicZone : MonoBehaviour
    {
        [SerializeField] MusicPlayer music;
        [Tooltip("Vida da Neti (ou de outro chefe) desta luta.")]
        [SerializeField] Health boss;

        int _playerLayer;

        void Awake() => _playerLayer = LayerMask.NameToLayer("Player");

        void OnEnable()
        {
            if (boss) boss.Died += OnBossDied;
        }

        void OnDisable()
        {
            if (boss) boss.Died -= OnBossDied;
        }

        void OnTriggerEnter(Collider other)
        {
            if (other.gameObject.layer != _playerLayer || !music || !boss || boss.IsDead) return;
            music.PlayBoss();
        }

        void OnBossDied()
        {
            if (music) music.PlayExplore();
        }
    }
}
