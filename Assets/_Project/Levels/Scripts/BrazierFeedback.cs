using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>
    /// Visual de um braseiro ligado a um <see cref="ISwitch"/> do mesmo objeto: apagado (cinza, luz desligada)
    /// ou aceso (chama colorida e luz). Fica separado da lógica para trocar pelo modelo e partícula finais.
    /// </summary>
    public class BrazierFeedback : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Parte que muda de cor (a chama ou a bacia do braseiro).")]
        [SerializeField] Renderer flame;
        [Tooltip("Luz que acende junto (opcional).")]
        [SerializeField] Light glow;
        [SerializeField] Color unlitColor = new Color(0.25f, 0.25f, 0.25f);
        [SerializeField] Color litColor = new Color(0.3f, 1f, 0.45f);
        [SerializeField, Min(0f)] float litEmission = 3f;

        ISwitch _switch;
        MaterialPropertyBlock _propertyBlock;

        void Awake()
        {
            _switch = GetComponent<ISwitch>();
            Apply(_switch != null && _switch.IsActivated);
        }

        void OnEnable()
        {
            if (_switch == null) return;
            _switch.StateChanged += Apply;
            Apply(_switch.IsActivated);
        }

        void OnDisable()
        {
            if (_switch != null) _switch.StateChanged -= Apply;
        }

        void Apply(bool lit)
        {
            if (glow) glow.enabled = lit;
            if (!flame) return;

            _propertyBlock ??= new MaterialPropertyBlock();
            flame.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor(BaseColorId, lit ? litColor : unlitColor);
            _propertyBlock.SetColor(EmissionColorId, lit ? litColor * litEmission : Color.black);
            flame.SetPropertyBlock(_propertyBlock);
        }
    }
}
