using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bloxstrap;
using Bloxstrap.Models.Persistable;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class RenameTests
    {
        private string _dir = null!, _old = null!, _new = null!;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), $"RoblobMove_{Guid.NewGuid():N}");
            _old = Path.Combine(_dir, "Susstrap"); _new = Path.Combine(_dir, "Roblob");
            foreach (string f in new[] { "Settings.json", "RobloxState.json", "CustomShiftLock.png", @"StudioRedLayer\theme-remembered.json", @"Versions\version-a\RobloxPlayerBeta.exe", @"Modifications\content\x.png", @"Logs\old.log" })
            { string p = Path.Combine(_old, f); Directory.CreateDirectory(Path.GetDirectoryName(p)!); File.WriteAllText(p, f); }
            Directory.CreateDirectory(_new);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_dir, true);

        [Test]
        public void Import_BringsEverythingOver_AndTheOldAppStaysWhole()
        {
            var before = Directory.GetFiles(_old, "*", SearchOption.AllDirectories);
            new Installer { BloxstrapInstallDirectory = _old, InstallLocation = _new }.ImportSettingsFromBloxstrap();
            foreach (string f in before.Where(x => !x.EndsWith(".log")))
                Assert.That(File.ReadAllText(f.Replace(_old, _new)), Is.EqualTo(File.ReadAllText(f)));
            Assert.That(Directory.Exists(Path.Combine(_new, "Logs")), Is.False);

            // removing either one does not touch the other
            Directory.Delete(Path.Combine(_new, "Versions"), true);
            Assert.That(before.All(File.Exists), Is.True);
        }

        [Test]
        public void Settings_FromBothOldNames_GetTheNewOne([Values("Susstrap", "Strapmaxx")] string old)
        {
            var s = new Settings { BootstrapperTitle = old, CleanerDirectories = new List<string> { "RobloxLogs", old + "Logs", old + "Cache" } };
            Installer.MigrateRenamedSettings(s);
            Assert.That(s.BootstrapperTitle, Is.EqualTo("Roblob"));
            Assert.That(s.CleanerDirectories, Is.EqualTo(new[] { "RobloxLogs", "RoblobLogs", "RoblobCache" }));
        }

        [Test]
        public void Shortcuts_ForStudioMove_OthersStay()
        {
            string oldExe = Path.Combine(_old, "Susstrap.exe"), newExe = Path.Combine(_new, "Roblob.exe"), other = Path.Combine(_dir, "Other.exe");
            foreach (string f in new[] { oldExe, newExe, other }) File.WriteAllText(f, "x");
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
            void Make(string name, string target, string args) { dynamic l = shell.CreateShortcut(Path.Combine(_dir, name + ".lnk")); l.TargetPath = target; l.Arguments = args; l.IconLocation = other + ",0"; l.Save(); }
            Make("Roblox Studio", oldExe, "-studio"); Make("Susstrap", oldExe, ""); Make("Other", other, "-studio");

            Assert.That(Installer.RepointShortcuts(oldExe, newExe, new[] { _dir, Path.Combine(_dir, "missing") }), Is.EqualTo(1));
            dynamic studio = shell.CreateShortcut(Path.Combine(_dir, "Roblox Studio.lnk"));
            Assert.That(((string)studio.TargetPath).EndsWith(@"Roblob\Roblob.exe"), Is.True);
            Assert.That((string)studio.Arguments, Is.EqualTo("-studio")); Assert.That((string)studio.IconLocation, Does.Contain("Other.exe"));
            Assert.That(((string)shell.CreateShortcut(Path.Combine(_dir, "Susstrap.lnk")).TargetPath).EndsWith("Susstrap.exe"), Is.True);
        }
    }
}
