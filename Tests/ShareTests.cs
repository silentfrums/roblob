using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Bloxstrap;
using Bloxstrap.Utility;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class ShareTests
    {
        private string _dir = null!;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), $"RoblobShare_{Guid.NewGuid():N}");
            Paths.Initialize(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void StudioLayer_ComesWithTheApp()
        {
            Assert.That(StudioLayer.Installed, Is.False);
            StudioLayer.Install();
            Assert.That(StudioLayer.Installed, Is.True);

            string dir = Path.GetDirectoryName(Paths.StudioLayer)!;
            Assert.That(Directory.GetFiles(dir).Select(Path.GetFileName), Is.EquivalentTo(new[] { "StudioRedLayer.exe", "StudioRedLayer.dll", "StudioRedLayer.deps.json", "StudioRedLayer.runtimeconfig.json" }));

            // a made up program name so it never touches a real studio
            File.WriteAllText(Paths.StudioThemeActive, "{\"Colors\":[\"red\"]}");
            using var run = Process.Start(new ProcessStartInfo(Paths.StudioLayer, "--process RoblobNoSuchThing --shot x.png") { WorkingDirectory = dir })!;
            Assert.That(run.WaitForExit(20000), Is.True);
            Assert.That(run.ExitCode, Is.EqualTo(2));
        }

        [Test]
        public void StudioLayer_GetsReplacedByUpdates()
        {
            Assert.That(StudioLayer.Replace(), Is.False);
            Assert.That(StudioLayer.Installed, Is.False);

            StudioLayer.Install();
            string dir = Path.GetDirectoryName(Paths.StudioLayer)!;
            string dll = Path.Combine(dir, "StudioRedLayer.dll");
            byte[] good = File.ReadAllBytes(dll);
            string theme = "{\"Colors\":[\"blue\"]}";
            File.WriteAllText(Paths.StudioThemeActive, theme);

            using var run = Process.Start(new ProcessStartInfo(Paths.StudioLayer, "--process RoblobNoSuchThing2") { WorkingDirectory = dir })!;
            Assert.That(run.WaitForExit(1500), Is.False);
            Assert.That(StudioLayer.Replace(), Is.True);
            Assert.That(run.HasExited, Is.True);

            File.WriteAllText(dll, "old");
            Assert.That(StudioLayer.Replace(), Is.False);
            Assert.That(File.ReadAllBytes(dll), Is.EqualTo(good));
            Assert.That(File.ReadAllText(Paths.StudioThemeActive), Is.EqualTo(theme));
        }

        [Test]
        public void Build_HasNoPcOrUserName()
        {
            foreach (string file in new[] { typeof(App).Assembly.Location, typeof(Wpf.Ui.Controls.JellyBorder).Assembly.Location })
            {
                byte[] data = File.ReadAllBytes(file);
                foreach (string word in new[] { Environment.MachineName, $@"Users\{Environment.UserName}" })
                    foreach (var kind in new[] { Encoding.UTF8, Encoding.Unicode })
                        Assert.That(data.AsSpan().IndexOf(kind.GetBytes(word)), Is.EqualTo(-1), Path.GetFileName(file));
            }
        }
    }
}
