using System;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.ObjectScripts;

namespace ScheduleIQoLMod.Patches
{
    public static class ProductionPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch Plant.Initialize → divide GrowthTime for faster growth
                var plantInit = AccessTools.Method(typeof(Plant), "Initialize");
                if (plantInit != null)
                {
                    harmony.Patch(plantInit,
                        postfix: new HarmonyMethod(typeof(ProductionPatches), nameof(PlantInitPostfix)));
                    MelonLogger.Msg("  [OK] Plant.Initialize");
                }
                else
                    MelonLogger.Warning("  [WARN] Plant.Initialize not found");

                // Patch DryingRack.GetDryMultiplier → multiply return for faster drying
                var getDryMult = AccessTools.Method(typeof(DryingRack), "GetDryMultiplier");
                if (getDryMult != null)
                {
                    harmony.Patch(getDryMult,
                        postfix: new HarmonyMethod(typeof(ProductionPatches), nameof(DryMultiplierPostfix)));
                    MelonLogger.Msg("  [OK] DryingRack.GetDryMultiplier");
                }
                else
                    MelonLogger.Warning("  [WARN] DryingRack.GetDryMultiplier not found");

                // Patch MixingStation.Awake → we'll adjust CurrentMixTime via StartOperation
                var mixStart = AccessTools.Method(typeof(MixingStation), "StartMix");
                if (mixStart != null)
                {
                    harmony.Patch(mixStart,
                        postfix: new HarmonyMethod(typeof(ProductionPatches), nameof(MixStartPostfix)));
                    MelonLogger.Msg("  [OK] MixingStation.StartMix");
                }
                else
                {
                    // Try alternative method name
                    var mixBegin = AccessTools.Method(typeof(MixingStation), "BeginMix");
                    if (mixBegin != null)
                    {
                        harmony.Patch(mixBegin,
                            postfix: new HarmonyMethod(typeof(ProductionPatches), nameof(MixStartPostfix)));
                        MelonLogger.Msg("  [OK] MixingStation.BeginMix");
                    }
                    else
                        MelonLogger.Warning("  [WARN] MixingStation.StartMix/BeginMix not found - mix speed not patched");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"ProductionPatches.Apply failed: {ex.Message}");
            }
        }

        public static void PlantInitPostfix(Plant __instance)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            float mult = ScheduleIQoLMain.Settings.GrowthSpeed;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            // Higher GrowthSpeed multiplier = faster growth = lower GrowthTime
            int newTime = Math.Max(1, (int)(__instance.GrowthTime / mult));
            __instance.GrowthTime = newTime;
        }

        public static void DryMultiplierPostfix(ref float __result)
        {
            float mult = ScheduleIQoLMain.Settings.StationSpeed;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            // Higher StationSpeed = faster drying = higher multiplier
            __result *= mult;
        }

        public static void MixStartPostfix(MixingStation __instance)
        {
            float mult = ScheduleIQoLMain.Settings.StationSpeed;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            // Higher StationSpeed = faster mixing = lower mix time
            int currentTime = __instance.CurrentMixTime;
            __instance.CurrentMixTime = Math.Max(1, (int)(currentTime / mult));
        }
    }
}
