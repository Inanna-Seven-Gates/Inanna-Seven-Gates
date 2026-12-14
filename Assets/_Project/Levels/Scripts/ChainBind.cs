using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Inanna.Audio;

namespace Inanna.Levels
{
    /// <summary>Correntes que sobem das argolas e prendem a Inanna, elo por elo.</summary>
    public class ChainBind : MonoBehaviour
    {
        [Serializable]
        struct Chain
        {
            public Transform anchor;
            public Transform target;
        }

        const int RingSegments = 16;
        const int TubeSegments = 8;
        const float RingRadius = 0.38f;
        const float TubeRadius = 0.12f;

        [SerializeField] Chain[] chains = Array.Empty<Chain>();
        [SerializeField] Material linkMaterial;
        [SerializeField, Min(0.05f)] float linkLength = 0.24f;
        [SerializeField, Min(0.02f)] float linkWidth = 0.14f;
        [Tooltip("Fração do comprimento do elo entre um centro e o próximo; menor que 1 faz os elos se encaixarem.")]
        [SerializeField, Range(0.4f, 1f)] float linkSpacing = 0.7f;
        [SerializeField, Min(0f)] float linkInterval = 0.03f;
        [SerializeField, Min(0f)] float chainInterval = 0.3f;
        [SerializeField] SoundEffect rattleSound = new SoundEffect();
        [SerializeField, Min(1)] int rattleEveryLinks = 4;
        [SerializeField] SoundEffect lockSound = new SoundEffect();
        [SerializeField] UnityEvent onBound = new UnityEvent();

        Mesh _linkMesh;
        List<GameObject>[] _built;

        public void SetTarget(int index, Transform target)
        {
            if (index >= 0 && index < chains.Length) chains[index].target = target;
        }

        void LateUpdate()
        {
            if (_built == null) return;
            for (int c = 0; c < chains.Length; c++)
                if (_built[c] != null) Place(chains[c], _built[c]);
        }

        public IEnumerator Bind()
        {
            for (int c = 0; c < chains.Length; c++)
            {
                var chain = chains[c];
                var links = BuildChain(c);
                for (int i = 0; i < links.Count; i++)
                {
                    links[i].SetActive(true);
                    if (i % rattleEveryLinks == 0) rattleSound.Play(links[i].transform.position);
                    if (linkInterval > 0f) yield return new WaitForSeconds(linkInterval);
                }
                if (chain.target) lockSound.Play(chain.target.position);
                yield return new WaitForSeconds(chainInterval);
            }
            onBound.Invoke();
        }

        public void BindImmediate()
        {
            for (int c = 0; c < chains.Length; c++)
                foreach (var link in BuildChain(c))
                    link.SetActive(true);
            onBound.Invoke();
        }

        void OnDestroy()
        {
            if (_linkMesh) Destroy(_linkMesh);
        }

        List<GameObject> BuildChain(int index)
        {
            var chain = chains[index];
            var built = new List<GameObject>();
            if (!chain.anchor || !chain.target) return built;

            float distance = Vector3.Distance(chain.anchor.position, chain.target.position);
            int count = Mathf.Max(1, Mathf.CeilToInt(distance / (linkLength * linkSpacing)));
            var mesh = LinkMesh();
            for (int i = 0; i < count; i++)
            {
                var link = new GameObject("Elo");
                link.SetActive(false);
                link.transform.SetParent(transform, false);
                link.transform.localScale = new Vector3(linkWidth, linkLength, linkWidth);
                link.AddComponent<MeshFilter>().sharedMesh = mesh;
                var meshRenderer = link.AddComponent<MeshRenderer>();
                if (linkMaterial) meshRenderer.sharedMaterial = linkMaterial;
                built.Add(link);
            }
            Place(chain, built);
            if (_built == null) _built = new List<GameObject>[chains.Length];
            _built[index] = built;
            return built;
        }

        static void Place(Chain chain, List<GameObject> links)
        {
            if (!chain.anchor || !chain.target || links.Count == 0) return;
            Vector3 from = chain.anchor.position;
            Vector3 dir = chain.target.position - from;
            if (dir.sqrMagnitude < 0.0001f) return;
            Quaternion along = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            for (int i = 0; i < links.Count; i++)
                links[i].transform.SetPositionAndRotation(from + dir * ((i + 0.5f) / links.Count), along * Quaternion.Euler(0f, i % 2 * 90f, 0f));
        }

        // Toro no plano XY com diâmetro externo 1; a escala em Y alonga o elo ao longo da corrente.
        Mesh LinkMesh()
        {
            if (_linkMesh) return _linkMesh;

            var vertices = new Vector3[(RingSegments + 1) * (TubeSegments + 1)];
            var normals = new Vector3[vertices.Length];
            var triangles = new int[RingSegments * TubeSegments * 6];
            int v = 0, t = 0;
            for (int i = 0; i <= RingSegments; i++)
            {
                float a = i * Mathf.PI * 2f / RingSegments;
                var center = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= TubeSegments; j++)
                {
                    float b = j * Mathf.PI * 2f / TubeSegments;
                    var normal = center * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    vertices[v] = center * RingRadius + normal * TubeRadius;
                    normals[v] = normal;
                    v++;
                    if (i < RingSegments && j < TubeSegments)
                    {
                        int k = i * (TubeSegments + 1) + j, next = k + TubeSegments + 1;
                        triangles[t++] = k; triangles[t++] = next; triangles[t++] = k + 1;
                        triangles[t++] = next; triangles[t++] = next + 1; triangles[t++] = k + 1;
                    }
                }
            }
            _linkMesh = new Mesh { name = "Elo_Corrente", vertices = vertices, normals = normals, triangles = triangles };
            _linkMesh.RecalculateBounds();
            return _linkMesh;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.gray;
            foreach (var chain in chains)
                if (chain.anchor && chain.target) Gizmos.DrawLine(chain.anchor.position, chain.target.position);
        }
    }
}
