using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Bloxstrap.Utility
{
    public static class StudioIcons
    {
        private const string LOG_IDENT = "StudioIcons::Apply";
        private const string IndexText = "[Icon Theme]\nName=RoblobIcons\nComment=Roblob Studio icons\nInherits=Roblox\nDirectories=s16,s24,s32,s48\n\n[s16]\nSize=16\nScale=1\n\n[s24]\nSize=24\nScale=1\n\n[s32]\nSize=32\nScale=1\n\n[s48]\nSize=48\nScale=1\n";

        private static readonly double[][] RedMap =
        {
            new[] { 0, 2, .74, .95 }, new[] { 25, 16, .80, 1 }, new[] { 45, 34, .72, 1 }, new[] { 60, 38, .66, 1 }, new[] { 95, 27, .70, .98 },
            new[] { 130, 22, .74, .97 }, new[] { 165, 12, .62, 1 }, new[] { 195, -12, .60, 1 }, new[] { 215, -14, .66, 1 }, new[] { 265, -38, .52, .95 },
            new[] { 300, -30, .50, 1 }, new[] { 330, -18, .62, 1 }, new[] { 360, 2, .74, .95 }
        };

        public static string Source(string studioDirectory) => Path.Combine(studioDirectory, "content", "studio_svg_textures", "Shared", "InsertableObjects", "Dark", "Standard");

        public static string Key(StudioTheme theme, string studioDirectory) => $"1|{string.Join(",", theme.Colors)}|{Path.GetFileName(studioDirectory)}";

        public static bool Apply(StudioTheme theme, string studioDirectory, string target, string store)
        {
            string key = Key(theme, studioDirectory), note = Path.Combine(store, "icons.txt"), red = Path.Combine(store, "icons-red"), index = Path.Combine(target, "index.theme");
            bool exists = Directory.Exists(target);

            if (exists)
            {
                string text = File.Exists(index) ? File.ReadAllText(index) : "";
                if (!text.Contains("Red script icons") && !text.Contains("Roblob Studio icons") && !text.Contains("Susstrap Studio icons"))
                {
                    App.Logger.WriteLine(LOG_IDENT, "Someone else's icon pack is installed, leaving it alone");
                    return false;
                }
                if (text.Contains("Red script icons") && !Directory.Exists(red))
                    CopyFolder(target, red);
            }

            if (File.Exists(note) && File.ReadAllText(note) == key && exists == theme.Colors.Any())
                return false;

            Directory.CreateDirectory(store);
            File.Delete(note);

            if (!theme.Colors.Any())
            {
                if (exists) Directory.Delete(target, true);
            }
            else if (theme.Colors.Count == 1 && theme.Colors[0] == "red" && Directory.Exists(red))
                CopyFolder(red, target);
            else
            {
                string source = Source(studioDirectory);
                if (!Directory.Exists(source))
                {
                    App.Logger.WriteLine(LOG_IDENT, "Studio's icons are not where they used to be");
                    return false;
                }
                var colors = theme.Colors.Select(x => StudioThemeColors.Find(x)!).ToArray();
                foreach (int size in new[] { 16, 24, 32, 48 }) Directory.CreateDirectory(Path.Combine(target, $"s{size}"));
                var names = Directory.GetFiles(source, "*.png").Select(x => Path.GetFileNameWithoutExtension(x)).Where(x => !x.Contains('@'));
                Parallel.ForEach(names, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, name =>
                {
                    Recolor(Path.Combine(source, $"{name}.png"), colors, (16, Path.Combine(target, "s16", $"{name}.png")));
                    Recolor(Path.Combine(source, $"{name}@2x.png"), colors, (32, Path.Combine(target, "s32", $"{name}.png")));
                    Recolor(Path.Combine(source, $"{name}@3x.png"), colors, (48, Path.Combine(target, "s48", $"{name}.png")), (24, Path.Combine(target, "s24", $"{name}.png")));
                });
                File.WriteAllText(index, IndexText);
            }

            File.WriteAllText(note, key);
            App.Logger.WriteLine(LOG_IDENT, $"Studio icons now match: {(theme.Colors.Any() ? string.Join(", ", theme.Colors) : "no theme")}");
            return true;
        }

        private static void Recolor(string from, StudioThemeColor[] colors, params (int Size, string Path)[] outputs)
        {
            if (!File.Exists(from)) return;
            using var original = new Bitmap(from);
            using var image = original.Clone(new Rectangle(0, 0, original.Width, original.Height), PixelFormat.Format32bppArgb);
            Recolor(image, colors);
            foreach (var (size, path) in outputs)
            {
                if (size >= image.Width) { image.Save(path, ImageFormat.Png); continue; }
                using var small = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(small))
                { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(image, new Rectangle(0, 0, size, size)); }
                small.Save(path, ImageFormat.Png);
            }
        }

        public static void Recolor(Bitmap image, StudioThemeColor[] colors)
        {
            var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            var px = new int[image.Width * image.Height];
            Marshal.Copy(data.Scan0, px, 0, px.Length);
            for (int i = 0; i < px.Length; i++)
            {
                int c = px[i], a = c >> 24 & 255; if (a == 0) continue;
                double p = colors.Length == 1 ? 0 : (i % image.Width + i / image.Width) / (double)Math.Max(1, image.Width + image.Height - 2) * (colors.Length - 1);
                int n = Math.Min((int)p, Math.Max(0, colors.Length - 2)); double t = p - n;
                var x = Shade(c, colors[n]);
                if (t > 0) { var y = Shade(c, colors[n + 1]); x = (x.R + (y.R - x.R) * t, x.G + (y.G - x.G) * t, x.B + (y.B - x.B) * t); }
                px[i] = a << 24 | (int)Math.Round(x.R) << 16 | (int)Math.Round(x.G) << 8 | (int)Math.Round(x.B);
            }
            Marshal.Copy(px, 0, data.Scan0, px.Length);
            image.UnlockBits(data);
        }

        private static (double R, double G, double B) Shade(int c, StudioThemeColor color)
        {
            var (h, s, v) = StudioThemeColors.ToHsv(c >> 16 & 255, c >> 8 & 255, c & 255);
            int i = 0; while (i < RedMap.Length - 2 && h > RedMap[i + 1][0]) i++;
            double[] a = RedMap[i], b = RedMap[i + 1]; double t = (h - a[0]) / (b[0] - a[0]);
            double At(int k) => a[k] + (b[k] - a[k]) * t;
            double spread = color.Id == "red" ? 1 : .35, turn = color.Hue - StudioThemeColors.RedHue;
            var q = StudioThemeColors.FromHsv(At(1) * spread + turn + 4, Math.Min(1, s * At(2) * 1.12 * color.Saturation), Math.Min(1, v * At(3)));
            var n = StudioThemeColors.FromHsv(16 + turn, .135 * color.Saturation, v);
            double w = Math.Min(1, s / .25);
            return (n.R + (q.R - n.R) * w, n.G + (q.G - n.G) * w, n.B + (q.B - n.B) * w);
        }

        private static void CopyFolder(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string path = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(file, path, true);
            }
        }
    }
}
