using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.Casino;
using Il2CppScheduleOne.Money;

namespace ScheduleIQoLMod.Patches
{
    public static class GamblingPatches
    {
        // Slot machine original bet amounts (saved before scaling)
        private static int[] _originalBetAmounts;

        // Cached reflection for blackjack/RTB private property setters
        private static MethodInfo _bjSetLocalPlayerBet;
        private static MethodInfo _rtbSetLocalPlayerBet;
        private static bool _bjSetterCached;
        private static bool _rtbSetterCached;

        // Gambling context flag — when true, positive ChangeCashBalance calls
        // are multiplied by GamblingReward * GamblingWinChance.
        // Set when casino game awards money, cleared when round/spin completes.
        public static bool InGamblingContext;
        private static int _cashLogCount;

        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // ═══ MONEY MANAGER — intercept all cash changes ═══
                var changeCash = AccessTools.Method(typeof(MoneyManager), "ChangeCashBalance");
                if (changeCash != null)
                {
                    harmony.Patch(changeCash,
                        prefix: new HarmonyMethod(typeof(GamblingPatches), nameof(ChangeCashBalancePrefix)));
                    MelonLogger.Msg("  [OK] MoneyManager.ChangeCashBalance (gambling reward interceptor)");
                }
                else
                    MelonLogger.Warning("  [WARN] MoneyManager.ChangeCashBalance not found");

                // ═══ SLOT MACHINE ═══

                // Bet scaling: modify BetAmounts array via Awake postfix
                var slotAwake = AccessTools.Method(typeof(SlotMachine), "Awake");
                if (slotAwake != null)
                {
                    harmony.Patch(slotAwake,
                        postfix: new HarmonyMethod(typeof(GamblingPatches), nameof(SlotAwakePostfix)));
                    MelonLogger.Msg("  [OK] SlotMachine.Awake (bet scaling)");
                }

                // Context flag: set when spin starts
                var startSpin = AccessTools.Method(typeof(SlotMachine), "StartSpin");
                if (startSpin != null)
                {
                    harmony.Patch(startSpin,
                        prefix: new HarmonyMethod(typeof(GamblingPatches), nameof(GamblingContextSetPrefix)));
                    MelonLogger.Msg("  [OK] SlotMachine.StartSpin (context flag set)");
                }

                // Context flag: clear when spin coroutine completes
                PatchCoroutineMoveNext(harmony, typeof(SlotMachine), "StartSpin", "slot spin");

                // ═══ BLACKJACK ═══

                // Bet scaling: bypass const BET_MAXIMUM
                var bjSetBet = AccessTools.Method(typeof(BlackjackGameController), "SetLocalPlayerBet");
                if (bjSetBet != null)
                {
                    harmony.Patch(bjSetBet,
                        prefix: new HarmonyMethod(typeof(GamblingPatches), nameof(BlackjackSetBetPrefix)));
                    MelonLogger.Msg("  [OK] BlackjackGameController.SetLocalPlayerBet (bet scaling)");
                }

                // Context flag: set when player removed (payout happens here)
                var bjRemove = AccessTools.Method(typeof(BlackjackGameController), "RemoveLocalPlayerFromGame");
                if (bjRemove != null)
                {
                    harmony.Patch(bjRemove,
                        prefix: new HarmonyMethod(typeof(GamblingPatches), nameof(GamblingContextSetPrefix)));
                    MelonLogger.Msg("  [OK] BlackjackGameController.RemoveLocalPlayerFromGame (context flag set)");
                }
                PatchCoroutineMoveNext(harmony, typeof(BlackjackGameController), "RemoveLocalPlayerFromGame", "blackjack payout");

                // ═══ RIDE THE BUS ═══

                // Bet scaling: bypass const BET_MAXIMUM
                var rtbSetBet = AccessTools.Method(typeof(RTBGameController), "SetLocalPlayerBet");
                if (rtbSetBet != null)
                {
                    harmony.Patch(rtbSetBet,
                        prefix: new HarmonyMethod(typeof(GamblingPatches), nameof(RTBSetBetPrefix)));
                    MelonLogger.Msg("  [OK] RTBGameController.SetLocalPlayerBet (bet scaling)");
                }

                // Context flag: set when player removed (payout happens here)
                var rtbRemove = AccessTools.Method(typeof(RTBGameController), "RemoveLocalPlayerFromGame");
                if (rtbRemove != null)
                {
                    harmony.Patch(rtbRemove,
                        prefix: new HarmonyMethod(typeof(GamblingPatches), nameof(GamblingContextSetPrefix)));
                    MelonLogger.Msg("  [OK] RTBGameController.RemoveLocalPlayerFromGame (context flag set)");
                }
                PatchCoroutineMoveNext(harmony, typeof(RTBGameController), "RemoveLocalPlayerFromGame", "RTB payout");
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"GamblingPatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Recursively searches nested types for a coroutine state machine
        /// containing the given name, then patches its MoveNext to clear
        /// the gambling context flag when the coroutine completes.
        /// </summary>
        private static void PatchCoroutineMoveNext(HarmonyLib.Harmony harmony, Type parentType, string nameContains, string label)
        {
            try
            {
                Type coroutineType = FindNestedType(parentType, nameContains);
                if (coroutineType != null)
                {
                    var moveNext = AccessTools.Method(coroutineType, "MoveNext");
                    if (moveNext != null)
                    {
                        harmony.Patch(moveNext,
                            postfix: new HarmonyMethod(typeof(GamblingPatches), nameof(CoroutineMoveNextPostfix)));
                        MelonLogger.Msg($"  [OK] {coroutineType.Name}.MoveNext ({label} context clear)");
                    }
                    else
                        MelonLogger.Warning($"  [WARN] MoveNext not found on {coroutineType.Name}");
                }
                else
                    MelonLogger.Warning($"  [WARN] Coroutine type containing '{nameContains}' not found in {parentType.Name}");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"  [WARN] Failed to patch {label} coroutine: {ex.Message}");
            }
        }

        private static Type FindNestedType(Type parentType, string nameContains)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Public;
            foreach (var nested in parentType.GetNestedTypes(flags))
            {
                if (nested.Name.Contains(nameContains))
                    return nested;
                // Check deeper nesting (coroutine types are often nested 2 levels deep)
                var deeper = FindNestedType(nested, nameContains);
                if (deeper != null) return deeper;
            }
            return null;
        }

        // ═══════════════════════════════════════════
        //  MONEY MANAGER — CENTRAL REWARD INTERCEPTOR
        // ═══════════════════════════════════════════

        /// <summary>
        /// Prefix on MoneyManager.ChangeCashBalance. When InGamblingContext is true
        /// and the change is positive (a win), multiply it by GamblingReward * GamblingWinChance.
        /// This catches all casino payouts regardless of whether IL2CPP inlined
        /// GetWinAmount/GetPayout into coroutines.
        /// </summary>
        public static void ChangeCashBalancePrefix(ref float change)
        {
            if (!InGamblingContext) return;
            if (change <= 0f) return; // only multiply winnings, not charges

            float combined = ScheduleIQoLMain.Settings.GamblingReward
                           * ScheduleIQoLMain.Settings.GamblingWinChance;
            if (Math.Abs(combined - 1.0f) < 0.01f) return;

            float original = change;
            change *= combined;

            _cashLogCount++;
            if (_cashLogCount <= 10 || _cashLogCount % 50 == 0)
                MelonLogger.Msg($"  [GAMBLING] ChangeCashBalance: {original:F0} -> {change:F0} (x{combined})");
        }

        // ═══════════════════════════════════════════
        //  CONTEXT FLAG MANAGEMENT
        // ═══════════════════════════════════════════

        /// <summary>
        /// Generic prefix that sets the gambling context flag.
        /// Used on: SlotMachine.StartSpin, BlackjackGameController.RemoveLocalPlayerFromGame,
        /// RTBGameController.RemoveLocalPlayerFromGame.
        /// </summary>
        public static void GamblingContextSetPrefix()
        {
            InGamblingContext = true;
        }

        /// <summary>
        /// Postfix on coroutine MoveNext. When MoveNext returns false
        /// (coroutine completed), clear the gambling context flag.
        /// </summary>
        public static void CoroutineMoveNextPostfix(bool __result)
        {
            if (!__result) // coroutine finished
            {
                InGamblingContext = false;
            }
        }

        // ═══════════════════════════════════════════
        //  SLOT MACHINE — BET SCALING
        // ═══════════════════════════════════════════

        /// <summary>
        /// Scales the static BetAmounts array by GamblingBetAmount.
        /// Called from RetroactiveApply and SlotAwake postfix.
        /// </summary>
        public static void ScaleSlotBetAmounts()
        {
            float mult = ScheduleIQoLMain.Settings.GamblingBetAmount;

            try
            {
                if (SlotMachine.BetAmounts == null) return;

                if (_originalBetAmounts == null)
                {
                    _originalBetAmounts = new int[SlotMachine.BetAmounts.Length];
                    for (int i = 0; i < SlotMachine.BetAmounts.Length; i++)
                        _originalBetAmounts[i] = SlotMachine.BetAmounts[i];
                    MelonLogger.Msg($"  [SLOTS] Saved original BetAmounts: [{string.Join(", ", _originalBetAmounts)}]");
                }

                for (int i = 0; i < SlotMachine.BetAmounts.Length; i++)
                    SlotMachine.BetAmounts[i] = Math.Max(1, (int)(_originalBetAmounts[i] * mult));

                MelonLogger.Msg($"  [SLOTS] BetAmounts scaled to: [{string.Join(", ", SlotMachine.BetAmounts)}] (x{mult})");
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"  [SLOTS] BetAmounts scaling error: {ex.Message}");
            }
        }

        public static void SlotAwakePostfix()
        {
            if (!ScheduleIQoLMain.GameplayReady) return;
            float mult = ScheduleIQoLMain.Settings.GamblingBetAmount;
            if (Math.Abs(mult - 1.0f) < 0.01f) return;
            ScaleSlotBetAmounts();
        }

        // ═══════════════════════════════════════════
        //  BLACKJACK — BET SCALING
        // ═══════════════════════════════════════════

        /// <summary>
        /// PREFIX REPLACEMENT for BlackjackGameController.SetLocalPlayerBet.
        /// BET_MAXIMUM (1000) is const/inlined — we bypass the clamp.
        /// </summary>
        public static bool BlackjackSetBetPrefix(BlackjackGameController __instance, float bet)
        {
            float betMult = ScheduleIQoLMain.Settings.GamblingBetAmount;
            if (Math.Abs(betMult - 1.0f) < 0.01f) return true;

            try
            {
                float scaledBet = bet * betMult;
                float scaledMax = 1000f * betMult;
                float clamped = Math.Clamp(scaledBet, 10f, scaledMax);

                if (!_bjSetterCached)
                {
                    _bjSetLocalPlayerBet = AccessTools.PropertySetter(
                        typeof(BlackjackGameController), "LocalPlayerBet");
                    _bjSetterCached = true;
                    if (_bjSetLocalPlayerBet != null)
                        MelonLogger.Msg("  [BJ] Cached LocalPlayerBet setter");
                }

                if (_bjSetLocalPlayerBet != null)
                    _bjSetLocalPlayerBet.Invoke(__instance, new object[] { clamped });
                else
                {
                    var field = AccessTools.Field(typeof(BlackjackGameController),
                        "<LocalPlayerBet>k__BackingField");
                    if (field != null)
                        field.SetValue(__instance, clamped);
                }

                try { __instance.onLocalPlayerBetChange?.Invoke(); } catch { }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"  [BJ] SetLocalPlayerBet prefix error: {ex.Message}");
                return true;
            }

            return false;
        }

        // ═══════════════════════════════════════════
        //  RIDE THE BUS — BET SCALING
        // ═══════════════════════════════════════════

        /// <summary>
        /// PREFIX REPLACEMENT for RTBGameController.SetLocalPlayerBet.
        /// BET_MAXIMUM (500) is const/inlined — we bypass the clamp.
        /// </summary>
        public static bool RTBSetBetPrefix(RTBGameController __instance, float bet)
        {
            float betMult = ScheduleIQoLMain.Settings.GamblingBetAmount;
            if (Math.Abs(betMult - 1.0f) < 0.01f) return true;

            try
            {
                float scaledBet = bet * betMult;
                float scaledMax = 500f * betMult;
                float clamped = Math.Clamp(scaledBet, 10f, scaledMax);

                if (!_rtbSetterCached)
                {
                    _rtbSetLocalPlayerBet = AccessTools.PropertySetter(
                        typeof(RTBGameController), "LocalPlayerBet");
                    _rtbSetterCached = true;
                    if (_rtbSetLocalPlayerBet != null)
                        MelonLogger.Msg("  [RTB] Cached LocalPlayerBet setter");
                }

                if (_rtbSetLocalPlayerBet != null)
                    _rtbSetLocalPlayerBet.Invoke(__instance, new object[] { clamped });
                else
                {
                    var field = AccessTools.Field(typeof(RTBGameController),
                        "<LocalPlayerBet>k__BackingField");
                    if (field != null)
                        field.SetValue(__instance, clamped);
                }

                try { __instance.onLocalPlayerBetChange?.Invoke(); } catch { }
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"  [RTB] SetLocalPlayerBet prefix error: {ex.Message}");
                return true;
            }

            return false;
        }
    }
}
