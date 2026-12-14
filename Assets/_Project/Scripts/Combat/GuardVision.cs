using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Inanna.Player;

namespace Inanna.Combat
{
    /// <summary>
    /// Transforma um Gidim em guarda: patrulha uma rota, só enxerga dentro de um cone desenhado no chão
    /// (recortado pelas paredes) e demora um instante para reagir, enquanto a suspeita enche (o cone vai do
    /// amarelo ao vermelho). O Manto esconde a Inanna do cone. Com lanterna, o cone é a luz do guarda.
    /// Ao notar a Inanna, avisa os guardas próximos e luta normalmente; ao perdê-la, volta para a patrulha.
    /// </summary>
    [RequireComponent(typeof(GidimAIBase))]
    public class GuardVision : MonoBehaviour, IGuardBehaviour
    {
        static readonly List<GuardVision> All = new();

        [Header("Visão")]
        [SerializeField] float viewDistance = 8f;
        [Range(10f, 180f)] [SerializeField] float viewAngle = 80f;
        [Tooltip("Tempo vendo a Inanna até o guarda reagir.")]
        [SerializeField] float suspicionTime = 0.8f;
        [Tooltip("Perto assim, o guarda percebe mesmo de costas (a não ser com o Manto).")]
        [SerializeField] float closeDetectRadius = 1.6f;
        [SerializeField] float alertNearbyRadius = 9f;
        [SerializeField] LayerMask obstructionMask = ~((1 << 2) | (1 << 10) | (1 << 11));

        [Header("Patrulha")]
        [Tooltip("Pontos da rota. Vazio: vai e volta numa linha a partir de onde o guarda começa.")]
        [SerializeField] Transform[] route = System.Array.Empty<Transform>();
        [SerializeField] float patrolLength = 7f;
        [Tooltip("Direção da patrulha automática (zero = para onde o guarda está virado).")]
        [SerializeField] Vector3 patrolAxis;
        [Range(0.2f, 1f)] [SerializeField] float patrolSpeedMultiplier = 0.5f;
        [SerializeField] float waitAtPoint = 1.4f;

        [Header("Lanterna")]
        [SerializeField] bool lantern;
        [SerializeField] Color lanternColor = new(1f, 0.78f, 0.45f, 1f);
        [SerializeField] float lanternIntensity = 9f;

        [Header("Cone no chão")]
        [SerializeField] bool showCone = true;
        [SerializeField] Color calmColor = new(1f, 0.85f, 0.4f, 0.16f);
        [SerializeField] Color alertColor = new(1f, 0.2f, 0.12f, 0.32f);
        [SerializeField] int coneSegments = 22;

        [Header("Som")]
        [SerializeField] Inanna.Audio.SoundEffect spottedSound = new();

        GidimAIBase _ai;
        Health _health;
        Transform _player;
        Collider _playerCollider;
        PlayerProgress _progress;
        readonly List<Vector3> _points = new();
        int _pointIndex;
        int _direction = 1;
        float _waitUntil;
        float _suspicion;
        bool _alerted;
        bool _hadTarget;
        GameObject _cone;
        Mesh _coneMesh;
        MeshRenderer _coneRenderer;
        MaterialPropertyBlock _block;
        Vector3[] _vertices;
        Light _spot, _glow;
        static Material _coneMaterial;

        /// <summary>Usado pela <c>GuardPatrolZone</c> ao criar o guarda em tempo de execução.</summary>
        public void Configure(float distance, float angle, float length, Vector3 axis, bool withLantern)
        {
            viewDistance = distance;
            viewAngle = angle;
            patrolLength = length;
            patrolAxis = axis;
            lantern = withLantern;
        }

        void Awake()
        {
            _ai = GetComponent<GidimAIBase>();
            _ai.Guard = this;
            _health = GetComponent<Health>();
            if (_health)
            {
                _health.Damaged += OnDamaged;
                _health.Died += OnDied;
            }
        }

        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            if (_cone) _cone.SetActive(false);
        }

        void Start()
        {
            BuildRoute();
            if (showCone) BuildCone();
            if (lantern) BuildLantern();
        }

        void OnDestroy()
        {
            if (_health)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= OnDied;
            }
            if (_cone) Destroy(_cone);
            if (_coneMesh) Destroy(_coneMesh);
            if (_ai && ReferenceEquals(_ai.Guard, this)) _ai.Guard = null;
        }

        void OnDamaged(DamageInfo _) => Alert();

        void OnDied()
        {
            if (_cone) _cone.SetActive(false);
            if (_spot) _spot.enabled = false;
            if (_glow) _glow.enabled = false;
            enabled = false;
        }

        public bool CanSpot() => _alerted;

        /// <summary>Nota a Inanna na hora (levou dano ou um guarda vizinho deu o alarme).</summary>
        public void Alert()
        {
            if (_alerted) return;
            _alerted = true;
            _suspicion = 1f;
        }

        // ---------------- Patrulha ----------------
        void BuildRoute()
        {
            _points.Clear();
            foreach (Transform point in route)
                if (point) _points.Add(point.position);
            if (_points.Count > 0) return;

            Vector3 axis = patrolAxis.sqrMagnitude > 0.01f ? patrolAxis : transform.forward;
            axis.y = 0f;
            axis = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.forward;
            Vector3 origin = transform.position;
            _points.Add(PatrolEnd(origin, axis));
            _points.Add(PatrolEnd(origin, -axis));
        }

        Vector3 PatrolEnd(Vector3 origin, Vector3 axis)
        {
            if (!NavMesh.SamplePosition(origin, out NavMeshHit start, 3f, NavMesh.AllAreas)) return origin + axis * patrolLength * 0.5f;
            Vector3 target = start.position + axis * (patrolLength * 0.5f);
            if (NavMesh.Raycast(start.position, target, out NavMeshHit hit, NavMesh.AllAreas))
                target = hit.position - axis * 0.6f;
            return target;
        }

        public void TickPatrol()
        {
            if (_points.Count == 0) return;
            if (_suspicion > 0.25f && _player)
            {
                // Desconfiado: para e olha para onde viu algo.
                _ai.GuardStop();
                Vector3 look = _player.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) _ai.GuardFace(look);
                return;
            }
            if (Time.time < _waitUntil) return;

            Vector3 target = _points[_pointIndex];
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.magnitude <= 0.7f)
            {
                _waitUntil = Time.time + waitAtPoint;
                _ai.GuardStop();
                if (_points.Count == 2 || route.Length == 0)
                {
                    if (_pointIndex + _direction >= _points.Count || _pointIndex + _direction < 0) _direction = -_direction;
                    _pointIndex += _direction;
                }
                else _pointIndex = (_pointIndex + 1) % _points.Count;
                return;
            }
            _ai.GuardMoveTo(target, patrolSpeedMultiplier);
            _ai.GuardFace(flat);
        }

        // ---------------- Visão ----------------
        void Update()
        {
            if (!_player && !FindPlayer()) return;

            bool fighting = _ai.HasTarget;
            if (_hadTarget && !fighting)
            {
                // Perdeu a Inanna (Manto, distância): volta a patrulhar do zero.
                _alerted = false;
                _suspicion = 0f;
                _waitUntil = Time.time + waitAtPoint;
            }
            if (!_hadTarget && fighting) spottedSound.Play(transform.position);
            _hadTarget = fighting;

            if (!fighting && !_alerted)
            {
                bool seen = PlayerInView(out bool close);
                if (close) _suspicion = 1f;
                else if (seen) _suspicion += Time.deltaTime / Mathf.Max(0.05f, suspicionTime) * (1.5f - DistanceFactor() * 0.8f);
                else _suspicion -= Time.deltaTime * 0.4f;
                _suspicion = Mathf.Clamp01(_suspicion);
                if (_suspicion >= 1f)
                {
                    Alert();
                    foreach (GuardVision other in All)
                        if (other != this && other._ai && Vector3.Distance(other.transform.position, transform.position) <= alertNearbyRadius)
                            other.Alert();
                }
            }
        }

        void LateUpdate()
        {
            if (_cone) UpdateCone();
        }

        bool FindPlayer()
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (!go) return false;
            _player = go.transform;
            _playerCollider = go.GetComponent<Collider>();
            _progress = go.GetComponent<PlayerProgress>();
            return true;
        }

        Vector3 Eye => new(transform.position.x, FeetY + 1.1f, transform.position.z);

        float FeetY
        {
            get
            {
                Collider body = GetComponent<Collider>();
                return body ? body.bounds.min.y : transform.position.y;
            }
        }

        float DistanceFactor()
        {
            if (!_player) return 1f;
            Vector3 d = _player.position - transform.position;
            d.y = 0f;
            return Mathf.Clamp01(d.magnitude / Mathf.Max(0.1f, viewDistance));
        }

        bool PlayerInView(out bool close)
        {
            close = false;
            if (_progress && _progress.IsInvisible) return false;
            Health playerHealth = _player.GetComponent<Health>();
            if (playerHealth && playerHealth.IsDead) return false;

            Vector3 target = _playerCollider && _playerCollider.enabled ? _playerCollider.bounds.center : _player.position + Vector3.up;
            Vector3 eye = Eye;
            if (Mathf.Abs(target.y - eye.y) > 2.2f) return false;
            Vector3 flat = target - eye;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance <= closeDetectRadius)
            {
                close = true;
                return true;
            }
            if (distance > viewDistance) return false;
            if (Vector3.Angle(transform.forward, flat) > viewAngle * 0.5f) return false;
            Vector3 toTarget = target - eye;
            return !Physics.Raycast(eye, toTarget.normalized, toTarget.magnitude, obstructionMask, QueryTriggerInteraction.Ignore);
        }

        // ---------------- Cone e lanterna ----------------
        void BuildCone()
        {
            _coneMaterial ??= new Material(Shader.Find("Sprites/Default")) { name = "Runtime_GuardCone" };
            _cone = new GameObject(name + "_Visao");
            _cone.AddComponent<MeshFilter>().sharedMesh = _coneMesh = new Mesh { name = "GuardCone" };
            _coneMesh.MarkDynamic();
            _coneRenderer = _cone.AddComponent<MeshRenderer>();
            _coneRenderer.sharedMaterial = _coneMaterial;
            _coneRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _coneRenderer.receiveShadows = false;
            _block = new MaterialPropertyBlock();

            int segments = Mathf.Max(4, coneSegments);
            _vertices = new Vector3[segments + 2];
            var triangles = new int[segments * 3];
            for (int i = 0; i < segments; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
            _coneMesh.vertices = _vertices;
            _coneMesh.triangles = triangles;
        }

        void UpdateCone()
        {
            bool visible = enabled && _health && !_health.IsDead && !_ai.HasTarget;
            if (_cone.activeSelf != visible) _cone.SetActive(visible);
            if (!visible) return;

            Vector3 eye = Eye;
            float floor = FeetY + 0.06f;
            _cone.transform.SetPositionAndRotation(new Vector3(eye.x, floor, eye.z), Quaternion.identity);
            int segments = _vertices.Length - 2;
            _vertices[0] = Vector3.zero;
            float half = viewAngle * 0.5f;
            for (int i = 0; i <= segments; i++)
            {
                float angle = Mathf.Lerp(-half, half, (float)i / segments);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * Flat(transform.forward);
                float reach = viewDistance;
                if (Physics.Raycast(eye, direction, out RaycastHit hit, viewDistance, obstructionMask, QueryTriggerInteraction.Ignore))
                    reach = hit.distance;
                Vector3 point = direction * reach;
                _vertices[i + 1] = new Vector3(point.x, 0f, point.z);
            }
            _coneMesh.vertices = _vertices;
            _coneMesh.RecalculateBounds();

            Color color = Color.Lerp(calmColor, alertColor, _suspicion);
            if (lantern) color.a *= 0.7f;
            _block.SetColor("_Color", color);
            _block.SetColor("_BaseColor", color);
            _coneRenderer.SetPropertyBlock(_block);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        void BuildLantern()
        {
            var holder = new GameObject("Lanterna").transform;
            holder.SetParent(transform, false);
            holder.position = new Vector3(transform.position.x, FeetY + 1.7f, transform.position.z) + transform.forward * 0.35f;
            holder.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(32f, transform.right) * transform.forward, Vector3.up);

            _spot = holder.gameObject.AddComponent<Light>();
            _spot.type = LightType.Spot;
            _spot.color = lanternColor;
            _spot.intensity = lanternIntensity;
            _spot.range = viewDistance + 3f;
            _spot.spotAngle = viewAngle + 8f;
            _spot.innerSpotAngle = viewAngle * 0.6f;
            _spot.shadows = LightShadows.None;

            var glowObject = new GameObject("Brilho");
            glowObject.transform.SetParent(holder, false);
            _glow = glowObject.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.color = lanternColor;
            _glow.intensity = lanternIntensity * 0.25f;
            _glow.range = 2.6f;
            _glow.shadows = LightShadows.None;

            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bulb.GetComponent<Collider>());
            bulb.name = "Lanterna_Visual";
            bulb.transform.SetParent(holder, false);
            bulb.transform.localScale = Vector3.one * 0.22f;
            var renderer = bulb.GetComponent<Renderer>();
            _coneMaterial ??= new Material(Shader.Find("Sprites/Default")) { name = "Runtime_GuardCone" };
            renderer.sharedMaterial = _coneMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", lanternColor);
            renderer.SetPropertyBlock(block);
        }
    }
}
