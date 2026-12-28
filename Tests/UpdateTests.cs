using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Bloxstrap;
using Bloxstrap.UI.Elements.Bootstrapper;
using Bloxstrap.UI.Elements.Bootstrapper.Base;
using NUnit.Framework;

namespace Roblob.Tests
{
    [TestFixture]
    public class UpdateTests
    {
        private string _dir = null!;

        [SetUp]
        public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), $"RoblobUpdate_{Guid.NewGuid():N}");

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [TestCase("3.1.6", "3.1.6", false)]
        [TestCase("3.1.6", "v3.1.6", false)]
        [TestCase("3.1.6", "3.1.5", false)]
        [TestCase("3.1.5", "3.1.6", true)]
        [TestCase("3.1.9", "3.1.10", true)]
        public void OnlyUpdatesToNewerVersions(string current, string latest, bool needed)
        {
            Assert.That(Bootstrapper.UpdateNeeded(current, latest), Is.EqualTo(needed));
        }

        [Test]
        public void ReleaseNotes_OpenOurOwnPage()
        {
            byte[] data = File.ReadAllBytes(typeof(App).Assembly.Location);
            Assert.That(data.AsSpan().IndexOf(Encoding.Unicode.GetBytes("wiki.fishstrap.app")), Is.EqualTo(-1));
            Assert.That(App.ProjectDownloadLink, Is.EqualTo("https://github.com/silentfrums/roblob/releases"));
        }

        [Test]
        public async Task SlowDownload_OutlastsTheClientTimeout()
        {
            var (url, server) = Serve(8, 8, 300);
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
            string path = Path.Combine(_dir, "3.1.6", "RoblobInstaller.exe");

            await Bootstrapper.DownloadUpdate(client, url, path);
            await server;

            Assert.That(File.ReadAllText(path), Is.EqualTo("xxxxxxxx"));
            Assert.That(File.Exists(path + ".part"), Is.False);
        }

        [Test]
        public void BrokenDownload_LeavesNoInstaller()
        {
            var (url, _) = Serve(8, 3, 10);
            using var client = new HttpClient();
            string path = Path.Combine(_dir, "3.1.6", "RoblobInstaller.exe");

            Assert.CatchAsync(() => Bootstrapper.DownloadUpdate(client, url, path));
            Assert.That(File.Exists(path), Is.False);
        }

        private static (string, Task) Serve(int size, int send, int delay)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var task = Task.Run(async () =>
            {
                using var client = await listener.AcceptTcpClientAsync();
                listener.Stop();
                var stream = client.GetStream();
                await stream.ReadAsync(new byte[4096]);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {size}\r\n\r\n"));
                for (int i = 0; i < send; i++)
                {
                    await stream.WriteAsync(new[] { (byte)'x' });
                    await Task.Delay(delay);
                }
            });
            return ($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/", task);
        }

        [TestCase(typeof(VistaDialog))]
        [TestCase(typeof(ProgressDialog))]
        [TestCase(typeof(LegacyDialog2008))]
        [TestCase(typeof(LegacyDialog2011))]
        public void OldWindows_DontFreezeWhileDownloading(Type type)
        {
            const long total = 253L * 1024 * 1024;
            int ticks = 0;
            long done = 0;
            double seconds = 0;
            Exception? error = null;

            var ui = new Thread(() =>
            {
                try
                {
                    System.Windows.Forms.Application.SetUnhandledExceptionMode(System.Windows.Forms.UnhandledExceptionMode.ThrowException, true);
                    System.Windows.Forms.Application.EnableVisualStyles();
                    var dialog = (WinFormsDialogBase)Activator.CreateInstance(type)!;
                    var boot = (Bootstrapper)FormatterServices.GetUninitializedObject(typeof(Bootstrapper));
                    boot.Dialog = dialog;
                    Set(boot, "AppData", new Bloxstrap.AppData.RobloxPlayerData());
                    Set(boot, "_totalPackagedBytes", total);
                    Set(boot, "_progressIncrement", 10000.0 / total);
                    var update = typeof(Bootstrapper).GetMethod("UpdateProgressBar", BindingFlags.NonPublic | BindingFlags.Instance)!.CreateDelegate<Action<bool>>(boot);
                    var bytes = typeof(Bootstrapper).GetField("_totalDownloadedBytes", BindingFlags.NonPublic | BindingFlags.Instance)!;

                    // timers go last like clicks and redraws do
                    var timer = new System.Windows.Forms.Timer { Interval = 50 };
                    timer.Tick += (_, _) => ticks++;
                    timer.Start();

                    dialog.HandleCreated += (_, _) => Task.Run(() =>
                    {
                        Thread.Sleep(700);
                        dialog.ProgressMaximum = 10000;
                        ticks = 0;
                        var clock = Stopwatch.StartNew();
                        var threads = Enumerable.Range(0, 5).Select(_ => new Thread(() =>
                        {
                            while (clock.Elapsed.TotalSeconds < 5)
                            {
                                long now = Interlocked.Add(ref done, 4096);
                                if (now > 30L * 1024 * 1024 * clock.Elapsed.TotalSeconds) Thread.Sleep(1);
                                bytes.SetValue(boot, now);
                                update(false);
                            }
                        })).ToArray();
                        foreach (var thread in threads) thread.Start();
                        foreach (var thread in threads) thread.Join();
                        seconds = clock.Elapsed.TotalSeconds;
                        dialog.CloseBootstrapper();
                    });
                    dialog.ShowBootstrapper();
                }
                catch (Exception ex) { error = ex; }
            });
            ui.SetApartmentState(ApartmentState.STA);
            ui.IsBackground = true;
            ui.Start();

            Assert.That(ui.Join(30000), Is.True, "window never closed");
            Assert.That(error, Is.Null);
            TestContext.Out.WriteLine($"{type.Name}: {done / 1048576.0 / seconds:0.0} MB/s, {ticks} turns in {seconds:0.0}s");
            Assert.That(ticks, Is.GreaterThan(40));
        }

        private static void Set(object target, string name, object value) =>
            typeof(Bootstrapper).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);
    }
}
