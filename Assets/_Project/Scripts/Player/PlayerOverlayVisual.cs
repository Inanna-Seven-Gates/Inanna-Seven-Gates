using System.Collections.Generic;
using UnityEngine;

namespace Inanna.Player
{
    /// <summary>Marca um filho da Inanna que não faz parte do corpo (mira, círculo de alcance, golpe).</summary>
    public class PlayerOverlayVisual : MonoBehaviour
    {
        public static void Mark(GameObject target)
        {
            if (target && !target.GetComponent<PlayerOverlayVisual>()) target.AddComponent<PlayerOverlayVisual>();
        }
    }

    /// <summary>Renderers que formam o corpo da Inanna, sem overlays, partículas, linhas ou rastros.</summary>
    public static class PlayerBody
    {
        public static Renderer[] GetRenderers(Transform root)
        {
            var result = new List<Renderer>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer) continue;
                if (renderer.GetComponentInParent<PlayerOverlayVisual>(true)) continue;
                result.Add(renderer);
            }
            return result.ToArray();
        }
    }
}
