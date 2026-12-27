using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Wpf.Ui.Jelly;

internal sealed class JellySurface : FrameworkElement, IJelly
{
    // turn these down if its too wobly
    private const double Shape = 230, Body = 105, Link = 2200, Loose = 4.2, Most = 20;

    private sealed class Look
    {
        public readonly Brush Calm, Warm, Pressed, Edge, Glow;
        public Look(Color c)
        {
            var light = Color.FromRgb(255, 190, 160);
            if (c.R < c.G + 60 || c.R < c.B + 60) light = Colors.White;
            Brush Fill(double k, double glow) => Down(Stop(0, Mix(c, Colors.Black, .07 - k)), Stop(.35, Mix(c, Colors.Black, -k)), Stop(.7, Mix(c, light, .08 + k)), Stop(1, Mix(c, light, glow)));
            Calm = Fill(0, .42); Warm = Fill(.10, .55); Pressed = Fill(-.18, .30);
            var dark = Mix(c, Colors.Black, .45); Edge = Tint(58, dark.R, dark.G, dark.B); var g = Mix(c, light, .6); Glow = Down((0, g.R, g.G, g.B, 0), (.72, g.R, g.G, g.B, 0), (1, g.R, g.G, g.B, 150));
        }
        private static (double, byte, byte, byte, byte) Stop(double at, Color c) => (at, c.R, c.G, c.B, (byte)(240 * JellyTheme.Solid));
        private static Color Mix(Color a, Color b, double k)
        {
            if (k < 0) { b = Colors.White; k = -k; }
            byte One(byte x, byte y) => (byte)(x + (y - x) * k); return Color.FromRgb(One(a.R, b.R), One(a.G, b.G), One(a.B, b.B));
        }
    }

    private static readonly System.Collections.Generic.Dictionary<Color, Look> Looks = new();
    private static readonly System.Collections.Generic.Dictionary<(Brush, int), Pen> Pens = new();
    private static Brush Shade = null!, BubbleFill = null!, BubbleRim = null!;
    private static readonly Brush Wet1 = Tint(80, 255, 230, 226), Wet2 = Tint(225, 255, 255, 255), Soft1 = Tint(40, 255, 230, 226), Soft2 = Tint(150, 255, 240, 238), BubbleDot = Tint(235, 255, 255, 255);

    internal static int Busy;

    private static int _version = -1;
    private static void Renew()
    {
        if (_version == JellyTheme.Version) return;
        _version = JellyTheme.Version; Looks.Clear(); Pens.Clear();
        Shade = Of(40, 0, 8, 44); BubbleFill = Of(255, 120, 100, 60); BubbleRim = Of(255, 180, 160, 150);
    }
    internal static Brush Of(byte r, byte g, byte b, byte a = 255) { var x = new SolidColorBrush(JellyTheme.Shade(r, g, b, a)); x.Freeze(); return x; }

    internal void Dress() => (_owner as Controls.JellyBorder)?.Dress();

    private static Pen Keep(Brush b, double size)
    {
        var key = (b, (int)Math.Round(size * 4)); if (!Pens.TryGetValue(key, out var pen)) Pens[key] = pen = Ink(b, key.Item2 / 4.0); return pen;
    }

    private readonly Border _owner;
    private Point[] _rest = Array.Empty<Point>();
    private Vector[] _off = Array.Empty<Vector>(), _speed = Array.Empty<Vector>();
    private Vector _mean, _pull;
    private Point _mouse, _from;
    private bool _hover, _down, _entered, _seen = true;
    private long _nextLook;
    private static int _count;
    private readonly int _turn = _count++;

    internal bool Seen => _seen;
    internal bool Stale;
    internal double NextNear;
    internal JellySurface[] Near = Array.Empty<JellySurface>();

    public Window? Window { get; private set; }
    public bool Awake { get; private set; }
    public bool Bumped { get; private set; }
    public double W => ActualWidth;
    public double H => ActualHeight;

    public JellySurface(Border owner)
    {
        _owner = owner; IsHitTestVisible = false;
        Loaded += (_, _) => { Window = Window.GetWindow(this); Build(); Enter(); JellyClock.Add(this); };
        Unloaded += (_, _) => { JellyClock.Remove(this); Window = null; };
        SizeChanged += (_, _) => { Build(); JellyClock.Wake(); };
    }

    internal static Pen Ink(Brush b, double size)
    {
        var pen = new Pen(b, size) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; pen.Freeze(); return pen;
    }

    internal static Brush Down(params (double At, byte R, byte G, byte B, byte A)[] stops)
    {
        var b = new LinearGradientBrush(new GradientStopCollection(stops.Select(x => new GradientStop(Color.FromArgb(x.A, x.R, x.G, x.B), x.At))), 90); b.Freeze(); return b;
    }

    private double Limit => Math.Min(Most, Math.Max(4, Math.Min(W, H) * .34));

    private void Build()
    {
        if (W < 6 || H < 6) { _rest = Array.Empty<Point>(); InvalidateVisual(); return; }
        double r = Math.Min(Math.Max(_owner.CornerRadius.TopLeft, 6) * 1.35, Math.Min(W, H) / 2), w = W - 2 * r, h = H - 2 * r, arc = Math.PI * r / 2, all = 2 * w + 2 * h + 4 * arc;
        int count = Math.Clamp((int)(all / 9), 24, 110); var rest = new Point[count];
        for (int i = 0; i < count; i++)
        {
            double at = all * i / count;
            Point Corner(double x, double y, double a) => new(x + Math.Cos(a) * r, y + Math.Sin(a) * r);
            if (at < w) rest[i] = new Point(r + at, 0);
            else if ((at -= w) < arc) rest[i] = Corner(W - r, r, -Math.PI / 2 + at / r);
            else if ((at -= arc) < h) rest[i] = new Point(W, r + at);
            else if ((at -= h) < arc) rest[i] = Corner(W - r, H - r, at / r);
            else if ((at -= arc) < w) rest[i] = new Point(W - r - at, H);
            else if ((at -= w) < arc) rest[i] = Corner(r, H - r, Math.PI / 2 + at / r);
            else if ((at -= arc) < h) rest[i] = new Point(0, H - r - at);
            else rest[i] = Corner(r, r, Math.PI + (at - h) / r);
        }
        if (_off.Length != count) { _off = new Vector[count]; _speed = new Vector[count]; }
        _rest = rest; InvalidateVisual();
    }

    private void Enter()
    {
        if (_entered) return;
        _entered = true; double late = Window is null || !Window.IsAncestorOf(this) ? 0 : TransformToAncestor(Window).Transform(new Point()).Y;
        for (int i = 0; i < _speed.Length; i++) _speed[i] += new Vector(0, -120 - late * .3 + Math.Sin(_rest[i].X * .02) * 60) * Limit / Most;
    }

    #region mouse
    public void Enter(Point p) { _hover = true; _mouse = p; Poke(p, new Vector(0, p.Y < H / 2 ? 130 : -130), 60); }

    public void Leave() { _hover = false; if (_down) Release(); InvalidateVisual(); JellyClock.Wake(); }

    public void Move(Point p)
    {
        var d = p - _mouse; _mouse = p;
        if (_down) { _pull = p - _from; JellyClock.Wake(); }
        else Poke(p, d * 5, 55);
    }

    public void Press(Point p) { _down = true; _from = _mouse = p; _pull = default; Poke(p, new Vector(0, 140), 90); InvalidateVisual(); }

    public void Release()
    {
        if (!_down) return;
        _down = false; Poke(_from, new Vector(0, -330), 120); InvalidateVisual();
    }

    internal void Push(Vector force)
    {
        double k = Limit / Most;
        for (int i = 0; i < _rest.Length; i++) _speed[i] += force * k * (.5 + .5 * Math.Sign((_rest[i].X - W / 2) * force.X + (_rest[i].Y - H / 2) * force.Y) * .6);
        JellyClock.Wake();
    }

    private void Poke(Point p, Vector force, double wide)
    {
        double k = Limit / Most;
        for (int i = 0; i < _rest.Length; i++) _speed[i] += force * k * Math.Exp(-(_rest[i] - p).LengthSquared / (wide * wide));
        JellyClock.Wake();
    }
    #endregion

    private Vector Want(int i)
    {
        if (!_down) return default;
        var p = _rest[i]; double k = Limit / Most, near = Math.Exp(-(p - _from).LengthSquared / 9000);
        double side = Math.Clamp((p.X - W / 2) / Math.Max(30, W / 2), -1, 1);
        var pull = _pull * .4; if (pull.Length > 16) pull *= 16 / pull.Length;
        return (new Vector(side * 7, (p.Y < H / 2 ? 15 : 2) * near + (p.Y < H / 2 ? 2 : 0)) + pull * (.35 + .65 * near)) * k;
    }

    public bool Step(double dt, Vector push)
    {
        bool awake = Move(dt, push);
        if (CacheMode is null && W * H > 0) CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX);
        return awake;
    }

    private bool Move(double dt, Vector push)
    {
        int n = _rest.Length; Bumped = false;
        if (n == 0 || !IsVisible) return Awake = false;
        bool still = !Awake && !_down && push.LengthSquared < 1 && Still();
        if (Environment.TickCount64 > _nextLook) { _nextLook = Environment.TickCount64 + 150; _seen = InView(); if (_seen && Stale) { Stale = false; InvalidateVisual(); } }
        if (still) return false;
        if (!_seen) { Array.Clear(_off); Array.Clear(_speed); return Awake = false; }
        const int steps = 4; double t = dt / steps, most = Limit, energy = 0;
        if (push.Length > 900) push *= 900 / push.Length;
        for (int i = 0; i < n; i++) _speed[i] += push * (most / Most) * (.35 + .25 * Math.Sin(_rest[i].X * .013 + _rest[i].Y * .03));

        for (int s = 0; s < steps; s++)
        {
            var mean = new Vector(); foreach (var o in _off) mean += o; mean /= n;
            for (int i = 0; i < n; i++)
            {
                var want = Want(i); var near = (_off[(i + 1) % n] + _off[(i + n - 1) % n]) / 2;
                var pull = (want - (_off[i] - mean)) * Shape - mean * Body + (near - _off[i]) * Link;
                _speed[i] += (pull - _speed[i] * Loose) * t;
            }
            for (int i = 0; i < n; i++)
            {
                _off[i] += _speed[i] * t;
                if (_off[i].Length > most) { _off[i] *= most / _off[i].Length; _speed[i] *= .8; }
            }
            _mean = mean;
        }
        for (int i = 0; i < n; i++) energy = Math.Max(energy, _speed[i].Length * .05 + (_down ? 0 : _off[i].Length));
        bool awake = energy > .3;
        if (!awake && !_down) for (int i = 0; i < n; i++) { _off[i] = default; _speed[i] = default; }
        Awake = awake; bool wait = awake && Busy > 6 && !_hover && !_down && (JellyClock.Ticks + _turn) % 2 == 0;
        if (!wait) { InvalidateVisual(); (_owner as Controls.JellyBorder)?.Follow(); }
        return Awake = awake;
    }

    private bool Still()
    {
        for (int i = 0; i < _speed.Length; i++) if (_speed[i].X != 0 || _speed[i].Y != 0 || _off[i].X != 0 || _off[i].Y != 0) return false;
        return true;
    }

    internal bool Close(JellySurface other)
    {
        if (_rest.Length == 0 || other._rest.Length == 0 || !other.IsVisible || !IsVisible || Window is null) return false;
        if (_owner.IsAncestorOf(other) || other._owner.IsAncestorOf(this)) return false;
        var to = TransformToVisual(other).Transform(new Point()); var room = new Rect(to.X, to.Y, W, H); room.Inflate(Most, Most);
        return room.IntersectsWith(new Rect(0, 0, other.W, other.H));
    }

    private bool InView()
    {
        for (DependencyObject? p = VisualTreeHelper.GetParent(this); p is not null; p = VisualTreeHelper.GetParent(p))
            if (p is ScrollViewer s) return TransformToAncestor(s).TransformBounds(new Rect(0, 0, W, H)).IntersectsWith(new Rect(-10, -30, s.ActualWidth + 20, s.ActualHeight + 60));
        return true;
    }

    public bool Bump(JellySurface other)
    {
        if (_rest.Length == 0 || other._rest.Length == 0 || !other.IsVisible || !IsVisible || Window is null) return false;
        var to = TransformToVisual(other).Transform(new Point());
        if (new Rect(to.X, to.Y, W, H).IntersectsWith(new Rect(0, 0, other.W, other.H))) return false;
        bool hit = false;
        for (int i = 0; i < _rest.Length; i++)
        {
            var p = _rest[i] + _off[i] + new Vector(to.X, to.Y) - other._mean;
            double left = p.X, right = other.W - p.X, up = p.Y, low = other.H - p.Y, least = Math.Min(Math.Min(left, right), Math.Min(up, low));
            if (least <= 0) continue;
            var way = least == up ? new Vector(0, 1) : least == low ? new Vector(0, -1) : least == left ? new Vector(1, 0) : new Vector(-1, 0);
            _speed[i] -= way * least * 22; other.Shove(p, way * Math.Min(8, least) * 9); hit = true;
        }
        return hit;
    }

    private void Shove(Point p, Vector force)
    {
        for (int i = 0; i < _rest.Length; i++) _speed[i] += force * Math.Exp(-(_rest[i] - p).LengthSquared / 1600);
        Bumped = true;
    }

    public Matrix Carry()
    {
        if (_rest.Length == 0) return Matrix.Identity;
        Vector a = default, b = default; double top = 0, low = 0; int na = 0, nb = 0, nt = 0, nl = 0;
        for (int i = 0; i < _rest.Length; i++)
        {
            if (_rest[i].X < W / 2) { a += _off[i]; na++; } else { b += _off[i]; nb++; }
            if (_rest[i].Y < H / 2) { top += _off[i].Y; nt++; } else { low += _off[i].Y; nl++; }
        }
        a /= Math.Max(1, na); b /= Math.Max(1, nb); top /= Math.Max(1, nt); low /= Math.Max(1, nl);
        var m = Matrix.Identity; m.ScaleAt(1 + (b.X - a.X) / Math.Max(60, W), Math.Clamp(1 + (low - top) / Math.Max(30, H), .7, 1.3), W / 2, H / 2);
        m.RotateAt(Math.Atan2(b.Y - a.Y, W * .6) * 57.3, W / 2, H / 2); m.Translate((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        return m;
    }

    private double Shown()
    {
        double a = _owner.Background is SolidColorBrush b ? b.Color.A / 255.0 * b.Opacity : _owner.Background is null ? 0 : 1;
        return (a < .004 ? _hover ? .8 : 0 : 1) * (_owner.IsEnabled ? 1 : .5);
    }

    private StreamGeometry Outline(double inside = 0, double ring = 0)
    {
        var g = new StreamGeometry();
        using (var c = g.Open()) { Around(c, inside); if (ring > 0) Around(c, ring); }
        g.Freeze(); return g;
    }

    private static Point[] _q = new Point[128];

    private void Around(StreamGeometryContext c, double inside)
    {
        int all = _rest.Length, n = 0; bool many = Awake && Busy > 6; double x = Math.Min(inside, W / 2), y = Math.Min(inside, H / 2);
        for (int i = 0; i < all; i++)
        {
            Point at = _rest[i], next = _rest[(i + 1) % all], last = _rest[(i + all - 1) % all];
            if (many && i % 2 == 1 && ((last.X == at.X && at.X == next.X) || (last.Y == at.Y && at.Y == next.Y))) continue;
            if (inside > 0)
            {
                var along = next - last; if (along.Length > 0) along.Normalize();
                at += new Vector(-along.Y, along.X) * inside; at = new Point(Math.Clamp(at.X, x, W - x), Math.Clamp(at.Y, y, H - y));
            }
            _q[n++] = at + _off[i];
        }
        c.BeginFigure(_q[0], true, true);
        for (int i = 0; i < n; i++)
        {
            Point a = _q[(i + n - 1) % n], b = _q[i], d = _q[(i + 1) % n], e = _q[(i + 2) % n];
            c.BezierTo(b + (d - a) / 6, d - (e - b) / 6, d, true, true);
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        double shown = Shown(); if (_rest.Length == 0 || shown == 0) return;
        Renew(); var border = (Controls.JellyBorder)_owner; var color = border.JellyColor; if (!Looks.TryGetValue(color, out var look)) Looks[color] = look = new Look(color);
        double puff = Math.Clamp(Math.Min(W, H) * .17, 2, 9); var shape = Outline(); int layers = Awake && Busy > 6 ? 2 : 4;
        if (Awake) dc.DrawRectangle(Brushes.Transparent, null, new Rect(-Most - 6, -Most - 6, W + 2 * Most + 12, H + 2 * Most + 12));
        if (shown < 1) dc.PushOpacity(shown);
        for (int i = 2; i > 0; i--) { dc.PushTransform(new TranslateTransform(0, i * puff * .5)); dc.DrawGeometry(Shade, null, shape); dc.Pop(); }
        dc.DrawGeometry(_down && border.Clickable ? look.Pressed : _hover && border.Clickable ? look.Warm : look.Calm, null, shape);

        for (int i = 1; i <= layers; i++) dc.DrawGeometry(look.Edge, null, Outline(0, puff * .75 * i / layers));
        for (int i = 1; i <= layers / 2; i++) { double half = puff * 2 * i / (layers / 2); dc.DrawGeometry(Shine(look, i - 1, puff * .45 - half), null, Outline(0, puff * .45 + half)); }

        if (H >= 10) { Streak(dc, puff, border.Clickable); if (H >= 46) Bubbles(dc); }
        if (shown < 1) dc.Pop();
    }

    private readonly Brush?[] _shine = new Brush?[2];
    private readonly (Look?, double, double)[] _shineFor = new (Look?, double, double)[2];

    private Brush Shine(Look look, int i, double top)
    {
        if (_shine[i] is { } old && _shineFor[i] == (look, H, top)) return old;
        var b = new LinearGradientBrush(((LinearGradientBrush)look.Glow).GradientStops, new Point(0, top), new Point(0, H - top)) { MappingMode = BrushMappingMode.Absolute }; b.Freeze();
        _shineFor[i] = (look, H, top); return _shine[i] = b;
    }

    private void Streak(DrawingContext dc, double puff, bool strong)
    {
        int n = _rest.Length; double side = Math.Min(H * .30, 20), deep = puff * .95 + 1.5; var line = new System.Collections.Generic.List<Point>();
        for (int i = 0; i < n; i++)
        {
            int k = (i + n * 3 / 4) % n;
            if (_rest[k].Y > H * .32 || _rest[k].X > W - side * .4) continue;
            var along = _rest[(k + 1) % n] + _off[(k + 1) % n] - (_rest[(k + n - 1) % n] + _off[(k + n - 1) % n]); if (along.X <= 0) continue;
            along.Normalize(); line.Add(_rest[k] + _off[k] + new Vector(-along.Y, along.X) * deep);
        }
        if (line.Count < 3) return;
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(line[0], false, false);
            for (int i = 1; i < line.Count - 1; i++) c.QuadraticBezierTo(line[i], line[i] + (line[i + 1] - line[i]) / 2, true, true);
        }
        g.Freeze(); double wide = Math.Clamp(H * .075, 1.2, 4);
        dc.DrawGeometry(null, Keep(strong ? Wet1 : Soft1, wide * 1.8), g); dc.DrawGeometry(null, Keep(strong ? Wet2 : Soft2, wide * .75), g);
    }

    private void Bubbles(DrawingContext dc)
    {
        foreach (var (x, y, r) in new[] { (W - 13.0, .70, 2.6), (W - 23, .84, 1.7), (W - 60, .86, 1.9) }) Bubble(dc, new Point(x, y * H) + _mean, r, 1);
    }

    internal static void Bubble(DrawingContext dc, Point at, double r, double strong)
    {
        Renew(); dc.PushOpacity(strong); dc.DrawEllipse(BubbleFill, Keep(BubbleRim, Math.Max(.8, r * .3)), at, r, r);
        dc.DrawEllipse(BubbleDot, null, at - new Vector(r * .35, r * .35), r * .32, r * .32); dc.Pop();
    }

    internal static Brush Tint(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
}
