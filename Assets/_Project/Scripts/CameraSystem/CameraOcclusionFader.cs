using System.Collections.Generic;
using UnityEngine;

namespace Inanna.CameraSystem
{
    /// <summary>
    /// Evita que o cenário tape a Inanna como em jogos isométricos (Tunic, Death's Door): as paredes da layer
    /// "Occluder" usam uma cópia do Lit que abre um recorte circular com borda pontilhada ao redor dela,
    /// só no que fica entre ela e a câmera e acima da altura dos pés. O recorte abre suavemente quando algo
    /// a cobre e fecha quando ela fica visível. Sombras não mudam.
    /// </summary>
    public class CameraOcclusionFader : MonoBehaviour
    {
        static readonly int TargetId = Shader.PropertyToID("_InannaCutoutTarget");
        static readonly int ParamsId = Shader.PropertyToID("_InannaCutoutParams");

        [SerializeField] Transform target;
        [SerializeField] LayerMask occluderMask;
        [Tooltip("Espessura do 'raio' que detecta se algo tapa a Inanna.")]
        [SerializeField] float radius = 0.8f;
        [SerializeField] float targetHeight = 1f;
        [SerializeField] float checkInterval = 0.05f;

        [Header("Recorte")]
        [SerializeField] Shader cutoutShader;
        [Tooltip("Raio do recorte, em metros, na distância da Inanna.")]
        [SerializeField] float cutoutRadius = 2.4f;
        [Range(0.05f, 1f)] [SerializeField] float edgeSoftness = 0.45f;
        [Tooltip("Velocidade de abertura e fechamento do recorte (por segundo).")]
        [SerializeField] float fadeSpeed = 4f;
        [Tooltip("O que estiver abaixo desta altura acima dos pés não é recortado (chão, degraus).")]
        [SerializeField] float minimumCutHeight = 0.3f;
        [Tooltip("Folga de profundidade: só recorta o que está pelo menos isto mais perto da câmera que a Inanna.")]
        [SerializeField] float depthSlack = 0.6f;
        [SerializeField] float rescanInterval = 2f;

        readonly Dictionary<Material, Material> _cutoutMaterials = new();
        readonly HashSet<Renderer> _converted = new();
        readonly RaycastHit[] _hits = new RaycastHit[16];
        CharacterController _targetController;
        float _nextCheck;
        float _nextScan;
        bool _occluded;
        float _strength;

        void OnEnable() => _nextScan = 0f;

        void OnDisable()
        {
            Shader.SetGlobalVector(TargetId, Vector4.zero);
        }

        void LateUpdate()
        {
            if (!target)
            {
                GameObject go = GameObject.FindGameObjectWithTag("Player");
                if (go)
                {
                    target = go.transform;
                    _targetController = go.GetComponent<CharacterController>();
                }
            }

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + rescanInterval;
                ConvertOccluders();
            }
            if (!target)
            {
                Shader.SetGlobalVector(TargetId, Vector4.zero);
                return;
            }

            Vector3 center = target.position + Vector3.up * targetHeight;
            float feet = _targetController ? _targetController.bounds.min.y : target.position.y;
            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + checkInterval;
                _occluded = IsOccluded(center);
            }

            _strength = Mathf.MoveTowards(_strength, _occluded ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
            float eased = _strength * _strength * (3f - 2f * _strength);
            Shader.SetGlobalVector(TargetId, new Vector4(center.x, center.y, center.z, eased));
            Shader.SetGlobalVector(ParamsId, new Vector4(cutoutRadius, edgeSoftness, depthSlack, feet + minimumCutHeight));
        }

        bool IsOccluded(Vector3 center)
        {
            Vector3 from = transform.position;
            Vector3 direction = center - from;
            float distance = direction.magnitude;
            if (distance < 0.01f) return false;
            int count = Physics.SphereCastNonAlloc(from, radius, direction / distance, _hits, distance - 0.3f,
                occluderMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!_hits[i].collider.transform.IsChildOf(target)) return true;
            return false;
        }

        /// <summary>Troca os materiais Lit das paredes Occluder pela versão com recorte (uma cópia por material).</summary>
        void ConvertOccluders()
        {
            Shader shader = cutoutShader ? cutoutShader : Shader.Find("Inanna/OccluderCutout");
            if (!shader || !shader.isSupported) return;

            foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (_converted.Contains(renderer) || (occluderMask.value & (1 << renderer.gameObject.layer)) == 0) continue;
                _converted.Add(renderer);
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material original = materials[i];
                    if (!original || original.shader.name != "Universal Render Pipeline/Lit") continue;
                    if (!_cutoutMaterials.TryGetValue(original, out Material cutout))
                    {
                        cutout = new Material(original) { name = original.name + " (Recorte)", shader = shader };
                        cutout.CopyPropertiesFromMaterial(original);
                        cutout.shaderKeywords = original.shaderKeywords;
                        cutout.renderQueue = original.renderQueue;
                        _cutoutMaterials.Add(original, cutout);
                    }
                    materials[i] = cutout;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = materials;
            }
        }

        void OnDestroy()
        {
            foreach (Material material in _cutoutMaterials.Values)
                if (material) Destroy(material);
        }
    }
}
