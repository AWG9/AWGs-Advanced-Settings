using System;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.Levelling;
using Il2CppScheduleOne.Economy;

namespace ScheduleIQoLMod.Patches
{
    public static class EconomyPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch LevelManager.AddXP → multiply XP gained
                var addXP = AccessTools.Method(typeof(LevelManager), "AddXP");
                if (addXP != null)
                {
                    harmony.Patch(addXP,
                        prefix: new HarmonyMethod(typeof(EconomyPatches), nameof(AddXPPrefix)));
                    MelonLogger.Msg("  [OK] LevelManager.AddXP");
                }
                else
                    MelonLogger.Warning("  [WARN] LevelManager.AddXP not found");

                // Patch CustomerData.GetAdjustedWeeklySpend → multiply customer budget
                var getWeeklySpend = AccessTools.Method(typeof(CustomerData), "GetAdjustedWeeklySpend");
                if (getWeeklySpend != null)
                {
                    harmony.Patch(getWeeklySpend,
                        postfix: new HarmonyMethod(typeof(EconomyPatches), nameof(WeeklySpendPostfix)));
                    MelonLogger.Msg("  [OK] CustomerData.GetAdjustedWeeklySpend");
                }
                else
                    MelonLogger.Warning("  [WARN] CustomerData.GetAdjustedWeeklySpend not found");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"EconomyPatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Multiplies XP gained before it's processed by the level system.
        /// </summary>
        public static void AddXPPrefix(ref int xp)
        {
            float mult = ScheduleIQoLMain.Settings.XPMultiplier;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            xp = Math.Max(1, (int)(xp * mult));
        }

        /// <summary>
        /// Multiplies the customer's adjusted weekly spending budget.
        /// Higher values mean customers spend more per week.
        /// </summary>
        public static void WeeklySpendPostfix(ref float __result)
        {
            float mult = ScheduleIQoLMain.Settings.CustomerBudget;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            __result *= mult;
        }
    }
}
