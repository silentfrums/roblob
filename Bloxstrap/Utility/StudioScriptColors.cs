using System.Text.Json;
using Microsoft.Win32;

namespace Bloxstrap.Utility
{
    public static class StudioScriptColors
    {
        private const string LOG_IDENT = "StudioScriptColors::Apply";
        public const string RegistryPath = @"Software\Roblox\RobloxStudio\Themes\Dark\ScriptEditorColors\SyntaxHighlighting\custom";

        private static readonly Dictionary<string, string> Red = Read("default e0dccf operator b0a89c number e8c39e string e0d7a0 comment 7d7568 keyword f0a878 builtin d05a45 method e0dccf property e0dccf nil f0a878 bool f0a878 function f0a878 local f0a878 self d05a45 luaukeyword 8db8e8 functionname e0dccf todo 7d7568 background 0b0802 selectiontext 000000 matchingwordbackground 3a2a20 whitespace 3a332a activeline 1a120e ruler 3a332a bracket e0dccf menuscrollbarbackground 161a1e type d05a45");
        private static readonly Dictionary<string, string> Normal = Read("background 202227 default bcbec8 activeline 353741 keyword eb7973 local eb7973 function eb7973 self eb7973 luaukeyword eb7973 bool f2ba2a nil f2ba2a number f2ba2a builtin 8fb4ff type 528bff string 8ee9b6 operator bcbec8 bracket bcbec8 method fae4aa property 70a0ff functionname fae4aa comment 6a6f81 todo 6a6f81 ruler 6a6f81 whitespace 494d5a matchingwordbackground 494d5a menuscrollbarbackground 191a1f");

        private static readonly string[][] Groups = { Array.Empty<string>(), new[] { "builtin", "type", "self" }, new[] { "string", "number" }, new[] { "functionname", "method", "luaukeyword" } };

        private static Dictionary<string, string> Read(string text)
        {
            string[] x = text.Split(' ');
            return Enumerable.Range(0, x.Length / 2).ToDictionary(i => x[i * 2], i => $"#{x[i * 2 + 1]}");
        }

        public sealed class Saved
        {
            public Dictionary<string, string> Original { get; set; } = new();
            public HashSet<string> Written { get; set; } = new();
        }

        private static Saved? Load(string file)
        {
            try { return JsonSerializer.Deserialize<Saved>(File.ReadAllText(file)); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static Dictionary<string, string> ReadKey(RegistryKey key) =>
            key.GetValueNames().Where(x => key.GetValue(x) is string s && IsColor(s)).ToDictionary(x => x, x => ((string)key.GetValue(x)!).ToLowerInvariant());

        private static bool IsColor(string s) => s.Length == 7 && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);

        public static int Apply(StudioTheme theme, string registryPath, string file)
        {
            using var key = Registry.CurrentUser.OpenSubKey(registryPath, true);
            if (key is null)
            {
                App.Logger.WriteLine(LOG_IDENT, "Studio has no script colors of its own to change");
                return 0;
            }

            var now = ReadKey(key);
            var saved = Load(file) ?? new Saved { Original = now };
            var wanted = For(theme, saved.Original);
            var change = wanted.Where(x => now.TryGetValue(x.Key, out string? c) && c != x.Value && (c == saved.Original[x.Key] || saved.Written.Contains(c))).ToList();

            saved.Written.UnionWith(wanted.Values);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(file + ".tmp", file, true);

            foreach (var (name, color) in change) key.SetValue(name, color, RegistryValueKind.String);
            App.Logger.WriteLine(LOG_IDENT, $"Changed {change.Count} script colors");
            return change.Count;
        }

        public static Dictionary<string, string> Original(string registryPath, string file)
        {
            var colors = new Dictionary<string, string>(Red);
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(registryPath);
                foreach (var (name, color) in Load(file)?.Original ?? (key is null ? new() : ReadKey(key))) colors[name] = color;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or System.Security.SecurityException) { }
            return colors;
        }

        public static Dictionary<string, string> For(StudioTheme theme, IReadOnlyDictionary<string, string> original)
        {
            var colors = theme.Colors.Select(StudioThemeColors.Find).Where(x => x is not null).Select(x => x!).ToArray();
            return original.ToDictionary(x => x.Key, x =>
            {
                if (colors.Length == 0) return Normal.GetValueOrDefault(x.Key, x.Value);
                var color = colors[Math.Max(0, Array.FindIndex(Groups, g => g.Contains(x.Key))) % colors.Length];
                return color.Id == "red" ? x.Value : Turn(x.Value, color);
            });
        }

        private static string Turn(string hex, StudioThemeColor color)
        {
            int c = Convert.ToInt32(hex[1..], 16);
            var (h, s, v) = StudioThemeColors.ToHsv(c >> 16 & 255, c >> 8 & 255, c & 255);
            double away = ((h - StudioThemeColors.RedHue + 540) % 360) - 180;
            if (Math.Abs(away) < 90) away *= .55;
            var x = StudioThemeColors.FromHsv(color.Hue + away, Math.Min(1, s * Math.Max(.25, color.Saturation * 1.1)), v);
            double want = Light(c >> 16 & 255, c >> 8 & 255, c & 255);
            var best = (x.R, x.G, x.B); double miss = double.MaxValue;
            for (int i = -100; i <= 100; i++)
            {
                double t = i / 100.0;
                byte P(byte p) => (byte)Math.Round(t < 0 ? p * (1 + t) : p + (255 - p) * t);
                var y = (P(x.R), P(x.G), P(x.B)); double m = Math.Abs(Light(y.Item1, y.Item2, y.Item3) - want);
                if (m < miss) { miss = m; best = y; }
            }
            return $"#{best.R:x2}{best.G:x2}{best.B:x2}";
        }

        public static double Light(int r, int g, int b)
        {
            static double L(int x) { double c = x / 255.0; return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4); }
            return .2126 * L(r) + .7152 * L(g) + .0722 * L(b);
        }
    }
}
