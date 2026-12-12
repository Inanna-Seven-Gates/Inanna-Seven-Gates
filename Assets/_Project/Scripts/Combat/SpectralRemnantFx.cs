using UnityEngine;

namespace Inanna.Combat
{
    /// <summary>Esfera espectral que sobe, acelera e voa até a Inanna. Provisório até a arte entregar o efeito.</summary>
    public class SpectralRemnantFx : MonoBehaviour
    {
        const float Duration = 0.7f;
        const float Arc = 0.8f;

        Transform _target;
        Vector3 _start;
        float _t;

        public static void Spawn(Vector3 from, Transform target, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SpectralRemnantFX";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = from;
            go.transform.localScale = Vector3.one * 0.25f;

            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            r.SetPropertyBlock(mpb);

            var fx = go.AddComponent<SpectralRemnantFx>();
            fx._target = target;
            fx._start = from;
        }

        void Update()
        {
            if (!_target) { Destroy(gameObject); return; }

            _t += Time.deltaTime / Duration;
            Vector3 end = _target.position + Vector3.up;

            Vector3 p = Vector3.Lerp(_start, end, _t * _t);   // começa devagar e acelera
            p.y += Mathf.Sin(Mathf.Clamp01(_t) * Mathf.PI) * Arc;
            transform.position = p;
            transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 0.1f, _t);

            if (_t >= 1f) Destroy(gameObject);
        }
    }
}
