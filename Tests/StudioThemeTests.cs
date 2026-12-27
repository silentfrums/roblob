using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bloxstrap;
using Bloxstrap.UI.ViewModels;
using Bloxstrap.Utility;
using NUnit.Framework;
using Rectangle = System.Drawing.Rectangle;

namespace Roblob.Tests
{
    [TestFixture]
    public class StudioThemeTests
    {
        private static readonly string Reg = $@"Software\RoblobTests_{Guid.NewGuid():N}";
        private string _dir = null!, _studio = null!, _pack = null!;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), $"RoblobTheme_{Guid.NewGuid():N}");
            Paths.Initialize(_dir);
            Directory.CreateDirectory(Path.GetDirectoryName(Paths.StudioLayer)!);
            File.WriteAllText(Paths.StudioLayer, "not a program");
            _studio = Path.Combine(_dir, "version-x"); _pack = Path.Combine(_dir, "RobloxCustom");
            Directory.CreateDirectory(StudioIcons.Source(_studio));
            foreach (var (suffix, size) in new[] { ("", 16), ("@2x", 32), ("@3x", 48) })
            {
                using var b = new System.Drawing.Bitmap(size, size);
                using (var g = System.Drawing.Graphics.FromImage(b)) g.Clear(System.Drawing.Color.FromArgb(255, 40, 120, 230));
                b.SetPixel(0, 0, System.Drawing.Color.Transparent);
                b.Save(Path.Combine(StudioIcons.Source(_studio), $"Part{suffix}.png"));
            }
            Bootstrapper.StudioThemePicked = false;
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Reg);
            foreach (var (n, c) in Mine) key.SetValue(n, c);
        }

        [TearDown]
        public void TearDown() { Bootstrapper.StudioThemePicked = false; Directory.Delete(_dir, true); Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Reg, false); }

        private static readonly Dictionary<string, string> Mine = new() { ["background"] = "#0b0802", ["keyword"] = "#f0a878", ["builtin"] = "#d05a45", ["string"] = "#e0d7a0", ["comment"] = "#7d7568", ["luaukeyword"] = "#8db8e8", ["default"] = "#e0dccf" };
        private static Dictionary<string, string> Now() { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Reg)!; return k.GetValueNames().ToDictionary(x => x, x => (string)k.GetValue(x)!); }
        private static double Light(string c) { int x = Convert.ToInt32(c[1..], 16); return StudioScriptColors.Light(x >> 16 & 255, x >> 8 & 255, x & 255); }

        private static StudioPanels Panels() => new() { Width = 400, Height = 300, Bars = { new(0, 0, 400, 40) }, Panels = { new(0, 40, 100, 260) }, Open = { new(100, 40, 300, 260) } };
        private static StudioTheme Theme(params string[] colors) => new() { Colors = colors.ToList() };

        [Test]
        public void MissingDamagedOrOddFiles_GiveASafeTheme()
        {
            string f = Path.Combine(_dir, "t.json");
            Assert.That(StudioTheme.Load(f).Colors, Is.EqualTo(new[] { "red" }));
            File.WriteAllText(f, "{ broken"); Assert.That(StudioTheme.Load(f).Colors, Is.EqualTo(new[] { "red" }));
            File.WriteAllText(f, "{\"Colors\":[\"blue\",\"nope\",\"blue\"],\"Speed\":99,\"Brightness\":null}");
            var t = StudioTheme.Load(f);
            Assert.That(t.Colors, Is.EqualTo(new[] { "blue" })); Assert.That(t.Speed, Is.EqualTo(StudioTheme.MaxSpeed)); Assert.That(t.BrightnessOf("blue"), Is.EqualTo(1));
        }

        [Test]
        public void View_StaysCompletelyClear_AndBrightnessWorks([Values("red", "blue", "graphite")] string id)
        {
            var normal = new StudioThemeFrames(Panels(), Theme(id));
            var bright = Theme(id); bright.Brightness[id] = 2; var b = new StudioThemeFrames(Panels(), bright);
            Assert.That(normal.Row(150)[200], Is.Zero);
            Assert.That(normal.Animated, Is.False);
            int Sum(int c) => (c >> 16 & 255) + (c >> 8 & 255) + (c & 255);
            Assert.That(Sum(b.Row(150)[50]), Is.GreaterThan(Sum(normal.Row(150)[50])));
        }

        [Test]
        public void Gradient_Moves_StopsAtZero_AndLinesUpBetweenWindows()
        {
            var t = Theme("red", "blue", "purple"); var f = new StudioThemeFrames(Panels(), t);
            Assert.That(f.Animated, Is.True);
            f.Compose(0, 0, 400); int a = f.Row(20)[300]; f.Compose(3, 0, 400); Assert.That(f.Row(20)[300], Is.Not.EqualTo(a));
            f.Compose(0, 100, 400); Assert.That(f.Row(20)[200], Is.EqualTo(a));
            t.Speed = 0; Assert.That(new StudioThemeFrames(Panels(), t).Animated, Is.False);
        }

        [Test]
        public void Remembered_IsKept_AndAnUnrememberedPickLastsOnce()
        {
            var vm = new StudioThemeViewModel();
            vm.Choices.First(x => x.Color.Id == "blue").IsSelected = true; vm.Choices.First(x => x.Color.Id == "red").IsSelected = false;
            vm.Use();
            Assert.That(StudioTheme.Load(Paths.StudioThemeRemembered).Colors, Is.EqualTo(new[] { "blue" }));

            var once = new StudioThemeViewModel { Remember = false };
            once.Choices.First(x => x.Color.Id == "purple").IsSelected = true; once.Use();
            Assert.That(StudioTheme.Load(Paths.StudioThemeActive).Colors, Is.EqualTo(new[] { "blue", "purple" }));
            Bootstrapper.PrepareStudioTheme(_studio, _pack, Reg);   // opened from the menu
            Assert.That(StudioTheme.Load(Paths.StudioThemeActive).Colors, Is.EqualTo(new[] { "blue", "purple" }));

            Bootstrapper.StudioThemePicked = false;             // next time, from the shortcut
            Bootstrapper.PrepareStudioTheme(_studio, _pack, Reg);
            Assert.That(StudioTheme.Load(Paths.StudioThemeActive).Colors, Is.EqualTo(new[] { "blue" }));
        }

        [Test]
        public void Icons_FollowTheColor_AndRedComesBackExactly()
        {
            Directory.CreateDirectory(Path.Combine(_pack, "s16"));
            File.WriteAllText(Path.Combine(_pack, "index.theme"), "Comment=Red script icons"); File.WriteAllText(Path.Combine(_pack, "s16", "Part.png"), "handmade");
            string store = Path.GetDirectoryName(Paths.StudioLayer)!, icon = Path.Combine(_pack, "s16", "Part.png");

            Assert.That(StudioIcons.Apply(Theme("green"), _studio, _pack, store), Is.True);
            using (var b = new System.Drawing.Bitmap(icon)) { var c = b.GetPixel(8, 8); Assert.That(c.G, Is.GreaterThan(c.R)); Assert.That(c.G, Is.GreaterThan(c.B)); Assert.That(b.GetPixel(0, 0).A, Is.Zero); }
            foreach (int s in new[] { 24, 32, 48 }) using (var b = new System.Drawing.Bitmap(Path.Combine(_pack, $"s{s}", "Part.png"))) Assert.That(b.Width, Is.EqualTo(s));
            Assert.That(StudioIcons.Apply(Theme("green"), _studio, _pack, store), Is.False);

            StudioIcons.Apply(Theme(), _studio, _pack, store); Assert.That(Directory.Exists(_pack), Is.False);
            StudioIcons.Apply(Theme("red"), _studio, _pack, store); Assert.That(File.ReadAllText(icon), Is.EqualTo("handmade"));
        }

        [Test]
        public void Icons_FromSomeoneElse_AreNeverTouched()
        {
            Directory.CreateDirectory(_pack); string index = Path.Combine(_pack, "index.theme"); File.WriteAllText(index, "Comment=My icons");
            Assert.That(StudioIcons.Apply(Theme(), _studio, _pack, _dir), Is.False);
            Assert.That(StudioIcons.Apply(Theme("blue"), _studio, _pack, _dir), Is.False);
            Assert.That(File.ReadAllText(index), Is.EqualTo("Comment=My icons"));
        }

        [Test]
        public void ScriptColors_FollowTheTheme_StayReadable_AndRedComesBackExactly([Values("blue", "purple", "pink", "orange", "green", "cyan", "graphite")] string id)
        {
            string file = Paths.StudioScriptColorsFile;
            Assert.That(StudioScriptColors.Apply(Theme(id), Reg, file), Is.GreaterThan(4));
            var now = Now();
            Assert.That(now.Keys, Is.EquivalentTo(Mine.Keys));
            foreach (var (n, c) in Mine) if (n != "background")
                Assert.That((Light(now[n]) + .05) / (Light(now["background"]) + .05), Is.GreaterThan((Light(c) + .05) / (Light(Mine["background"]) + .05) * .93), n);
            Assert.That(StudioScriptColors.Apply(Theme(id), Reg, file), Is.Zero);

            StudioScriptColors.Apply(Theme(), Reg, file); Assert.That(Now()["background"], Is.EqualTo("#202227"));
            StudioScriptColors.Apply(Theme("red"), Reg, file); Assert.That(Now(), Is.EquivalentTo(Mine));
        }

        [Test]
        public void ScriptColors_SetByHand_AreLeftAlone()
        {
            StudioScriptColors.Apply(Theme("blue"), Reg, Paths.StudioScriptColorsFile);
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Reg, true)!) k.SetValue("string", "#12ab34");
            StudioScriptColors.Apply(Theme("green"), Reg, Paths.StudioScriptColorsFile);
            Assert.That(Now()["string"], Is.EqualTo("#12ab34"));
            StudioScriptColors.Apply(Theme("red"), Reg, Paths.StudioScriptColorsFile);
            Assert.That(Now()["keyword"], Is.EqualTo(Mine["keyword"]));
        }

        [Test]
        public void ScriptColors_WithADamagedNoteOrNoColors_ChangeNothing()
        {
            File.WriteAllText(Paths.StudioScriptColorsFile, "{ broken");
            Bootstrapper.StudioThemePicked = true; Theme("blue").Save(Paths.StudioThemeActive);
            Bootstrapper.PrepareStudioTheme(_studio, _pack, Reg);
            Assert.That(Now(), Is.EquivalentTo(Mine));
            Assert.That(StudioScriptColors.Apply(Theme("blue"), Reg + "_none", Path.Combine(_dir, "x.json")), Is.Zero);
        }
    }
}
