using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Wpf.Ui.Jelly;

namespace Wpf.Ui.Controls;

public class JellyBackdrop : FrameworkElement, IJelly
{
    private const int Frames = 24, Cell = 96;
    private sealed class Block { public double X, Y, VX, VY, Turn, Spin, R; public int Color, Shown = -1; public readonly DrawingVisual Picture = new(); }

    public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached("On", typeof(bool), typeof(JellyBackdrop), new PropertyMetadata(false));
    public static bool GetOn(DependencyObject o) => (bool)o.GetValue(OnProperty);
    public static void SetOn(DependencyObject o, bool value) => o.SetValue(OnProperty, value);

    private static readonly Random Dice = new();
    private static ImageSource[][] Cut(double light)
    {
        BitmapSource sheet = new FormatConvertedBitmap(new BitmapImage(new Uri("pack://application:,,,/Wpf.Ui;component/Jelly/Blocks.png")), PixelFormats.Pbgra32, null, 0);
        int w = sheet.PixelWidth, h = sheet.PixelHeight; var data = new byte[w * h * 4]; sheet.CopyPixels(data, w * 4, 0);
        for (int i = 0; i < data.Length; i++) if (i % 4 != 3) data[i] = (byte)(data[i] * light);
        sheet = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, data, w * 4);
        return Enumerable.Range(0, h / Cell).Select(r => Enumerable.Range(0, Frames).Select(i => { var one = new CroppedBitmap(sheet, new Int32Rect(i * Cell, r * Cell, Cell, Cell)); one.Freeze(); return (ImageSource)one; }).ToArray()).ToArray();
    }

    private static readonly Lazy<ImageSource[][]> Pictures = new(() => Cut(1)), DarkPictures = new(() => Cut(.56));

    public static readonly DependencyProperty BrightProperty = DependencyProperty.RegisterAttached("Bright", typeof(bool), typeof(JellyBackdrop), new PropertyMetadata(false));
    public static bool GetBright(DependencyObject o) => (bool)o.GetValue(BrightProperty);
    public static void SetBright(DependencyObject o, bool value) => o.SetValue(BrightProperty, value);

    private readonly DrawingVisual _back = new(), _front = new();
    private readonly ContainerVisual _middle = new();
    private Size _drawn; private int _color = -1; private ImageSource[][]? _set;
    private readonly List<Block> _blocks = new();
    private readonly List<(double X, double Y, double R)> _bubbles = new();
    public Window? Window { get; private set; }

    public JellyBackdrop()
    {
        IsHitTestVisible = false; ClipToBounds = true;
        AddVisualChild(_back); AddVisualChild(_middle); AddVisualChild(_front);
        Loaded += (_, _) =>
        {
            Window = Window.GetWindow(this);
            if (Window is null || !GetOn(Window) || SystemParameters.HighContrast) { Visibility = Visibility.Collapsed; return; }
            Window.PreviewMouseDown += OnClick; Window.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScroll), true);
            Fill(); InvalidateVisual(); JellyClock.Add(this);
        };
        Unloaded += (_, _) =>
        {
            JellyClock.Remove(this); if (Window is null) return;
            Window.PreviewMouseDown -= OnClick; Window.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScroll)); Window = null;
        };
        SizeChanged += (_, _) => { Fill(); InvalidateVisual(); };
    }

    private void OnClick(object sender, MouseButtonEventArgs e) => Splash(e.GetPosition(this));

    private void OnScroll(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange != 0 && Window is not null) JellyClock.Kick(Window, new Vector(0, -Math.Clamp(e.VerticalChange * 3, -260, 260)));
    }

    internal void Splash(Point p)
    {
        foreach (var b in _blocks)
        {
            double x = b.X - p.X, y = b.Y - p.Y, far = Math.Max(12, Math.Sqrt(x * x + y * y)), k = 620 * Math.Exp(-far / 190);
            b.VX += x / far * k; b.VY += y / far * k; b.Spin += (x > 0 ? 1 : -1) * k * .05;
        }
        JellyClock.Wake();
    }

    private void Fill()
    {
        double w = ActualWidth, h = ActualHeight; if (w < 60 || h < 60 || Window is null) return;
        int want = (int)Math.Clamp(w * h / 14000, 7, 26);
        for (int tries = 0; _blocks.Count < want && tries < 600; tries++)
        {
            var b = new Block { R = 15 + Dice.NextDouble() * 13, Turn = Dice.Next(Frames), Spin = Dice.NextDouble() * 10 - 5, VX = Dice.Next(-60, 60), VY = Dice.Next(-60, 60), Color = _blocks.Count % 5 };
            b.X = b.R + Dice.NextDouble() * (w - 2 * b.R); b.Y = b.R + Dice.NextDouble() * (h - 2 * b.R);
            if (tries > 500 || _blocks.All(o => Math.Abs(o.X - b.X) + Math.Abs(o.Y - b.Y) > (o.R + b.R) * 1.5)) _blocks.Add(b);
        }
        while (_bubbles.Count < 16) _bubbles.Add((Dice.NextDouble(), Dice.NextDouble(), 2.5 + Dice.NextDouble() * 4.5));
        foreach (var b in _blocks) { b.X = Math.Clamp(b.X, b.R, w - b.R); b.Y = Math.Clamp(b.Y, b.R, h - b.R); }
    }

    bool IJelly.Step(double dt, Vector push)
    {
        if (!IsVisible) return false;
        double w = ActualWidth, h = ActualHeight, drag = Math.Exp(-.95 * dt), fastest = 0;
        for (int i = 0; i < _blocks.Count; i++)
        {
            var b = _blocks[i]; double light = 22 / b.R;
            b.VX += push.X * .75 * light; b.VY += push.Y * .75 * light; b.Spin += (push.X - push.Y) * .012;
            b.VX *= drag; b.VY *= drag; b.Spin *= drag;
            double fast = Math.Sqrt(b.VX * b.VX + b.VY * b.VY); if (fast > 800) { b.VX *= 800 / fast; b.VY *= 800 / fast; }
            fastest = Math.Max(fastest, Math.Max(fast, Math.Abs(b.Spin) * 6));
            b.X += b.VX * dt; b.Y += b.VY * dt; b.Turn = ((b.Turn + b.Spin * dt) % Frames + Frames) % Frames;
            if (b.X < b.R) { b.X = b.R; b.VX = Math.Abs(b.VX) * .8; b.Spin += b.VY * .03; }
            if (b.X > w - b.R) { b.X = w - b.R; b.VX = -Math.Abs(b.VX) * .8; b.Spin -= b.VY * .03; }
            if (b.Y < b.R) { b.Y = b.R; b.VY = Math.Abs(b.VY) * .8; b.Spin -= b.VX * .03; }
            if (b.Y > h - b.R) { b.Y = h - b.R; b.VY = -Math.Abs(b.VY) * .8; b.Spin += b.VX * .03; }
            for (int k = i + 1; k < _blocks.Count; k++)
            {
                var o = _blocks[k]; double x = o.X - b.X, y = o.Y - b.Y, far = Math.Sqrt(x * x + y * y), need = b.R + o.R;
                if (far >= need || far < .001) continue;
                x /= far; y /= far; double gap = (need - far) / 2; b.X -= x * gap; b.Y -= y * gap; o.X += x * gap; o.Y += y * gap;
                double into = (b.VX - o.VX) * x + (b.VY - o.VY) * y; if (into <= 0) continue;
                into *= .9; b.VX -= x * into; b.VY -= y * into; o.VX += x * into; o.VY += y * into; b.Spin += into * .03; o.Spin -= into * .03;
            }
        }
        Place();
        return fastest > 5;
    }

    protected override int VisualChildrenCount => 3;
    protected override Visual GetVisualChild(int index) => index == 0 ? _back : index == 1 ? _middle : _front;

    private void Place()
    {
        var set = _set ??= (Window is not null && GetBright(Window) ? Pictures : DarkPictures).Value;
        foreach (var b in _blocks)
        {
            int turn = (int)b.Turn % Frames;
            if (b.Shown != turn)
            {
                if (b.Shown < 0) _middle.Children.Add(b.Picture);
                b.Shown = turn; using var dc = b.Picture.RenderOpen();
                dc.DrawImage(set[b.Color][turn], new Rect(-b.R * 1.4, -b.R * 1.4, b.R * 2.8, b.R * 2.8));
            }
            b.Picture.Offset = new Vector(b.X, b.Y);
        }
    }

    protected override void OnRender(DrawingContext _)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 1 || h < 1 || Window is null) return;
        Renew(); Place();
        if (_drawn == RenderSize && _color == _version) return;
        _drawn = RenderSize; _color = _version;
        var all = new Rect(0, 0, w, h);
        using (var dc = _back.RenderOpen())
        {
            dc.DrawRectangle(_body, null, all);
            foreach (var (x, y, r) in _bubbles) JellySurface.Bubble(dc, new Point(x * w, y * h), r, .7);
        }
        _front.CacheMode ??= new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX);
        using (var dc = _front.RenderOpen()) Front(dc, w, h, all);
    }

    private static void Front(DrawingContext dc, double w, double h, Rect all)
    {
        dc.DrawRectangle(_over, null, all);

        const double e = 11, r1 = 9, r2 = 13;
        var flat = new Rect(e, e, Math.Max(1, w - 2 * e), Math.Max(1, h - 2 * e)); var slope = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(flat, r2, r2));
        dc.DrawRectangle(_glow, null, new Rect(0, Math.Max(0, h - 34), w, Math.Min(h, 34)));
        for (int i = 1; i <= 3; i++) dc.DrawRoundedRectangle(null, JellySurface.Ink(_edge, i * 4), new Rect(e - 1, e - 1, flat.Width + 2, flat.Height + 2), r2, r2);
        dc.PushClip(slope); double c = Math.Min(w, h) / 2;
        dc.DrawRectangle(_body, null, all);
        Side(dc, _lit, new(0, 0), new(w, 0), new(w - c, c), new(c, c)); Side(dc, _side, new(0, 0), new(c, c), new(c, h - c), new(0, h));
        Side(dc, _low, new(0, h), new(c, h - c), new(w - c, h - c), new(w, h)); Side(dc, _dim, new(w, 0), new(w, h), new(w - c, h - c), new(w - c, c));
        dc.Pop();
        dc.DrawRoundedRectangle(null, _outline, new Rect(.75, .75, Math.Max(1, w - 1.5), Math.Max(1, h - 1.5)), r1, r1);
        dc.DrawRoundedRectangle(null, _ridge, flat, r2, r2);
        dc.DrawLine(Soft, new Point(20, 5), new Point(w - 20, 5)); dc.DrawLine(Wet, new Point(20, 4.6), new Point(Math.Max(21, w * .62), 4.6)); dc.DrawLine(Wet, new Point(w * .62 + 10, 4.6), new Point(w * .62 + 16, 4.6));
        dc.DrawLine(Soft, new Point(5, 20), new Point(5, Math.Max(21, h * .4)));
    }

    private static void Side(DrawingContext dc, Brush brush, params Point[] p)
    {
        var g = new StreamGeometry(); using (var t = g.Open()) { t.BeginFigure(p[0], true, true); t.PolyLineTo(p.Skip(1).ToList(), false, false); }
        dc.DrawGeometry(brush, null, g);
    }

    private static readonly Pen Wet = JellySurface.Ink(JellySurface.Tint(220, 255, 255, 255), 2.4), Soft = JellySurface.Ink(JellySurface.Tint(70, 255, 240, 236), 5);
    private static int _version = -1;
    private static Brush _body = null!, _over = null!, _edge = null!, _glow = null!, _lit = null!, _side = null!, _low = null!, _dim = null!;
    private static Pen _outline = null!, _ridge = null!;

    private static void Renew()
    {
        if (_version == JellyTheme.Version) return;
        _version = JellyTheme.Version;
        (double, byte, byte, byte, byte) At(double at, byte r, byte g, byte b, byte a = 255) { var c = JellyTheme.Shade(r, g, b, a); return (at, c.R, c.G, c.B, a); }
        _body = JellySurface.Down(At(0, 136, 6, 18), At(.55, 150, 8, 20), At(1, 186, 26, 32)); _over = JellySurface.Of(160, 8, 22, 62); _edge = JellySurface.Of(70, 0, 10, 46);
        _glow = JellySurface.Down(At(0, 255, 110, 90, 0), At(1, 255, 120, 98, 90));
        _lit = JellySurface.Of(255, 120, 104, 205); _side = JellySurface.Of(255, 84, 74, 140); _low = JellySurface.Of(66, 0, 10, 190); _dim = JellySurface.Of(66, 0, 10, 135);
        _outline = JellySurface.Ink(JellySurface.Of(60, 0, 10), 1.5); _ridge = JellySurface.Ink(JellySurface.Down(At(0, 255, 190, 180, 200), At(.5, 255, 110, 96, 90), At(1, 255, 150, 126, 190)), 1.4);
    }
}
