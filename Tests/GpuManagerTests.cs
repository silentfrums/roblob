using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Bloxstrap.Enums;
using Bloxstrap.Models.Persistable;
using Bloxstrap.Utility;
using Microsoft.Win32;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class GpuManagerTests
    {
        private const string DirectXRegistryPath = @"Software\Microsoft\DirectX\UserGpuPreferences";
        private string _testExePath = string.Empty;

        [SetUp]
        public void Setup()
        {
            _testExePath = Path.Combine(Path.GetTempPath(), $"RoblobTest_{Guid.NewGuid():N}.exe");
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(DirectXRegistryPath, true);
                key?.DeleteValue(_testExePath, false);
            }
            catch { }
        }

        [Test]
        public void GetRegistryValue_DedicatedGpu_ReturnsPreference2()
        {
            string? val = GpuManager.GetRegistryValue(GpuPreference.DedicatedGpu);
            Assert.That(val, Is.EqualTo("GpuPreference=2;"));
        }

        [Test]
        public void GetRegistryValue_Cpu_ReturnsPreference1()
        {
            string? val = GpuManager.GetRegistryValue(GpuPreference.Cpu);
            Assert.That(val, Is.EqualTo("GpuPreference=1;"));
        }

        [Test]
        public void GetRegistryValue_Default_ReturnsNull()
        {
            string? val = GpuManager.GetRegistryValue(GpuPreference.Default);
            Assert.That(val, Is.Null);
        }

        [Test]
        public void ApplyPreference_DedicatedGpu_WritesToRegistry()
        {
            GpuManager.ApplyPreference(_testExePath, GpuPreference.DedicatedGpu);

            using var key = Registry.CurrentUser.OpenSubKey(DirectXRegistryPath);
            Assert.That(key, Is.Not.Null);
            object? val = key!.GetValue(_testExePath);
            Assert.That(val, Is.EqualTo("GpuPreference=2;"));
        }

        [Test]
        public void ApplyPreference_Cpu_WritesToRegistry()
        {
            GpuManager.ApplyPreference(_testExePath, GpuPreference.Cpu);

            using var key = Registry.CurrentUser.OpenSubKey(DirectXRegistryPath);
            Assert.That(key, Is.Not.Null);
            object? val = key!.GetValue(_testExePath);
            Assert.That(val, Is.EqualTo("GpuPreference=1;"));
        }

        [Test]
        public void ApplyPreference_Default_RemovesFromRegistry()
        {
            // First set it
            GpuManager.ApplyPreference(_testExePath, GpuPreference.DedicatedGpu);

            // Now reset to default
            GpuManager.ApplyPreference(_testExePath, GpuPreference.Default);

            using var key = Registry.CurrentUser.OpenSubKey(DirectXRegistryPath);
            object? val = key?.GetValue(_testExePath);
            Assert.That(val, Is.Null);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        public void ApplyPreference_InvalidPaths_DoNotThrow(string? invalidPath)
        {
            Assert.DoesNotThrow(() => GpuManager.ApplyPreference(invalidPath!, GpuPreference.DedicatedGpu));
            Assert.DoesNotThrow(() => GpuManager.ApplyPreference(invalidPath!, GpuPreference.Cpu));
            Assert.DoesNotThrow(() => GpuManager.ApplyPreference(invalidPath!, GpuPreference.Default));
        }

        [Test]
        public void ConfigureProcessStartInfo_DedicatedGpu_SetsExpectedVariables()
        {
            var psi = new ProcessStartInfo("cmd.exe");
            GpuManager.ConfigureProcessStartInfo(psi, GpuPreference.DedicatedGpu);

            Assert.That(psi.EnvironmentVariables["SHIM_MCCOMPAT"], Is.EqualTo("0x0000000000000001"));
            Assert.That(psi.EnvironmentVariables["__NV_PRIME_RENDER_OFFLOAD"], Is.EqualTo("1"));
            Assert.That(psi.EnvironmentVariables["DRI_PRIME"], Is.EqualTo("1"));
        }

        [Test]
        public void ConfigureProcessStartInfo_Cpu_SetsExpectedVariables()
        {
            var psi = new ProcessStartInfo("cmd.exe");
            GpuManager.ConfigureProcessStartInfo(psi, GpuPreference.Cpu);

            Assert.That(psi.EnvironmentVariables["SHIM_MCCOMPAT"], Is.EqualTo("0x0000000000000000"));
            Assert.That(psi.EnvironmentVariables["__NV_PRIME_RENDER_OFFLOAD"], Is.EqualTo("0"));
            Assert.That(psi.EnvironmentVariables["DRI_PRIME"], Is.EqualTo("0"));
        }

        [Test]
        public void ConfigureProcessStartInfo_NullStartInfo_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => GpuManager.ConfigureProcessStartInfo(null!, GpuPreference.DedicatedGpu));
        }

        [Test]
        public void GraphicsCards_FindsRealOnes()
        {
            var cards = GraphicsCards.Find();
            foreach (string card in cards) TestContext.Progress.WriteLine(card);
            Assert.That(cards, Is.Not.Empty.And.Unique.And.None.Contains("Basic Render"));
        }

        [Test]
        public void Describe_FitsAnyPc()
        {
            Assert.That(GpuManager.Describe(new string[0]), Does.Contain("by itself"));
            Assert.That(GpuManager.Describe(new[] { "Intel UHD" }), Does.Contain("has one, Intel UHD"));
            Assert.That(GpuManager.Describe(new[] { "Radeon RX 7600", "Intel UHD" }), Does.Contain("here that's Radeon RX 7600").And.Contain("Also found: Intel UHD"));
        }

        [Test]
        public void GetRegistryValue_CpuWarp_ReturnsPreference1()
        {
            string? val = GpuManager.GetRegistryValue(GpuPreference.CpuWarp);
            Assert.That(val, Is.EqualTo("GpuPreference=1;"));
        }

        [Test]
        public void ApplyPreference_CpuWarp_WritesToRegistry()
        {
            GpuManager.ApplyPreference(_testExePath, GpuPreference.CpuWarp);

            using var key = Registry.CurrentUser.OpenSubKey(DirectXRegistryPath);
            Assert.That(key, Is.Not.Null);
            object? val = key!.GetValue(_testExePath);
            Assert.That(val, Is.EqualTo("GpuPreference=1;"));
        }

        [Test]
        public void ConfigureProcessStartInfo_UseShellExecute_DoesNotAddEnvVarsOrThrow()
        {
            var psi = new ProcessStartInfo("cmd.exe") { UseShellExecute = true };

            // these can already be set by whatever launched the tests, so check that they don't change
            var inherited = new ProcessStartInfo("cmd.exe").Environment;

            Assert.DoesNotThrow(() => GpuManager.ConfigureProcessStartInfo(psi, GpuPreference.DedicatedGpu));
            Assert.That(psi.Environment, Is.EquivalentTo(inherited));

            // Also test with Cpu
            Assert.DoesNotThrow(() => GpuManager.ConfigureProcessStartInfo(psi, GpuPreference.Cpu));
            Assert.That(psi.Environment, Is.EquivalentTo(inherited));
        }

        [Test]
        public void ConfigureProcessStartInfo_CpuWarp_SetsExpectedVariables()
        {
            var psi = new ProcessStartInfo("cmd.exe");
            GpuManager.ConfigureProcessStartInfo(psi, GpuPreference.CpuWarp);

            Assert.That(psi.EnvironmentVariables["SHIM_MCCOMPAT"], Is.EqualTo("0x0000000000000000"));
            Assert.That(psi.EnvironmentVariables["__NV_PRIME_RENDER_OFFLOAD"], Is.EqualTo("0"));
            Assert.That(psi.EnvironmentVariables["DRI_PRIME"], Is.EqualTo("0"));
        }

        [Test]
        public void EnsureClientAppSettingsGpuPreference_CpuWarp_WritesWARPFlag()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), $"RoblobDir_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempDir);
            try
            {
                GpuManager.EnsureClientAppSettingsGpuPreference(tempDir, GpuPreference.CpuWarp);
                string jsonFile = Path.Combine(tempDir, "ClientSettings", "ClientAppSettings.json");
                Assert.That(File.Exists(jsonFile), Is.True);
                string content = File.ReadAllText(jsonFile);
                Assert.That(content, Does.Contain("FFlagDebugGraphicsPreferD3D11WARP"));

                // Now test switching back to DedicatedGpu removes it
                GpuManager.EnsureClientAppSettingsGpuPreference(tempDir, GpuPreference.DedicatedGpu);
                content = File.ReadAllText(jsonFile);
                Assert.That(content, Does.Not.Contain("FFlagDebugGraphicsPreferD3D11WARP"));
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void Settings_GpuPreference_Serialization_Works()
        {
            var settings = new Settings
            {
                GpuPreference = GpuPreference.DedicatedGpu
            };

            string json = JsonSerializer.Serialize(settings);
            Assert.That(json.Contains("\"GpuPreference\":1") || json.Contains("\"GpuPreference\":\"DedicatedGpu\"") || json.Contains("DedicatedGpu"), Is.True);

            var deserialized = JsonSerializer.Deserialize<Settings>(json);
            Assert.That(deserialized, Is.Not.Null);
            Assert.That(deserialized!.GpuPreference, Is.EqualTo(GpuPreference.DedicatedGpu));

            settings.GpuPreference = GpuPreference.Cpu;
            json = JsonSerializer.Serialize(settings);
            deserialized = JsonSerializer.Deserialize<Settings>(json);
            Assert.That(deserialized!.GpuPreference, Is.EqualTo(GpuPreference.Cpu));

            settings.GpuPreference = GpuPreference.CpuWarp;
            json = JsonSerializer.Serialize(settings);
            deserialized = JsonSerializer.Deserialize<Settings>(json);
            Assert.That(deserialized!.GpuPreference, Is.EqualTo(GpuPreference.CpuWarp));
        }
    }
}
