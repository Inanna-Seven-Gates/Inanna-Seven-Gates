using System.Collections;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Leva a câmera até um ponto por alguns segundos e volta (ex.: mostrar a grade do santuário abrindo).
    /// Não mexe no script da câmera: desliga o componente que segue a Inanna, move a câmera mantendo o mesmo
    /// ângulo e religa no fim. Quando a câmera ganhar um jeito oficial de trocar o alvo, troque por ele.
    /// </summary>
    public class CameraFocusCue : MonoBehaviour
    {
        [Tooltip("A câmera (normalmente a Main Camera).")]
        [SerializeField] Transform cameraTransform;
        [Tooltip("O componente que faz a câmera seguir a Inanna (IsometricCameraFollow). Fica desligado durante o corte.")]
        [SerializeField] Behaviour cameraFollow;
        [Tooltip("A Inanna: a câmera volta para ela.")]
        [SerializeField] Transform player;
        [Tooltip("O que a câmera mostra.")]
        [SerializeField] Transform focusPoint;
        [SerializeField, Min(0.05f)] float travelSeconds = 0.7f;
        [SerializeField, Min(0f)] float holdSeconds = 1.6f;

        Coroutine _playing;

        public void Play()
        {
            if (!isActiveAndEnabled || !cameraTransform || !cameraFollow || !player || !focusPoint) return;
            if (_playing != null) return;
            _playing = StartCoroutine(PlayRoutine());
        }

        IEnumerator PlayRoutine()
        {
            // Mesma distância e ângulo que a câmera tem agora em relação à Inanna.
            var offset = cameraTransform.position - player.position;
            cameraFollow.enabled = false;

            yield return Move(() => player.position + offset, () => focusPoint.position + offset);
            yield return new WaitForSeconds(holdSeconds);
            yield return Move(() => focusPoint.position + offset, () => player.position + offset);
            _playing = null;
            cameraFollow.enabled = true;
        }

        IEnumerator Move(System.Func<Vector3> from, System.Func<Vector3> to)
        {
            for (float t = 0f; t < travelSeconds; t += Time.deltaTime)
            {
                cameraTransform.position = Vector3.Lerp(from(), to(), Mathf.SmoothStep(0f, 1f, t / travelSeconds));
                yield return null;
            }
            cameraTransform.position = to();
        }

        // Corte interrompido: a câmera volta a seguir a Inanna, senão ela fica parada no santuário.
        void OnDisable() => Finish();

        void Finish()
        {
            if (_playing != null) StopCoroutine(_playing);
            _playing = null;
            if (cameraFollow) cameraFollow.enabled = true;
        }
    }
}
