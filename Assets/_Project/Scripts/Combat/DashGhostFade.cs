using UnityEngine;

namespace Inanna.Combat
{
    /// <summary>Desvanece as malhas temporárias deixadas durante o dash.</summary>
    public class DashGhostFade : MonoBehaviour
    {
        Renderer[] _renderers;
        Color _color;
        float _duration;
        float _started;

        public void Initialize(Renderer[] renderers, Color color, float duration)
        {
            _renderers = renderers;
            _color = color;
            _duration = Mathf.Max(0.01f, duration);
            _started = Time.time;
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - _started) / _duration);
            Color color = _color;
            color.a *= 1f - t;
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            foreach (Renderer renderer in _renderers)
                if (renderer) renderer.SetPropertyBlock(block);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
