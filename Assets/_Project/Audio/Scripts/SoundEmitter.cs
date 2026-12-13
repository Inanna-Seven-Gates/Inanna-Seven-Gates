using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Som para ligar em qualquer UnityEvent do Inspector (ex.: onBroken da parede falsa, onFired do lançador).
    /// </summary>
    public class SoundEmitter : MonoBehaviour
    {
        [SerializeField] SoundEffect sound = new SoundEffect();
        [Tooltip("Ligado: soa igual em qualquer lugar (aviso). Desligado: soa no ponto deste objeto.")]
        [SerializeField] bool ignoreDistance;

        public void Play()
        {
            if (ignoreDistance) sound.Play2D();
            else sound.Play(transform.position);
        }
    }
}
