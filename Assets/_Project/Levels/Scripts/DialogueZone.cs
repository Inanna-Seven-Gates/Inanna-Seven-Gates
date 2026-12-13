using UnityEngine;
using Inanna.UI;

namespace Inanna.Levels
{
    /// <summary>Área que abre um diálogo uma vez quando a Inanna entra (ex.: a fala da Ereshkigal no Trono).</summary>
    [RequireComponent(typeof(Collider))]
    public class DialogueZone : MonoBehaviour
    {
        [SerializeField] DialogueLine[] lines;
        [SerializeField] LayerMask playerMask;

        bool _shown;

        void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
            playerMask = LayerMask.GetMask("Player");
        }

        void OnTriggerEnter(Collider other)
        {
            if (_shown || DialogueBox.IsOpen || (playerMask.value & (1 << other.gameObject.layer)) == 0) return;
            _shown = true;
            DialogueBox.Show(lines, null, null);
        }
    }
}
