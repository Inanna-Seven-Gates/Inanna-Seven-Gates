using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>Gera silhuetas translúcidas do corpo da Inanna durante a esquiva (sem mira nem círculo de alcance).</summary>
    public class PlayerGhostTrail : MonoBehaviour
    {
        [SerializeField] float interval = 0.045f;
        [SerializeField] float fadeDuration = 0.22f;
        [SerializeField] Color ghostColor = new Color(0.55f, 0.88f, 1f, 0.35f);

        Material _ghostMaterial;
        Coroutine _routine;

        void Awake()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Sprites/Default");
            _ghostMaterial = new Material(shader) { name = "Runtime_GhostTrail", color = ghostColor };
            if (_ghostMaterial.HasProperty("_BaseColor")) _ghostMaterial.SetColor("_BaseColor", ghostColor);
            if (_ghostMaterial.HasProperty("_Surface")) _ghostMaterial.SetFloat("_Surface", 1f);
            if (_ghostMaterial.HasProperty("_Blend")) _ghostMaterial.SetFloat("_Blend", 0f);
            if (_ghostMaterial.HasProperty("_SrcBlend")) _ghostMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (_ghostMaterial.HasProperty("_DstBlend")) _ghostMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (_ghostMaterial.HasProperty("_ZWrite")) _ghostMaterial.SetInt("_ZWrite", 0);
            _ghostMaterial.SetOverrideTag("RenderType", "Transparent");
            _ghostMaterial.renderQueue = 3000;
        }

        public void Play(float duration)
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(SpawnRoutine(duration));
        }

        IEnumerator SpawnRoutine(float duration)
        {
            float end = Time.time + duration;
            while (Time.time < end)
            {
                SpawnGhost();
                yield return new WaitForSeconds(interval);
            }
            _routine = null;
        }

        void SpawnGhost()
        {
            var root = new GameObject("InannaDashGhost");
            root.transform.SetPositionAndRotation(transform.position, transform.rotation);
            var fade = root.AddComponent<DashGhostFade>();
            var renderers = new List<Renderer>();

            foreach (Renderer source in PlayerBody.GetRenderers(transform))
            {
                if (!source.enabled || !source.gameObject.activeInHierarchy) continue;
                Mesh mesh = null;
                bool temporary = false;
                if (source is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh);
                    temporary = true;
                }
                else
                {
                    MeshFilter filter = source.GetComponent<MeshFilter>();
                    if (filter) mesh = filter.sharedMesh;
                }

                if (!mesh) continue;
                var part = new GameObject("GhostMesh");
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = transform.InverseTransformPoint(source.transform.position);
                part.transform.localRotation = Quaternion.Inverse(transform.rotation) * source.transform.rotation;
                Vector3 playerScale = transform.lossyScale;
                Vector3 sourceScale = source.transform.lossyScale;
                part.transform.localScale = new Vector3(
                    Mathf.Abs(playerScale.x) > 0.0001f ? sourceScale.x / playerScale.x : sourceScale.x,
                    Mathf.Abs(playerScale.y) > 0.0001f ? sourceScale.y / playerScale.y : sourceScale.y,
                    Mathf.Abs(playerScale.z) > 0.0001f ? sourceScale.z / playerScale.z : sourceScale.z);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _ghostMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderers.Add(renderer);
                if (temporary) Destroy(mesh, fadeDuration + 0.1f);
            }

            fade.Initialize(renderers.ToArray(), ghostColor, fadeDuration);
        }

        void OnDestroy()
        {
            if (_ghostMaterial) Destroy(_ghostMaterial);
        }
    }
}
