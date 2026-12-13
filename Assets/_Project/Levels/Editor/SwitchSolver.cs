using System.Linq;
using UnityEngine;

namespace Inanna.Levels.EditorTools
{
    /// <summary>
    /// Faz o que o jogador faria para destravar o caminho: pega chaves alcançadas, aciona alavancas que o
    /// bumerangue alcança e reavalia as portas (<see cref="SwitchGate"/>).
    /// </summary>
    public static class SwitchSolver
    {
        const float KeyPickupRadius = 1f;

        /// <summary>Tenta destravar algo a partir da área já alcançada. True se mudou alguma coisa na cena.</summary>
        public static bool TryProgress(TraversalGrid grid, Reachability reach, TraversalSettings settings, TraversalReport report)
        {
            bool changed = CollectReachableKeys(grid, reach, report) || ClearReachedRooms(grid, reach, report) || TryActivateRangedSwitch(grid, reach, settings, report);
            if (changed) EvaluateSwitchGates(report);
            return changed;
        }

        /// <summary>Pega as chaves perto de um ponto (ex.: quando a rota chega na chave). True se pegou alguma.</summary>
        public static bool CollectKeysNear(Vector3 feet, float radius, TraversalReport report)
        {
            bool collected = false;
            foreach (var key in Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None))
            {
                if (key.IsActivated || TraversalQueries.HorizontalDistance(key.transform.position, feet) > radius) continue;
                key.SetActivatedImmediate(true);
                report.AddStep($"Chave '{key.KeyName}' pega.");
                collected = true;
            }
            if (collected) EvaluateSwitchGates(report);
            return collected;
        }

        public static void EvaluateSwitchGates(TraversalReport report)
        {
            foreach (var gate in Object.FindObjectsByType<SwitchGate>(FindObjectsSortMode.None).OrderBy(g => g.name))
            {
                bool wasOpen = gate.IsOpen;
                gate.EvaluateImmediate();
                if (!wasOpen && gate.IsOpen) report.AddStep($"Porta '{gate.name}' abriu.");
            }
        }

        static bool CollectReachableKeys(TraversalGrid grid, Reachability reach, TraversalReport report)
        {
            bool collected = false;
            foreach (var key in Object.FindObjectsByType<KeyPickup>(FindObjectsSortMode.None))
            {
                if (key.IsActivated) continue;
                // Mesmo andar da chave (fase com andares empilhados).
                var keyPosition = key.transform.position;
                if (!grid.WalkableCellsAround(keyPosition, KeyPickupRadius).Any(c => reach.IsReached(c) && Mathf.Abs(grid.FeetPosition(c).y - keyPosition.y) < 2.5f)) continue;
                key.SetActivatedImmediate(true);
                report.AddStep($"Chave '{key.KeyName}' pega (alcançável).");
                collected = true;
            }
            return collected;
        }

        /// <summary>
        /// Sala de combate alcançada conta como vencida (o validador assume que o jogador derrota os inimigos):
        /// liga os interruptores dela, como os braseiros da P3.
        /// </summary>
        static bool ClearReachedRooms(TraversalGrid grid, Reachability reach, TraversalReport report)
        {
            bool changed = false;
            foreach (var roomSwitch in Object.FindObjectsByType<RoomClearSwitch>(FindObjectsSortMode.None).OrderBy(s => s.name))
            {
                if (roomSwitch.IsActivated || !roomSwitch.Room) continue;
                var trigger = roomSwitch.Room.TriggerBounds;
                float radius = Mathf.Max(trigger.extents.x, trigger.extents.z);
                bool reached = grid.WalkableCellsAround(trigger.center, radius).Any(c => reach.IsReached(c) && trigger.Contains(grid.FeetPosition(c) + Vector3.up * 0.5f));
                if (!reached) continue;
                roomSwitch.SetActivatedImmediate(true);
                report.AddStep($"Sala '{roomSwitch.Room.name}' vencida: '{roomSwitch.name}' ligou.");
                changed = true;
            }
            return changed;
        }

        static bool TryActivateRangedSwitch(TraversalGrid grid, Reachability reach, TraversalSettings settings, TraversalReport report)
        {
            foreach (var damageSwitch in Object.FindObjectsByType<DamageSwitch>(FindObjectsSortMode.None).OrderBy(s => s.name))
            {
                if (damageSwitch.IsActivated) continue;
                if (!TraversalQueries.TryGetBounds(damageSwitch.transform, out var bounds)) continue;
                if (!TraversalQueries.TryFindRangedSpot(grid, reach, damageSwitch.transform, bounds, settings, out var eye, out float distance)) continue;

                report.AddStep($"Alavanca '{damageSwitch.name}' acionada a {distance:0.0} m, de ({eye.x:0.0}, {eye.z:0.0}).");
                if (damageSwitch.RangedOnly)
                {
                    if (distance <= settings.MeleeReach + settings.AgentRadius)
                        report.AddWarning($"'{damageSwitch.name}' é alcançável no corpo a corpo ({distance:0.0} m): não obriga o uso do bumerangue.");
                    float comfortable = settings.RangedReach * settings.ComfortableReachRatio;
                    if (distance > comfortable)
                        report.AddWarning($"'{damageSwitch.name}' exige arremesso de {distance:0.0} m ({distance / settings.RangedReach:P0} do alcance). No caminho obrigatório, o ideal é até {comfortable:0.0} m.");
                }
                damageSwitch.SetActivatedImmediate(true);
                return true;
            }
            return false;
        }
    }
}
