using System;
using System.Windows.Media;
using System.Windows.Threading;

namespace Wpf.Ui.Jelly;

public static class JellyTheme
{
    public static readonly Color Standard = Color.FromRgb(236, 34, 32);
    private static DispatcherTimer? _wait;

    public static Color Main { get; private set; } = Standard;
    public static double Solid { get; private set; } = 1;
    internal static int Version { get; private set; }

    public static event Action? Settled;
    public static bool Resting => JellyClock.Resting;

    public static void Set(Color color)
    {
        double solid = Math.Clamp(color.A / 255.0, .3, 1); color.A = 255;
        if (color == Main && Math.Abs(solid - Solid) < .002) return;
        Main = color; Solid = solid; Version++;
        JellyClock.Repaint();
        if (_wait is null) { _wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) }; _wait.Tick += (_, _) => { _wait.Stop(); Settled?.Invoke(); JellyClock.Repaint(true); }; }
        _wait.Stop(); _wait.Start();
    }

    public static Color Shade(byte r, byte g, byte b, byte a = 255)
    {
        if (Main == Standard) return Color.FromArgb(a, r, g, b);
        double k = r / 236.0, white = Math.Max(0, (Math.Min(g, b) - 34 * Math.Min(1, k)) / 221);
        byte One(byte c) { double v = c * Math.Min(1, k); return (byte)Math.Clamp(v + (255 - v) * white, 0, 255); }
        return Color.FromArgb(a, One(Main.R), One(Main.G), One(Main.B));
    }

    public static double Contrast(Color a, Color b)
    {
        static double Lin(byte c) { double v = c / 255.0; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
        static double Lum(Color c) => .2126 * Lin(c.R) + .7152 * Lin(c.G) + .0722 * Lin(c.B);
        double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05);
    }

    public static Color TextOn(Color c) => Contrast(Colors.White, c) >= 2.6 ? Colors.White : Color.FromRgb((byte)(c.R * .16), (byte)(c.G * .16), (byte)(c.B * .16));
}
