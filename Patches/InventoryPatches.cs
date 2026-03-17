using System;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.Storage;

namespace ScheduleIQoLMod.Patches
{
    public static class InventoryPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Patch ItemInstance.get_StackLimit → multiply return value
                var stackLimitGetter = AccessTools.Method(typeof(ItemInstance), "get_StackLimit");
                if (stackLimitGetter != null)
                {
                    harmony.Patch(stackLimitGetter,
                        postfix: new HarmonyMethod(typeof(InventoryPatches), nameof(StackLimitPostfix)));
                    MelonLogger.Msg("  [OK] ItemInstance.get_StackLimit");
                }
                else
                    MelonLogger.Warning("  [WARN] ItemInstance.get_StackLimit not found");

                // Patch StorageEntity.Awake → multiply SlotCount before slots are created
                var storageAwake = AccessTools.Method(typeof(StorageEntity), "Awake");
                if (storageAwake != null)
                {
                    harmony.Patch(storageAwake,
                        prefix: new HarmonyMethod(typeof(InventoryPatches), nameof(StorageAwakePrefix)));
                    MelonLogger.Msg("  [OK] StorageEntity.Awake");
                }
                else
                    MelonLogger.Warning("  [WARN] StorageEntity.Awake not found");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"InventoryPatches.Apply failed: {ex.Message}");
            }
        }

        public static void StackLimitPostfix(ref int __result)
        {
            float mult = ScheduleIQoLMain.Settings.StackSizeMultiplier;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            __result = Math.Max(1, (int)(__result * mult));
        }

        public static void StorageAwakePrefix(StorageEntity __instance)
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            float mult = ScheduleIQoLMain.Settings.StorageSizeMultiplier;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return;

            int newCount = Math.Max(1, (int)(__instance.SlotCount * mult));
            // Clamp to game's MAX_SLOTS to avoid issues
            if (StorageEntity.MAX_SLOTS > 0)
                newCount = Math.Min(newCount, StorageEntity.MAX_SLOTS);

            __instance.SlotCount = newCount;
        }
    }
}
