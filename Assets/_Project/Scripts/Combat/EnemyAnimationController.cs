using UnityEngine;
using UnityEngine.AI;

namespace Inanna.Combat
{
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyAnimationController : MonoBehaviour
    {
        [SerializeField] private Animator animator;

        private NavMeshAgent agent;
        private Health health;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();

            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void Update()
        {
            if (animator == null || health.IsDead)
                return;

            float speed = 0f;

            if (agent.enabled && agent.isOnNavMesh)
                speed = agent.velocity.magnitude;

            animator.SetFloat("Speed", speed);
        }

        public void PlayBowDraw()
        {
            if (animator == null || health.IsDead)
                return;

            animator.ResetTrigger("BowRelease");
            animator.SetBool("Attacking", true);
            animator.SetTrigger("BowDraw");
        }

        public void PlayBowRelease()
        {
            if (animator == null || health.IsDead)
                return;

            animator.ResetTrigger("BowDraw");
            animator.SetTrigger("BowRelease");
        }

        public void EndBowAttack()
        {
            if (animator == null)
                return;

            animator.ResetTrigger("BowDraw");
            animator.ResetTrigger("BowRelease");
            animator.SetBool("Attacking", false);
        }
        public void PlayStab()
        {
            if (animator == null || health.IsDead)
                return;

            animator.ResetTrigger("Chop");
            animator.SetBool("Attacking", true);
            animator.SetTrigger("Stab");
        }

        public void PlayChop()
        {
            if (animator == null || health.IsDead)
                return;

            animator.ResetTrigger("Stab");
            animator.SetBool("Attacking", true);
            animator.SetTrigger("Chop");
        }

        public void EndAttack()
        {
            if (animator == null)
                return;

            animator.ResetTrigger("Stab");
            animator.ResetTrigger("Chop");
            animator.SetBool("Attacking", false);
        }

        private void OnDamaged(DamageInfo info)
        {
            if (animator == null || health.Current <= 0f)
                return;

            animator.SetTrigger("Hit");
        }

        private void OnDied()
        {
            if (animator == null)
                return;

            EndAttack();

            animator.ResetTrigger("Hit");
            animator.SetFloat("Speed", 0f);
            animator.SetBool("Dead", true);
        }
    }
}