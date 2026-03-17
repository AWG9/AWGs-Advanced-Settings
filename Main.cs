using System;
using MelonLoader;
using HarmonyLib;
using UnityEngine;
using Il2CppInterop.Runtime;
using ScheduleIQoLMod.Utilities;
using ScheduleIQoLMod.UI;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.UI.ATM;
using Il2CppScheduleOne.Property;
using GameProperty = Il2CppScheduleOne.Property.Property;

[assembly: MelonInfo(typeof(ScheduleIQoLMod.ScheduleIQoLMain), "AWG's Advanced Settings", "1.0.0", "AWG")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace ScheduleIQoLMod
{
    public class ScheduleIQoLMain : MelonMod
    {
        public static ScheduleIQoLMain Instance { get; private set; }
        public static ModSettings Settings { get; set; }
        public static new HarmonyLib.Harmony HarmonyInstance { get; private set; }

        /// <summary>
        /// True once per-save settings are loaded and RetroactiveApply has run.
        /// Awake/Start patches check this flag to avoid firing with wrong settings
        /// during scene loading (before per-save config is loaded).
        /// After this is true, new objects (bought storage, spawned NPCs) get
        /// caught by Harmony patches normally.
        /// </summary>
        public static bool GameplayReady { get; private set; }

        // Tracks whether gameplay patches have been applied for the current session
        private bool _patchesApplied;

        // The save folder path for the currently loaded game
        private string _currentSavePath;

        // Delayed employee scan: employees spawn via network after scene load
        private float _employeeScanTimer = -1f;
        private bool _employeeScanDone;
        private const float EMPLOYEE_SCAN_DELAY = 5f; // seconds after scene load

        // ATM persistent tracking: we keep WeeklyDepositSum at 0 and track deposits ourselves.
        // This bypasses all inlined const "if (sum >= 10000)" checks in the game code.
        private static float _atmRealDepositTotal;
        private static bool _atmTrackingActive;

        public override void OnInitializeMelon()
        {
            Instance = this;
            Settings = new ModSettings();
            HarmonyInstance = new HarmonyLib.Harmony("com.awgryann.schedulei.qol");

            LoggerInstance.Msg("══════════════════════════════════════");
            LoggerInstance.Msg("  Schedule I QoL Mod v1.0.0");
            LoggerInstance.Msg("  Initializing...");
            LoggerInstance.Msg("══════════════════════════════════════");

            // Load global config as the default baseline
            try
            {
                ModSettings globalSettings = ConfigManager.LoadGlobal();
                if (globalSettings != null)
                {
                    Settings = globalSettings;
                    LoggerInstance.Msg("Loaded global settings as baseline.");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Failed to load global config: {ex.Message}");
            }

            // Register SetupScreen patches (UI hooks for new-save settings panel)
            try
            {
                Patches.SetupScreenPatches.Apply(HarmonyInstance);
                LoggerInstance.Msg("SetupScreen UI patches registered.");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Failed to register SetupScreen patches: {ex.Message}");
            }

            // Register ALL gameplay Harmony patches early so they are in place
            // before any scene loads. Awake/Start patches check GameplayReady flag
            // to avoid firing prematurely during initial scene load.
            ApplyGameplayPatches();

            LoggerInstance.Msg("Schedule I QoL Mod initialized - waiting for game scene...");
        }

        public override void OnGUI()
        {
            NewSaveSettingsUI.Draw();
        }

        public override void OnUpdate()
        {
            // Delayed employee speed scan — employees spawn via network after scene load
            if (_employeeScanTimer > 0f && !_employeeScanDone)
            {
                _employeeScanTimer -= Time.deltaTime;
                if (_employeeScanTimer <= 0f)
                {
                    _employeeScanDone = true;
                    ApplyEmployeeSpeeds();
                }
            }

            // ATM persistent deposit tracking:
            // Every frame, check if game added to WeeklyDepositSum (a deposit happened).
            // Track the real total ourselves, then reset WeeklyDepositSum to 0.
            // This ensures the game's inlined "if (sum >= 10000)" never triggers.
            if (GameplayReady && _atmTrackingActive)
            {
                try
                {
                    float currentSum = ATM.WeeklyDepositSum;
                    if (currentSum > 0.01f)
                    {
                        // Game deposited money — track it
                        _atmRealDepositTotal += currentSum;
                        MelonLogger.Msg($"[ATM] Deposit detected: ${currentSum:N0}, total: ${_atmRealDepositTotal:N0}");
                    }
                    // Keep sum at 0 so inlined const checks never trigger
                    ATM.WeeklyDepositSum = 0f;
                }
                catch { }
            }
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            LoggerInstance.Msg($"Scene loaded: [{buildIndex}] {sceneName}");

            if (NewSaveSettingsUI.IsActive)
            {
                LoggerInstance.Msg("Safety: deactivating settings UI on scene load");
                NewSaveSettingsUI.Deactivate();
            }

            if (IsGameplayScene(sceneName))
            {
                LoadSettingsForCurrentSave();
            }
            else
            {
                GameplayReady = false;
                _employeeScanTimer = -1f;
                _employeeScanDone = false;
            }
        }

        private bool IsGameplayScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return false;

            string lower = sceneName.ToLowerInvariant();
            return lower.Contains("main") ||
                   lower.Contains("game") ||
                   lower.Contains("play") ||
                   lower.Contains("world");
        }

        private void LoadSettingsForCurrentSave()
        {
            try
            {
                string savePath = ConfigManager.FindActiveSaveFolderPath();

                if (savePath != null)
                {
                    _currentSavePath = savePath;

                    if (ConfigManager.ConfigExistsForSave(savePath))
                    {
                        Settings = ConfigManager.LoadFromFile(savePath);
                        LoggerInstance.Msg($"Loaded per-save settings from: {savePath}");
                    }
                    else
                    {
                        LoggerInstance.Msg("No per-save config found, using current settings.");
                        ConfigManager.SaveToFile(Settings, savePath);
                    }
                }
                else
                {
                    LoggerInstance.Warning("Could not determine active save folder.");
                }

                // Retroactively apply modifications to objects already in the scene
                RetroactiveApply();

                // Enable Awake patches for new objects created during gameplay
                GameplayReady = true;

                // Schedule delayed employee scan (they spawn via network after scene load)
                _employeeScanDone = false;
                _employeeScanTimer = EMPLOYEE_SCAN_DELAY;

                LogCurrentSettings();
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"Error loading save settings: {ex.Message}");
            }
        }

        public void ApplySettingsToNewSave(ModSettings settings, string saveFolderPath)
        {
            Settings = settings;
            _currentSavePath = saveFolderPath;

            ConfigManager.SaveToFile(settings, saveFolderPath);
            ConfigManager.SaveGlobal(settings);

            LoggerInstance.Msg($"Applied QoL settings to new save: {saveFolderPath}");
        }

        private void RetroactiveApply()
        {
            LoggerInstance.Msg("Retroactively applying settings to existing objects...");

            // Storage entities — multiply SlotCount
            float storageMult = Settings.StorageSizeMultiplier;
            if (Math.Abs(storageMult - 1.0f) > 0.01f)
            {
                int count = 0;
                var storageObjects = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<StorageEntity>());
                foreach (var obj in storageObjects)
                {
                    var storage = obj.Cast<StorageEntity>();
                    int newCount = Math.Max(1, (int)(storage.SlotCount * storageMult));
                    if (StorageEntity.MAX_SLOTS > 0)
                        newCount = Math.Min(newCount, StorageEntity.MAX_SLOTS);
                    storage.SlotCount = newCount;
                    count++;
                }
                LoggerInstance.Msg($"  Storage entities adjusted: {count}");
            }

            // Plants — divide GrowthTime
            float growMult = Settings.GrowthSpeed;
            if (Math.Abs(growMult - 1.0f) > 0.01f)
            {
                int count = 0;
                var plantObjects = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<Plant>());
                foreach (var obj in plantObjects)
                {
                    var plant = obj.Cast<Plant>();
                    plant.GrowthTime = Math.Max(1, (int)(plant.GrowthTime / growMult));
                    count++;
                }
                LoggerInstance.Msg($"  Plants adjusted: {count}");
            }

            // Properties — multiply EmployeeCapacity (no arbitrary cap)
            float empMult = Settings.EmployeeSlotMultiplier;
            if (Math.Abs(empMult - 1.0f) > 0.01f)
            {
                int count = 0;
                var propObjects = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<GameProperty>());
                foreach (var obj in propObjects)
                {
                    var prop = obj.Cast<GameProperty>();
                    if (prop.EmployeeCapacity > 0)
                    {
                        // Track original capacity to avoid double-multiplication
                        int instanceId = prop.GetInstanceID();
                        if (!Patches.PropertyPatches.OriginalCapacities.ContainsKey(instanceId))
                            Patches.PropertyPatches.OriginalCapacities[instanceId] = prop.EmployeeCapacity;

                        int baseCap = Patches.PropertyPatches.OriginalCapacities[instanceId];
                        int newCap = Math.Max(1, (int)(baseCap * empMult));
                        prop.EmployeeCapacity = newCap;

                        // Resize EmployeeIdlePoints array to prevent IndexOutOfRangeException
                        Patches.PropertyPatches.EnsureIdlePointsCapacity(prop, newCap);
                        count++;
                    }
                }
                LoggerInstance.Msg($"  Properties adjusted: {count}");
            }

            // Businesses — multiply LaunderCapacity for laundering amount
            float launderMult = Settings.LaunderingAmount;
            if (Math.Abs(launderMult - 1.0f) > 0.01f)
            {
                int count = 0;
                var businessObjects = UnityEngine.Object.FindObjectsOfType(Il2CppType.Of<Business>());
                foreach (var obj in businessObjects)
                {
                    var biz = obj.Cast<Business>();
                    if (biz.LaunderCapacity > 0)
                    {
                        biz.LaunderCapacity *= launderMult;
                        count++;
                    }
                }
                LoggerInstance.Msg($"  Businesses LaunderCapacity adjusted: {count}");
            }

            // ATM — activate persistent deposit tracking
            float depositMult = Settings.BankDepositSize;
            if (Math.Abs(depositMult - 1.0f) > 0.01f)
            {
                // Capture any existing deposit sum as our starting point
                _atmRealDepositTotal = ATM.WeeklyDepositSum;
                ATM.WeeklyDepositSum = 0f; // reset to 0 so game's inlined checks don't trigger
                _atmTrackingActive = true;

                LoggerInstance.Msg($"  ATM deposit tracking active: {depositMult}x (effective limit: ${10000f * depositMult:N0})");
                LoggerInstance.Msg($"  ATM real deposit total: ${_atmRealDepositTotal:N0}");
            }

            // Slot machine — scale BetAmounts static array
            Patches.GamblingPatches.ScaleSlotBetAmounts();

            LoggerInstance.Msg("Retroactive apply complete.");
        }

        /// <summary>
        /// Delayed scan for employee NPCs. Called ~5 seconds after scene load
        /// to give network spawning time to complete.
        /// </summary>
        private void ApplyEmployeeSpeeds()
        {
            float moveMult = Settings.WorkerMovementSpeed;
            float effMult = Settings.WorkerEfficiency;
            float stationMult = Settings.WorkerStationSpeed;
            float empSlotMult = Settings.EmployeeSlotMultiplier;

            bool needsSpeed = Math.Abs(moveMult - 1.0f) > 0.01f || Math.Abs(effMult - 1.0f) > 0.01f;
            bool needsStation = Math.Abs(stationMult - 1.0f) > 0.01f;
            bool needsCollision = empSlotMult > 1.01f;

            if (!needsSpeed && !needsStation && !needsCollision)
                return;

            LoggerInstance.Msg("Applying employee adjustments (delayed scan)...");

            // Use EmployeeManager.AllEmployees — more reliable than FindObjectsOfType
            // for network-spawned objects
            EmployeeManager mgr = null;
            try
            {
                mgr = EmployeeManager.Instance;
            }
            catch (Exception ex)
            {
                LoggerInstance.Warning($"  EmployeeManager.Instance not available: {ex.Message}");
            }

            if (mgr == null || mgr.AllEmployees == null)
            {
                LoggerInstance.Msg("  EmployeeManager not ready or no employees list.");
                return;
            }

            int count = 0;
            foreach (var emp in mgr.AllEmployees)
            {
                try
                {
                    if (emp == null) continue;
                    var movementComp = emp.GetComponent(Il2CppType.Of<NPCMovement>());
                    if (movementComp == null) continue;
                    var npc = movementComp.Cast<NPCMovement>();

                    if (Math.Abs(moveMult - 1.0f) > 0.01f)
                    {
                        npc.WalkSpeed *= moveMult;
                        npc.RunSpeed *= moveMult;
                    }
                    if (Math.Abs(effMult - 1.0f) > 0.01f)
                    {
                        npc.MoveSpeedMultiplier *= effMult;
                    }
                    count++;
                }
                catch (Exception ex)
                {
                    LoggerInstance.Warning($"  Employee speed adjust error: {ex.Message}");
                }
            }
            LoggerInstance.Msg($"  Employees adjusted: {count}");

            // Also adjust speed controllers
            int ctrlCount = 0;
            foreach (var emp in mgr.AllEmployees)
            {
                try
                {
                    if (emp == null) continue;
                    var ctrlComp = emp.GetComponent(Il2CppType.Of<NPCSpeedController>());
                    if (ctrlComp == null) continue;
                    var ctrl = ctrlComp.Cast<NPCSpeedController>();

                    if (Math.Abs(moveMult - 1.0f) > 0.01f)
                    {
                        ctrl.DefaultWalkSpeed *= moveMult;
                    }
                    ctrlCount++;
                }
                catch { }
            }
            LoggerInstance.Msg($"  Employee speed controllers adjusted: {ctrlCount}");

            // Apply WorkerStationSpeed to Packager's PackagingSpeedMultiplier
            if (needsStation)
            {
                int packagerCount = 0;
                foreach (var emp in mgr.AllEmployees)
                {
                    try
                    {
                        if (emp == null) continue;
                        var packagerComp = emp.GetComponent(Il2CppType.Of<Packager>());
                        if (packagerComp == null) continue;
                        var packager = packagerComp.Cast<Packager>();
                        packager.PackagingSpeedMultiplier *= stationMult;
                        packagerCount++;
                    }
                    catch { }
                }
                LoggerInstance.Msg($"  Packager speed adjusted: {packagerCount}");
            }

            // Disable employee collisions when more employees are added
            if (needsCollision)
            {
                int collisionCount = 0;
                foreach (var emp in mgr.AllEmployees)
                {
                    try
                    {
                        if (emp == null) continue;
                        Patches.WorkerPatches.DisableCollisions(emp);
                        collisionCount++;
                    }
                    catch { }
                }
                LoggerInstance.Msg($"  Employee collisions disabled: {collisionCount}");
            }
        }

        private void ApplyGameplayPatches()
        {
            if (_patchesApplied)
            {
                LoggerInstance.Msg("Gameplay patches already applied for this session.");
                return;
            }

            LoggerInstance.Msg("Applying gameplay patches...");

            Patches.InventoryPatches.Apply(HarmonyInstance);
            Patches.WorkerPatches.Apply(HarmonyInstance);
            Patches.ProductionPatches.Apply(HarmonyInstance);
            Patches.LaunderingPatches.Apply(HarmonyInstance);
            Patches.EconomyPatches.Apply(HarmonyInstance);
            Patches.PropertyPatches.Apply(HarmonyInstance);
            Patches.GamblingPatches.Apply(HarmonyInstance);
            Patches.TimePatches.Apply(HarmonyInstance);

            // ATM deposit limit — REPLACE the getter entirely (prefix returning false).
            // The original returns (10000 - sum) where 10000 is a const inlined everywhere.
            // Our prefix returns (10000 * mult - sum) directly.
            try
            {
                var getRemainingDeposit = AccessTools.Method(typeof(ATMInterface), "get_remainingAllowedDeposit");
                if (getRemainingDeposit != null)
                {
                    HarmonyInstance.Patch(getRemainingDeposit,
                        prefix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(RemainingDepositPrefix)));
                    LoggerInstance.Msg("  [OK] ATMInterface.get_remainingAllowedDeposit (PREFIX REPLACE)");
                }
                else
                    LoggerInstance.Warning("  [WARN] ATMInterface.get_remainingAllowedDeposit not found");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"ATM deposit patch failed: {ex.Message}");
            }

            // ATM deposit amounts — swap amounts array when entering deposit mode
            try
            {
                var depositPressed = AccessTools.Method(typeof(ATMInterface), "DepositButtonPressed");
                var withdrawPressed = AccessTools.Method(typeof(ATMInterface), "WithdrawButtonPressed");

                if (depositPressed != null)
                {
                    HarmonyInstance.Patch(depositPressed,
                        prefix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(DepositButtonPrefix)));
                    LoggerInstance.Msg("  [OK] ATMInterface.DepositButtonPressed");
                }
                if (withdrawPressed != null)
                {
                    HarmonyInstance.Patch(withdrawPressed,
                        prefix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(WithdrawButtonPrefix)));
                    LoggerInstance.Msg("  [OK] ATMInterface.WithdrawButtonPressed");
                }
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"ATM button patches failed: {ex.Message}");
            }

            // ATM — temp-deflate WeeklyDepositSum during limit checks.
            // The game inlines the const 10000 limit everywhere, so we temporarily
            // reduce the sum by 1/mult during method execution, making the inlined
            // check "sum >= 10000" effectively "realSum >= 10000 * mult".
            try
            {
                var updateAmounts = AccessTools.Method(typeof(ATMInterface), "UpdateAvailableAmounts");
                if (updateAmounts != null)
                {
                    HarmonyInstance.Patch(updateAmounts,
                        prefix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMDeflatePrefix)),
                        postfix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMDeflatePostfix)));
                    LoggerInstance.Msg("  [OK] ATMInterface.UpdateAvailableAmounts");
                }
                else
                    LoggerInstance.Warning("  [WARN] ATMInterface.UpdateAvailableAmounts not found");

                var amountConfirmed = AccessTools.Method(typeof(ATMInterface), "AmountConfirmed");
                if (amountConfirmed != null)
                {
                    HarmonyInstance.Patch(amountConfirmed,
                        prefix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMDeflatePrefix)),
                        postfix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMDeflatePostfix)));
                    LoggerInstance.Msg("  [OK] ATMInterface.AmountConfirmed");
                }
                else
                    LoggerInstance.Warning("  [WARN] ATMInterface.AmountConfirmed not found");

                // CRITICAL: ProcessTransaction is a COROUTINE. Patching the method itself
                // only hooks IEnumerator creation. The ACTUAL deposit logic runs in the
                // compiler-generated MoveNext() of the state machine class.
                var nestedTypes = typeof(ATMInterface).GetNestedTypes(
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                Type coroutineType = null;
                foreach (var nt in nestedTypes)
                {
                    if (nt.Name.Contains("ProcessTransaction"))
                    {
                        coroutineType = nt;
                        break;
                    }
                }

                if (coroutineType != null)
                {
                    var moveNext = AccessTools.Method(coroutineType, "MoveNext");
                    if (moveNext != null)
                    {
                        HarmonyInstance.Patch(moveNext,
                            prefix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMDeflatePrefix)),
                            postfix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMDeflatePostfix)));
                        LoggerInstance.Msg($"  [OK] {coroutineType.Name}.MoveNext (ProcessTransaction coroutine)");
                    }
                    else
                        LoggerInstance.Warning("  [WARN] ProcessTransaction MoveNext not found");
                }
                else
                    LoggerInstance.Warning("  [WARN] ProcessTransaction coroutine state machine type not found");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"ATM limit deflation patches failed: {ex.Message}");
            }

            // ATM — patch WeekPass to reset our deposit tracker weekly
            try
            {
                var weekPass = AccessTools.Method(typeof(ATM), "WeekPass");
                if (weekPass != null)
                {
                    HarmonyInstance.Patch(weekPass,
                        postfix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMWeekPassPostfix)));
                    LoggerInstance.Msg("  [OK] ATM.WeekPass (weekly deposit reset)");
                }
                else
                    LoggerInstance.Warning("  [WARN] ATM.WeekPass not found");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"ATM WeekPass patch failed: {ex.Message}");
            }

            // ATM — fix deposit limit text display (shows inlined $10,000 limit)
            try
            {
                var lateUpdate = AccessTools.Method(typeof(ATMInterface), "LateUpdate");
                if (lateUpdate != null)
                {
                    HarmonyInstance.Patch(lateUpdate,
                        postfix: new HarmonyMethod(typeof(ScheduleIQoLMain), nameof(ATMLateUpdatePostfix)));
                    LoggerInstance.Msg("  [OK] ATMInterface.LateUpdate (deposit limit text fix)");
                }
                else
                    LoggerInstance.Warning("  [WARN] ATMInterface.LateUpdate not found");
            }
            catch (Exception ex)
            {
                LoggerInstance.Error($"ATM LateUpdate patch failed: {ex.Message}");
            }

            _patchesApplied = true;
            LoggerInstance.Msg("All gameplay patches applied.");
        }

        /// <summary>
        /// PREFIX REPLACEMENT for ATMInterface.get_remainingAllowedDeposit.
        /// Uses our own deposit tracker instead of the game's WeeklyDepositSum
        /// (which we keep at 0 to bypass inlined const checks).
        /// Returns false to skip the original method.
        /// </summary>
        private static int _remainingDepositLogCount;
        public static bool RemainingDepositPrefix(ref float __result)
        {
            float mult = Settings.BankDepositSize;
            if (Math.Abs(mult - 1.0f) < 0.01f)
                return true; // run original

            float effectiveLimit = 10000f * mult;
            __result = Math.Max(0f, effectiveLimit - _atmRealDepositTotal);

            // Log periodically (every 300 calls)
            _remainingDepositLogCount++;
            if (_remainingDepositLogCount % 300 == 1)
                MelonLogger.Msg($"[ATM] remainingDeposit: limit=${effectiveLimit:N0}, deposited=${_atmRealDepositTotal:N0}, remaining=${__result:N0}");

            return false; // skip original
        }

        // Original ATM amounts saved before scaling
        private static int[] _originalATMAmounts;

        /// <summary>
        /// Prefix on DepositButtonPressed — scale amounts array BEFORE the
        /// deposit UI opens so button labels show multiplied values.
        /// Sum deflation is now handled by UpdateAvailableAmounts/ProcessTransaction patches.
        /// </summary>
        public static void DepositButtonPrefix()
        {
            float mult = Settings.BankDepositSize;
            if (Math.Abs(mult - 1.0f) < 0.01f) return;

            MelonLogger.Msg($"[ATM] DepositButtonPressed — WeeklyDepositSum={ATM.WeeklyDepositSum}, mult={mult}");

            // Scale amounts array for deposit buttons
            try
            {
                var amounts = ATMInterface.amounts;
                if (amounts == null) return;

                if (_originalATMAmounts == null)
                {
                    _originalATMAmounts = new int[amounts.Length];
                    for (int i = 0; i < amounts.Length; i++)
                        _originalATMAmounts[i] = amounts[i];
                }

                for (int i = 0; i < amounts.Length; i++)
                    amounts[i] = (int)(_originalATMAmounts[i] * mult);
            }
            catch { }
        }

        /// <summary>
        /// Prefix on WithdrawButtonPressed — restore original amounts.
        /// </summary>
        public static void WithdrawButtonPrefix()
        {
            RestoreATMAmounts();
        }

        private static void RestoreATMAmounts()
        {
            if (_originalATMAmounts == null) return;
            try
            {
                var amounts = ATMInterface.amounts;
                if (amounts == null) return;
                for (int i = 0; i < amounts.Length; i++)
                    amounts[i] = _originalATMAmounts[i];
            }
            catch { }
        }

        // --- Legacy deflation stubs (kept as no-ops since patches are registered) ---
        // The persistent sum-reset in OnUpdate handles everything now.
        public static void ATMDeflatePrefix() { }
        public static void ATMDeflatePostfix() { }

        /// <summary>
        /// Postfix on ATM.WeekPass — resets our deposit tracker for the new week.
        /// </summary>
        public static void ATMWeekPassPostfix()
        {
            if (_atmRealDepositTotal > 0.01f)
                MelonLogger.Msg($"[ATM] Weekly reset — deposited ${_atmRealDepositTotal:N0} this week");
            _atmRealDepositTotal = 0f;
        }

        // --- ATM LateUpdate postfix: fix deposit limit text display ---
        // The game's LateUpdate sets depositLimitText using the inlined const $10,000.
        // We overwrite it every frame with the correct effective limit.
        // If multiplier is very high (>=10x), hide the limit container entirely
        // (like ATMUnlimitedDeposit mod does).
        private static System.Reflection.FieldInfo _depositLimitTextField;
        private static System.Reflection.FieldInfo _depositLimitContainerField;
        private static System.Reflection.FieldInfo _depositingField;
        private static bool _fieldsCached;

        public static void ATMLateUpdatePostfix(ATMInterface __instance)
        {
            float mult = Settings.BankDepositSize;
            if (Math.Abs(mult - 1.0f) < 0.01f) return;

            try
            {
                // Cache field references once
                if (!_fieldsCached)
                {
                    _depositLimitTextField = AccessTools.Field(typeof(ATMInterface), "depositLimitText");
                    _depositLimitContainerField = AccessTools.Field(typeof(ATMInterface), "depositLimitContainer");
                    _depositingField = AccessTools.Field(typeof(ATMInterface), "depositing");
                    _fieldsCached = true;
                }

                if (_depositingField == null) return;

                // Only modify during deposit mode
                bool isDepositing = (bool)_depositingField.GetValue(__instance);
                if (!isDepositing) return;

                // For very high multipliers (10x+), hide the limit UI entirely
                if (mult >= 10.0f && _depositLimitContainerField != null)
                {
                    try
                    {
                        var containerObj = _depositLimitContainerField.GetValue(__instance);
                        if (containerObj != null)
                        {
                            var container = (RectTransform)containerObj;
                            if (container != null && container.gameObject.activeSelf)
                                container.gameObject.SetActive(false);
                        }
                    }
                    catch { }
                    return;
                }

                // For moderate multipliers, show correct limit text
                if (_depositLimitTextField == null) return;

                var textObj = _depositLimitTextField.GetValue(__instance);
                if (textObj == null) return;

                var text = (UnityEngine.UI.Text)textObj;
                if (text == null) return;

                float effectiveLimit = 10000f * mult;
                text.text = $"${_atmRealDepositTotal:N0} / ${effectiveLimit:N0}";
            }
            catch { }
        }

        private void LogCurrentSettings()
        {
            LoggerInstance.Msg("──────────────────────────────────────");
            LoggerInstance.Msg("  Current QoL Settings:");
            LoggerInstance.Msg($"  Safe Mode: {(Settings.SafeModeEnabled ? "ON" : "OFF")}");
            LoggerInstance.Msg($"  Stack Size:       {Settings.StackSizeMultiplier:F2}x");
            LoggerInstance.Msg($"  Storage Size:     {Settings.StorageSizeMultiplier:F2}x");
            LoggerInstance.Msg($"  Worker Movement:  {Settings.WorkerMovementSpeed:F2}x");
            LoggerInstance.Msg($"  Worker Efficiency:{Settings.WorkerEfficiency:F2}x");
            LoggerInstance.Msg($"  Employee Slots:   {Settings.EmployeeSlotMultiplier:F2}x");
            LoggerInstance.Msg($"  Station Speed:    {Settings.StationSpeed:F2}x");
            LoggerInstance.Msg($"  Growth Speed:     {Settings.GrowthSpeed:F2}x");
            LoggerInstance.Msg($"  Launder Speed:    {Settings.LaunderingSpeed:F2}x");
            LoggerInstance.Msg($"  Launder Amount:   {Settings.LaunderingAmount:F2}x");
            LoggerInstance.Msg($"  Bank Deposit:     {Settings.BankDepositSize:F2}x");
            LoggerInstance.Msg($"  Deposit Interval: {Settings.DepositInterval:F2}x");
            LoggerInstance.Msg($"  Customer Budget:  {Settings.CustomerBudget:F2}x");
            LoggerInstance.Msg($"  XP Multiplier:    {Settings.XPMultiplier:F2}x");
            LoggerInstance.Msg($"  Gambling Win:     {Settings.GamblingWinChance:F2}x");
            LoggerInstance.Msg($"  Gambling Reward:  {Settings.GamblingReward:F2}x");
            LoggerInstance.Msg($"  Gambling Bet:     {Settings.GamblingBetAmount:F2}x");
            LoggerInstance.Msg($"  Day Speed:        {Settings.DaySpeed:F2}x");
            LoggerInstance.Msg("──────────────────────────────────────");
        }

        public override void OnDeinitializeMelon()
        {
            if (_currentSavePath != null)
            {
                ConfigManager.SaveToFile(Settings, _currentSavePath);
                LoggerInstance.Msg("Settings saved on mod unload.");
            }

            LoggerInstance.Msg("Schedule I QoL Mod unloaded.");
        }
    }
}
