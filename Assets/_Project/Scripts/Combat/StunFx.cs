using UnityEngine;
using UnityEngine.Rendering;

namespace Inanna.Combat
{
    /// <summary>Efeitos do atordoamento: onda no chão ao lançar e estrelas girando sobre quem ficou atordoado.</summary>
    public class StunFx : MonoBehaviour
    {
        static readonly Color StunColor = new(1f, 0.85f, 0.35f, 1f);
        static Material _material;

        static Material SharedMaterial =>
            _material ? _material : _material = new Material(Shader.Find("Sprites/Default")) { name = "Runtime_StunFx" };

        /// <summary>Anel que se expande pelo chão a partir de <paramref name="center"/>.</summary>
        public static void Shockwave(Vector3 center, float radius)
        {
            var go = new GameObject("StunShockwave");
            go.transform.position = center + Vector3.up * 0.06f;
            go.AddComponent<MeshFilter>().sharedMesh = OverlayMeshes.Ring(0.86f);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.AddComponent<StunWave>().Init(radius);
        }

        /// <summary>Mostra as estrelas sobre o alvo até o atordoamento acabar.</summary>
        public static void Attach(Transform target, float duration)
        {
            if (!target || duration <= 0f) return;
            StunFx fx = target.GetComponent<StunFx>();
            if (!fx) fx = target.gameObject.AddComponent<StunFx>();
            fx._until = Mathf.Max(fx._until, Time.time + duration);
            fx.Show(true);
        }

        public static void Detach(Transform target)
        {
            if (target && target.TryGetComponent(out StunFx fx)) fx._until = 0f;
        }

        float _until;
        Transform _halo;
        Health _health;
        MaterialPropertyBlock _block;

        void Show(bool visible)
        {
            if (visible && !_halo) BuildHalo();
            if (_halo) _halo.gameObject.SetActive(visible);
        }

        void BuildHalo()
        {
            _health = GetComponent<Health>();
            _block = new MaterialPropertyBlock();
            _halo = new GameObject("StunHalo").transform;
            Collider body = GetComponent<Collider>();
            float top = body ? body.bounds.max.y : transform.position.y + 2f;
            _halo.position = new Vector3(transform.position.x, top + 0.35f, transform.position.z);
            _halo.SetParent(transform, true);
            _halo.localScale = new Vector3(1f / transform.lossyScale.x, 1f / transform.lossyScale.y, 1f / transform.lossyScale.z);
            _block.SetColor("_Color", StunColor);
            _block.SetColor("_BaseColor", StunColor);
            for (int i = 0; i < 3; i++)
            {
                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(star.GetComponent<Collider>());
                star.transform.SetParent(_halo, false);
                float angle = i * Mathf.PI * 2f / 3f;
                star.transform.localPosition = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.4f;
                star.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                star.transform.localScale = Vector3.one * 0.16f;
                Renderer r = star.GetComponent<Renderer>();
                r.sharedMaterial = SharedMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.SetPropertyBlock(_block);
            }
        }

        void Update()
        {
            if (!_halo || !_halo.gameObject.activeSelf) return;
            if (Time.time >= _until || _health && _health.IsDead)
            {
                Show(false);
                return;
            }
            _halo.Rotate(0f, 360f * Time.deltaTime, 0f, Space.World);
            float bob = Mathf.Sin(Time.time * 6f) * 0.05f;
            foreach (Transform star in _halo) star.localPosition = new Vector3(star.localPosition.x, bob, star.localPosition.z);
        }

        /// <summary>Animação do anel da onda.</summary>
        class StunWave : MonoBehaviour
        {
            const float Duration = 0.4f;
            float _radius, _start;
            Renderer _renderer;
            MaterialPropertyBlock _block;

            public void Init(float radius)
            {
                _radius = radius;
                _start = Time.time;
                _renderer = GetComponent<Renderer>();
                _block = new MaterialPropertyBlock();
                Tick();
            }

            void Update()
            {
                if (_block == null) Destroy(gameObject);
                else Tick();
            }

            void Tick()
            {
                float t = Mathf.Clamp01((Time.time - _start) / Duration);
                float eased = 1f - (1f - t) * (1f - t);
                float r = Mathf.Lerp(0.4f, _radius, eased);
                transform.localScale = new Vector3(r, 1f, r);
                Color c = StunColor;
                c.a = 0.85f * (1f - t);
                _block.SetColor("_Color", c);
                _block.SetColor("_BaseColor", c);
                _renderer.SetPropertyBlock(_block);
                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}
