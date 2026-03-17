using System;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.GameTime;

namespace ScheduleIQoLMod.Patches
{
    public static class TimePatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch TimeManager.get_MinuteDuration → scale game minute length
                var getMinDuration = AccessTools.Method(typeof(TimeManager), "get_MinuteDuration");
                if (getMinDuration != null)
                {
                    harmony.Patch(getMinDuration,
                        postfix: new HarmonyMethod(typeof(TimePatches), nameof(MinuteDurationPostfix)));
                    MelonLogger.Msg("  [OK] TimeManager.get_MinuteDuration");
                }
                else
                    MelonLogger.Warning("  [WARN] TimeManager.get_MinuteDuration not found");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"TimePatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Scales the duration of each in-game minute.
        /// Higher DaySpeed = shorter minute duration = faster time passage.
        /// </summary>
        public static void MinuteDurationPostfix(ref float __result)
        {
            float mult = ScheduleIQoLMain.Settings.DaySpeed;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            // Prevent extremely small durations that could cause issues
            __result = Math.Max(0.001f, __result / mult);
        }
    }
}
