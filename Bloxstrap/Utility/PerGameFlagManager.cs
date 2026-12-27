namespace Bloxstrap.Utility
{
    /// <summary>
    /// Applies extra FastFlags only when launching a specific game (by place ID).
    /// Profiles live in PerGameFlags.json in the Roblob base folder and can be edited by hand:
    /// {
    ///   "6945584306": { "Name": "Azure Latch", "Flags": { "FFlagSomething": "False" } }
    /// }
    /// When launching any other game, flags that a profile set are reverted to the
    /// user's global FastFlag value (or removed if there is none).
    /// </summary>
    public static class PerGameFlagManager
    {
        private const string LOG_IDENT_CLASS = "PerGameFlagManager";

        public const long AzureLatchPlaceId = 6945584306;

        public class GameFlagProfile
        {
            public string Name { get; set; } = "";
            public Dictionary<string, string> Flags { get; set; } = new();
        }

        public static string FileLocation => Path.Combine(Paths.Base, "PerGameFlags.json");

        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        public static Dictionary<string, GameFlagProfile> Load()
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Load";

            try
            {
                if (!File.Exists(FileLocation))
                {
                    var defaults = new Dictionary<string, GameFlagProfile>
                    {
                        // Roblox currently ignores FastFlags that aren't on its allowlist, and no
                        // allowlisted flag hides chat bubbles, so this starts empty. Add flags here
                        // if one becomes available.
                        [AzureLatchPlaceId.ToString()] = new GameFlagProfile { Name = "Azure Latch" }
                    };

                    Directory.CreateDirectory(Paths.Base);
                    File.WriteAllText(FileLocation, JsonSerializer.Serialize(defaults, _jsonOptions));
                    App.Logger.WriteLine(LOG_IDENT, $"Created default per-game flag file at {FileLocation}");
                    return defaults;
                }

                var profiles = JsonSerializer.Deserialize<Dictionary<string, GameFlagProfile>>(File.ReadAllText(FileLocation));
                return profiles ?? new();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to load per-game flags");
                App.Logger.WriteException(LOG_IDENT, ex);
                return new();
            }
        }

        /// <summary>
        /// Patches ClientAppSettings.json in the Roblox version folder for the game being launched.
        /// Call right before starting the Roblox process.
        /// </summary>
        public static void Apply(string? versionDirectory, long? placeId)
        {
            const string LOG_IDENT = $"{LOG_IDENT_CLASS}::Apply";

            if (string.IsNullOrWhiteSpace(versionDirectory) || !Directory.Exists(versionDirectory))
                return;

            var profiles = Load();
            if (profiles.Count == 0)
                return;

            try
            {
                string clientSettingsDir = Path.Combine(versionDirectory, "ClientSettings");
                string clientAppSettingsFile = Path.Combine(clientSettingsDir, "ClientAppSettings.json");

                var flags = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(clientAppSettingsFile))
                {
                    var parsed = JsonSerializer.Deserialize<Dictionary<string, object>>(File.ReadAllText(clientAppSettingsFile));
                    if (parsed != null)
                        flags = new Dictionary<string, object>(parsed, StringComparer.OrdinalIgnoreCase);
                }

                GameFlagProfile? active = null;
                if (placeId is not null)
                    profiles.TryGetValue(placeId.Value.ToString(), out active);

                bool modified = false;

                // revert flags owned by other profiles back to the user's global value
                foreach (var profile in profiles.Values)
                {
                    if (profile == active)
                        continue;

                    foreach (string key in profile.Flags.Keys)
                    {
                        if (active is not null && active.Flags.ContainsKey(key))
                            continue;

                        string? globalValue = App.Settings.Prop.UseFastFlagManager ? App.FastFlags.GetValue(key) : null;

                        if (globalValue is null)
                        {
                            modified |= flags.Remove(key);
                        }
                        else if (!flags.TryGetValue(key, out object? current) || current?.ToString() != globalValue)
                        {
                            flags[key] = globalValue;
                            modified = true;
                        }
                    }
                }

                if (active is not null)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Applying {active.Flags.Count} per-game flag(s) for '{active.Name}' ({placeId})");

                    foreach (var pair in active.Flags)
                    {
                        if (!flags.TryGetValue(pair.Key, out object? current) || current?.ToString() != pair.Value)
                        {
                            flags[pair.Key] = pair.Value;
                            modified = true;
                        }
                    }
                }

                if (modified)
                {
                    Directory.CreateDirectory(clientSettingsDir);
                    Filesystem.AssertReadOnly(clientAppSettingsFile);
                    File.WriteAllText(clientAppSettingsFile, JsonSerializer.Serialize(flags, _jsonOptions));
                    App.Logger.WriteLine(LOG_IDENT, $"Updated ClientAppSettings.json for place {placeId?.ToString() ?? "unknown"}");
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to apply per-game flags");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
