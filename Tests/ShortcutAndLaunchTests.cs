using System;
using System.IO;
using System.Linq;
using Bloxstrap.Utility;
using Bloxstrap.UI.ViewModels.Settings;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class ShortcutAndLaunchTests
    {
        private string _tempDir = null!;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "RoblobTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                try
                {
                    Directory.Delete(_tempDir, true);
                }
                catch
                {
                    // ignored
                }
            }
        }

        [Test]
        public void Shortcut_Create_CreatesLnkFile_WithWorkingDirectory()
        {
            string fakeExe = Path.Combine(_tempDir, "FakeApp.exe");
            File.WriteAllText(fakeExe, "fake exe");
            string lnkPath = Path.Combine(_tempDir, "FakeApp.lnk");

            Shortcut.Create(fakeExe, "-arg1", lnkPath, false);

            Assert.That(File.Exists(lnkPath), Is.True, "Shortcut file should have been created");

            var shortcut = ShellLink.Shortcut.ReadFromFile(lnkPath);
            Assert.That(shortcut.StringData.WorkingDir, Is.EqualTo(_tempDir));
        }

        [Test]
        public void Shortcut_Create_DoesNotOverwrite_WhenOverwriteIsFalse()
        {
            string fakeExe = Path.Combine(_tempDir, "FakeApp.exe");
            File.WriteAllText(fakeExe, "fake exe");
            string lnkPath = Path.Combine(_tempDir, "FakeApp.lnk");

            Shortcut.Create(fakeExe, "-initial", lnkPath, false);
            var initialShortcut = ShellLink.Shortcut.ReadFromFile(lnkPath);
            Assert.That(initialShortcut.StringData.CommandLineArguments, Is.EqualTo("-initial"));

            Shortcut.Create(fakeExe, "-updated", lnkPath, false);
            var preservedShortcut = ShellLink.Shortcut.ReadFromFile(lnkPath);
            Assert.That(preservedShortcut.StringData.CommandLineArguments, Is.EqualTo("-initial"));
        }

        [Test]
        public void Shortcut_Create_Overwrites_WhenOverwriteIsTrue()
        {
            string fakeExe = Path.Combine(_tempDir, "FakeApp.exe");
            File.WriteAllText(fakeExe, "fake exe");
            string lnkPath = Path.Combine(_tempDir, "FakeApp.lnk");

            Shortcut.Create(fakeExe, "-initial", lnkPath, false);
            var initialShortcut = ShellLink.Shortcut.ReadFromFile(lnkPath);
            Assert.That(initialShortcut.StringData.CommandLineArguments, Is.EqualTo("-initial"));

            Shortcut.Create(fakeExe, "-updated", lnkPath, true);
            var updatedShortcut = ShellLink.Shortcut.ReadFromFile(lnkPath);
            Assert.That(updatedShortcut.StringData.CommandLineArguments, Is.EqualTo("-updated"));
        }

        [Test]
        public void Filesystem_CopyExecutableAndDependencies_CopiesDependencies()
        {
            string sourceDir = Path.Combine(_tempDir, "source");
            string destDir = Path.Combine(_tempDir, "dest");
            Directory.CreateDirectory(sourceDir);
            Directory.CreateDirectory(destDir);

            string sourceExe = Path.Combine(sourceDir, "Roblob.exe");
            string sourceDll = Path.Combine(sourceDir, "Roblob.dll");
            string sourceConfig = Path.Combine(sourceDir, "Roblob.runtimeconfig.json");
            string sourceUnrelated = Path.Combine(sourceDir, "ignore.txt");

            File.WriteAllText(sourceExe, "exe content");
            File.WriteAllText(sourceDll, "dll content");
            File.WriteAllText(sourceConfig, "config content");
            File.WriteAllText(sourceUnrelated, "txt content");

            string destExe = Path.Combine(destDir, "Roblob.exe");

            Filesystem.CopyExecutableAndDependencies(sourceExe, destExe);

            Assert.That(File.Exists(destExe), Is.True, "dest exe must exist");
            Assert.That(File.Exists(Path.Combine(destDir, "Roblob.dll")), Is.True, "accompanying dll must be copied");
            Assert.That(File.Exists(Path.Combine(destDir, "Roblob.runtimeconfig.json")), Is.True, "runtimeconfig must be copied");
            Assert.That(File.Exists(Path.Combine(destDir, "ignore.txt")), Is.False, "unrelated files should not be copied");
        }

        [Test]
        public void Filesystem_CopyExecutableAndDependencies_CopiesSatelliteDirectories()
        {
            string sourceDir = Path.Combine(_tempDir, "sourceSat");
            string destDir = Path.Combine(_tempDir, "destSat");
            Directory.CreateDirectory(sourceDir);
            Directory.CreateDirectory(destDir);

            string sourceExe = Path.Combine(sourceDir, "Roblob.exe");
            File.WriteAllText(sourceExe, "exe content");

            string langDir = Path.Combine(sourceDir, "es-ES");
            Directory.CreateDirectory(langDir);
            string resourceDll = Path.Combine(langDir, "Roblob.resources.dll");
            File.WriteAllText(resourceDll, "spanish resources");

            string runtimeDir = Path.Combine(sourceDir, "runtimes", "win-x64", "native");
            Directory.CreateDirectory(runtimeDir);
            string nativeDll = Path.Combine(runtimeDir, "native.dll");
            File.WriteAllText(nativeDll, "native lib");

            string destExe = Path.Combine(destDir, "Roblob.exe");
            Filesystem.CopyExecutableAndDependencies(sourceExe, destExe);

            Assert.That(File.Exists(Path.Combine(destDir, "es-ES", "Roblob.resources.dll")), Is.True, "Satellite assembly in es-ES should be copied");
            Assert.That(File.Exists(Path.Combine(destDir, "runtimes", "win-x64", "native", "native.dll")), Is.True, "Native runtimes should be copied");
        }

        [Test]
        public void Shortcut_Create_SetsTargetLocalBasePath()
        {
            string fakeExe = Path.Combine(_tempDir, "AppToTarget.exe");
            File.WriteAllText(fakeExe, "target exe");
            string lnkPath = Path.Combine(_tempDir, "AppToTarget.lnk");

            Shortcut.Create(fakeExe, "", lnkPath, true);

            var sc = ShellLink.Shortcut.ReadFromFile(lnkPath);
            string? target = sc.LinkInfo?.LocalBasePath ?? sc.ExtraData?.EnvironmentVariableDataBlock?.TargetUnicode;
            Assert.That(target, Is.EqualTo(fakeExe));
        }

        [Test]
        public void LogDiscovery_FindsRecentLogFileInSubdirectory()
        {
            string rbxDir = Path.Combine(_tempDir, "Roblox");
            string rbxLogsDir = Path.Combine(rbxDir, "logs");
            Directory.CreateDirectory(rbxLogsDir);

            string dummyLog = Path.Combine(rbxLogsDir, "0.741.0.test_Player_12345_last.log");
            File.WriteAllText(dummyLog, "Roblox log test content");

            var candidate = new DirectoryInfo(rbxLogsDir)
                .GetFiles("*.log", SearchOption.AllDirectories)
                .Where(f => f.LastWriteTimeUtc >= DateTime.UtcNow.AddMinutes(-2))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();

            Assert.That(candidate, Is.Not.Null);
            Assert.That(candidate!.FullName, Is.EqualTo(dummyLog));
        }

        [Test]
        public void MainWindowViewModel_SaveAndLaunch_SetsFlagAndRequestsClose()
        {
            Bloxstrap.Paths.Initialize(_tempDir);

            var vm = new MainWindowViewModel();
            Assert.That(vm.LaunchPlayerOnClose, Is.False);

            bool closeRequested = false;
            vm.RequestCloseWindowEvent += (_, _) => closeRequested = true;

            vm.SaveAndLaunchSettings();

            Assert.That(vm.LaunchPlayerOnClose, Is.True, "LaunchPlayerOnClose should be set to true on Save and Launch");
            Assert.That(closeRequested, Is.True, "CloseWindow should be requested on Save and Launch");
        }
    }
}
