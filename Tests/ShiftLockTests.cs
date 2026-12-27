using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Media.Imaging;
using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Models.Persistable;
using Bloxstrap.Models.SettingTasks;
using Bloxstrap.UI.ViewModels.Settings;
using Bloxstrap.Utility;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture, Apartment(ApartmentState.STA)]
    public class ShiftLockTests
    {
        [Test]
        public void Render_EveryStyle_HasRequestedSizeAndIsVisible([Values] ShiftLockStyle style, [Values(8, 32, 128)] int size)
        {
            var custom = ShiftLockRenderer.Render(ShiftLockStyle.Dot, ShiftLockColor.Red, 50);
            var image = ShiftLockRenderer.Render(style, ShiftLockColor.White, size, custom);

            Assert.That(image.PixelWidth, Is.EqualTo(size));
            Assert.That(image.PixelHeight, Is.EqualTo(size));

            var pixels = new byte[size * size * 4];
            image.CopyPixels(pixels, size * 4, 0);
            Assert.That(Array.Exists(pixels, x => x != 0), Is.True, "cursor must not be blank");
        }

        [Test]
        public void Task_InstallsThenRemovesCursor()
        {
            string dir = Path.Combine(Path.GetTempPath(), $"RoblobShiftLock_{Guid.NewGuid():N}");
            Paths.Initialize(dir);
            Directory.CreateDirectory(dir);
            string file = Path.Combine(Paths.Modifications, "content", "textures", "MouseLockedCursor.png");

            try
            {
                App.Settings.Prop = new Settings();
                var task = new ShiftLockTask();

                App.Settings.Prop.ShiftLockStyle = ShiftLockStyle.Heart;
                App.Settings.Prop.ShiftLockSize = 64;
                task.MarkChanged();
                task.Execute();

                using (var stream = File.OpenRead(file))
                    Assert.That(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).PixelWidth, Is.EqualTo(64));

                App.Settings.Prop.ShiftLockStyle = ShiftLockStyle.Default;
                task.MarkChanged();
                task.Execute();
                Assert.That(File.Exists(file), Is.False);

                // a cursor the user added by hand must survive
                File.WriteAllText(file, "mine");
                task.MarkChanged();
                task.Execute();
                Assert.That(File.Exists(file), Is.True);
            }
            finally
            {
                App.PendingSettingTasks.Clear();
                App.Settings.Prop = new Settings();
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ShiftLockAndCameraControl_KeepTheirOwnSizeAndImage()
        {
            string dir = Path.Combine(Path.GetTempPath(), $"RoblobCrosshairs_{Guid.NewGuid():N}");
            Paths.Initialize(dir);
            Directory.CreateDirectory(dir);
            string textures = Path.Combine(Paths.Modifications, "content", "textures");
            string shiftFile = Path.Combine(textures, "MouseLockedCursor.png");
            string cameraFile = Path.Combine(textures, "Cursors", "CrossMouseIcon.png");

            try
            {
                App.Settings.Prop = new Settings();
                var shift = new CrosshairViewModel(new ShiftLockTask(), "", "");
                var cameraTask = new CameraControlTask();
                var camera = new CrosshairViewModel(cameraTask, "", "");

                shift.SelectedStyle = ShiftLockStyle.Dot;
                shift.Size = 16;
                cameraTask.SetCustomImage(ShiftLockRenderer.Render(ShiftLockStyle.Heart, ShiftLockColor.Red, 100));
                camera.SelectedStyle = ShiftLockStyle.CustomImage;
                camera.Size = 40;

                Assert.That(shift.Size, Is.EqualTo(16));
                Assert.That(App.PendingSettingTasks, Has.Count.EqualTo(2), "both must be saved, not just the last one");

                foreach (var task in App.PendingSettingTasks.Values)
                    task.Execute();

                Assert.That(ShiftLockRenderer.LoadImage(shiftFile)!.PixelWidth, Is.EqualTo(16));
                Assert.That(ShiftLockRenderer.LoadImage(cameraFile)!.PixelWidth, Is.EqualTo(40));
                Assert.That(File.Exists(Path.Combine(dir, "CustomCameraControl.png")), Is.True);
                Assert.That(File.Exists(Path.Combine(dir, "CustomShiftLock.png")), Is.False);

                byte[] shiftBefore = File.ReadAllBytes(shiftFile);
                camera.Size = 12;
                cameraTask.Execute();
                Assert.That(ShiftLockRenderer.LoadImage(cameraFile)!.PixelWidth, Is.EqualTo(12));
                Assert.That(File.ReadAllBytes(shiftFile), Is.EqualTo(shiftBefore));

                camera.SelectedStyle = ShiftLockStyle.Default;
                cameraTask.Execute();
                Assert.That(File.Exists(cameraFile), Is.False);
                Assert.That(File.Exists(shiftFile), Is.True);
            }
            finally
            {
                App.PendingSettingTasks.Clear();
                App.Settings.Prop = new Settings();
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ImportedSettings_AreMovedToTheNewName()
        {
            var settings = new Settings
            {
                BootstrapperTitle = "Strapmaxx",
                CleanerDirectories = new List<string> { "RobloxLogs", "StrapmaxxLogs" }
            };

            Installer.MigrateRenamedSettings(settings);

            Assert.That(settings.BootstrapperTitle, Is.EqualTo("Roblob"));
            Assert.That(settings.CleanerDirectories, Is.EqualTo(new[] { "RobloxLogs", "RoblobLogs" }));
        }
    }
}
