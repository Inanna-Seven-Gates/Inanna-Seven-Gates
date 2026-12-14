using System;
using UnityEngine;

namespace Inanna.Levels
{
    /// <summary>Troca o alvo de cada corrente por um osso do modelo da Inanna (pulsos, tornozelos), para a corrente acompanhar a animação.</summary>
    public class ChainBoneTargets : MonoBehaviour
    {
        [SerializeField] ChainBind chains;
        [Tooltip("Nome do osso para cada corrente, na mesma ordem do ChainBind. Vazio mantém o alvo atual.")]
        [SerializeField] string[] boneNames = Array.Empty<string>();
        [SerializeField] string playerTag = "Player";

        public void Attach()
        {
            if (!chains) return;
            var player = GameObject.FindWithTag(playerTag);
            if (!player) return;

            var bones = player.GetComponentsInChildren<Transform>();
            for (int i = 0; i < boneNames.Length; i++)
            {
                if (string.IsNullOrEmpty(boneNames[i])) continue;
                foreach (var bone in bones)
                {
                    if (bone.name != boneNames[i]) continue;
                    chains.SetTarget(i, bone);
                    break;
                }
            }
        }
    }
}
