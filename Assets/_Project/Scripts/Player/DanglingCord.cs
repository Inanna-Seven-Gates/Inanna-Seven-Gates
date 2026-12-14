using UnityEngine;

namespace Inanna.Player
{
    /// <summary>Fio que pende de um ponto e balança com o movimento (Verlet), desenhado com LineRenderer; um peso opcional fica na ponta.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public class DanglingCord : MonoBehaviour
    {
        [SerializeField] Transform anchor;
        [SerializeField] Transform weight;
        [SerializeField, Range(2, 32)] int points = 10;
        [SerializeField, Min(0.01f)] float segmentLength = 0.06f;
        [SerializeField, Range(0f, 1f)] float damping = 0.06f;
        [SerializeField, Range(1, 12)] int iterations = 6;
        [Tooltip("Se a âncora pular mais que isso num frame (ex.: troca de mão), o fio é refeito parado.")]
        [SerializeField, Min(0.1f)] float resetDistance = 0.8f;

        LineRenderer _line;
        Vector3[] _current;
        Vector3[] _previous;
        Vector3 _lastAnchor;

        void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.positionCount = points;
            _current = new Vector3[points];
            _previous = new Vector3[points];
        }

        void OnEnable() => ResetCord();

        void ResetCord()
        {
            if (!anchor || _current == null) return;
            for (int i = 0; i < points; i++)
                _current[i] = _previous[i] = anchor.position + Vector3.down * (segmentLength * i);
            _lastAnchor = anchor.position;
        }

        void LateUpdate()
        {
            if (!anchor) return;
            if ((anchor.position - _lastAnchor).sqrMagnitude > resetDistance * resetDistance) ResetCord();
            _lastAnchor = anchor.position;

            float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
            Vector3 gravity = Physics.gravity * (dt * dt);
            for (int i = 1; i < points; i++)
            {
                Vector3 velocity = (_current[i] - _previous[i]) * (1f - damping);
                _previous[i] = _current[i];
                _current[i] += velocity + gravity;
            }

            for (int k = 0; k < iterations; k++)
            {
                _current[0] = anchor.position;
                for (int i = 0; i < points - 1; i++)
                {
                    Vector3 delta = _current[i + 1] - _current[i];
                    float length = delta.magnitude;
                    if (length < 1e-5f) continue;
                    Vector3 fix = delta * ((length - segmentLength) / length);
                    if (i == 0) _current[i + 1] -= fix;
                    else { _current[i] += fix * 0.5f; _current[i + 1] -= fix * 0.5f; }
                }
            }

            _line.SetPositions(_current);
            if (weight) weight.position = _current[points - 1];
        }
    }
}
