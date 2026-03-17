using System;
using System.Collections.Generic;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Employees;
using GameProperty = Il2CppScheduleOne.Property.Property;

namespace ScheduleIQoLMod.Patches
{
    public static class PropertyPatches
    {
        // Track original employee capacities to avoid double-multiplication.
        // Key = GameObject instance ID, Value = original (unmodified) EmployeeCapacity.
        public static Dictionary<int, int> OriginalCapacities = new Dictionary<int, int>();

        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch Property.Awake → multiply EmployeeCapacity
                var propAwake = AccessTools.Method(typeof(GameProperty), "Awake");
                if (propAwake != null)
                {
                    harmony.Patch(propAwake,
                        postfix: new HarmonyMethod(typeof(PropertyPatches), nameof(PropertyAwakePostfix)));
                    MelonLogger.Msg("  [OK] Property.Awake");
                }
                else
                    MelonLogger.Warning("  [WARN] Property.Awake not found");

                // Patch Employee.AssignProperty → ensure property has enough capacity
                // and that EmployeeIdlePoints array is large enough
                var assignProp = AccessTools.Method(typeof(Employee), "AssignProperty");
                if (assignProp != null)
                {
                    harmony.Patch(assignProp,
                        prefix: new HarmonyMethod(typeof(PropertyPatches), nameof(AssignPropertyPrefix)));
                    MelonLogger.Msg("  [OK] Employee.AssignProperty (capacity enforcement)");
                }
                else
                    MelonLogger.Warning("  [WARN] Employee.AssignProperty not found");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"PropertyPatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Multiplies the employee capacity of properties and resizes
        /// the EmployeeIdlePoints array to match.
        /// Only affects properties that allow employees (EmployeeCapacity > 0).
        /// </summary>
        public static void PropertyAwakePostfix(GameProperty __instance)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            float mult = ScheduleIQoLMain.Settings.EmployeeSlotMultiplier;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            if (__instance.EmployeeCapacity <= 0)
                return;

            int instanceId = __instance.GetInstanceID();
            if (!OriginalCapacities.ContainsKey(instanceId))
                OriginalCapacities[instanceId] = __instance.EmployeeCapacity;

            int baseCap = OriginalCapacities[instanceId];
            int newCap = Math.Max(1, (int)(baseCap * mult));
            __instance.EmployeeCapacity = newCap;

            // Resize EmployeeIdlePoints array to prevent IndexOutOfRangeException
            EnsureIdlePointsCapacity(__instance, newCap);
        }

        /// <summary>
        /// Prefix on Employee.AssignProperty — ensures the target property has
        /// enough capacity and that internal arrays are properly sized.
        /// Only runs after GameplayReady (avoids premature modification during save loading).
        /// </summary>
        public static void AssignPropertyPrefix(Employee __instance, GameProperty __0)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            if (__0 == null) return;
            float mult = ScheduleIQoLMain.Settings.EmployeeSlotMultiplier;
            if (Math.Abs(mult - 1.0f) < 0.01f) return;

            try
            {
                if (__0.EmployeeCapacity <= 0) return;

                int instanceId = __0.GetInstanceID();
                if (!OriginalCapacities.ContainsKey(instanceId))
                    OriginalCapacities[instanceId] = __0.EmployeeCapacity;

                int baseCap = OriginalCapacities[instanceId];
                int newCap = Math.Max(1, (int)(baseCap * mult));
                if (__0.EmployeeCapacity < newCap)
                    __0.EmployeeCapacity = newCap;

                // Ensure EmployeeIdlePoints array is large enough
                EnsureIdlePointsCapacity(__0, newCap);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"  [PROPERTY] AssignProperty prefix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Resizes the EmployeeIdlePoints Transform[] array if it's smaller than
        /// the required capacity. Extra slots wrap around to reuse existing points.
        /// This prevents IndexOutOfRangeException when AssignProperty accesses
        /// EmployeeIdlePoints[employeeIndex] for employees beyond original capacity.
        /// </summary>
        public static void EnsureIdlePointsCapacity(GameProperty prop, int requiredCap)
        {
            try
            {
                var original = prop.EmployeeIdlePoints;
                if (original == null || original.Length == 0) return;
                if (original.Length >= requiredCap) return;

                int origLen = original.Length;
                var newPoints = new Il2CppReferenceArray<Transform>(requiredCap);
                for (int i = 0; i < requiredCap; i++)
                    newPoints[i] = original[i % origLen];
                prop.EmployeeIdlePoints = newPoints;

                MelonLogger.Msg($"  [PROPERTY] Resized EmployeeIdlePoints: {origLen} -> {requiredCap} for {prop.PropertyName}");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"  [PROPERTY] EnsureIdlePointsCapacity error: {ex.Message}");
            }
        }
    }
}
