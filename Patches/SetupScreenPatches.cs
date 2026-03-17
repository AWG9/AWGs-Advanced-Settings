using System;
using HarmonyLib;
using MelonLoader;
using Il2CppScheduleOne.UI.MainMenu;

namespace ScheduleIQoLMod.Patches
{
    /// <summary>
    /// Harmony patches for the new-game SetupScreen.
    /// Detects when the setup screen opens/closes and hooks the StartGame flow
    /// so our QoL settings get applied to newly created saves.
    /// </summary>
    public static class SetupScreenPatches
    {
        /// <summary>Whether the SetupScreen is currently visible.</summary>
        public static bool IsSetupScreenActive { get; private set; }

        /// <summary>The currently active SetupScreen instance (null when not active).</summary>
        public static SetupScreen ActiveInstance { get; private set; }

        /// <summary>The save slot index selected for the new game.</summary>
        public static int SelectedSlotIndex { get; private set; }

        /// <summary>
        /// Registers all patches in this class on the provided Harmony instance.
        /// </summary>
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            try
            {
                // Primary trigger: NewGameScreen.SlotSelected(int) - called when user clicks a save slot
                var slotSelectedMethod = AccessTools.Method(typeof(NewGameScreen), "SlotSelected");
                if (slotSelectedMethod != null)
                {
                    harmony.Patch(slotSelectedMethod,
                        postfix: new HarmonyMethod(typeof(SetupScreenPatches), nameof(SlotSelectedPostfix)));
                    MelonLogger.Msg("  [OK] NewGameScreen.SlotSelected patched");
                }
                else
                {
                    MelonLogger.Warning("  [WARN] NewGameScreen.SlotSelected method not found");
                }

                // Fallback trigger: SetupScreen.Initialize(int) - in case SlotSelected doesn't fire
                var initMethod = AccessTools.Method(typeof(SetupScreen), "Initialize");
                if (initMethod != null)
                {
                    harmony.Patch(initMethod,
                        postfix: new HarmonyMethod(typeof(SetupScreenPatches), nameof(InitializePostfix)));
                    MelonLogger.Msg("  [OK] SetupScreen.Initialize patched");
                }
                else
                {
                    MelonLogger.Warning("  [WARN] SetupScreen.Initialize method not found");
                }

                // Fallback trigger: SetupScreen.Start() - fires when the component first starts
                var startMethod = AccessTools.Method(typeof(SetupScreen), "Start");
                if (startMethod != null)
                {
                    harmony.Patch(startMethod,
                        postfix: new HarmonyMethod(typeof(SetupScreenPatches), nameof(SetupStartPostfix)));
                    MelonLogger.Msg("  [OK] SetupScreen.Start patched");
                }
                else
                {
                    MelonLogger.Warning("  [WARN] SetupScreen.Start method not found");
                }

                // Patch SetupScreen.StartGame() - called when user clicks Start
                var startGameMethod = AccessTools.Method(typeof(SetupScreen), "StartGame");
                if (startGameMethod != null)
                {
                    harmony.Patch(startGameMethod,
                        prefix: new HarmonyMethod(typeof(SetupScreenPatches), nameof(StartGamePrefix)));
                    MelonLogger.Msg("  [OK] SetupScreen.StartGame patched");
                }
                else
                {
                    MelonLogger.Warning("  [WARN] SetupScreen.StartGame method not found");
                }

                // Patch MainMenuScreen.Close(bool) - to detect when setup screen is dismissed
                var closeMethod = AccessTools.Method(typeof(MainMenuScreen), "Close");
                if (closeMethod != null)
                {
                    harmony.Patch(closeMethod,
                        postfix: new HarmonyMethod(typeof(SetupScreenPatches), nameof(ClosePostfix)));
                    MelonLogger.Msg("  [OK] MainMenuScreen.Close patched");
                }
                else
                {
                    MelonLogger.Warning("  [WARN] MainMenuScreen.Close method not found");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"SetupScreenPatches.Apply failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for NewGameScreen.SlotSelected(int slotIndex).
        /// Primary trigger - fires when the user clicks a save slot on the new game screen.
        /// </summary>
        public static void SlotSelectedPostfix(NewGameScreen __instance, int slotIndex)
        {
            try
            {
                MelonLogger.Msg($"[SetupScreenPatches] SlotSelected fired for slot {slotIndex}");

                // Avoid re-activation if already active
                if (IsSetupScreenActive)
                {
                    MelonLogger.Msg("[SetupScreenPatches] Already active, skipping re-activation");
                    return;
                }

                SelectedSlotIndex = slotIndex;
                ActiveInstance = __instance.SetupScreen;

                ActivateUI();
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SetupScreenPatches] SlotSelectedPostfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for SetupScreen.Initialize(int index).
        /// Fallback trigger if SlotSelected doesn't fire.
        /// </summary>
        public static void InitializePostfix(SetupScreen __instance, int index)
        {
            try
            {
                MelonLogger.Msg($"[SetupScreenPatches] Initialize fired for slot {index}");

                if (IsSetupScreenActive)
                    return;

                SelectedSlotIndex = index;
                ActiveInstance = __instance;

                ActivateUI();
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SetupScreenPatches] InitializePostfix error: {ex.Message}");
            }
        }

        /// <summary>
        /// Postfix for SetupScreen.Start().
        /// Another fallback - fires when the SetupScreen component first starts.
        /// </summary>
        public static void SetupStartPostfix(SetupScreen __instance)
        {
            try
            {
                MelonLogger.Msg("[SetupScreenPatches] SetupScreen.Start fired");

                // Start only fires once, so we just cache the instance
                // The UI will be activated when Initialize or SlotSelected fires
                if (ActiveInstance == null)
                    ActiveInstance = __instance;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SetupScreenPatches] SetupStartPostfix error: {ex.Message}");
            }
        }

        private static void ActivateUI()
        {
            IsSetupScreenActive = true;
            UI.NewSaveSettingsUI.Activate(ScheduleIQoLMain.Settings.Clone());
            MelonLogger.Msg($"[SetupScreenPatches] QoL settings UI activated for slot {SelectedSlotIndex}");
        }

        /// <summary>
        /// Prefix for SetupScreen.StartGame().
        /// Called just BEFORE the game creates the save folder and loads.
        /// </summary>
        public static void StartGamePrefix(SetupScreen __instance)
        {
            try
            {
                MelonLogger.Msg("[SetupScreenPatches] StartGame fired");

                // Commit the UI settings to the main mod settings
                ModSettings configured = UI.NewSaveSettingsUI.GetConfiguredSettings();
                if (configured != null)
                {
                    ScheduleIQoLMain.Settings = configured;
                    MelonLogger.Msg("[SetupScreenPatches] QoL settings committed for new save");
                }

                // Also save as global defaults for future new games
                try
                {
                    Utilities.ConfigManager.SaveGlobal(ScheduleIQoLMain.Settings);
                }
                catch (Exception saveEx)
                {
                    MelonLogger.Warning($"[SetupScreenPatches] Failed to save global config: {saveEx.Message}");
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SetupScreenPatches] StartGamePrefix error: {ex.Message}");
            }
            finally
            {
                // ALWAYS deactivate the UI - even if saving fails
                // Otherwise the IMGUI panel renders every frame during gameplay
                Deactivate();
                MelonLogger.Msg("[SetupScreenPatches] UI deactivated");
            }
        }

        /// <summary>
        /// Postfix for MainMenuScreen.Close(bool).
        /// Detects if the SetupScreen specifically was closed (e.g., user pressed Back).
        /// </summary>
        public static void ClosePostfix(MainMenuScreen __instance)
        {
            try
            {
                // Check if the closed screen is our cached SetupScreen
                if (IsSetupScreenActive && ActiveInstance != null &&
                    __instance.Pointer == ActiveInstance.Pointer)
                {
                    MelonLogger.Msg("[SetupScreenPatches] Setup screen closed (back/cancel)");
                    Deactivate();
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[SetupScreenPatches] ClosePostfix error: {ex.Message}");
            }
        }

        private static void Deactivate()
        {
            IsSetupScreenActive = false;
            ActiveInstance = null;
            UI.NewSaveSettingsUI.Deactivate();
        }
    }
}
