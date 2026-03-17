using System;
using HarmonyLib;
using MelonLoader;
using Il2CppInterop.Runtime;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Employees;
using UnityEngine;

namespace ScheduleIQoLMod.Patches
{
    public static class WorkerPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch NPCMovement.Awake → multiply WalkSpeed, RunSpeed (employees only)
                var movementAwake = AccessTools.Method(typeof(NPCMovement), "Awake");
                if (movementAwake != null)
                {
                    harmony.Patch(movementAwake,
                        postfix: new HarmonyMethod(typeof(WorkerPatches), nameof(MovementAwakePostfix)));
                    MelonLogger.Msg("  [OK] NPCMovement.Awake");
                }
                else
                    MelonLogger.Warning("  [WARN] NPCMovement.Awake not found");

                // Patch NPCSpeedController.Awake → multiply DefaultWalkSpeed (employees only)
                var speedCtrlAwake = AccessTools.Method(typeof(NPCSpeedController), "Awake");
                if (speedCtrlAwake != null)
                {
                    harmony.Patch(speedCtrlAwake,
                        postfix: new HarmonyMethod(typeof(WorkerPatches), nameof(SpeedControllerAwakePostfix)));
                    MelonLogger.Msg("  [OK] NPCSpeedController.Awake");
                }
                else
                    MelonLogger.Warning("  [WARN] NPCSpeedController.Awake not found");

                // Patch Employee.Awake → disable collisions when employee slots are increased
                var empAwake = AccessTools.Method(typeof(Employee), "Awake");
                if (empAwake != null)
                {
                    harmony.Patch(empAwake,
                        postfix: new HarmonyMethod(typeof(WorkerPatches), nameof(EmployeeAwakeCollisionPostfix)));
                    MelonLogger.Msg("  [OK] Employee.Awake (collision disable)");
                }
                else
                    MelonLogger.Warning("  [WARN] Employee.Awake not found");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"WorkerPatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Check if this NPC's GameObject has an Employee component (Botanist, Chemist, Cleaner, Packager).
        /// </summary>
        private static bool IsEmployee(Component component)
        {
            try
            {
                return component.GetComponent(Il2CppType.Of<Employee>()) != null;
            }
            catch
            {
                return false;
            }
        }

        public static void MovementAwakePostfix(NPCMovement __instance)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            if (!IsEmployee(__instance)) return;

            float moveMult = ScheduleIQoLMain.Settings.WorkerMovementSpeed;
            if (Math.Abs(moveMult - 1.0f) > 0.01f)
            {
                __instance.WalkSpeed *= moveMult;
                __instance.RunSpeed *= moveMult;
            }

            float effMult = ScheduleIQoLMain.Settings.WorkerEfficiency;
            if (Math.Abs(effMult - 1.0f) > 0.01f)
            {
                __instance.MoveSpeedMultiplier *= effMult;
            }
        }

        public static void SpeedControllerAwakePostfix(NPCSpeedController __instance)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            if (!IsEmployee(__instance)) return;

            float moveMult = ScheduleIQoLMain.Settings.WorkerMovementSpeed;
            if (Math.Abs(moveMult - 1.0f) > 0.01f)
            {
                __instance.DefaultWalkSpeed *= moveMult;
            }
        }

        /// <summary>
        /// Disable collisions on employees when EmployeeSlotMultiplier > 1.0.
        /// Prevents pathfinding issues when more employees are added to properties.
        /// </summary>
        public static void EmployeeAwakeCollisionPostfix(Employee __instance)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            float mult = ScheduleIQoLMain.Settings.EmployeeSlotMultiplier;
            if (mult <= 1.01f) return;

            DisableCollisions(__instance);
        }

        /// <summary>
        /// Disables physical collisions on an employee NPC by setting their
        /// collider to trigger mode. This prevents NPC-to-NPC collision
        /// while keeping raycasts/interactions functional.
        /// </summary>
        public static void DisableCollisions(Component npc)
        {
            try
            {
                var colliderComp = npc.GetComponent(Il2CppType.Of<Collider>());
                if (colliderComp != null)
                {
                    var collider = colliderComp.Cast<Collider>();
                    collider.isTrigger = true;
                }
            }
            catch { }
        }
    }
}
