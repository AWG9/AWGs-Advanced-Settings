using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.Property;
using Il2CppTMPro;

namespace ScheduleIQoLMod.Patches
{
    public static class LaunderingPatches
    {
        // Cached reflection for laundering UI label
        private static FieldInfo _launderCapacityLabelField;
        private static bool _labelFieldCached;

        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch LaunderingInterface.get_maxLaunderAmount → multiply by LaunderingAmount
                var getMaxAmount = AccessTools.Method(typeof(LaunderingInterface), "get_maxLaunderAmount");
                if (getMaxAmount != null)
                {
                    harmony.Patch(getMaxAmount,
                        postfix: new HarmonyMethod(typeof(LaunderingPatches), nameof(MaxLaunderAmountPostfix)));
                    MelonLogger.Msg("  [OK] LaunderingInterface.get_maxLaunderAmount");
                }
                else
                    MelonLogger.Warning("  [WARN] LaunderingInterface.get_maxLaunderAmount not found");

                // Patch Business.get_appliedLaunderLimit → multiply by LaunderingAmount
                var getLaunderLimit = AccessTools.Method(typeof(Business), "get_appliedLaunderLimit");
                if (getLaunderLimit != null)
                {
                    harmony.Patch(getLaunderLimit,
                        postfix: new HarmonyMethod(typeof(LaunderingPatches), nameof(AppliedLaunderLimitPostfix)));
                    MelonLogger.Msg("  [OK] Business.get_appliedLaunderLimit");
                }
                else
                    MelonLogger.Warning("  [WARN] Business.get_appliedLaunderLimit not found");

                // Patch Business.StartLaunderingOperation → adjust speed and deposit size
                var startOp = AccessTools.Method(typeof(Business), "StartLaunderingOperation");
                if (startOp != null)
                {
                    harmony.Patch(startOp,
                        postfix: new HarmonyMethod(typeof(LaunderingPatches), nameof(StartLaunderingPostfix)));
                    MelonLogger.Msg("  [OK] Business.StartLaunderingOperation");
                }
                else
                    MelonLogger.Warning("  [WARN] Business.StartLaunderingOperation not found");

                // Patch LaunderingInterface.Open → fix capacity label display
                var openMethod = AccessTools.Method(typeof(LaunderingInterface), "Open");
                if (openMethod != null)
                {
                    harmony.Patch(openMethod,
                        postfix: new HarmonyMethod(typeof(LaunderingPatches), nameof(LaunderingOpenPostfix)));
                    MelonLogger.Msg("  [OK] LaunderingInterface.Open (capacity label fix)");
                }
                else
                    MelonLogger.Warning("  [WARN] LaunderingInterface.Open not found");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"LaunderingPatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Multiplies the max amount that can be laundered per operation.
        /// </summary>
        public static void MaxLaunderAmountPostfix(ref int __result)
        {
            float mult = ScheduleIQoLMain.Settings.LaunderingAmount;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            __result = Math.Max(1, (int)(__result * mult));
        }

        /// <summary>
        /// Multiplies the business-level laundering limit.
        /// </summary>
        public static void AppliedLaunderLimitPostfix(ref float __result)
        {
            float mult = ScheduleIQoLMain.Settings.LaunderingAmount;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            __result *= mult;
        }

        /// <summary>
        /// After a laundering operation is created, adjusts its completion time
        /// (LaunderingSpeed + DepositInterval) and deposit amount (BankDepositSize).
        /// </summary>
        public static void StartLaunderingPostfix(Business __instance)
        {
            float speedMult = ScheduleIQoLMain.Settings.LaunderingSpeed;
            float depositMult = ScheduleIQoLMain.Settings.BankDepositSize;
            float intervalMult = ScheduleIQoLMain.Settings.DepositInterval;

            bool needsSpeedAdjust = Math.Abs(speedMult - 1.0f) > 0.01f || Math.Abs(intervalMult - 1.0f) > 0.01f;
            bool needsDepositAdjust = Math.Abs(depositMult - 1.0f) > 0.01f;

            if (!needsSpeedAdjust && !needsDepositAdjust)
                return;

            try
            {
                var ops = __instance.LaunderingOperations;
                if (ops == null || ops.Count == 0)
                    return;

                // Adjust the most recently added operation
                var lastOp = ops[ops.Count - 1];

                // Faster completion: divide time by combined speed multipliers
                if (needsSpeedAdjust)
                {
                    float combinedSpeed = speedMult * intervalMult;
                    lastOp.completionTime_Minutes = Math.Max(1, (int)(lastOp.completionTime_Minutes / combinedSpeed));
                }

                // Bigger deposits: multiply the operation amount
                if (needsDepositAdjust)
                {
                    lastOp.amount *= depositMult;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"LaunderingPatches.StartLaunderingPostfix: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix on LaunderingInterface.Open — updates the capacity label to show
        /// the multiplied laundering capacity instead of the base value.
        /// </summary>
        public static void LaunderingOpenPostfix(LaunderingInterface __instance)
        {
            float mult = ScheduleIQoLMain.Settings.LaunderingAmount;
            if (Math.Abs(mult - 1.0f) < 0.01f) return;

            try
            {
                if (!_labelFieldCached)
                {
                    _launderCapacityLabelField = AccessTools.Field(typeof(LaunderingInterface), "launderCapacityLabel");
                    _labelFieldCached = true;
                }

                if (_launderCapacityLabelField == null) return;

                var labelObj = _launderCapacityLabelField.GetValue(__instance);
                if (labelObj == null) return;

                var label = (TextMeshProUGUI)labelObj;
                if (label == null) return;

                // Get the business to read multiplied capacity
                var biz = __instance.business;
                if (biz == null) return;

                // The display should show the effective (multiplied) capacity
                float effectiveCap = biz.LaunderCapacity;
                // appliedLaunderLimit already has our postfix multiplier applied
                float effectiveLimit = biz.appliedLaunderLimit;

                // Update label with the effective capacity
                label.text = $"${effectiveCap:N0}";
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"LaunderingPatches.LaunderingOpenPostfix: {ex.Message}");
            }
        }
    }
}
