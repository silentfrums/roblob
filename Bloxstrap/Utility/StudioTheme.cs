#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Rectangle = System.Drawing.Rectangle;

namespace Bloxstrap.Utility
{
    public sealed record StudioThemeColor(string Id, string Name, double Hue, double Saturation, double Value, double Opacity)
    {
        public (byte R, byte G, byte B) Swatch => StudioThemeColors.FromHsv(Hue, Math.Min(1, .82 * Saturation), Math.Min(.92, .72 * Value));
    }

    public static class StudioThemeColors
    {
        public const double RedHue = 356;

        public static readonly IReadOnlyList<StudioThemeColor> All = new StudioThemeColor[]
        {
            new("red", "Red", RedHue, 1, 1, 1),
            new("blue", "Frosted blue", 205, .58, 2.0, 1.4),
            new("purple", "Purple", 270, .85, 1.25, 1),
            new("pink", "Pink", 326, .78, 1.3, 1),
            new("orange", "Orange", 24, 1, 1.12, 1),
            new("green", "Green", 148, .85, .95, 1),
            new("cyan", "Cyan", 184, .9, 1.05, 1),
            new("graphite", "Graphite", 220, .12, .95, 1),
        };

        public static StudioThemeColor? Find(string id) => All.FirstOrDefault(x => x.Id == id);

        public static (byte R, byte G, byte B) FromHsv(double h, double s, double v)
        {
            h = ((h % 360) + 360) % 360 / 60;
            int i = (int)h; double f = h - i, p = v * (1 - s), q = v * (1 - s * f), t = v * (1 - s * (1 - f));
            var (r, g, b) = i switch { 0 => (v, t, p), 1 => (q, v, p), 2 => (p, v, t), 3 => (p, q, v), 4 => (t, p, v), _ => (v, p, q) };
            static byte B(double x) => (byte)Math.Round(Math.Clamp(x, 0, 1) * 255);
            return (B(r), B(g), B(b));
        }

        public static (double H, double S, double V) ToHsv(int r, int g, int b)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            double h = d == 0 ? 0 : max == r ? 60 * ((g - b) / d) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
            return ((h + 360) % 360, max == 0 ? 0 : d / max, max / 255);
        }
    }

    public sealed class StudioTheme
    {
        public const double MinBrightness = .4, MaxBrightness = 2.2, MaxSpeed = 4;

        public List<string> Colors { get; set; } = new() { "red" };
        public Dictionary<string, double> Brightness { get; set; } = new();
        public double Speed { get; set; } = 1;
        public bool Remember { get; set; } = true;

        public double BrightnessOf(string id) => Brightness.TryGetValue(id, out double x) ? Math.Clamp(x, MinBrightness, MaxBrightness) : 1;

        public StudioTheme Clone() => new() { Colors = new(Colors), Brightness = new(Brightness), Speed = Speed, Remember = Remember };

        public static StudioTheme Load(string path)
        {
            StudioTheme theme;
            try { theme = JsonSerializer.Deserialize<StudioTheme>(File.ReadAllText(path)) ?? new(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { theme = new(); }

            theme.Colors = (theme.Colors ?? new()).Where(x => StudioThemeColors.Find(x) is not null).Distinct().ToList();
            theme.Brightness ??= new();
            theme.Speed = double.IsFinite(theme.Speed) ? Math.Clamp(theme.Speed, 0, MaxSpeed) : 1;
            return theme;
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = $"{path}.{Environment.ProcessId}.tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
        }
    }

    public sealed class StudioPanels
    {
        public int Width, Height;
        public float Scale = 1;
        public bool Floating;
        public List<Rectangle> Panels = new(), Bars = new(), Open = new(), Toolbars = new();
    }

    public sealed class StudioThemeFrames
    {
        public int Width { get; }
        public int Height { get; }
        public bool Animated => _rows.Length > 1 && _speed > 0;

        private readonly double _speed;
        private readonly int[] _rowOf;
        private readonly int[][][] _rows;
        private readonly int[][] _mixed;
        private readonly int[] _from, _to, _mix;

        public StudioThemeFrames(StudioPanels panels, StudioTheme theme)
        {
            Width = Math.Max(1, panels.Width); Height = Math.Max(1, panels.Height); _speed = theme.Speed;
            var colors = theme.Colors.Select(StudioThemeColors.Find).Where(x => x is not null).Select(x => x!).ToList();
            var buffer = new int[Width * Height];
            _rowOf = new int[Height];
            var sources = new List<int>();
            _rows = new int[colors.Count][][];
            for (int c = 0; c < colors.Count; c++)
            {
                if (c > 0) Array.Clear(buffer);
                Paint(buffer, panels, colors[c], theme.BrightnessOf(colors[c].Id));
                if (c == 0) FindRows(buffer, sources);
                _rows[c] = sources.Select(y => buffer.AsSpan(y * Width, Width).ToArray()).ToArray();
            }
            _mixed = colors.Count > 1 ? sources.Select(_ => new int[Width]).ToArray() : colors.Count == 1 ? _rows[0] : new[] { new int[Width] };
            _from = new int[Width]; _to = new int[Width]; _mix = new int[Width];
        }

        private void FindRows(int[] buffer, List<int> sources)
        {
            var seen = new Dictionary<int, List<int>>();
            for (int y = 0; y < Height; y++)
            {
                var row = buffer.AsSpan(y * Width, Width);
                var hash = new HashCode(); hash.AddBytes(System.Runtime.InteropServices.MemoryMarshal.AsBytes(row)); int key = hash.ToHashCode();
                if (!seen.TryGetValue(key, out var same)) seen[key] = same = new();
                int found = -1;
                foreach (int i in same) if (row.SequenceEqual(buffer.AsSpan(sources[i] * Width, Width))) { found = i; break; }
                if (found < 0) { found = sources.Count; sources.Add(y); same.Add(found); }
                _rowOf[y] = found;
            }
        }

        public void Compose(double seconds, int left, int span)
        {
            int n = _rows.Length; if (n < 2) return;
            double shift = seconds * _speed / 12;
            for (int x = 0; x < Width; x++)
            {
                double p = (left + x) / (double)Math.Max(1, span) - shift; p = (p - Math.Floor(p)) * n;
                int i = Math.Min(n - 1, (int)p); double f = p - i;
                _from[x] = i; _to[x] = (i + 1) % n; _mix[x] = (int)(f * f * (3 - 2 * f) * 256);
            }
            for (int r = 0; r < _mixed.Length; r++)
            {
                var o = _mixed[r];
                for (int x = 0; x < o.Length; x++)
                {
                    uint a = (uint)_rows[_from[x]][r][x], b = (uint)_rows[_to[x]][r][x];
                    if (a == b) { o[x] = (int)a; continue; }
                    uint w = (uint)_mix[x], v = 256 - w;
                    uint rb = (((a & 0xFF00FF) * v + (b & 0xFF00FF) * w) >> 8) & 0xFF00FF;
                    uint ag = (((a >> 8) & 0xFF00FF) * v + ((b >> 8) & 0xFF00FF) * w) & 0xFF00FF00;
                    o[x] = (int)(rb | ag);
                }
            }
        }

        public int[] Row(int y) => _mixed[_rowOf[y]];


        private static void Paint(int[] px, StudioPanels l, StudioThemeColor color, double brightness)
        {
            int W = Math.Max(1, l.Width), H = Math.Max(1, l.Height);

            (int A, int R, int G, int B) Shade(int a, int r, int g, int b, bool dark = false)
            {
                var (h, s, v) = StudioThemeColors.ToHsv(r, g, b);
                var c = StudioThemeColors.FromHsv(h + color.Hue - StudioThemeColors.RedHue, Math.Min(1, s * color.Saturation), Math.Min(1, v * (dark ? 1 : color.Value * brightness)));
                return ((int)Math.Min(255, a * (dark ? 1 : color.Opacity)), c.R, c.G, c.B);
            }
            static int Pre((int A, int R, int G, int B) c) => c.A << 24 | (c.R * c.A + 127) / 255 << 16 | (c.G * c.A + 127) / 255 << 8 | (c.B * c.A + 127) / 255;

            void Fill(Rectangle r, (int A, int R, int G, int B) top, (int A, int R, int G, int B) bottom)
            {
                int x0 = Math.Max(0, r.Left), x1 = Math.Min(W, r.Right); if (x1 <= x0) return;
                for (int y = Math.Max(0, r.Top); y < Math.Min(H, r.Bottom); y++)
                {
                    double t = (y - r.Top + 1.0) / (r.Height + 2);
                    int M(int a, int b) => (int)Math.Round(a + (b - a) * t);
                    Array.Fill(px, Pre((M(top.A, bottom.A), M(top.R, bottom.R), M(top.G, bottom.G), M(top.B, bottom.B))), y * W + x0, x1 - x0);
                }
            }
            void Over(int x, int y, (int A, int R, int G, int B) c)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                uint d = (uint)px[y * W + x], s = (uint)Pre(c); int k = 255 - c.A;
                uint Ch(int sh) => Math.Min(255, (s >> sh & 255) + ((d >> sh & 255) * (uint)k + 127) / 255) << sh;
                px[y * W + x] = (int)(Ch(24) | Ch(16) | Ch(8) | Ch(0));
            }
            void Line(int xa, int ya, int xb, int yb, (int A, int R, int G, int B) c)
            { for (int y = ya; y <= yb; y++) for (int x = xa; x <= xb; x++) Over(x, y, c); }

            int edge = Math.Max(2, (int)Math.Round(2 * l.Scale));
            void Bevel(Rectangle r, bool raised)
            {
                int n = raised ? edge : 1;
                for (int i = 0; i < n; i++)
                {
                    var q = Rectangle.Inflate(r, -i, -i); if (q.Width < 4 || q.Height < 4) return;
                    var light = Shade((raised ? 112 : 48) / (i + 1), 255, 112, 106); var dark = Shade((raised ? 190 : 150) / (i + 1), 10, 0, 1, true);
                    var (tl, br) = raised ? (light, dark) : (dark, light);
                    Line(q.X, q.Y, q.Right - 1, q.Y, tl); Line(q.X, q.Y + 1, q.X, q.Bottom - 1, tl);
                    Line(q.X + 1, q.Bottom - 1, q.Right - 1, q.Bottom - 1, br); Line(q.Right - 1, q.Y + 1, q.Right - 1, q.Bottom - 2, br);
                }
            }

            var basic = Shade(84, 52, 0, 5); var tint = Shade(60, 78, 2, 8);
            var barTop = Shade(72, 112, 14, 20); var barEnd = Shade(70, 54, 0, 5);
            var headTop = Shade(104, 138, 24, 30); var headEnd = Shade(84, 62, 0, 6);
            int head = (int)Math.Round(24 * l.Scale);

            if (l.Open.Count > 0) Fill(new Rectangle(0, 0, W, H), basic, basic);
            foreach (var r in l.Bars) Fill(r, barTop, barEnd);
            foreach (var r in l.Panels) { Fill(r, tint, tint); Fill(new Rectangle(r.X, r.Y, r.Width, Math.Min(head, r.Height)), headTop, headEnd); }
            foreach (var r in l.Open) Fill(r, default, default);
            foreach (var r in l.Toolbars) Fill(r, barTop, barEnd);
            foreach (var r in l.Bars) Bevel(r, true);
            foreach (var r in l.Panels)
            {
                Bevel(r, true);
                Bevel(Rectangle.FromLTRB(r.X + edge, Math.Min(r.Y + head, r.Bottom), r.Right - edge, r.Bottom - edge), false);
            }
        }
    }
}
