using System;
using System.IO;
using MelonLoader;
using Newtonsoft.Json;

namespace ScheduleIQoLMod.Utilities
{
    /// <summary>
    /// Handles per-save-file JSON config for mod settings.
    /// Config is saved alongside the game's save data so each save
    /// has independent QoL settings.
    /// </summary>
    public static class ConfigManager
    {
        private const string CONFIG_FILENAME = "qol_settings.json";
        private const string BACKUP_SUFFIX = ".backup";

        // Fallback location for global/default settings
        // MelonLoader's UserData directory lives next to the game executable
        private static readonly string UserDataDir =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UserData");

        private static string GlobalConfigDir =>
            Path.Combine(UserDataDir, "ScheduleIQoLMod");

        private static string GlobalConfigPath =>
            Path.Combine(GlobalConfigDir, CONFIG_FILENAME);

        // Base saves directory for Schedule I
        // Structure: {BaseSavesDir}/{SteamID}/{SaveName}/
        private static readonly string BaseSavesDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "Low",
            "TVGS", "Schedule I", "Saves");

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            MissingMemberHandling = MissingMemberHandling.Ignore
        };

        /// <summary>
        /// Saves settings to a specific save file's directory.
        /// </summary>
        public static bool SaveToFile(ModSettings settings, string saveFolderPath)
        {
            try
            {
                string configPath = Path.Combine(saveFolderPath, CONFIG_FILENAME);
                string json = JsonConvert.SerializeObject(settings, JsonSettings);

                // Create backup of existing config
                if (File.Exists(configPath))
                {
                    string backupPath = configPath + BACKUP_SUFFIX;
                    File.Copy(configPath, backupPath, true);
                }

                Directory.CreateDirectory(saveFolderPath);
                File.WriteAllText(configPath, json);

                MelonLogger.Msg($"[ConfigManager] Settings saved to: {configPath}");
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ConfigManager] Failed to save settings: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Loads settings from a specific save file's directory.
        /// Returns default settings if file doesn't exist or is corrupted.
        /// </summary>
        public static ModSettings LoadFromFile(string saveFolderPath)
        {
            string configPath = Path.Combine(saveFolderPath, CONFIG_FILENAME);

            try
            {
                if (!File.Exists(configPath))
                {
                    MelonLogger.Msg($"[ConfigManager] No config found at {configPath}, using defaults.");
                    return new ModSettings();
                }

                string json = File.ReadAllText(configPath);
                ModSettings settings = JsonConvert.DeserializeObject<ModSettings>(json, JsonSettings);

                if (settings == null)
                {
                    MelonLogger.Warning("[ConfigManager] Config deserialized as null, using defaults.");
                    return new ModSettings();
                }

                settings.EnforceRanges();
                MelonLogger.Msg($"[ConfigManager] Settings loaded from: {configPath}");
                return settings;
            }
            catch (JsonException jsonEx)
            {
                MelonLogger.Error($"[ConfigManager] Corrupted config at {configPath}: {jsonEx.Message}");
                return TryLoadBackup(saveFolderPath);
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ConfigManager] Failed to load config: {ex.Message}");
                return new ModSettings();
            }
        }

        /// <summary>
        /// Attempts to recover settings from the backup file.
        /// </summary>
        private static ModSettings TryLoadBackup(string saveFolderPath)
        {
            string backupPath = Path.Combine(saveFolderPath, CONFIG_FILENAME + BACKUP_SUFFIX);

            try
            {
                if (!File.Exists(backupPath))
                {
                    MelonLogger.Warning("[ConfigManager] No backup file found, using defaults.");
                    return new ModSettings();
                }

                string json = File.ReadAllText(backupPath);
                ModSettings settings = JsonConvert.DeserializeObject<ModSettings>(json, JsonSettings);

                if (settings != null)
                {
                    settings.EnforceRanges();
                    MelonLogger.Msg("[ConfigManager] Recovered settings from backup.");

                    // Restore backup over the corrupted main file
                    string mainPath = Path.Combine(saveFolderPath, CONFIG_FILENAME);
                    File.Copy(backupPath, mainPath, true);

                    return settings;
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ConfigManager] Backup recovery also failed: {ex.Message}");
            }

            MelonLogger.Warning("[ConfigManager] All recovery failed, using defaults.");
            return new ModSettings();
        }

        /// <summary>
        /// Saves settings to the global (non-save-specific) config location.
        /// Used as a fallback or for default presets.
        /// </summary>
        public static bool SaveGlobal(ModSettings settings)
        {
            return SaveToFile(settings, GlobalConfigDir);
        }

        /// <summary>
        /// Loads settings from the global config location.
        /// </summary>
        public static ModSettings LoadGlobal()
        {
            return LoadFromFile(GlobalConfigDir);
        }

        /// <summary>
        /// Checks whether a QoL config exists for a given save folder.
        /// </summary>
        public static bool ConfigExistsForSave(string saveFolderPath)
        {
            return File.Exists(Path.Combine(saveFolderPath, CONFIG_FILENAME));
        }

        /// <summary>
        /// Attempts to find the active save folder path by scanning the saves directory.
        /// Looks for the most recently modified save folder.
        /// Returns null if no saves are found.
        /// </summary>
        public static string FindActiveSaveFolderPath()
        {
            try
            {
                if (!Directory.Exists(BaseSavesDir))
                {
                    MelonLogger.Warning($"[ConfigManager] Saves directory not found: {BaseSavesDir}");
                    return null;
                }

                // Iterate through Steam ID folders
                foreach (string steamIdDir in Directory.GetDirectories(BaseSavesDir))
                {
                    // Look for SaveGame_* folders
                    string[] saveDirs = Directory.GetDirectories(steamIdDir, "SaveGame_*");
                    if (saveDirs.Length == 0) continue;

                    // Return the most recently written save folder
                    string mostRecent = null;
                    DateTime latestWrite = DateTime.MinValue;

                    foreach (string saveDir in saveDirs)
                    {
                        // Check for Game.json as a sign this is a valid save
                        string gameJson = Path.Combine(saveDir, "Game.json");
                        if (!File.Exists(gameJson)) continue;

                        DateTime writeTime = File.GetLastWriteTime(gameJson);
                        if (writeTime > latestWrite)
                        {
                            latestWrite = writeTime;
                            mostRecent = saveDir;
                        }
                    }

                    if (mostRecent != null)
                    {
                        MelonLogger.Msg($"[ConfigManager] Found active save: {mostRecent}");
                        return mostRecent;
                    }
                }
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ConfigManager] Error finding save folder: {ex.Message}");
            }

            return null;
        }

        /// <summary>
        /// Returns all save folder paths found on disk.
        /// </summary>
        public static string[] GetAllSaveFolders()
        {
            try
            {
                if (!Directory.Exists(BaseSavesDir))
                    return Array.Empty<string>();

                var result = new System.Collections.Generic.List<string>();

                foreach (string steamIdDir in Directory.GetDirectories(BaseSavesDir))
                {
                    foreach (string saveDir in Directory.GetDirectories(steamIdDir, "SaveGame_*"))
                    {
                        if (File.Exists(Path.Combine(saveDir, "Game.json")))
                            result.Add(saveDir);
                    }
                }

                return result.ToArray();
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[ConfigManager] Error listing save folders: {ex.Message}");
                return Array.Empty<string>();
            }
        }
    }
}
