using UnityEngine;
using UnityEngine.Rendering;

namespace Inanna.Combat
{
    /// <summary>Flecha espectral do Gidim Arqueiro: voa em linha reta, brilha, deixa rastro e é bloqueada por obstáculos.</summary>
    public class GidimArrowProjectile : MonoBehaviour
    {
        [SerializeField] float speed = 11f;
        [SerializeField] float damage = 10f;
        [SerializeField] float knockback = 2f;
        [SerializeField] float radius = 0.25f;
        [SerializeField] float maxDistance = 16f;
        [SerializeField] LayerMask playerMask = 1 << 10;
        [SerializeField] LayerMask obstructionMask = (1 << 0) | (1 << 8) | (1 << 9);

        static Mesh _cube;
        static Material _bodyMaterial;
        static Material _trailMaterial;

        Vector3 _direction;
        float _travelled;
        bool _launched;

        public static GidimArrowProjectile Spawn(Vector3 origin, Vector3 direction, float speed, float damage,
            float maxDistance, float radius, Color color)
        {
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            var root = new GameObject("FlechaEspectral");
            root.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction));

            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            AddPart(root.transform, new Vector3(0f, 0f, -0.3f), Quaternion.identity, new Vector3(0.07f, 0.07f, 0.9f), block);
            AddPart(root.transform, new Vector3(0f, 0f, 0.2f), Quaternion.Euler(0f, 45f, 0f), new Vector3(0.24f, 0.09f, 0.24f), block);

            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = TrailMaterial;
            trail.time = 0.25f;
            trail.minVertexDistance = 0.05f;
            trail.widthMultiplier = 0.2f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;

            GidimArrowProjectile projectile = root.AddComponent<GidimArrowProjectile>();
            projectile.maxDistance = maxDistance;
            projectile.radius = radius;
            projectile.Launch(direction, speed, damage);
            return projectile;
        }

        static void AddPart(Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, MaterialPropertyBlock block)
        {
            var part = new GameObject("Parte");
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(position, rotation);
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = CubeMesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = BodyMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.SetPropertyBlock(block);
        }

        static Mesh CubeMesh
        {
            get
            {
                if (_cube) return _cube;
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _cube = temp.GetComponent<MeshFilter>().sharedMesh;
                DestroyImmediate(temp);
                return _cube;
            }
        }

        static Material BodyMaterial
        {
            get
            {
                if (_bodyMaterial) return _bodyMaterial;
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (!shader) shader = Shader.Find("Sprites/Default");
                return _bodyMaterial = new Material(shader) { name = "Runtime_ArrowBody" };
            }
        }

        static Material TrailMaterial =>
            _trailMaterial ? _trailMaterial : (_trailMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Runtime_ArrowTrail" });

        public void Launch(Vector3 direction, float projectileSpeed, float projectileDamage)
        {
            speed = projectileSpeed;
            damage = projectileDamage;
            _direction = direction.normalized;
            _launched = true;
            if (_direction.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(_direction);
        }

        void Update()
        {
            if (!_launched) return;
            float step = speed * Time.deltaTime;
            if (Physics.SphereCast(transform.position, radius, _direction, out RaycastHit hit, step,
                playerMask | obstructionMask, QueryTriggerInteraction.Ignore))
            {
                if (((1 << hit.collider.gameObject.layer) & playerMask.value) != 0)
                {
                    Health target = hit.collider.GetComponentInParent<Health>();
                    if (target && !target.IsDead)
                        target.TakeDamage(new DamageInfo(damage, transform.position, _direction, knockback, gameObject));
                }
                Destroy(gameObject);
                return;
            }

            transform.position += _direction * step;
            _travelled += step;
            if (_travelled >= maxDistance) Destroy(gameObject);
        }
    }
}
