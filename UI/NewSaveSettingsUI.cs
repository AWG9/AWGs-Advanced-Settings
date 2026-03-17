using System;
using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace ScheduleIQoLMod.UI
{
    /// <summary>
    /// IMGUI-based settings panel that appears alongside the new-game SetupScreen.
    /// Uses only IL2CPP-safe IMGUI primitives (Label, Button, Box, BeginArea)
    /// to avoid method unstripping failures.
    /// </summary>
    public static class NewSaveSettingsUI
    {
        // ─── State ────────────────────────────────────────────
        private static bool _active;
        private static ModSettings _workingSettings;
        private static Rect _windowRect = new Rect(20, 60, 430, 720);
        private static bool _initialized;

        // Safe mode confirmation dialog
        private static bool _showSafeModeConfirm;
        private static bool _drawErrorLogged;

        // Collapsible section states (true = expanded)
        private static Dictionary<string, bool> _sectionExpanded = new Dictionary<string, bool>();

        // ─── IL2CPP-safe texture references (prevent GC) ──
        private static readonly List<Texture2D> _textures = new List<Texture2D>();

        // ─── Manual drag state ──
        private static bool _isDragging;
        private static Vector2 _dragOffset;

        // ─── Manual scroll state ──
        private static float _scrollOffset;

        // ─── Styles (lazy-init) ───────────────────────────────
        private static GUIStyle _windowStyle;
        private static GUIStyle _headerStyle;
        private static GUIStyle _sectionHeaderStyle;
        private static GUIStyle _labelStyle;
        private static GUIStyle _valueStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _smallButtonStyle;
        private static GUIStyle _tinyButtonStyle;
        private static GUIStyle _warningStyle;
        private static GUIStyle _presetButtonStyle;
        private static GUIStyle _tooltipStyle;

        // ─── Color Definitions ────────────────────────────────
        private static readonly Color COL_GREEN = new Color(0.3f, 0.85f, 0.3f);
        private static readonly Color COL_YELLOW = new Color(0.95f, 0.85f, 0.2f);
        private static readonly Color COL_ORANGE = new Color(0.95f, 0.55f, 0.1f);
        private static readonly Color COL_RED = new Color(0.95f, 0.2f, 0.2f);
        private static readonly Color COL_BG_DARK = new Color(0.12f, 0.12f, 0.15f, 0.96f);
        private static readonly Color COL_BG_SECTION = new Color(0.18f, 0.18f, 0.22f, 0.9f);
        private static readonly Color COL_TEXT = new Color(0.9f, 0.9f, 0.9f);
        private static readonly Color COL_TEXT_DIM = new Color(0.6f, 0.6f, 0.65f);
        private static readonly Color COL_ACCENT = new Color(0.4f, 0.7f, 1.0f);
        private static readonly Color COL_SLIDER_BG = new Color(0.2f, 0.2f, 0.25f, 0.9f);
        private static readonly Color COL_SLIDER_FILL = new Color(0.35f, 0.6f, 0.9f, 0.9f);

        // ─── Presets ─────────────────────────────────────────
        private static readonly (string name, string desc, Action<ModSettings> apply)[] Presets = new[]
        {
            ("Vanilla", "All settings at 1.0x", (Action<ModSettings>)(s => s.ResetAll())),
            ("Casual", "Gentle boosts for a relaxed experience", (Action<ModSettings>)(s => {
                s.ResetAll();
                s.StackSizeMultiplier = 1.5f;
                s.StorageSizeMultiplier = 1.5f;
                s.WorkerMovementSpeed = 1.3f;
                s.WorkerEfficiency = 1.3f;
                s.StationSpeed = 1.2f;
                s.GrowthSpeed = 1.3f;
                s.CustomerBudget = 1.2f;
                s.XPMultiplier = 1.25f;
            })),
            ("Hustle", "Faster production & workers, bigger stacks", (Action<ModSettings>)(s => {
                s.ResetAll();
                s.SafeModeEnabled = false;
                s.StackSizeMultiplier = 2.0f;
                s.StorageSizeMultiplier = 2.0f;
                s.WorkerStationSpeed = 1.8f;
                s.WorkerMovementSpeed = 1.5f;
                s.WorkerEfficiency = 1.5f;
                s.EmployeeSlotMultiplier = 1.5f;
                s.StationSpeed = 1.8f;
                s.GrowthSpeed = 1.5f;
                s.LaunderingSpeed = 1.3f;
                s.LaunderingAmount = 1.3f;
                s.CustomerBudget = 1.5f;
                s.XPMultiplier = 1.5f;
            })),
            ("Chaos", "Everything cranked up - expect instability", (Action<ModSettings>)(s => {
                s.ResetAll();
                s.SafeModeEnabled = false;
                s.StackSizeMultiplier = 5.0f;
                s.StorageSizeMultiplier = 5.0f;
                s.WorkerStationSpeed = 3.0f;
                s.WorkerMovementSpeed = 2.5f;
                s.WorkerEfficiency = 3.0f;
                s.EmployeeSlotMultiplier = 3.0f;
                s.StationSpeed = 3.0f;
                s.GrowthSpeed = 3.0f;
                s.LaunderingSpeed = 2.0f;
                s.LaunderingAmount = 3.0f;
                s.BankDepositSize = 3.0f;
                s.CustomerBudget = 3.0f;
                s.XPMultiplier = 3.0f;
                s.GamblingWinChance = 2.0f;
                s.GamblingReward = 3.0f;
                s.DaySpeed = 0.5f;
            })),
        };

        // ─── Slider Definition ───────────────────────────────
        private struct SliderDef
        {
            public string Label;
            public string Tooltip;
            public bool IsCritical;
            public Func<ModSettings, float> Get;
            public Action<ModSettings, float> Set;
        }

        // ─── Section Definitions ─────────────────────────────
        private static readonly (string name, SliderDef[] sliders)[] Sections = new[]
        {
            ("Inventory & Storage", new SliderDef[] {
                new SliderDef { Label = "Stack Size", Tooltip = "Multiplies max item stack count", IsCritical = false,
                    Get = s => s.StackSizeMultiplier, Set = (s,v) => s.StackSizeMultiplier = v },
                new SliderDef { Label = "Storage Size", Tooltip = "Multiplies storage container capacity", IsCritical = false,
                    Get = s => s.StorageSizeMultiplier, Set = (s,v) => s.StorageSizeMultiplier = v },
            }),
            ("Workers", new SliderDef[] {
                new SliderDef { Label = "Movement Speed", Tooltip = "Worker walking/pathfinding speed", IsCritical = false,
                    Get = s => s.WorkerMovementSpeed, Set = (s,v) => s.WorkerMovementSpeed = v },
                new SliderDef { Label = "Efficiency", Tooltip = "Overall worker task completion rate", IsCritical = false,
                    Get = s => s.WorkerEfficiency, Set = (s,v) => s.WorkerEfficiency = v },
            }),
            ("Property", new SliderDef[] {
                new SliderDef { Label = "Employee Slots", Tooltip = "Multiplies max employees per property", IsCritical = false,
                    Get = s => s.EmployeeSlotMultiplier, Set = (s,v) => s.EmployeeSlotMultiplier = v },
            }),
            ("Production", new SliderDef[] {
                new SliderDef { Label = "Station Speed", Tooltip = "Production station processing speed", IsCritical = false,
                    Get = s => s.StationSpeed, Set = (s,v) => s.StationSpeed = v },
                new SliderDef { Label = "Growth Speed", Tooltip = "Plant/crop growth rate", IsCritical = false,
                    Get = s => s.GrowthSpeed, Set = (s,v) => s.GrowthSpeed = v },
            }),
            ("Money Laundering", new SliderDef[] {
                new SliderDef { Label = "Launder Speed", Tooltip = "Speed of laundering operations", IsCritical = true,
                    Get = s => s.LaunderingSpeed, Set = (s,v) => s.LaunderingSpeed = v },
                new SliderDef { Label = "Launder Amount", Tooltip = "Amount laundered per cycle", IsCritical = true,
                    Get = s => s.LaunderingAmount, Set = (s,v) => s.LaunderingAmount = v },
                new SliderDef { Label = "Bank Deposit", Tooltip = "Max bank deposit size", IsCritical = true,
                    Get = s => s.BankDepositSize, Set = (s,v) => s.BankDepositSize = v },
                new SliderDef { Label = "Deposit Interval", Tooltip = "Time between auto-deposits", IsCritical = true,
                    Get = s => s.DepositInterval, Set = (s,v) => s.DepositInterval = v },
            }),
            ("Economy", new SliderDef[] {
                new SliderDef { Label = "Customer Budget", Tooltip = "How much customers are willing to spend", IsCritical = false,
                    Get = s => s.CustomerBudget, Set = (s,v) => s.CustomerBudget = v },
                new SliderDef { Label = "XP Multiplier", Tooltip = "Experience points earned per action", IsCritical = true,
                    Get = s => s.XPMultiplier, Set = (s,v) => s.XPMultiplier = v },
            }),
            ("Gambling", new SliderDef[] {
                new SliderDef { Label = "Win Chance", Tooltip = "Casino win probability multiplier", IsCritical = true,
                    Get = s => s.GamblingWinChance, Set = (s,v) => s.GamblingWinChance = v },
                new SliderDef { Label = "Reward", Tooltip = "Casino payout multiplier", IsCritical = true,
                    Get = s => s.GamblingReward, Set = (s,v) => s.GamblingReward = v },
                new SliderDef { Label = "Bet Amount", Tooltip = "Casino bet size multiplier", IsCritical = true,
                    Get = s => s.GamblingBetAmount, Set = (s,v) => s.GamblingBetAmount = v },
            }),
            ("Time", new SliderDef[] {
                new SliderDef { Label = "Day Speed", Tooltip = "How fast a day passes (lower = longer days)", IsCritical = false,
                    Get = s => s.DaySpeed, Set = (s,v) => s.DaySpeed = v },
            }),
        };

        // ═══════════════════════════════════════════════════════
        //  PUBLIC API
        // ═══════════════════════════════════════════════════════

        public static void Activate(ModSettings settings)
        {
            _workingSettings = settings;
            _active = true;
            _showSafeModeConfirm = false;
            _drawErrorLogged = false;
            _scrollOffset = 0f;

            // Reset styles so they reinitialize with fresh GUI.skin
            _initialized = false;

            // Start all sections collapsed - user expands what they need
            _sectionExpanded.Clear();
            foreach (var section in Sections)
                _sectionExpanded[section.name] = false;

            MelonLogger.Msg("[NewSaveSettingsUI] Activated");
        }

        public static void Deactivate()
        {
            _active = false;
            _showSafeModeConfirm = false;
        }

        public static bool IsActive => _active;

        public static ModSettings GetConfiguredSettings()
        {
            return _workingSettings;
        }

        /// <summary>
        /// Called from MelonMod.OnGUI() every frame.
        /// Uses only IL2CPP-safe IMGUI methods (no delegates, no stripped methods).
        /// </summary>
        public static void Draw()
        {
            if (!_active || _workingSettings == null)
                return;

            try
            {
                InitStyles();
                HandleDrag();
                HandleScroll();

                // Draw window background
                GUI.Box(_windowRect, "", _windowStyle);

                // Draw contents using BeginArea (no delegate needed)
                GUILayout.BeginArea(new Rect(
                    _windowRect.x + 12, _windowRect.y + 10,
                    _windowRect.width - 24, _windowRect.height - 20));

                DrawWindowContents();

                GUILayout.EndArea();

                // Draw safe mode confirmation overlay
                if (_showSafeModeConfirm)
                    DrawSafeModeConfirmDialog();
            }
            catch (Exception ex)
            {
                // Ensure EndArea is called even on error
                try { GUILayout.EndArea(); } catch { }

                if (!_drawErrorLogged)
                {
                    MelonLogger.Error($"[NewSaveSettingsUI] Draw error: {ex}");
                    _drawErrorLogged = true;
                }
            }
        }

        // ═══════════════════════════════════════════════════════
        //  DRAG & SCROLL
        // ═══════════════════════════════════════════════════════

        private static void HandleDrag()
        {
            Event e = Event.current;
            if (e == null) return;

            Rect titleBar = new Rect(_windowRect.x, _windowRect.y, _windowRect.width, 50);

            if (e.type == EventType.MouseDown && e.button == 0 && titleBar.Contains(e.mousePosition))
            {
                _isDragging = true;
                _dragOffset = new Vector2(e.mousePosition.x - _windowRect.x, e.mousePosition.y - _windowRect.y);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _isDragging)
            {
                _windowRect.x = e.mousePosition.x - _dragOffset.x;
                _windowRect.y = e.mousePosition.y - _dragOffset.y;
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _isDragging)
            {
                _isDragging = false;
            }
        }

        private static void HandleScroll()
        {
            Event e = Event.current;
            if (e == null) return;

            if (e.type == EventType.ScrollWheel && _windowRect.Contains(e.mousePosition))
            {
                _scrollOffset += e.delta.y * 30f;
                _scrollOffset = Mathf.Max(0, _scrollOffset);
                // Clamp to content height later in draw
                e.Use();
            }
        }

        // ═══════════════════════════════════════════════════════
        //  WINDOW CONTENT
        // ═══════════════════════════════════════════════════════

        private static void DrawWindowContents()
        {
            // ─── Title ───
            GUI.contentColor = COL_ACCENT;
            GUILayout.Label("QoL Settings", _headerStyle);
            GUI.contentColor = COL_TEXT_DIM;
            GUILayout.Label("Configure before starting your new save", _labelStyle);
            GUI.contentColor = COL_TEXT;

            GUILayout.Space(6);

            // ─── Top bar: Safe Mode + Reset All ───
            DrawTopBar();

            GUILayout.Space(2);

            // ─── Preset buttons ───
            DrawPresetBar();

            GUILayout.Space(6);

            // ─── Scroll hint ───
            if (_scrollOffset > 0)
            {
                GUI.contentColor = COL_TEXT_DIM;
                GUILayout.Label("  ^ Scroll up ^", _tooltipStyle);
                GUI.contentColor = COL_TEXT;
            }

            // ─── Sections (collapsible) ───
            // We track approximate Y to skip items above scroll offset
            // and stop drawing below visible area. This is a simple
            // approach that works without BeginScrollView.
            foreach (var section in Sections)
            {
                DrawSection(section.name, section.sliders);
            }

            GUILayout.Space(10);

            GUI.contentColor = COL_TEXT_DIM;
            GUILayout.Label("Scroll wheel to see more. Click headers to expand.", _tooltipStyle);
            GUI.contentColor = COL_TEXT;
        }

        private static void DrawTopBar()
        {
            GUILayout.BeginHorizontal();

            // Safe Mode toggle
            bool wasSafe = _workingSettings.SafeModeEnabled;
            Color safeColor = wasSafe ? COL_GREEN : COL_RED;
            GUI.contentColor = safeColor;
            string safeLabel = wasSafe ? "SAFE: ON" : "SAFE: OFF";
            if (GUILayout.Button(safeLabel, _buttonStyle, GUILayout.Width(100)))
            {
                if (wasSafe)
                    _showSafeModeConfirm = true;
                else
                {
                    _workingSettings.SafeModeEnabled = true;
                    _workingSettings.EnforceRanges();
                }
            }
            GUI.contentColor = COL_TEXT;

            GUILayout.Label("", GUILayout.Width(10)); // spacer

            // Reset All
            if (GUILayout.Button("Reset All", _smallButtonStyle, GUILayout.Width(70)))
                _workingSettings.ResetAll();

            GUILayout.Label("", GUILayout.Width(10)); // spacer

            // Expand/Collapse all
            if (GUILayout.Button("Expand All", _smallButtonStyle, GUILayout.Width(80)))
            {
                foreach (var section in Sections)
                    _sectionExpanded[section.name] = true;
            }

            if (GUILayout.Button("Collapse", _smallButtonStyle, GUILayout.Width(65)))
            {
                foreach (var section in Sections)
                    _sectionExpanded[section.name] = false;
            }

            GUILayout.EndHorizontal();
        }

        private static void DrawPresetBar()
        {
            GUILayout.BeginHorizontal();
            GUI.contentColor = COL_TEXT_DIM;
            GUILayout.Label("Presets:", _labelStyle, GUILayout.Width(55));
            GUI.contentColor = COL_TEXT;

            foreach (var preset in Presets)
            {
                if (GUILayout.Button(preset.name, _presetButtonStyle))
                {
                    preset.apply(_workingSettings);
                    _workingSettings.EnforceRanges();
                }
            }
            GUILayout.EndHorizontal();
        }

        // ═══════════════════════════════════════════════════════
        //  SECTIONS & VALUE CONTROLS
        // ═══════════════════════════════════════════════════════

        private static void DrawSection(string sectionName, SliderDef[] sliders)
        {
            bool expanded = _sectionExpanded.ContainsKey(sectionName) && _sectionExpanded[sectionName];

            // Section header (clickable to collapse/expand)
            GUILayout.Space(2);

            string arrow = expanded ? "v" : ">";

            // Check stability zones for section warning indicators
            bool hasCritical = false;
            bool hasWarning = false;
            foreach (var slider in sliders)
            {
                int zone = ModSettings.GetStabilityZone(slider.Get(_workingSettings));
                if (zone >= 3) hasCritical = true;
                else if (zone >= 2) hasWarning = true;
            }

            Color headerCol = COL_TEXT;
            string suffix = "";
            if (hasCritical) { headerCol = COL_RED; suffix = " (!)"; }
            else if (hasWarning) { headerCol = COL_ORANGE; suffix = " (!)"; }

            GUI.contentColor = headerCol;
            if (GUILayout.Button($" {arrow}  {sectionName}{suffix}", _sectionHeaderStyle))
            {
                _sectionExpanded[sectionName] = !expanded;
            }
            GUI.contentColor = COL_TEXT;

            if (!expanded)
                return;

            // Draw each value control in the section
            foreach (var slider in sliders)
            {
                DrawValueControl(slider);
            }
        }

        /// <summary>
        /// Draws a value control row using only Buttons and Labels.
        /// Layout: [Label] [--] [-] [value] [+] [++] [R]
        /// </summary>
        private static void DrawValueControl(SliderDef def)
        {
            float value = def.Get(_workingSettings);
            float min = _workingSettings.SafeModeEnabled
                ? (def.IsCritical ? ModSettings.CRITICAL_SAFE_MIN : ModSettings.SAFE_MIN)
                : ModSettings.ABSOLUTE_MIN;
            float max = _workingSettings.SafeModeEnabled
                ? (def.IsCritical ? ModSettings.CRITICAL_SAFE_MAX : ModSettings.SAFE_MAX)
                : ModSettings.ABSOLUTE_MAX;

            int zone = ModSettings.GetStabilityZone(value);
            Color zoneColor = GetZoneColor(zone);

            GUILayout.BeginHorizontal();
            GUILayout.Space(12);

            // Label
            GUI.contentColor = COL_TEXT;
            GUILayout.Label(def.Label, _labelStyle, GUILayout.Width(105));

            // Big decrease (--) = -0.5
            GUI.contentColor = COL_TEXT_DIM;
            if (GUILayout.Button("--", _tinyButtonStyle, GUILayout.Width(26)))
            {
                float newVal = Mathf.Clamp(Mathf.Round((value - 0.5f) * 20f) / 20f, min, max);
                def.Set(_workingSettings, newVal);
            }

            // Small decrease (-) = -0.1
            if (GUILayout.Button("-", _tinyButtonStyle, GUILayout.Width(22)))
            {
                float newVal = Mathf.Clamp(Mathf.Round((value - 0.1f) * 20f) / 20f, min, max);
                def.Set(_workingSettings, newVal);
            }

            // Value display (color-coded, centered)
            GUI.contentColor = zoneColor;
            GUILayout.Label($"{value:F2}x", _valueStyle, GUILayout.Width(52));

            // Small increase (+) = +0.1
            GUI.contentColor = COL_TEXT_DIM;
            if (GUILayout.Button("+", _tinyButtonStyle, GUILayout.Width(22)))
            {
                float newVal = Mathf.Clamp(Mathf.Round((value + 0.1f) * 20f) / 20f, min, max);
                def.Set(_workingSettings, newVal);
            }

            // Big increase (++) = +0.5
            if (GUILayout.Button("++", _tinyButtonStyle, GUILayout.Width(26)))
            {
                float newVal = Mathf.Clamp(Mathf.Round((value + 0.5f) * 20f) / 20f, min, max);
                def.Set(_workingSettings, newVal);
            }

            // Warning indicator
            if (zone >= 2)
            {
                GUI.contentColor = zone >= 3 ? COL_RED : COL_ORANGE;
                GUILayout.Label("!", _warningStyle, GUILayout.Width(16));
            }
            else
            {
                GUILayout.Label("", GUILayout.Width(16));
            }

            // Reset to 1.0
            GUI.contentColor = COL_TEXT_DIM;
            if (GUILayout.Button("R", _tinyButtonStyle, GUILayout.Width(22)))
                def.Set(_workingSettings, 1.0f);

            GUI.contentColor = COL_TEXT;
            GUILayout.EndHorizontal();
        }

        // ═══════════════════════════════════════════════════════
        //  SAFE MODE CONFIRMATION DIALOG
        // ═══════════════════════════════════════════════════════

        private static void DrawSafeModeConfirmDialog()
        {
            float dialogW = 360;
            float dialogH = 170;
            float x = (Screen.width - dialogW) / 2f;
            float y = (Screen.height - dialogH) / 2f;
            Rect dialogRect = new Rect(x, y, dialogW, dialogH);

            // Dim background
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");

            // Dialog background
            GUI.Box(dialogRect, "", _windowStyle);

            GUILayout.BeginArea(new Rect(x + 12, y + 10, dialogW - 24, dialogH - 20));

            GUI.contentColor = COL_RED;
            GUILayout.Label("Disable Safe Mode?", _headerStyle);
            GUILayout.Space(4);

            GUI.contentColor = COL_TEXT;
            GUILayout.Label(
                "Safe Mode restricts settings to stable ranges.\n" +
                "Disabling it allows extreme values that may\n" +
                "cause crashes, save corruption, or other issues.",
                _labelStyle);
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();

            GUI.contentColor = COL_RED;
            if (GUILayout.Button("Disable Safe Mode", _buttonStyle, GUILayout.Width(150)))
            {
                _workingSettings.SafeModeEnabled = false;
                _showSafeModeConfirm = false;
            }

            GUILayout.Label("", GUILayout.Width(10));

            GUI.contentColor = COL_GREEN;
            if (GUILayout.Button("Keep Safe Mode", _buttonStyle, GUILayout.Width(130)))
            {
                _showSafeModeConfirm = false;
            }
            GUI.contentColor = COL_TEXT;

            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        // ═══════════════════════════════════════════════════════
        //  HELPERS
        // ═══════════════════════════════════════════════════════

        private static Color GetZoneColor(int zone)
        {
            switch (zone)
            {
                case 0: return COL_GREEN;
                case 1: return COL_YELLOW;
                case 2: return COL_ORANGE;
                default: return COL_RED;
            }
        }

        private static void InitStyles()
        {
            if (_initialized)
                return;
            _initialized = true;

            // Background texture helper - stores in static list to prevent IL2CPP GC
            Texture2D MakeTex(int w, int h, Color col)
            {
                var pix = new Color[w * h];
                for (int i = 0; i < pix.Length; i++) pix[i] = col;
                var t = new Texture2D(w, h);
                t.SetPixels(pix);
                t.Apply();
                t.hideFlags = HideFlags.HideAndDontSave;
                _textures.Add(t);
                return t;
            }

            _windowStyle = new GUIStyle(GUI.skin.box);
            _windowStyle.normal.background = MakeTex(1, 1, COL_BG_DARK);
            _windowStyle.padding = new RectOffset(12, 12, 10, 10);
            _windowStyle.border = new RectOffset(0, 0, 0, 0);

            _headerStyle = new GUIStyle(GUI.skin.label);
            _headerStyle.fontSize = 18;
            _headerStyle.fontStyle = FontStyle.Bold;
            _headerStyle.alignment = TextAnchor.MiddleLeft;

            _sectionHeaderStyle = new GUIStyle(GUI.skin.button);
            _sectionHeaderStyle.fontSize = 13;
            _sectionHeaderStyle.fontStyle = FontStyle.Bold;
            _sectionHeaderStyle.alignment = TextAnchor.MiddleLeft;
            _sectionHeaderStyle.normal.background = MakeTex(1, 1, COL_BG_SECTION);
            _sectionHeaderStyle.hover.background = MakeTex(1, 1, new Color(0.25f, 0.25f, 0.3f, 0.9f));
            _sectionHeaderStyle.active.background = MakeTex(1, 1, new Color(0.2f, 0.2f, 0.25f, 0.9f));
            _sectionHeaderStyle.padding = new RectOffset(8, 8, 4, 4);
            _sectionHeaderStyle.margin = new RectOffset(0, 0, 1, 1);

            _labelStyle = new GUIStyle(GUI.skin.label);
            _labelStyle.fontSize = 12;

            _valueStyle = new GUIStyle(GUI.skin.label);
            _valueStyle.fontSize = 12;
            _valueStyle.fontStyle = FontStyle.Bold;
            _valueStyle.alignment = TextAnchor.MiddleCenter;

            _buttonStyle = new GUIStyle(GUI.skin.button);
            _buttonStyle.fontSize = 12;
            _buttonStyle.fontStyle = FontStyle.Bold;
            _buttonStyle.padding = new RectOffset(8, 8, 4, 4);

            _smallButtonStyle = new GUIStyle(GUI.skin.button);
            _smallButtonStyle.fontSize = 10;
            _smallButtonStyle.padding = new RectOffset(4, 4, 2, 2);

            _tinyButtonStyle = new GUIStyle(GUI.skin.button);
            _tinyButtonStyle.fontSize = 11;
            _tinyButtonStyle.fontStyle = FontStyle.Bold;
            _tinyButtonStyle.padding = new RectOffset(2, 2, 1, 1);
            _tinyButtonStyle.margin = new RectOffset(1, 1, 2, 2);

            _warningStyle = new GUIStyle(GUI.skin.label);
            _warningStyle.fontSize = 12;
            _warningStyle.fontStyle = FontStyle.Bold;
            _warningStyle.alignment = TextAnchor.MiddleCenter;

            _presetButtonStyle = new GUIStyle(GUI.skin.button);
            _presetButtonStyle.fontSize = 11;
            _presetButtonStyle.padding = new RectOffset(6, 6, 3, 3);
            _presetButtonStyle.margin = new RectOffset(2, 2, 0, 0);

            _tooltipStyle = new GUIStyle(GUI.skin.label);
            _tooltipStyle.fontSize = 10;
            _tooltipStyle.fontStyle = FontStyle.Italic;
            _tooltipStyle.normal.textColor = new Color(0.6f, 0.6f, 0.7f);
        }
    }
}
