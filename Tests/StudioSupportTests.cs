using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.UI.ViewModels.Settings;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class StudioSupportTests
    {
        private const string PlayerFlags = "{ \"DFIntPlayerFlag\": \"1\" }";

        private string _dir = null!;
        private string _studioDir = null!;
        private string _studioExe = null!;
        private string _studioFlags = null!;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), $"RoblobStudio_{Guid.NewGuid():N}");
            Paths.Initialize(_dir);

            _studioDir = Path.Combine(_dir, "Versions", "version-studio");
            _studioExe = Path.Combine(_studioDir, "RobloxStudioBeta.exe");
            _studioFlags = Path.Combine(_studioDir, "ClientSettings", "ClientAppSettings.json");
            Directory.CreateDirectory(_studioDir);

            Write(Path.Combine(Paths.Modifications, "ClientSettings", "ClientAppSettings.json"), PlayerFlags);
            Write(Path.Combine(Paths.Modifications, "content", "textures", "MouseLockedCursor.png"), "cursor");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_dir, true);

        private static void Write(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }

        [Test]
        public void StudioLayer_MissingOrBroken_DoesNotThrow()
        {
            Assert.That(Bootstrapper.StartStudioLayer(Paths.StudioLayer), Is.False);

            Write(Paths.StudioLayer, "not a program");
            Assert.That(Bootstrapper.StartStudioLayer(Paths.StudioLayer), Is.False);
        }

        [Test]
        public void StudioLayer_StartsWhenInstalled()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.StudioLayer)!);
            File.Copy(Path.Combine(Environment.SystemDirectory, "HOSTNAME.EXE"), Paths.StudioLayer);
            Assert.That(Bootstrapper.StartStudioLayer(Paths.StudioLayer), Is.True);
            System.Threading.Thread.Sleep(1000); // let it finish so the folder can be removed
        }

        [Test]
        public async Task PrepareStudio_GivesItNoFlagsOrMods()
        {
            await Bootstrapper.PrepareStudioDirectory(_studioDir);

            string[] files = Directory.GetFiles(_studioDir, "*", SearchOption.AllDirectories);
            Assert.That(files, Is.EqualTo(new[] { Path.Combine(_studioDir, "AppSettings.xml") }));
            Assert.That(File.ReadAllText(files[0]), Does.Contain("<BaseUrl>http://www.roblox.com</BaseUrl>"));
        }

        [Test]
        public async Task PrepareStudio_RemovesFlagsCopiedFromPlayer()
        {
            Write(_studioFlags, PlayerFlags);
            await Bootstrapper.PrepareStudioDirectory(_studioDir);
            Assert.That(File.Exists(_studioFlags), Is.False);
        }

        [Test]
        public async Task PrepareStudio_KeepsFlagsFromOtherTools()
        {
            Write(_studioFlags, "{ \"FIntStudioMaxInstanceCount\": \"100000\" }");
            await Bootstrapper.PrepareStudioDirectory(_studioDir);
            Assert.That(File.ReadAllText(_studioFlags), Does.Contain("FIntStudioMaxInstanceCount"));
        }

        [Test]
        public void Upgrade_NotDeferred_WhenStudioIsMissingOrClosed()
        {
            Assert.That(Bootstrapper.ShouldDeferStudioUpgrade(LaunchMode.Studio, _studioExe, _studioDir), Is.False);
            Assert.That(Bootstrapper.ShouldDeferStudioUpgrade(LaunchMode.StudioAuth, _studioExe, _studioDir), Is.False);

            Write(_studioExe, "studio");
            Assert.That(Bootstrapper.ShouldDeferStudioUpgrade(LaunchMode.Studio, _studioExe, _studioDir), Is.False);
        }

        [Test]
        public void Upgrade_Deferred_OnlyWhenItWouldReplaceARunningStudio()
        {
            // stand-in for studio: a real process running from the installed path
            File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), _studioExe);
            using var process = Process.Start(new ProcessStartInfo(_studioExe, "-n 30 127.0.0.1") { CreateNoWindow = true })!;

            try
            {
                Assert.That(Bootstrapper.ShouldDeferStudioUpgrade(LaunchMode.Studio, _studioExe, _studioDir), Is.True);

                // a new version goes in its own folder, so it's fine to install while the old one is open
                string newDir = Path.Combine(_dir, "Versions", "version-new");
                Assert.That(Bootstrapper.ShouldDeferStudioUpgrade(LaunchMode.Studio, _studioExe, newDir), Is.False);
            }
            finally
            {
                process.Kill();
                process.WaitForExit();
            }
        }

        [Test]
        public void Upgrade_Deferred_WhenLoggingIn()
        {
            Write(_studioExe, "studio");
            Assert.That(Bootstrapper.ShouldDeferStudioUpgrade(LaunchMode.StudioAuth, _studioExe, Path.Combine(_dir, "new")), Is.True);
        }

        [Test]
        public void StudioShortcut_IsAlwaysOffered() => Assert.That(new ShortcutsViewModel().IsStudioOptionVisible, Is.True);
    }
}
