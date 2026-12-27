using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Bloxstrap.Enums;
using Microsoft.Win32;

namespace Bloxstrap.Utility
{
    public static class GpuManager
    {
        private const string LOG_IDENT = "GpuManager";
        private const string DirectXRegistryPath = @"Software\Microsoft\DirectX\UserGpuPreferences";

        private static readonly string[] RobloxExecutableNames = { "RobloxPlayerBeta.exe", "RobloxStudioBeta.exe" };

        /// <summary>
        /// Re-applies the GPU preference to every installed Roblox executable and removes registry
        /// entries for executables that no longer exist.
        /// Roblox installs every update into a brand new "version-xxxx" folder and wipes the old one,
        /// and Windows stores GPU preferences per full exe path, so the preference has to be re-applied
        /// after every update. This is called on every Roblob launch and after every Roblox install.
        /// </summary>
        public static void RefreshAll(GpuPreference preference)
        {
            ApplyPreference(preference);
            PruneStaleEntries();
        }

        /// <summary>
        /// Deletes UserGpuPreferences entries that point at Roblox executables inside version folders
        /// that have since been deleted by an update. Entries for any other program are never touched.
        /// </summary>
        public static void PruneStaleEntries()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(DirectXRegistryPath, writable: true);
                if (key == null)
                    return;

                int removed = 0;

                foreach (string valueName in key.GetValueNames())
                {
                    string fileName;
                    try
                    {
                        fileName = Path.GetFileName(valueName);
                    }
                    catch
                    {
                        continue;
                    }

                    bool isRobloxExe = Array.Exists(RobloxExecutableNames, n => n.Equals(fileName, StringComparison.OrdinalIgnoreCase));
                    bool isInVersionsFolder = valueName.Contains(@"\Versions\", StringComparison.OrdinalIgnoreCase);

                    if (!isRobloxExe || !isInVersionsFolder || File.Exists(valueName))
                        continue;

                    key.DeleteValue(valueName, false);
                    removed++;
                }

                if (removed > 0)
                    App.Logger.WriteLine(LOG_IDENT, $"Removed {removed} stale GPU preference entries for deleted Roblox versions");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to prune stale GPU preference entries: {ex.Message}");
            }
        }

        /// <summary>
        /// Translates a GpuPreference enum value to the Windows DirectX UserGpuPreferences string value.
        /// GpuPreference=2; -> High Performance (Dedicated GPU)
        /// GpuPreference=1; -> Power Saving (CPU / Integrated GPU / WARP)
        /// GpuPreference=0; -> Let Windows decide (Default)
        /// </summary>
        public static string? GetRegistryValue(GpuPreference preference) => preference switch
        {
            GpuPreference.DedicatedGpu => "GpuPreference=2;",
            GpuPreference.Cpu or GpuPreference.CpuWarp => "GpuPreference=1;",
            _ => null // Default removes or sets 0
        };

        /// <summary>
        /// Sets or clears the GPU preference for a specific executable path in the Windows DirectX registry.
        /// </summary>
        public static void ApplyPreference(string executablePath, GpuPreference preference)
        {
            if (string.IsNullOrWhiteSpace(executablePath))
                return;

            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(DirectXRegistryPath);
                if (key == null)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Could not open or create registry key: {DirectXRegistryPath}");
                    return;
                }

                string? regValue = GetRegistryValue(preference);
                if (regValue != null)
                {
                    key.SetValue(executablePath, regValue, RegistryValueKind.String);
                    App.Logger.WriteLine(LOG_IDENT, $"Set GPU preference for '{executablePath}' to '{regValue}' ({preference})");
                }
                else
                {
                    // For default, remove existing entry if present
                    if (key.GetValue(executablePath) != null)
                    {
                        key.DeleteValue(executablePath, false);
                        App.Logger.WriteLine(LOG_IDENT, $"Cleared GPU preference for '{executablePath}' (reverted to system default)");
                    }
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to apply GPU preference to '{executablePath}': {ex.Message}");
            }
        }

        /// <summary>
        /// Applies the current GPU preference to all known Roblox executables on the system
        /// (including Roblob/Bloxstrap version directories and standard Roblox directories).
        /// </summary>
        public static void ApplyPreference(GpuPreference preference)
        {
            App.Logger.WriteLine(LOG_IDENT, $"Applying global GPU preference: {preference}");

            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddExecutableIfPresent(string? exePath)
            {
                if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(exePath))
                    targets.Add(exePath);
            }

            void ScanDirectory(string? dir)
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                    return;

                try
                {
                    // Roblox executables only ever sit at the root of a version folder
                    // (Versions\version-xxxx\RobloxPlayerBeta.exe), so only look there
                    // instead of recursing through thousands of content files.
                    var candidateDirs = new List<string> { dir };
                    candidateDirs.AddRange(Directory.GetDirectories(dir));

                    foreach (var candidate in candidateDirs)
                    {
                        foreach (var exeName in RobloxExecutableNames)
                            AddExecutableIfPresent(Path.Combine(candidate, exeName));
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Error scanning directory '{dir}': {ex.Message}");
                }
            }

            // 1. Current AppData executable paths if available
            try
            {
                var playerData = new AppData.RobloxPlayerData();
                AddExecutableIfPresent(playerData.ExecutablePath);
            }
            catch { }

            try
            {
                var studioData = new AppData.RobloxStudioData();
                AddExecutableIfPresent(studioData.ExecutablePath);
            }
            catch { }

            // 2. Paths.Versions directory in Roblob
            try
            {
                if (!string.IsNullOrWhiteSpace(Paths.Versions))
                    ScanDirectory(Paths.Versions);
            }
            catch { }

            // 3. Standard LocalAppData Roblox versions
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string robloxVersionsDir = Path.Combine(localAppData, "Roblox", "Versions");
            ScanDirectory(robloxVersionsDir);

            // 4. Bloxstrap versions directory if present
            string bloxstrapVersionsDir = Path.Combine(localAppData, "Bloxstrap", "Versions");
            ScanDirectory(bloxstrapVersionsDir);

            // 5. Roblob versions directory if present
            string roblobVersionsDir = Path.Combine(localAppData, "Roblob", "Versions");
            ScanDirectory(roblobVersionsDir);

            // names the app had before
            ScanDirectory(Path.Combine(localAppData, "Susstrap", "Versions"));
            ScanDirectory(Path.Combine(localAppData, "Strapmaxx", "Versions"));

            // 6. Existing Fishstrap versions directory if present
            string fishstrapVersionsDir = Path.Combine(localAppData, "Fishstrap", "Versions");
            ScanDirectory(fishstrapVersionsDir);

            // Apply to all found targets
            foreach (var target in targets)
            {
                ApplyPreference(target, preference);
            }
        }

        /// <summary>
        /// Syncs FastFlag presets in App.FastFlags depending on the GPU/CPU preference (e.g. enabling WARP CPU rasterizer).
        /// </summary>
        public static void SyncFastFlags(GpuPreference preference)
        {
            try
            {
                if (preference == GpuPreference.CpuWarp)
                {
                    App.FastFlags.SetValue("FFlagDebugGraphicsPreferD3D11WARP", "True");
                    App.FastFlags.SetValue("FFlagDebugGraphicsPreferD3D11", "True");
                    App.Logger.WriteLine(LOG_IDENT, "Enabled FFlagDebugGraphicsPreferD3D11WARP for CPU WARP software rendering");
                }
                else
                {
                    App.FastFlags.SetValue("FFlagDebugGraphicsPreferD3D11WARP", null);
                    App.Logger.WriteLine(LOG_IDENT, "Cleared FFlagDebugGraphicsPreferD3D11WARP");
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to sync FastFlags: {ex.Message}");
            }
        }

        /// <summary>
        /// Ensures the version directory's ClientAppSettings.json has the appropriate FastFlags configured
        /// for direct launches of Roblox.
        /// </summary>
        public static void EnsureClientAppSettingsGpuPreference(string? versionDirectory, GpuPreference preference)
        {
            if (string.IsNullOrWhiteSpace(versionDirectory) || !Directory.Exists(versionDirectory))
                return;

            try
            {
                string clientSettingsDir = Path.Combine(versionDirectory, "ClientSettings");
                string clientAppSettingsFile = Path.Combine(clientSettingsDir, "ClientAppSettings.json");

                var flags = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(clientAppSettingsFile))
                {
                    string existingJson = File.ReadAllText(clientAppSettingsFile);
                    var parsed = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(existingJson);
                    if (parsed != null)
                        flags = new Dictionary<string, object>(parsed, StringComparer.OrdinalIgnoreCase);
                }

                bool modified = false;

                if (preference == GpuPreference.CpuWarp)
                {
                    if (!flags.ContainsKey("FFlagDebugGraphicsPreferD3D11WARP") || flags["FFlagDebugGraphicsPreferD3D11WARP"]?.ToString() != "True")
                    {
                        flags["FFlagDebugGraphicsPreferD3D11WARP"] = "True";
                        flags["FFlagDebugGraphicsPreferD3D11"] = "True";
                        modified = true;
                    }
                }
                else
                {
                    if (flags.ContainsKey("FFlagDebugGraphicsPreferD3D11WARP"))
                    {
                        flags.Remove("FFlagDebugGraphicsPreferD3D11WARP");
                        modified = true;
                    }
                }

                if (modified)
                {
                    Directory.CreateDirectory(clientSettingsDir);
                    var options = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
                    File.WriteAllText(clientAppSettingsFile, System.Text.Json.JsonSerializer.Serialize(flags, options));
                    App.Logger.WriteLine(LOG_IDENT, $"Updated ClientAppSettings.json in '{clientSettingsDir}' for {preference}");
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to update ClientAppSettings.json for GPU preference: {ex.Message}");
            }
        }

        /// <summary>
        /// Configures process environment variables to enforce GPU or CPU choice at process launch time.
        /// If UseShellExecute is true, environment variables cannot be modified in .NET Core.
        /// </summary>
        public static void ConfigureProcessStartInfo(ProcessStartInfo startInfo, GpuPreference preference)
        {
            if (startInfo == null)
                return;

            // In .NET Core / .NET 6+, setting EnvironmentVariables when UseShellExecute is true throws InvalidOperationException
            if (startInfo.UseShellExecute)
                return;

            try
            {
                if (preference == GpuPreference.DedicatedGpu)
                {
                    // Windows driver / vendor shims for high performance dGPU
                    startInfo.EnvironmentVariables["SHIM_MCCOMPAT"] = "0x0000000000000001";
                    startInfo.EnvironmentVariables["__NV_PRIME_RENDER_OFFLOAD"] = "1";
                    startInfo.EnvironmentVariables["__GLX_VENDOR_LIBRARY_NAME"] = "nvidia";
                    startInfo.EnvironmentVariables["DRI_PRIME"] = "1";
                    App.Logger.WriteLine(LOG_IDENT, "Configured process environment variables for Dedicated GPU");
                }
                else if (preference == GpuPreference.Cpu || preference == GpuPreference.CpuWarp)
                {
                    // Force integrated / CPU graphics
                    startInfo.EnvironmentVariables["SHIM_MCCOMPAT"] = "0x0000000000000000";
                    startInfo.EnvironmentVariables["__NV_PRIME_RENDER_OFFLOAD"] = "0";
                    startInfo.EnvironmentVariables["DRI_PRIME"] = "0";
                    App.Logger.WriteLine(LOG_IDENT, $"Configured process environment variables for {preference}");
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to configure process environment variables: {ex.Message}");
            }
        }

        // cards come best first
        public static string Describe(IReadOnlyList<string> cards)
        {
            const string start = "Which graphics card Roblox and Roblox Studio run on. ";

            if (cards.Count == 0)
                return start + "Dedicated GPU picks the strongest one in your PC by itself.";

            if (cards.Count == 1)
                return start + $"Your PC has one, {cards[0]}, so Dedicated GPU uses that.";

            return start + $"Dedicated GPU picks the strongest one by itself, here that's {cards[0]}. Also found: {string.Join(", ", cards.Skip(1))}.";
        }
    }
}
