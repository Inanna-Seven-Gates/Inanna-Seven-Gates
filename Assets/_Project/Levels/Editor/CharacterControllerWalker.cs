using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Inanna.Levels.EditorTools
{
    /// <summary>
    /// Anda a rota com o CharacterController da Inanna (mesma colisão, degrau e queda do jogo).
    /// Confirma de verdade o que a grade calculou. Só funciona no Play mode e devolve a Inanna para onde estava.
    /// </summary>
    public static class CharacterControllerWalker
    {
        const float StepLength = 0.2f;
        const float FallPerStep = 0.25f;
        const float ArrivalTolerance = 0.15f;
        const int PathSampling = 4;
        const int MaxStepsPerTarget = 400;
        const int MaxStepsWithoutProgress = 30;

        public static bool Walk(CharacterController controller, IReadOnlyList<Vector3> path, TraversalReport report)
        {
            if (path.Count == 0) return false;

            var transform = controller.transform;
            var originalPosition = transform.position;
            var originalRotation = transform.rotation;
            // O validador assume inimigos derrotados: tira o corpo deles do caminho durante a caminhada.
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            var enemyBodies = Object.FindObjectsByType<Inanna.Combat.Health>(FindObjectsSortMode.None)
                .Where(h => h.gameObject.layer == enemyLayer)
                .SelectMany(h => h.GetComponentsInChildren<Collider>())
                .Where(c => c.enabled)
                .ToList();
            foreach (var body in enemyBodies) body.enabled = false;
            try
            {
                Physics.SyncTransforms();
                PlaceFeetAt(controller, path[0]);

                foreach (var (target, dash) in Targets(path))
                {
                    if (dash ? DashTo(controller, target) : WalkTo(controller, target)) continue;
                    var stuckAt = Feet(controller);
                    report.AddFailure($"O CharacterController travou em ({stuckAt.x:0.0}, {stuckAt.y:0.0}, {stuckAt.z:0.0}) indo para ({target.x:0.0}, {target.z:0.0}){(dash ? " num salto com dash" : "")}.");
                    report.FailurePoint = stuckAt;
                    return false;
                }

                report.AddStep("Caminhada real: a Inanna andou a rota inteira com o CharacterController.");
                return true;
            }
            finally
            {
                foreach (var body in enemyBodies) if (body) body.enabled = true;
                controller.enabled = false;
                transform.SetPositionAndRotation(originalPosition, originalRotation);
                controller.enabled = true;
                Physics.SyncTransforms();
            }
        }

        /// <summary>Trecho longo na mesma altura = a grade saltou um vão com o dash.</summary>
        public static bool IsDashJump(Vector3 from, Vector3 to, float stepHeight)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            return dx * dx + dz * dz > 0.75f * 0.75f && Mathf.Abs(to.y - from.y) <= stepHeight;
        }

        /// <summary>Pontos a visitar: um a cada <see cref="PathSampling"/>, e sempre a decolagem e o pouso de cada salto.</summary>
        static IEnumerable<(Vector3 target, bool dash)> Targets(IReadOnlyList<Vector3> path)
        {
            for (int j = 1; j < path.Count; j++)
            {
                if (IsDashJump(path[j - 1], path[j], 0.3f))
                {
                    yield return (path[j - 1], false);
                    yield return (path[j], true);
                }
                else if (j % PathSampling == 0 || j == path.Count - 1)
                {
                    yield return (path[j], false);
                }
            }
        }

        /// <summary>Dash: atravessa o vão em linha reta, sem gravidade, como o PlayerDash faz.</summary>
        static bool DashTo(CharacterController controller, Vector3 target)
        {
            for (int step = 0; step < MaxStepsPerTarget; step++)
            {
                var delta = target - Feet(controller);
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance <= ArrivalTolerance)
                {
                    controller.Move(Vector3.down * FallPerStep); // assenta no chão do pouso
                    return true;
                }
                var before = Feet(controller);
                controller.Move(delta / distance * Mathf.Min(StepLength, distance));
                if ((Feet(controller) - before).sqrMagnitude < 0.0001f) return false; // bateu em algo no ar
            }
            return false;
        }

        static bool WalkTo(CharacterController controller, Vector3 target)
        {
            float bestDistance = float.MaxValue;
            int stepsWithoutProgress = 0;

            for (int step = 0; step < MaxStepsPerTarget; step++)
            {
                var delta = target - Feet(controller);
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance <= ArrivalTolerance) return true;

                controller.Move(delta / distance * Mathf.Min(StepLength, distance) + Vector3.down * FallPerStep);

                if (distance < bestDistance - 0.05f)
                {
                    bestDistance = distance;
                    stepsWithoutProgress = 0;
                }
                else if (++stepsWithoutProgress > MaxStepsWithoutProgress)
                {
                    return false;
                }
            }
            return false;
        }

        static Vector3 Feet(CharacterController controller)
        {
            var center = controller.transform.TransformPoint(controller.center);
            return center + Vector3.down * (controller.height * controller.transform.lossyScale.y * 0.5f);
        }

        static void PlaceFeetAt(CharacterController controller, Vector3 feet)
        {
            var transform = controller.transform;
            var centerOffset = transform.TransformPoint(controller.center) - transform.position;
            float halfHeight = controller.height * transform.lossyScale.y * 0.5f;

            controller.enabled = false;
            transform.position = feet - centerOffset + Vector3.up * (halfHeight + controller.skinWidth);
            controller.enabled = true;
            Physics.SyncTransforms();
        }
    }
}
