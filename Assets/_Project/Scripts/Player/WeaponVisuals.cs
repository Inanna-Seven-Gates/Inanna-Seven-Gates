using UnityEngine;
using Inanna.Combat;

namespace Inanna.Player
{
    /// <summary>
    /// Mostra as armas no modelo da Inanna: os dois Gihar nas mãos (somem enquanto estão no ar) e o Cetro na mão
    /// quando está em uso, ou nas costas. Quem liga e desliga o Cetro na perda do me é o PlayerProgress.
    /// </summary>
    public class WeaponVisuals : MonoBehaviour
    {
        [SerializeField] PlayerMelee melee;
        [SerializeField] GiharLoadout gihar;
        [Tooltip("Primeiro Gihar a ser arremessado.")]
        [SerializeField] GameObject giharRight;
        [SerializeField] GameObject giharLeft;
        [SerializeField] Transform scepter;
        [SerializeField] Transform scepterHand;
        [SerializeField] Transform scepterBack;

        bool? _scepterInHand;

        void Awake()
        {
            if (!melee) melee = GetComponent<PlayerMelee>();
            if (!gihar) gihar = GetComponent<GiharLoadout>();
        }

        void LateUpdate()
        {
            bool usingScepter = melee && melee.UsingScepter;
            int inHand = gihar ? gihar.InHand : 2;
            if (giharRight) giharRight.SetActive(!usingScepter && inHand >= 2);
            if (giharLeft) giharLeft.SetActive(!usingScepter && inHand >= 1);

            if (!scepter || _scepterInHand == usingScepter) return;
            _scepterInHand = usingScepter;
            Transform socket = usingScepter ? scepterHand : scepterBack;
            if (!socket) return;
            scepter.SetParent(socket, false);
            scepter.localPosition = Vector3.zero;
            scepter.localRotation = Quaternion.identity;
        }
    }
}
