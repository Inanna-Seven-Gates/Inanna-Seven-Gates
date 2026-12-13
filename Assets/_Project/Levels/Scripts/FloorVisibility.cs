using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Inanna.Combat;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>
    /// Fases com andares (como em Tunic e Hades): a câmera só mostra o andar em que a Inanna está.
    /// Tudo que fica inteiro acima do andar atual some (o cenário continua projetando sombra) e, se
    /// <see cref="hideBelow"/> estiver ligado, também o que fica inteiro abaixo. Peças que atravessam
    /// andares (paredes externas, escadas) continuam visíveis. Na troca de andar a tela escurece rapidinho.
    /// Só muda o visual: colisores e lógica continuam iguais.
    /// </summary>
    public class FloorVisibility : MonoBehaviour
    {
        [Tooltip("Altura do piso de cada andar, de baixo para cima.")]
        [SerializeField] float[] floorHeights = { 0f, 5f };
        [Tooltip("Esconde também o que está inteiro abaixo do andar atual.")]
        [SerializeField] bool hideBelow;

        [Header("Troca de andar")]
        [Tooltip("Em que fração da altura entre dois andares a troca acontece (0 = assim que sai do piso de baixo, 0.5 = meio da escada).")]
        [Range(0.05f, 0.95f)] [SerializeField] float switchFraction = 0.5f;
        [Tooltip("Folga para não ficar trocando de andar parado no ponto de troca.")]
        [SerializeField] float hysteresis = 0.3f;
        [Tooltip("O que começa até esta distância abaixo do piso de cima conta como do andar de cima (a laje).")]
        [SerializeField] float slabThickness = 1f;
        [SerializeField] float belowMargin = 0.4f;
        [SerializeField] bool fadeOnChange = true;
        [SerializeField] float fadeOut = 0.12f;
        [SerializeField] float fadeIn = 0.25f;

        [Header("Luz por andar")]
        [Tooltip("Multiplicador da luz do sol e do ambiente em cada andar (vazio = não mexe). Ex.: P7 = 1 e 0.12, andar de cima escuro.")]
        [SerializeField] float[] lightByFloor = System.Array.Empty<float>();

        [Header("Atualização")]
        [SerializeField] float refreshInterval = 0.15f;
        [SerializeField] float rescanInterval = 1f;

        struct Entry
        {
            public Renderer Renderer;
            public ShadowCastingMode OriginalShadows;
            public bool Scenery;
            public bool Hidden;
        }

        readonly List<Entry> _entries = new();
        readonly HashSet<Renderer> _known = new();
        Transform _player;
        CharacterController _controller;
        int _floor = -1;
        float _nextRefresh, _nextScan;
        Image _fade;
        Coroutine _transition;

        Light _sun;
        float _sunIntensity, _ambientIntensity, _reflectionIntensity;
        Color _ambientColor, _ambientSky, _ambientEquator, _ambientGround;
        bool _lightCaptured;

        void OnDisable()
        {
            ApplyLight(1f);
            for (int i = 0; i < _entries.Count; i++) SetHidden(i, false);
            if (_fade) _fade.color = Color.clear;
        }

        void OnDestroy()
        {
            if (_fade) Destroy(_fade.canvas.gameObject);
        }

        void Update()
        {
            if (floorHeights == null || floorHeights.Length < 2) return;
            if (!_player && !FindPlayer()) return;

            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + rescanInterval;
                Scan();
            }

            int floor = DetectFloor();
            if (_floor < 0)
            {
                _floor = floor;
                ApplyFloorLight();
                Refresh();
            }
            else if (floor != _floor && _transition == null)
            {
                if (fadeOnChange) _transition = StartCoroutine(ChangeFloor(floor));
                else
                {
                    _floor = floor;
                    ApplyFloorLight();
                    Refresh();
                }
            }

            if (Time.unscaledTime >= _nextRefresh) Refresh();
        }

        bool FindPlayer()
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (!go) return false;
            _player = go.transform;
            _controller = go.GetComponent<CharacterController>();
            return true;
        }

        float Feet => _controller && _controller.enabled ? _controller.bounds.min.y : _player.position.y;

        int DetectFloor()
        {
            float feet = Feet;
            if (_floor < 0)
            {
                int start = 0;
                for (int i = 1; i < floorHeights.Length; i++)
                    if (feet >= SwitchHeight(i)) start = i;
                return start;
            }
            int floor = _floor;
            while (floor + 1 < floorHeights.Length && feet >= SwitchHeight(floor + 1)) floor++;
            while (floor > 0 && feet < SwitchHeight(floor) - hysteresis) floor--;
            return floor;
        }

        float SwitchHeight(int upper) =>
            Mathf.Lerp(floorHeights[upper - 1], floorHeights[upper], switchFraction);

        IEnumerator ChangeFloor(int floor)
        {
            EnsureFade();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeOut))
            {
                _fade.color = new Color(0f, 0f, 0f, t);
                yield return null;
            }
            _fade.color = Color.black;
            _floor = DetectFloor();
            if (_floor < 0) _floor = floor;
            ApplyFloorLight();
            Refresh();
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeIn))
            {
                _fade.color = new Color(0f, 0f, 0f, 1f - t);
                yield return null;
            }
            _fade.color = Color.clear;
            _transition = null;
        }

        void EnsureFade()
        {
            if (_fade) return;
            Canvas canvas = UIFactory.CreateCanvas("FloorFade", 140);
            _fade = UIFactory.Image(UIFactory.Stretch("Fade", canvas.transform), Color.clear);
            _fade.raycastTarget = false;
        }

        void Scan()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (_entries[i].Renderer) continue;
                _known.Remove(_entries[i].Renderer);
                _entries.RemoveAt(i);
            }

            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!_known.Add(r)) continue;
                if (_player && r.transform.IsChildOf(_player)) continue;
                if (r.GetComponentInParent<Camera>()) continue;
                bool character = r.GetComponentInParent<NavMeshAgent>() || r.GetComponentInParent<Health>() ||
                                 r.GetComponentInParent<Rigidbody>() || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer;
                _entries.Add(new Entry
                {
                    Renderer = r,
                    OriginalShadows = r.shadowCastingMode,
                    Scenery = !character && r.shadowCastingMode == ShadowCastingMode.On,
                });
            }
            _nextRefresh = 0f;
        }

        void ApplyFloorLight()
        {
            if (lightByFloor == null || lightByFloor.Length == 0 || _floor < 0) return;
            ApplyLight(lightByFloor[Mathf.Min(_floor, lightByFloor.Length - 1)]);
        }

        void ApplyLight(float multiplier)
        {
            if (!_lightCaptured)
            {
                if (multiplier == 1f) return;
                _sun = RenderSettings.sun;
                if (!_sun)
                    foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (l.type == LightType.Directional && (!_sun || l.intensity > _sun.intensity)) _sun = l;
                _sunIntensity = _sun ? _sun.intensity : 0f;
                _ambientIntensity = RenderSettings.ambientIntensity;
                _reflectionIntensity = RenderSettings.reflectionIntensity;
                _ambientColor = RenderSettings.ambientLight;
                _ambientSky = RenderSettings.ambientSkyColor;
                _ambientEquator = RenderSettings.ambientEquatorColor;
                _ambientGround = RenderSettings.ambientGroundColor;
                _lightCaptured = true;
            }
            if (_sun) _sun.intensity = _sunIntensity * multiplier;
            RenderSettings.ambientIntensity = _ambientIntensity * multiplier;
            RenderSettings.reflectionIntensity = _reflectionIntensity * multiplier;
            RenderSettings.ambientLight = _ambientColor * multiplier;
            RenderSettings.ambientSkyColor = _ambientSky * multiplier;
            RenderSettings.ambientEquatorColor = _ambientEquator * multiplier;
            RenderSettings.ambientGroundColor = _ambientGround * multiplier;
        }

        void Refresh()
        {
            _nextRefresh = Time.unscaledTime + refreshInterval;
            if (_floor < 0) return;
            float above = _floor + 1 < floorHeights.Length ? floorHeights[_floor + 1] - slabThickness : float.PositiveInfinity;
            float below = hideBelow && _floor > 0 ? floorHeights[_floor] - belowMargin : float.NegativeInfinity;
            for (int i = 0; i < _entries.Count; i++)
            {
                Renderer r = _entries[i].Renderer;
                if (!r) continue;
                Bounds b = r.bounds;
                SetHidden(i, b.min.y >= above || b.max.y <= below);
            }
        }

        void SetHidden(int index, bool hidden)
        {
            Entry e = _entries[index];
            if (e.Hidden == hidden || !e.Renderer) return;
            e.Hidden = hidden;
            // O cenário escondido continua fazendo sombra, para o andar de baixo não ficar iluminado de repente.
            if (e.Scenery) e.Renderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : e.OriginalShadows;
            else e.Renderer.forceRenderingOff = hidden;
            _entries[index] = e;
        }
    }
}
