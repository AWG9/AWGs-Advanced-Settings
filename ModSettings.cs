using System;
using Newtonsoft.Json;

namespace ScheduleIQoLMod
{
    [Serializable]
    public class ModSettings
    {
        // ═══════════════════════════════════════════
        //  INVENTORY & STORAGE
        // ═══════════════════════════════════════════
        public float StackSizeMultiplier = 1.0f;
        public float StorageSizeMultiplier = 1.0f;

        // ═══════════════════════════════════════════
        //  WORKER SETTINGS
        // ═══════════════════════════════════════════
        public float WorkerStationSpeed = 1.0f;
        public float WorkerMovementSpeed = 1.0f;
        public float WorkerEfficiency = 1.0f;

        // ═══════════════════════════════════════════
        //  PROPERTY MANAGEMENT
        // ═══════════════════════════════════════════
        public float EmployeeSlotMultiplier = 1.0f;

        // ═══════════════════════════════════════════
        //  PRODUCTION
        // ═══════════════════════════════════════════
        public float StationSpeed = 1.0f;
        public float GrowthSpeed = 1.0f;

        // ═══════════════════════════════════════════
        //  MONEY LAUNDERING
        // ═══════════════════════════════════════════
        public float LaunderingSpeed = 1.0f;
        public float LaunderingAmount = 1.0f;
        public float BankDepositSize = 1.0f;
        public float DepositInterval = 1.0f;

        // ═══════════════════════════════════════════
        //  ECONOMY
        // ═══════════════════════════════════════════
        public float CustomerBudget = 1.0f;
        public float XPMultiplier = 1.0f;

        // ═══════════════════════════════════════════
        //  GAMBLING
        // ═══════════════════════════════════════════
        public float GamblingWinChance = 1.0f;
        public float GamblingReward = 1.0f;
        public float GamblingBetAmount = 1.0f;

        // ═══════════════════════════════════════════
        //  TIME
        // ═══════════════════════════════════════════
        public float DaySpeed = 1.0f;

        // ═══════════════════════════════════════════
        //  META / SAFETY
        // ═══════════════════════════════════════════
        public bool SafeModeEnabled = true;

        [JsonIgnore] public string ModVersion = "1.0.0";

        // ═══════════════════════════════════════════
        //  RANGE DEFINITIONS
        // ═══════════════════════════════════════════

        // Absolute limits
        public static readonly float ABSOLUTE_MIN = 0.1f;
        public static readonly float ABSOLUTE_MAX = 10.0f;

        // Safe mode ranges (conservative)
        public static readonly float SAFE_MIN = 0.5f;
        public static readonly float SAFE_MAX = 2.0f;

        // Critical systems use tighter safe ranges (laundering, XP, gambling)
        public static readonly float CRITICAL_SAFE_MIN = 0.75f;
        public static readonly float CRITICAL_SAFE_MAX = 1.5f;

        // Color zone thresholds
        public static readonly float GREEN_MAX = 1.5f;   // Safe
        public static readonly float YELLOW_MAX = 2.5f;   // Caution
        public static readonly float ORANGE_MAX = 5.0f;   // Warning
        // Above 5.0 = RED (Danger)

        /// <summary>
        /// Clamps a value to the appropriate range based on safe mode and whether
        /// the modifier controls a critical system.
        /// </summary>
        public float ClampValue(float value, bool isCritical)
        {
            if (SafeModeEnabled)
            {
                float min = isCritical ? CRITICAL_SAFE_MIN : SAFE_MIN;
                float max = isCritical ? CRITICAL_SAFE_MAX : SAFE_MAX;
                return Math.Clamp(value, min, max);
            }
            return Math.Clamp(value, ABSOLUTE_MIN, ABSOLUTE_MAX);
        }

        /// <summary>
        /// Enforces all field ranges based on the current SafeMode state.
        /// Call after loading from disk or toggling SafeMode.
        /// </summary>
        public void EnforceRanges()
        {
            // Inventory & Storage (low risk)
            StackSizeMultiplier = ClampValue(StackSizeMultiplier, false);
            StorageSizeMultiplier = ClampValue(StorageSizeMultiplier, false);

            // Workers (medium-high risk)
            WorkerStationSpeed = ClampValue(WorkerStationSpeed, false);
            WorkerMovementSpeed = ClampValue(WorkerMovementSpeed, false);
            WorkerEfficiency = ClampValue(WorkerEfficiency, false);

            // Property (medium risk)
            EmployeeSlotMultiplier = ClampValue(EmployeeSlotMultiplier, false);

            // Production (medium risk)
            StationSpeed = ClampValue(StationSpeed, false);
            GrowthSpeed = ClampValue(GrowthSpeed, false);

            // Laundering (critical)
            LaunderingSpeed = ClampValue(LaunderingSpeed, true);
            LaunderingAmount = ClampValue(LaunderingAmount, true);
            BankDepositSize = ClampValue(BankDepositSize, true);
            DepositInterval = ClampValue(DepositInterval, true);

            // Economy (critical)
            CustomerBudget = ClampValue(CustomerBudget, false);
            XPMultiplier = ClampValue(XPMultiplier, true);

            // Gambling (critical)
            GamblingWinChance = ClampValue(GamblingWinChance, true);
            GamblingReward = ClampValue(GamblingReward, true);
            GamblingBetAmount = ClampValue(GamblingBetAmount, true);

            // Time (medium risk)
            DaySpeed = ClampValue(DaySpeed, false);
        }

        /// <summary>
        /// Resets all modifiers to their default (1.0x) values.
        /// </summary>
        public void ResetAll()
        {
            StackSizeMultiplier = 1.0f;
            StorageSizeMultiplier = 1.0f;
            WorkerStationSpeed = 1.0f;
            WorkerMovementSpeed = 1.0f;
            WorkerEfficiency = 1.0f;
            EmployeeSlotMultiplier = 1.0f;
            StationSpeed = 1.0f;
            GrowthSpeed = 1.0f;
            LaunderingSpeed = 1.0f;
            LaunderingAmount = 1.0f;
            BankDepositSize = 1.0f;
            DepositInterval = 1.0f;
            CustomerBudget = 1.0f;
            XPMultiplier = 1.0f;
            GamblingWinChance = 1.0f;
            GamblingReward = 1.0f;
            GamblingBetAmount = 1.0f;
            DaySpeed = 1.0f;
            SafeModeEnabled = true;
        }

        /// <summary>
        /// Returns a deep copy of this settings instance.
        /// </summary>
        public ModSettings Clone()
        {
            string json = JsonConvert.SerializeObject(this);
            return JsonConvert.DeserializeObject<ModSettings>(json);
        }

        /// <summary>
        /// Determines the stability zone color for a given value.
        /// 0 = Green, 1 = Yellow, 2 = Orange, 3 = Red
        /// </summary>
        public static int GetStabilityZone(float value)
        {
            float abs = Math.Abs(value);
            if (abs <= GREEN_MAX) return 0;  // Green - Safe
            if (abs <= YELLOW_MAX) return 1; // Yellow - Caution
            if (abs <= ORANGE_MAX) return 2; // Orange - Warning
            return 3;                         // Red - Danger
        }
    }
}
