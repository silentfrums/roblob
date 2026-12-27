using System;
using System.IO;
using Bloxstrap;
using Bloxstrap.Resources;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class IconAndBrandingTests
    {
        [Test]
        public void App_ProjectName_IsRoblob()
        {
            Assert.That(App.ProjectName, Is.EqualTo("Roblob"));
        }

        [Test]
        public void Links_HaveNoOldNames()
        {
            string all = string.Join(" ", App.ProjectRepository, App.ProjectLink, App.ProjectDownloadLink, App.ProjectSupportLink, App.ProjectHelpLink);
            Assert.That(all, Does.Not.Contain("strapmaxx").IgnoreCase.And.Not.Contain("susstrap").IgnoreCase);
        }

        [Test]
        public void WelcomeText_LeavesOutTheDownloadPart_WhenThereIsNoPage()
        {
            string text = new Bloxstrap.UI.ViewModels.Installer.WelcomeViewModel().MainText;
            Assert.That(text, Does.Contain("Roblob").And.Not.Contain("{0}").And.Not.Contain("strapmaxx"));
            Assert.That(text.Contains("official"), Is.EqualTo(App.HasRepository));
        }

        [Test]
        public void Strings_MenuTitle_ContainsRoblob()
        {
            Assert.That(Strings.Menu_Title, Is.EqualTo("Roblob Settings"));
        }

        [Test]
        public void BloxstrapIco_IsValidMultiResIcon()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string? icoPath = null;
            var dir = new DirectoryInfo(appDir);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Bloxstrap", "Bloxstrap.ico");
                if (File.Exists(candidate))
                {
                    icoPath = candidate;
                    break;
                }
                dir = dir.Parent;
            }

            Assert.That(icoPath, Is.Not.Null, "Bloxstrap.ico must exist");
            byte[] bytes = File.ReadAllBytes(icoPath!);
            Assert.That(bytes.Length, Is.GreaterThan(100));

            // Verify ICO header: reserved=0, type=1
            ushort reserved = BitConverter.ToUInt16(bytes, 0);
            ushort type = BitConverter.ToUInt16(bytes, 2);
            ushort count = BitConverter.ToUInt16(bytes, 4);

            Assert.That(reserved, Is.EqualTo(0));
            Assert.That(type, Is.EqualTo(1));
            Assert.That(count, Is.GreaterThanOrEqualTo(5), "Icon should contain multiple resolutions");
        }

        [Test]
        public void BloxstrapPng_IsValidPng()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string? pngPath = null;
            var dir = new DirectoryInfo(appDir);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Bloxstrap", "Bloxstrap.png");
                if (File.Exists(candidate))
                {
                    pngPath = candidate;
                    break;
                }
                dir = dir.Parent;
            }

            Assert.That(pngPath, Is.Not.Null, "Bloxstrap.png must exist");
            byte[] bytes = File.ReadAllBytes(pngPath!);
            Assert.That(bytes.Length, Is.GreaterThan(8));

            // PNG signature: 137, 80, 78, 71, 13, 10, 26, 10
            byte[] pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            for (int i = 0; i < 8; i++)
            {
                Assert.That(bytes[i], Is.EqualTo(pngHeader[i]), $"PNG header mismatch at byte {i}");
            }
        }

        [Test]
        public void UIDialogs_HaveRoblobBranding()
        {
            string appDir = AppDomain.CurrentDomain.BaseDirectory;
            string? repoRoot = null;
            var dir = new DirectoryInfo(appDir);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Roblob.sln")))
                {
                    repoRoot = dir.FullName;
                    break;
                }
                dir = dir.Parent;
            }

            Assert.That(repoRoot, Is.Not.Null, "Repository root must be found");

            string customDialog = File.ReadAllText(Path.Combine(repoRoot!, "Bloxstrap", "UI", "Elements", "Bootstrapper", "CustomDialog.xaml"));
            Assert.That(customDialog, Does.Not.Contain("Title=\"Fishstrap\""));
            Assert.That(customDialog, Does.Contain("Title=\"Roblob\""));

            string launchMenu = File.ReadAllText(Path.Combine(repoRoot!, "Bloxstrap", "UI", "Elements", "Dialogs", "LaunchMenuDialog.xaml"));
            Assert.That(launchMenu, Does.Not.Contain("Text=\"Fishstrap\""));
            Assert.That(launchMenu, Does.Not.Contain("Title=\"Fishstrap\""));
            Assert.That(launchMenu, Does.Contain("Text=\"Roblob\""));

            string uninstaller = File.ReadAllText(Path.Combine(repoRoot!, "Bloxstrap", "UI", "Elements", "Dialogs", "UninstallerDialog.xaml"));
            Assert.That(uninstaller, Does.Not.Contain("Title=\"Fishstrap\""));

            string bloxshade = File.ReadAllText(Path.Combine(repoRoot!, "Bloxstrap", "UI", "Elements", "Dialogs", "BloxshadeDialog.xaml"));
            Assert.That(bloxshade, Does.Not.Contain("Title=\"Fishstrap\""));

            string fluentMsgBox = File.ReadAllText(Path.Combine(repoRoot!, "Bloxstrap", "UI", "Elements", "Dialogs", "FluentMessageBox.xaml"));
            Assert.That(fluentMsgBox, Does.Not.Contain("Title=\"Fishstrap\""));

            string channelPage = File.ReadAllText(Path.Combine(repoRoot!, "Bloxstrap", "UI", "Elements", "Settings", "Pages", "ChannelPage.xaml"));
            Assert.That(channelPage, Does.Not.Contain("Text=\"Fishstrap\""));
        }
    }
}
