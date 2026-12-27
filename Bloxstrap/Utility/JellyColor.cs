using System.Windows.Media;

namespace Bloxstrap.Utility
{
    public record struct JellyColor(double H, double S, double V, double A)
    {
        public static readonly string[] Formats = { "Hex", "RGB", "HSL", "OKLCH" };

        private static double Clamp(double x) => Math.Clamp(x, 0, 1);
        private static byte Byte(double x) => (byte)Math.Round(Clamp(x) * 255);

        public (double R, double G, double B) Rgb()
        {
            var (h, s, v, _) = this;
            double F(double n) { double k = (n + h / 60) % 6; return v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); }
            return (F(5), F(3), F(1));
        }

        public Color ToColor() { var (r, g, b) = Rgb(); return Color.FromArgb(Byte(A), Byte(r), Byte(g), Byte(b)); }

        public static JellyColor FromRgb(double r, double g, double b, double a = 1, double hue = 0)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min, h = hue;
            if (d > 1e-6)
            {
                h = max == r ? 60 * ((g - b) / d % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
                if (h < 0) h += 360;
            }
            return new(h, max == 0 ? 0 : d / max, max, a);
        }

        public string ToHex() { var c = ToColor(); return $"#{c.R:X2}{c.G:X2}{c.B:X2}" + (c.A < 255 ? $"{c.A:X2}" : ""); }

        public string Write(string format)
        {
            var (r, g, b) = Rgb(); string alpha = A < .999 ? $" / {Math.Round(A * 100)}%" : ""; FormattableString text;
            switch (format)
            {
                case "RGB": text = $"rgb({Byte(r)} {Byte(g)} {Byte(b)}{alpha})"; break;
                case "HSL":
                    double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min, s = d < 1e-6 ? 0 : d / (1 - Math.Abs(2 * l - 1));
                    text = $"hsl({Math.Round(H) % 360} {Math.Round(s * 100)}% {Math.Round(l * 100)}%{alpha})"; break;
                case "OKLCH":
                    var (L, C, h) = ToOklch(r, g, b, H);
                    text = $"oklch({Math.Round(L * 100, 1)}% {Math.Round(C, 3)} {Math.Round(h, 1) % 360}{alpha})"; break;
                default: return ToHex();
            }
            return text.ToString(CultureInfo.InvariantCulture);
        }

        private static double Lin(double c) => c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
        private static double Gam(double c) => c <= .0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - .055;

        private static (double L, double C, double H) ToOklch(double r, double g, double b, double hue)
        {
            r = Lin(r); g = Lin(g); b = Lin(b);
            double l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
            double A = 1.9779984951 * l - 2.428592205 * m + .4505937099 * s, B = .0259040371 * l + .7827717662 * m - .808675766 * s, C = Math.Sqrt(A * A + B * B), h = Math.Atan2(B, A) * 180 / Math.PI;
            return (.2104542553 * l + .793617785 * m - .0040720468 * s, C, C < .0005 ? hue : h < 0 ? h + 360 : h);
        }

        private static JellyColor FromOklch(double L, double C, double h, double a, double hue)
        {
            double A = C * Math.Cos(h * Math.PI / 180), B = C * Math.Sin(h * Math.PI / 180);
            double l = Math.Pow(L + .3963377774 * A + .2158037573 * B, 3), m = Math.Pow(L - .1055613458 * A - .0638541728 * B, 3), s = Math.Pow(L - .0894841775 * A - 1.291485548 * B, 3);
            return FromRgb(Clamp(Gam(4.0767416621 * l - 3.3077115913 * m + .2309699292 * s)), Clamp(Gam(-1.2684380046 * l + 2.6097574011 * m - .3413193965 * s)), Clamp(Gam(-.0041960863 * l - .7034186147 * m + 1.707614701 * s)), a, hue);
        }

        private static JellyColor FromHsl(double h, double s, double l, double a)
        {
            double c = s * Math.Min(l, 1 - l);
            double F(double n) { double k = (n + h / 30) % 12; return l - c * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)); }
            return FromRgb(F(0), F(8), F(4), a, h) with { H = h };
        }

        private const string N = @"([\d.]+)", End = @"(?:\s*[/,]\s*([\d.]+%?))?\s*\)$";

        public static JellyColor? Read(string? input, double hue = 0)
        {
            string text = (input ?? "").Trim().ToLowerInvariant();
            static bool Num(string s, out double x) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out x);
            static double Alpha(Group g) => !g.Success || !Num(g.Value.TrimEnd('%'), out double a) ? 1 : Clamp(g.Value.EndsWith('%') ? a / 100 : a);

            var hex = Regex.Match(text, "^#?([0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$");
            if (hex.Success)
            {
                string d = hex.Groups[1].Value; if (d.Length <= 4) d = string.Concat(d.Select(c => $"{c}{c}"));
                double Part(int i) => Convert.ToInt32(d.Substring(i, 2), 16) / 255.0;
                return FromRgb(Part(0), Part(2), Part(4), d.Length == 8 ? Part(6) : 1, hue);
            }

            foreach (var (kind, pattern) in new[] { ("rgb", $@"^rgba?\(\s*{N}[\s,]+{N}[\s,]+{N}{End}"), ("hsl", $@"^hsla?\(\s*{N}(?:deg)?[\s,]+{N}%?[\s,]+{N}%?{End}"), ("oklch", $@"^oklch\(\s*{N}%\s+{N}\s+{N}(?:deg)?{End}"), ("oklch1", $@"^oklch\(\s*{N}\s+{N}\s+{N}(?:deg)?{End}") })
            {
                var m = Regex.Match(text, pattern);
                if (!m.Success || !Num(m.Groups[1].Value, out double a) || !Num(m.Groups[2].Value, out double b) || !Num(m.Groups[3].Value, out double c)) continue;
                double alpha = Alpha(m.Groups[4]);
                return kind switch
                {
                    "rgb" => FromRgb(Clamp(a / 255), Clamp(b / 255), Clamp(c / 255), alpha, hue),
                    "hsl" => FromHsl(a % 360, Clamp(b / 100), Clamp(c / 100), alpha),
                    _ => FromOklch(Clamp(kind == "oklch" ? a / 100 : a), Math.Min(b, 1), c, alpha, hue)
                };
            }
            return null;
        }
    }
}
