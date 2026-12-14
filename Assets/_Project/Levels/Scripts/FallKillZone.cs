using UnityEngine;
using Inanna.Combat;

namespace Inanna.Levels
{
    /// <summary>
    /// Abismo: quem estiver dentro da área (vista de cima) e abaixo da altura deste objeto morre na hora, sem depender
    /// de trigger nem de redução de dano. Serve para os vazios em que a Inanna poderia cair e ficar presa lá embaixo.
    /// </summary>
    public class FallKillZone : MonoBehaviour
    {
        [Tooltip("Largura (x) e comprimento (z) da área. A altura de morte é a posição Y deste objeto.")]
        [SerializeField] Vector2 size = new(90f, 180f);

        Health _player;

        void Update()
        {
            if (!_player)
            {
                GameObject found = GameObject.FindGameObjectWithTag("Player");
                if (!found || !(_player = found.GetComponent<Health>())) return;
            }
            if (_player.IsDead) return;

            Vector3 p = _player.transform.position;
            Vector3 c = transform.position;
            if (p.y > c.y || Mathf.Abs(p.x - c.x) > size.x * 0.5f || Mathf.Abs(p.z - c.z) > size.y * 0.5f) return;
            _player.Kill(new DamageInfo(_player.Current, p + Vector3.down, Vector3.up, 0f, gameObject));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.5f);
            Gizmos.DrawWireCube(transform.position, new Vector3(size.x, 0.1f, size.y));
        }
    }
}
