using UnityEngine;
using UnityEngine.Rendering;

namespace Inanna.Combat
{
    /// <summary>
    /// Aviso de ataque desenhado no chão: a área inteira fica fraca e um preenchimento cresce até o golpe sair.
    /// Pode ser um setor (cortes) ou um retângulo (estocadas, investidas, abalos).
    /// </summary>
    public class AttackTelegraph
    {
        static Material _sharedMaterial;

        readonly GameObject _root;
        readonly MeshFilter _areaFilter, _fillFilter;
        readonly MeshRenderer _areaRenderer, _fillRenderer;
        readonly MaterialPropertyBlock _block = new();
        bool _isRect;
        float _range, _width, _startOffset;

        public bool Visible => _root && _root.activeSelf;

        public AttackTelegraph(Transform owner, float height, Material material = null)
        {
            _root = new GameObject("AttackTelegraph");
            _root.transform.SetParent(owner, false);
            _root.transform.position = owner.position + Vector3.up * height;
            Vector3 ownerScale = owner.lossyScale;
            _root.transform.localScale = new Vector3(1f / Mathf.Max(0.001f, ownerScale.x), 1f / Mathf.Max(0.001f, ownerScale.y),
                1f / Mathf.Max(0.001f, ownerScale.z));
            material = material ? material : SharedMaterial;
            (_areaFilter, _areaRenderer) = CreateLayer("Area", material);
            (_fillFilter, _fillRenderer) = CreateLayer("Fill", material);
            _fillRenderer.transform.localPosition = Vector3.up * 0.005f;
            _root.SetActive(false);
        }

        static Material SharedMaterial
        {
            get
            {
                if (_sharedMaterial) return _sharedMaterial;
                Shader shader = Shader.Find("Sprites/Default");
                return _sharedMaterial = new Material(shader) { name = "Runtime_AttackTelegraph" };
            }
        }

        (MeshFilter, MeshRenderer) CreateLayer(string name, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return (filter, renderer);
        }

        /// <summary>Setor com abertura total <paramref name="angle"/> e raio <paramref name="range"/>.</summary>
        public void ShowSector(float angle, float range, Color color, float progress = 0f)
        {
            _isRect = false;
            _range = range;
            Mesh mesh = OverlayMeshes.Sector(angle);
            _areaFilter.sharedMesh = mesh;
            _fillFilter.sharedMesh = mesh;
            _areaRenderer.transform.localScale = new Vector3(range, 1f, range);
            Show(color, progress);
        }

        /// <summary>Retângulo à frente do inimigo, começando em <paramref name="startOffset"/>.</summary>
        public void ShowRect(float length, float width, Color color, float progress = 0f, float startOffset = 0f)
        {
            _isRect = true;
            _range = length;
            _width = width;
            _startOffset = startOffset;
            Mesh mesh = OverlayMeshes.Rect();
            _areaFilter.sharedMesh = mesh;
            _fillFilter.sharedMesh = mesh;
            _areaRenderer.transform.localPosition = new Vector3(0f, 0f, startOffset);
            _areaRenderer.transform.localScale = new Vector3(width, 1f, length);
            Show(color, progress);
        }

        void Show(Color color, float progress)
        {
            _root.SetActive(true);
            SetColor(color);
            SetProgress(progress);
        }

        /// <summary>0 = só a área fraca, 1 = área cheia (momento do golpe).</summary>
        public void SetProgress(float progress)
        {
            progress = Mathf.Clamp01(progress);
            Transform fill = _fillRenderer.transform;
            if (_isRect)
            {
                fill.localPosition = new Vector3(0f, 0.005f, _startOffset);
                fill.localScale = new Vector3(_width, 1f, Mathf.Max(0.001f, _range * progress));
            }
            else
            {
                fill.localPosition = new Vector3(0f, 0.005f, 0f);
                float radius = Mathf.Max(0.001f, _range * progress);
                fill.localScale = new Vector3(radius, 1f, radius);
            }
        }

        public void SetColor(Color color)
        {
            Color area = color;
            area.a *= 0.35f;
            Apply(_areaRenderer, area);
            Apply(_fillRenderer, color);
        }

        void Apply(Renderer renderer, Color color)
        {
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_Color", color);
            renderer.SetPropertyBlock(_block);
        }

        public void Hide()
        {
            if (_root) _root.SetActive(false);
        }

        public void Destroy()
        {
            if (_root) Object.Destroy(_root);
        }
    }
}
