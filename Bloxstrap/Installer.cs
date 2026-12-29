using System.IO;
using System.Windows;
using System.Xml.Linq;
using Bloxstrap.AppData;
using Microsoft.Win32;

namespace Bloxstrap
{
    internal class Installer
    {
        /// <summary>
        /// Should this version automatically open the release notes page?
        /// Recommended for major updates only.
        /// </summary>
        private const bool OpenReleaseNotes = true;

        private static string DesktopShortcut => Path.Combine(Paths.Desktop, $"{App.ProjectName}.lnk");

        private static string StartMenuShortcut => Path.Combine(Paths.WindowsStartMenu, $"{App.ProjectName}.lnk");

        // names the app had before, newest first
        private static readonly string[] PreviousNames = { "Susstrap", "Strapmaxx" };

        private static string PreviousProjectName => PreviousNames.FirstOrDefault(x => File.Exists(Path.Combine(Paths.LocalAppData, x, "Settings.json"))) ?? PreviousNames[0];

        private static string PreviousInstallDirectory => Path.Combine(Paths.LocalAppData, PreviousProjectName);

        private static bool PreviousInstallFound => File.Exists(Path.Combine(PreviousInstallDirectory, "Settings.json"));

        public string ImportSourceName => PreviousInstallFound ? PreviousProjectName : "Bloxstrap";

        public string BloxstrapInstallDirectory = PreviousInstallFound
            ? PreviousInstallDirectory
            : Path.Combine(Paths.LocalAppData, "Bloxstrap"); // default directory for bloxstrap
                                                                                                 // TODO dynamically fetch from uninstall/player registry keys
        public string InstallLocation = Path.Combine(Paths.LocalAppData, App.ProjectName);

        public bool ExistingDataPresent => File.Exists(Path.Combine(InstallLocation, "Settings.json"));

        public bool CreateDesktopShortcuts = true;

        public bool CreateStartMenuShortcuts = true;

        // never over settings that are already here
        public bool ImportSettings = !File.Exists(Path.Combine(Paths.LocalAppData, App.ProjectName, "Settings.json")) && (PreviousInstallFound || Directory.Exists(Path.Combine(Paths.LocalAppData, "Bloxstrap"))); // if bloxstrap isnt detected this will be set to false
                                                                                                      // another scenerio is user simply toggling it off

        public bool IsImplicitInstall = false;

        public string InstallLocationError { get; set; } = "";

        // anything we want copied should be put in here
        // root directory only
        public string[] FilesForImporting = {
            "CustomThemes", // from feature/custom-bootstrappers
            "Modifications",
            "Settings.json",
            "PerGameFlags.json"
        };

        // only the app under its old name has these
        public static readonly string[] FilesFromPreviousName = {
            "StudioRedLayer",
            "CustomShiftLock.png",
            "CustomCameraControl.png",
            "RobloxState.json",
            "Versions"
        };

        private static void WriteLinks(RegistryKey key)
        {
            if (App.HasRepository)
            {
                key.SetValueSafe("URLInfoAbout", App.ProjectSupportLink);
                key.SetValueSafe("URLUpdateInfo", App.ProjectDownloadLink);
                return;
            }

            key.DeleteValue("URLInfoAbout", false);
            key.DeleteValue("URLUpdateInfo", false);
        }

        public void DoInstall()
        {
            const string LOG_IDENT = "Installer::DoInstall";

            App.Logger.WriteLine(LOG_IDENT, "Beginning installation");

            // should've been created earlier from the write test anyway
            Directory.CreateDirectory(InstallLocation);

            Paths.Initialize(InstallLocation);

            if (!IsImplicitInstall)
            {
                Filesystem.AssertReadOnly(Paths.Application);

                try
                {
                    Filesystem.CopyExecutableAndDependencies(Paths.Process, Paths.Application);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Could not overwrite executable");
                    App.Logger.WriteException(LOG_IDENT, ex);

                    Frontend.ShowMessageBox(Strings.Installer_Install_CannotOverwrite, MessageBoxImage.Error);
                    App.Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
                }
            }

            using (var uninstallKey = Registry.CurrentUser.CreateSubKey(App.UninstallKey))
            {
                uninstallKey.SetValueSafe("DisplayIcon", $"{Paths.Application},0");
                uninstallKey.SetValueSafe("DisplayName", App.ProjectName);

                uninstallKey.SetValueSafe("DisplayVersion", App.Version);

                if (uninstallKey.GetValue("InstallDate") is null)
                    uninstallKey.SetValueSafe("InstallDate", DateTime.Now.ToString("yyyyMMdd"));

                uninstallKey.SetValueSafe("InstallLocation", Paths.Base);
                uninstallKey.SetValueSafe("NoRepair", 1);
                uninstallKey.SetValueSafe("Publisher", App.ProjectOwner);
                uninstallKey.SetValueSafe("ModifyPath", $"\"{Paths.Application}\" -settings");
                uninstallKey.SetValueSafe("QuietUninstallString", $"\"{Paths.Application}\" -uninstall -quiet");
                uninstallKey.SetValueSafe("UninstallString", $"\"{Paths.Application}\" -uninstall");
                uninstallKey.SetValueSafe("HelpLink", App.ProjectHelpLink);
                WriteLinks(uninstallKey);
            }

            WindowsRegistry.RegisterApis();

            // only register player, for the scenario where the user installs bloxstrap, closes it,
            // and then launches from the website expecting it to work
            // studio can be implicitly registered when it's first launched manually
            WindowsRegistry.RegisterPlayer();

            if (CreateDesktopShortcuts)
            {
                Shortcut.Create(Paths.Application, "", DesktopShortcut, true);

                string oldFishstrapShortcut = Path.Combine(Paths.Desktop, "Fishstrap.lnk");
                if (File.Exists(oldFishstrapShortcut))
                {
                    try
                    {
                        File.Delete(oldFishstrapShortcut);
                    }
                    catch
                    {
                        // ignore
                    }
                }
            }

            if (CreateStartMenuShortcuts)
                Shortcut.Create(Paths.Application, "", StartMenuShortcut, true);

            if (ImportSettings)
            {
                // we dont have to worry about directories messing up
                // if something doenst exist fishstrap will recreate the file/directory
                try
                {
                    ImportSettingsFromBloxstrap();
                } catch (Exception ex)
                {
                    Frontend.ShowMessageBox(
                        String.Format(Strings.Installer_FailedToImportSettings, ex.Message),
                        MessageBoxImage.Error,
                        MessageBoxButton.OK
                    );
                }
            }

            // existing configuration persisting from an earlier install
            // or from importing settings
            App.Settings.Load(false);
            App.State.Load(false);
            App.RobloxState.Load(false);
            App.FastFlags.Load(false);

            MigrateRenamedSettings(App.Settings.Prop);

            if (App.IsStudioVisible)
                WindowsRegistry.RegisterStudio();

            App.Settings.Save();

            if (ImportSettings && !IsImplicitInstall)
                MoveFromPreviousName();

            App.Logger.WriteLine(LOG_IDENT, "Installation finished");

        }

        /// <summary>
        /// Updates imported settings that still carry the app's previous name
        /// </summary>
        internal static void MigrateRenamedSettings(Settings settings)
        {
            if (PreviousNames.Contains(settings.BootstrapperTitle))
                settings.BootstrapperTitle = App.ProjectName;

            settings.CleanerDirectories = settings.CleanerDirectories
                .Select(x => PreviousNames.Aggregate(x, (name, old) => name.Replace(old, App.ProjectName)))
                .Distinct()
                .ToList();
        }

        private bool ValidateLocation()
        {
            // prevent from installing to the root of a drive
            if (InstallLocation.Length <= 3)
                return false;

            // unc path, just to be safe
            if (InstallLocation.StartsWith("\\\\"))
                return false;

            if (InstallLocation.StartsWith(Path.GetTempPath(), StringComparison.InvariantCultureIgnoreCase)
                || InstallLocation.Contains("\\Temp\\", StringComparison.InvariantCultureIgnoreCase))
                return false;

            // prevent from installing to a onedrive folder
            if (InstallLocation.Contains("OneDrive", StringComparison.InvariantCultureIgnoreCase))
                return false;

            // prevent from installing to an essential user profile folder (e.g. Documents, Downloads, Contacts idk)
            if (String.Compare(Directory.GetParent(InstallLocation)?.FullName, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase) == 0)
                return false;

            // prevent from installing into the program files folder
            if (InstallLocation.Contains("Program Files"))
                return false;

            // prevent issues with settings importing
            if (InstallLocation.Contains("Local\\Bloxstrap"))
                return false;

            if (InstallLocation.Contains("WindowsApps"))
                return false;

            return true;
        }

        public bool CheckInstallLocation()
        {
            if (string.IsNullOrEmpty(InstallLocation))
            {
                InstallLocationError = Strings.Menu_InstallLocation_NotSet;
            }
            else if (!ValidateLocation())
            {
                InstallLocationError = Strings.Menu_InstallLocation_CantInstall;
            }
            else
            {
                if (!IsImplicitInstall 
                    && !InstallLocation.EndsWith(App.ProjectName, StringComparison.InvariantCultureIgnoreCase)
                    && Directory.Exists(InstallLocation)
                    && Directory.EnumerateFileSystemEntries(InstallLocation).Any())
                {
                    string suggestedChange = Path.Combine(InstallLocation, App.ProjectName);

                    MessageBoxResult result = Frontend.ShowMessageBox(
                        String.Format(Strings.Menu_InstallLocation_NotEmpty, suggestedChange),
                        MessageBoxImage.Warning,
                        MessageBoxButton.YesNoCancel,
                        MessageBoxResult.Yes
                    );

                    if (result == MessageBoxResult.Yes)
                        InstallLocation = suggestedChange;
                    else if (result == MessageBoxResult.Cancel || result == MessageBoxResult.None)
                        return false;
                }

                try
                {
                    // check if we can write to the directory (a bit hacky but eh)
                    string testFile = Path.Combine(InstallLocation, $"{App.ProjectName}WriteTest.txt");

                    Directory.CreateDirectory(InstallLocation);
                    File.WriteAllText(testFile, "");
                    File.Delete(testFile);
                }
                catch (UnauthorizedAccessException)
                {
                    InstallLocationError = Strings.Menu_InstallLocation_NoWritePerms;
                }
                catch (Exception ex)
                {
                    InstallLocationError = ex.Message;
                }
            }

            return String.IsNullOrEmpty(InstallLocationError);
        }

        public static void DoUninstall(bool keepData)
        {
            const string LOG_IDENT = "Installer::DoUninstall";

            var processes = new List<Process>();
            
            if (!String.IsNullOrEmpty(App.RobloxState.Prop.Player.VersionGuid))
                processes.AddRange(Process.GetProcessesByName(App.RobloxPlayerAppName));

            if (App.IsStudioVisible)
                processes.AddRange(Process.GetProcessesByName(App.RobloxStudioAppName));

            // prompt to shutdown roblox if its currently running
            if (processes.Any())
            {
                var result = Frontend.ShowMessageBox(
                    Strings.Bootstrapper_Uninstall_RobloxRunning,
                    MessageBoxImage.Information,
                    MessageBoxButton.OKCancel,
                    MessageBoxResult.OK
                );

                if (result != MessageBoxResult.OK)
                {
                    App.Terminate(ErrorCode.ERROR_CANCELLED);
                    return;
                }

                try
                {
                    foreach (var process in processes)
                    {
                        process.Kill();
                        process.Close();
                    }
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to close process! {ex}");
                }
            }

            string robloxFolder = Path.Combine(Paths.LocalAppData, "Roblox");
            bool playerStillInstalled = true;
            bool studioStillInstalled = true;

            // check if stock bootstrapper is still installed
            using var playerKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\roblox-player");
            var playerFolder = playerKey?.GetValue("InstallLocation");

            if (playerKey is null || playerFolder is not string)
            {
                playerStillInstalled = false;

                WindowsRegistry.Unregister("roblox");
                WindowsRegistry.Unregister("roblox-player");
            }
            else
            {
                string playerPath = Path.Combine((string)playerFolder, App.RobloxPlayerAppName);

                WindowsRegistry.RegisterPlayer(playerPath, "%1");
            }

            using var studioKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\roblox-studio");
            var studioFolder = studioKey?.GetValue("InstallLocation");

            if (studioKey is null || studioFolder is not string)
            {
                studioStillInstalled = false;

                WindowsRegistry.Unregister("roblox-studio");
                WindowsRegistry.Unregister("roblox-studio-auth");

                WindowsRegistry.Unregister("Roblox.Place");
                WindowsRegistry.Unregister(".rbxl");
                WindowsRegistry.Unregister(".rbxlx");
            }
            else
            {
                string studioPath = Path.Combine((string)studioFolder, App.RobloxStudioAppName);
                string studioLauncherPath = Path.Combine((string)studioFolder, "RobloxStudioLauncherBeta.exe");

                WindowsRegistry.RegisterStudioProtocol(studioPath, "%1");
                WindowsRegistry.RegisterStudioFileClass(studioPath, "-ide \"%1\"");
            }

            Registry.CurrentUser.DeleteSubKey(App.ApisKey);

            var cleanupSequence = new List<Action>
            {
                () =>
                {
                    foreach (var file in Directory.GetFiles(Paths.Desktop).Where(x => x.EndsWith("lnk")))
                    {
                        var shortcut = ShellLink.Shortcut.ReadFromFile(file);

                        if (shortcut.ExtraData.EnvironmentVariableDataBlock?.TargetUnicode == Paths.Application || shortcut.LinkInfo?.LocalBasePath == Paths.Application)
                            File.Delete(file);
                    }
                },

                () => File.Delete(StartMenuShortcut),

                StudioLayer.Remove,

                () => Directory.Delete(Paths.Versions, true),

                () => Directory.Delete(Paths.Downloads, true),

                () => File.Delete(App.State.FileLocation),

                () =>
                {
                string rbxPath = Paths.Roblox;

                if (rbxPath == Path.Combine(Paths.Base, "Roblox")) // checking if roblox is installed in base directory
                    Directory.Delete(rbxPath, true);               // made that to prevent accidental removals of different builds
                }
            };


            if (!keepData)
            {
                cleanupSequence.AddRange(new List<Action>
                {
                    () => Directory.Delete(Paths.Modifications, true),
                    () => Directory.Delete(Paths.Logs, true),

                    () => File.Delete(App.Settings.FileLocation)
                });
            }

            bool deleteFolder = Directory.GetFiles(Paths.Base).Length <= 3;

            if (deleteFolder)
                cleanupSequence.Add(() => Directory.Delete(Paths.Base, true));

            if (!playerStillInstalled && !studioStillInstalled && Directory.Exists(robloxFolder))
                cleanupSequence.Add(() => Directory.Delete(robloxFolder, true));

            cleanupSequence.Add(() => Registry.CurrentUser.DeleteSubKey(App.UninstallKey));

            foreach (var process in cleanupSequence)
            {
                try
                {
                    process();
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Encountered exception when running cleanup sequence (#{cleanupSequence.IndexOf(process)})");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            if (Directory.Exists(Paths.Base))
            {
                // this is definitely one of the workaround hacks of all time

                string deleteCommand;

                if (deleteFolder)
                    deleteCommand = $"del /Q \"{Paths.Base}\\*\" && rmdir \"{Paths.Base}\"";
                else
                    deleteCommand = $"del /Q \"{Paths.Application}\"";

                Process.Start(new ProcessStartInfo()
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c timeout 5 && {deleteCommand}",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
        }

        public static void HandleUpgrade()
        {
            const string LOG_IDENT = "Installer::HandleUpgrade";

            if (!File.Exists(Paths.Application) || Paths.Process == Paths.Application)
                return;

            // 2.0.0 downloads updates to <BaseFolder>/Updates so lol
            bool isAutoUpgrade = App.LaunchSettings.UpgradeFlag.Active
                || Paths.Process.StartsWith(Path.Combine(Paths.Base, "Updates"))
                || Paths.Process.StartsWith(Path.Combine(Paths.LocalAppData, "Temp"))
                || Paths.Process.StartsWith(Paths.TempUpdates);

            var existingVer = FileVersionInfo.GetVersionInfo(Paths.Application).ProductVersion;
            var currentVer = FileVersionInfo.GetVersionInfo(Paths.Process).ProductVersion;

            if (MD5Hash.FromFile(Paths.Process) == MD5Hash.FromFile(Paths.Application))
                return;

            if (currentVer is not null && existingVer is not null && Utilities.CompareVersions(currentVer, existingVer) == VersionComparison.LessThan)
            {
                var result = Frontend.ShowMessageBox(
                    Strings.InstallChecker_VersionLessThanInstalled,
                    MessageBoxImage.Question,
                    MessageBoxButton.YesNo
                );

                if (result != MessageBoxResult.Yes)
                    return;
            }

            // silently upgrade version if the command line flag is set or if we're launching from an auto update
            if (!isAutoUpgrade)
            {
                var result = Frontend.ShowMessageBox(
                    Strings.InstallChecker_VersionDifferentThanInstalled,
                    MessageBoxImage.Question,
                    MessageBoxButton.YesNo
                );

                if (result != MessageBoxResult.Yes)
                    return;
            }

            App.Logger.WriteLine(LOG_IDENT, "Doing upgrade");

            Filesystem.AssertReadOnly(Paths.Application);

            using (var ipl = new InterProcessLock("AutoUpdater", TimeSpan.FromSeconds(5)))
            {
                if (!ipl.IsAcquired)
                {
                    App.Logger.WriteLine(LOG_IDENT, "Failed to update! (Could not obtain singleton mutex)");
                    return;
                }
            }

            // prior to 2.8.0, auto-updating was handled with this... bruteforce method
            // now it's handled with the system mutex you see above, but we need to keep this logic for <2.8.0 versions
            for (int i = 1; i <= 10; i++)
            {
                try
                {
                    Filesystem.CopyExecutableAndDependencies(Paths.Process, Paths.Application);
                    break;
                }
                catch (Exception ex)
                {
                    if (i == 1)
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Waiting for write permissions to update version");
                    }
                    else if (i == 10)
                    {
                        App.Logger.WriteLine(LOG_IDENT, "Failed to update! (Could not get write permissions after 10 tries/5 seconds)");
                        App.Logger.WriteException(LOG_IDENT, ex);
                        return;
                    }

                    Thread.Sleep(500);
                }
            }

            using (var uninstallKey = Registry.CurrentUser.CreateSubKey(App.UninstallKey))
            {
                uninstallKey.SetValueSafe("DisplayVersion", App.Version);

                uninstallKey.SetValueSafe("Publisher", App.ProjectOwner);
                uninstallKey.SetValueSafe("HelpLink", App.ProjectHelpLink);
                WriteLinks(uninstallKey);
            }

            // update migrations

            if (existingVer is not null)
            {
                if (Utilities.CompareVersions(existingVer, "2.2.0") == VersionComparison.LessThan)
                {
                    string path = Path.Combine(Paths.Integrations, "rbxfpsunlocker");

                    try
                    {
                        if (Directory.Exists(path))
                            Directory.Delete(path, true);
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteException(LOG_IDENT, ex);
                    }
                }

                if (Utilities.CompareVersions(existingVer, "2.3.0") == VersionComparison.LessThan)
                {
                    string injectorLocation = Path.Combine(Paths.Modifications, "dxgi.dll");
                    string configLocation = Path.Combine(Paths.Modifications, "ReShade.ini");

                    if (File.Exists(injectorLocation))
                        File.Delete(injectorLocation);

                    if (File.Exists(configLocation))
                        File.Delete(configLocation);
                }


                if (Utilities.CompareVersions(existingVer, "2.5.0") == VersionComparison.LessThan)
                {
                    App.FastFlags.SetValue("DFFlagDisableDPIScale", null);
                    App.FastFlags.SetValue("DFFlagVariableDPIScale2", null);
                }

                if (Utilities.CompareVersions(existingVer, "2.6.0") == VersionComparison.LessThan)
                {
                    if (App.Settings.Prop.UseDisableAppPatch)
                    {
                        try
                        {
                            File.Delete(Path.Combine(Paths.Modifications, "ExtraContent\\places\\Mobile.rbxl"));
                        }
                        catch (Exception ex)
                        {
                            App.Logger.WriteException(LOG_IDENT, ex);
                        }

                        App.Settings.Prop.EnableActivityTracking = true;
                    }

                    if (App.Settings.Prop.BootstrapperStyle == BootstrapperStyle.ClassicFluentDialog)
                        App.Settings.Prop.BootstrapperStyle = BootstrapperStyle.FluentDialog;

                    _ = int.TryParse(App.FastFlags.GetPreset("Rendering.Framerate"), out int x);
                    if (x == 0)
                        App.FastFlags.SetPreset("Rendering.Framerate", null);
                }

                if (Utilities.CompareVersions(existingVer, "2.8.0") == VersionComparison.LessThan)
                {
                    if (isAutoUpgrade)
                    {
                        if (App.LaunchSettings.Args.Length == 0)
                            App.LaunchSettings.RobloxLaunchMode = LaunchMode.Player;

                        string? query = App.LaunchSettings.Args.FirstOrDefault(x => x.Contains("roblox"));

                        if (query is not null)
                        {
                            App.LaunchSettings.RobloxLaunchMode = LaunchMode.Player;
                            App.LaunchSettings.RobloxLaunchArgs = query;
                        }
                    }

                    string oldDesktopPath = Path.Combine(Paths.Desktop, "Play Roblox.lnk");
                    string oldStartPath = Path.Combine(Paths.WindowsStartMenu, "Bloxstrap");

                    if (File.Exists(oldDesktopPath))
                        File.Move(oldDesktopPath, DesktopShortcut, true);

                    if (Directory.Exists(oldStartPath))
                    {
                        try
                        {
                            Directory.Delete(oldStartPath, true);
                        }
                        catch (Exception ex)
                        {
                            App.Logger.WriteException(LOG_IDENT, ex);
                        }

                        Shortcut.Create(Paths.Application, "", StartMenuShortcut);
                    }

                    Registry.CurrentUser.DeleteSubKeyTree("Software\\Bloxstrap", false);

                    WindowsRegistry.RegisterPlayer();

                    App.FastFlags.SetValue("FFlagDisableNewIGMinDUA", null);
                    App.FastFlags.SetValue("FFlagFixGraphicsQuality", null);
                }

                if (Utilities.CompareVersions(existingVer, "2.8.1") == VersionComparison.LessThan)
                {
                    // wipe all escape menu flag presets
                    App.FastFlags.SetValue("FIntNewInGameMenuPercentRollout3", null);
                    App.FastFlags.SetValue("FFlagEnableInGameMenuControls", null);
                    App.FastFlags.SetValue("FFlagEnableInGameMenuModernization", null);
                    App.FastFlags.SetValue("FFlagEnableInGameMenuChrome", null);
                    App.FastFlags.SetValue("FFlagFixReportButtonCutOff", null);
                    App.FastFlags.SetValue("FFlagEnableMenuControlsABTest", null);
                    App.FastFlags.SetValue("FFlagEnableV3MenuABTest3", null);
                    App.FastFlags.SetValue("FFlagEnableInGameMenuChromeABTest3", null);
                    App.FastFlags.SetValue("FFlagEnableInGameMenuChromeABTest4", null);
                }

                if (Utilities.CompareVersions(existingVer, "2.8.2") == VersionComparison.LessThan)
                {
                    string robloxDirectory = Path.Combine(Paths.Base, "Roblox");

                    if (Directory.Exists(robloxDirectory))
                    {
                        try
                        {
                            Directory.Delete(robloxDirectory, true);
                        }
                        catch (Exception ex)
                        {
                            App.Logger.WriteLine(LOG_IDENT, "Failed to delete the Roblox directory");
                            App.Logger.WriteException(LOG_IDENT, ex);
                        }
                    }
                }

                if (Utilities.CompareVersions(existingVer, "2.9.0") == VersionComparison.LessThan)
                {
                    // move from App.State to App.RobloxState
                    if (App.State.Prop.GetDeprecatedPlayer() != null)
                        App.RobloxState.Prop.Player = App.State.Prop.GetDeprecatedPlayer()!;

                    if (App.State.Prop.GetDeprecatedStudio() != null)
                        App.RobloxState.Prop.Studio = App.State.Prop.GetDeprecatedStudio()!;

                    if (App.State.Prop.GetDeprecatedModManifest() != null)
                        App.RobloxState.Prop.ModManifest = App.State.Prop.GetDeprecatedModManifest()!;
                }

                App.Settings.Save();
                App.FastFlags.Save();
                App.State.Save();
                App.RobloxState.Save();

                StudioLayer.Update();
            }

            if (currentVer is null)
                return;

            if (isAutoUpgrade)
            {
#pragma warning disable CS0162 // Unreachable code detected
                if (OpenReleaseNotes)
                    Utilities.ShellExecute($"{App.ProjectDownloadLink}/latest");
#pragma warning restore CS0162 // Unreachable code detected
            }
            else
            {
                Frontend.ShowMessageBox(
                    string.Format(Strings.InstallChecker_Updated, currentVer),
                    MessageBoxImage.Information,
                    MessageBoxButton.OK
                );
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "CreateHardLinkW")]
        private static extern bool CreateHardLink(string newFile, string existingFile, IntPtr security);

        /// <summary>
        /// Shortcuts that start Roblox or Studio through the app's old name now go through this one
        /// </summary>
        internal static int RepointShortcuts(string oldApplication, string newApplication, IEnumerable<string> folders)
        {
            const string LOG_IDENT = "Installer::RepointShortcuts";
            int changed = 0;

            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null)
                return 0;

            dynamic shell = Activator.CreateInstance(type)!;

            foreach (string file in folders.Where(Directory.Exists).SelectMany(x => Directory.GetFiles(x, "*.lnk")).Distinct())
            {
                try
                {
                    dynamic link = shell.CreateShortcut(file);
                    string arguments = link.Arguments;

                    // the plain ones that open the old app stay as they are
                    if (!String.Equals((string)link.TargetPath, oldApplication, StringComparison.OrdinalIgnoreCase) || String.IsNullOrWhiteSpace(arguments))
                        continue;

                    link.TargetPath = newApplication;
                    link.WorkingDirectory = Path.GetDirectoryName(newApplication);
                    link.Save();
                    changed++;
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Could not change {file}");
                    App.Logger.WriteException(LOG_IDENT, ex);
                }
            }

            App.Logger.WriteLine(LOG_IDENT, $"Changed {changed} shortcuts");
            return changed;
        }

        /// <summary>
        /// Everything on the PC that still points at the app's old name
        /// </summary>
        private void MoveFromPreviousName()
        {
            const string LOG_IDENT = "Installer::MoveFromPreviousName";

            string oldName = Path.GetFileName(BloxstrapInstallDirectory);
            if (!PreviousNames.Contains(oldName))
                return;

            try
            {
                RepointShortcuts(Path.Combine(BloxstrapInstallDirectory, $"{oldName}.exe"), Paths.Application,
                    new[] { Paths.Desktop, Paths.WindowsStartMenu, Path.Combine(Paths.WindowsStartMenu, "Roblox") });

                foreach (var (isStudio, guid) in new[] { (false, App.RobloxState.Prop.Player.VersionGuid), (true, App.RobloxState.Prop.Studio.VersionGuid) })
                {
                    string directory = Path.Combine(Paths.Versions, guid);
                    if (!String.IsNullOrEmpty(guid) && Directory.Exists(directory))
                        WindowsRegistry.RegisterClientLocation(isStudio, directory);
                }

                // an open Studio keeps its colors, but from now on they come from here
                bool restart = false;
                foreach (var process in Process.GetProcessesByName("StudioRedLayer"))
                {
                    if (process.MainModule?.FileName?.StartsWith(BloxstrapInstallDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) != true)
                        continue;

                    process.Kill();
                    restart = true;
                }

                if (restart)
                    Bootstrapper.StartStudioLayer(Paths.StudioLayer);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Could not move everything over from the old name");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        public void ImportSettingsFromBloxstrap()
        {
            const string LOG_IDENT = "Installer::ImportSettings";

            if (!Directory.Exists(BloxstrapInstallDirectory))
            {
                Frontend.ShowMessageBox(Strings.Installer_InstallationNotFound, MessageBoxImage.Exclamation);
                return;
            } // bloxstrap default directory is not present

            bool renamed = PreviousNames.Contains(Path.GetFileName(BloxstrapInstallDirectory.TrimEnd(Path.DirectorySeparatorChar)));

            foreach (string FileName in renamed ? FilesForImporting.Concat(FilesFromPreviousName) : FilesForImporting)
            {
                string Source = Path.Combine(BloxstrapInstallDirectory, FileName);
                if (!Directory.Exists(Source) && !File.Exists(Source))
                    continue; // customthemes

                FileAttributes Attributes = File.GetAttributes(Source);
                bool IsDirectory = Attributes.HasFlag(FileAttributes.Directory);

                App.Logger.WriteLine(LOG_IDENT, $"Found file {Source}, IsDirectory: {IsDirectory}");

                if (IsDirectory)
                {
                    // delete existing file from fishstrap folder
                    string ExistingFile = Path.Combine(InstallLocation, FileName);
                    if (Directory.Exists(ExistingFile))
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"Deleting existing {FileName}...");
                        Directory.Delete(ExistingFile, true);
                    }

                    // https://stackoverflow.com/questions/58744/copy-the-entire-contents-of-a-directory-in-c-sharp
                    // we could use Directory.Move but that deletes the directory from bloxstrap folder
                    // instead we will use this

                    // create the directory
                    Directory.CreateDirectory(ExistingFile);

                    // Now Create all of the directories
                    foreach (string dirPath in Directory.GetDirectories(Source, "*", SearchOption.AllDirectories))
                    {
                        Directory.CreateDirectory(dirPath.Replace(Source, ExistingFile));
                    }

                    // Copy all the files & Replaces any files with the same name
                    foreach (string newPath in Directory.GetFiles(Source, "*.*", SearchOption.AllDirectories))
                    {
                        string target = newPath.Replace(Source, ExistingFile);

                        // Roblox itself is over 2 GB, so it is shared with the old folder when Windows allows it.
                        // Removing one of the two folders later does not hurt the other.
                        if (FileName != "Versions" || !CreateHardLink(target, newPath, IntPtr.Zero))
                            File.Copy(newPath, target, true);
                    }
                } else
                {
                    string FileLocation = Path.Combine(InstallLocation, FileName);
                    // we dont have to delete the file here
                    // we can simply override it
                    File.Copy(Source, FileLocation, true);
                    App.Logger.WriteLine(LOG_IDENT, $"Overridding {FileName} in InstallLocation");
                }
            }

            App.Logger.WriteLine(LOG_IDENT, $"Importing succeded");

            // these happen later on in installation process
            // App.Settings.Load(false);
            // App.State.Load(false);
            // App.FastFlags.Load(false);
        }
    }
}
