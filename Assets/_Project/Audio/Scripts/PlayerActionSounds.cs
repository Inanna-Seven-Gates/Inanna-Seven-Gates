using Inanna.Combat;
using Inanna.Player;
using UnityEngine;

namespace Inanna.Audio
{
    /// <summary>
    /// Sons das ações da Inanna: golpe, stun do Anel, dash, arremesso e volta do Gihar, e passos.
    /// Só observa o estado público dos componentes do jogador; não muda nada neles.
    /// </summary>
    public class PlayerActionSounds : MonoBehaviour
    {
        [SerializeField] PlayerMelee melee;
        [SerializeField] PlayerDash dash;
        [SerializeField] GiharLoadout gihar;
        [SerializeField] CharacterController controller;

        [Header("Sons")]
        [SerializeField] SoundEffect swing = new SoundEffect();
        [SerializeField] SoundEffect areaStun = new SoundEffect();
        [SerializeField] SoundEffect dashSound = new SoundEffect();
        [SerializeField] SoundEffect giharThrow = new SoundEffect();
        [SerializeField] SoundEffect giharCatch = new SoundEffect();
        [SerializeField] SoundEffect footstep = new SoundEffect();

        [Header("Passos")]
        [Tooltip("Metros andados entre um passo e outro.")]
        [SerializeField, Min(0.2f)] float stepDistance = 2.2f;
        [SerializeField, Min(0f)] float minStepSpeed = 1f;

        PlayerProgress _progress;
        bool _wasInvisible;
        bool _wasAttacking;
        bool _wasDashing;
        float _lastStunCooldown;
        int _giharInHand = 2;
        float _walked;

        void Reset()
        {
            melee = GetComponentInChildren<PlayerMelee>();
            dash = GetComponentInChildren<PlayerDash>();
            gihar = GetComponentInChildren<GiharLoadout>();
            controller = GetComponent<CharacterController>();
        }

        void OnEnable()
        {
            if (gihar) gihar.StateChanged += OnGiharChanged;
            _progress = GetComponentInChildren<PlayerProgress>();
            if (_progress) _progress.MeLost += OnMeLost;
        }

        void OnDisable()
        {
            if (gihar) gihar.StateChanged -= OnGiharChanged;
            if (_progress) _progress.MeLost -= OnMeLost;
        }

        void Update()
        {
            var position = transform.position;

            bool invisible = _progress && _progress.IsInvisible;
            if (invisible && !_wasInvisible) GdcAudio.Mantle(position);
            _wasInvisible = invisible;

            if (melee)
            {
                // O stun reinicia a recarga dele: se ela subiu de repente, foi o stun.
                float stunCooldown = melee.StunCooldownRemaining;
                bool stunned = stunCooldown > _lastStunCooldown + 0.5f;
                _lastStunCooldown = stunCooldown;

                bool attacking = melee.IsAttacking;
                if (stunned) areaStun.Play(position);
                else if (attacking && !_wasAttacking) swing.Play(position);
                _wasAttacking = attacking;
            }

            bool dashing = dash && dash.IsDashing;
            if (dashing && !_wasDashing) dashSound.Play(position);
            _wasDashing = dashing;

            UpdateFootsteps(dashing, position);
        }

        void UpdateFootsteps(bool dashing, Vector3 position)
        {
            if (!controller || dashing || !controller.isGrounded)
            {
                _walked = 0f;
                return;
            }
            var velocity = controller.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (speed < minStepSpeed)
            {
                _walked = stepDistance * 0.5f; // primeiro passo sai logo ao começar a andar
                return;
            }
            _walked += speed * Time.deltaTime;
            if (_walked < stepDistance) return;
            _walked = 0f;
            footstep.Play(position);
        }

        void OnMeLost(DivineMe _) => GdcAudio.MeLost();

        void OnGiharChanged(GiharHandState state)
        {
            int inHand = state == GiharHandState.TwoInHand ? 2 : state == GiharHandState.OneInHand ? 1 : 0;
            if (inHand < _giharInHand) giharThrow.Play(transform.position);
            else if (inHand > _giharInHand) giharCatch.Play(transform.position);
            _giharInHand = inHand;
        }
    }
}
