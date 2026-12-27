// Draws a click-through colored beveled layer over Roblox Studio's panels. It never touches Studio itself.
// The colors come from theme.json next to the exe, which Roblob writes. Changes show up right away.
// StudioRedLayer.exe [--pid N] [--shot out.png] [--seconds N] [--process NAME] [--theme FILE]
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using Bloxstrap.Utility;

static class Program
{
    static string Arg(string[] a, string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        int pid = int.Parse(Arg(args, "--pid") ?? "0");
        Native.ProcessName = Arg(args, "--process") ?? Native.ProcessName;
        string themeFile = Arg(args, "--theme") ?? Path.Combine(AppContext.BaseDirectory, "theme.json");
        var themeTime = File.GetLastWriteTimeUtc(themeFile); Overlay.Theme = StudioTheme.Load(themeFile);
        string shot = Arg(args, "--shot");
        if (shot != null)
        {
            var h = Native.StudioWindows(pid).FirstOrDefault();
            if (h == IntPtr.Zero) { Environment.ExitCode = 2; return; }
            using var bmp = Native.Capture(h);
            var frames = new StudioThemeFrames(Layout.Read(h).Shape, Overlay.Theme); frames.Compose(0, 0, frames.Width);
            using var canvas = new Canvas(frames.Width, frames.Height); canvas.Draw(frames); using var layer = canvas.Copy();
            using (var g = Graphics.FromImage(bmp)) { Native.GetWindowRect(h, out var o); var c = Native.Inside(h); g.DrawImageUnscaled(layer, c.L - o.L, c.T - o.T); }
            bmp.Save(shot, ImageFormat.Png);
            return;
        }
        string watch = Arg(args, "--watch");   // only records what happens, for finding flicker
        if (watch != null)
        {
            var h = Native.StudioWindows(pid).FirstOrDefault(); var sw = Stopwatch.StartNew(); string last = null; var lines = new List<string>();
            while (sw.Elapsed.TotalSeconds < 35)
            {
                var l = Layout.Read(h); var a = Native.GetWindow(h, 3); var n = new StringBuilder(60); Native.GetWindowText(a, n, 60);
                string now = $"above={(n.ToString() == "Studio red layer" ? "LAYER" : "other")} open={l.Open.Count} bars={l.Bars.Count} panels={l.Panels.Count} tools={l.Toolbars.Count} key={l.Key.GetHashCode():x}";
                if (now != last) { lines.Add($"{sw.ElapsedMilliseconds} {now}"); last = now; }
                Thread.Sleep(3);
            }
            File.WriteAllLines(watch, lines); return;
        }
        using var once = new Mutex(true, "StudioRedLayer" + (Native.ProcessName == "RobloxStudioBeta" ? "" : Native.ProcessName), out bool first);
        if (!first) return;
        double seconds = double.Parse(Arg(args, "--seconds") ?? "0");
        var live = new Dictionary<IntPtr, Overlay>();
        var started = Stopwatch.StartNew(); var empty = Stopwatch.StartNew();
        List<IntPtr> found = null; var scan = Stopwatch.StartNew();
        var timer = new System.Windows.Forms.Timer { Interval = 100 };
        void Quit() { foreach (var o in live.Values) o.Dispose(); live.Clear(); Application.Exit(); }
        void Tick()
        {
            var now = File.GetLastWriteTimeUtc(themeFile);
            if (now != themeTime) { themeTime = now; Overlay.Theme = StudioTheme.Load(themeFile); foreach (var o in live.Values) o.Repaint(); }
            if (Overlay.Theme.Colors.Count == 0) { Quit(); return; }
            // looking for Studio is the slow part, so only do it every 2 seconds
            if (found == null || scan.ElapsedMilliseconds > 2000 || found.Any(h => !Native.IsWindow(h)))
            { found = Native.StudioWindows(pid); if (found.Count > 0 || Native.StudioRunning(pid)) empty.Restart(); scan.Restart(); }
            // panels that were dragged out are windows of their own
            var floats = Native.FloatingPanels(found);
            foreach (var h in found) if (!live.ContainsKey(h)) live[h] = new Overlay(h, false);
            foreach (var h in floats) if (!live.ContainsKey(h)) live[h] = new Overlay(h, true);
            foreach (var h in live.Keys.Where(h => !found.Contains(h) && !floats.Contains(h)).ToList()) { live[h].Dispose(); live.Remove(h); }
            bool moving = false;
            foreach (var o in live.Values) moving |= o.Follow();
            timer.Interval = moving ? 15 : 100;
            // close by itself once Studio is gone. A Studio that is still loading or on its start page counts as open
            if (empty.Elapsed.TotalSeconds > 10 || (seconds > 0 && started.Elapsed.TotalSeconds > seconds))
                Quit();
        }
        timer.Tick += (_, _) => Tick();
        // Windows tells us the moment a Studio window moves, appears or goes away, so the layer sticks to it while it is dragged
        Native.EventProc onEvent = (_, e, h, obj, child, _, _) =>
        {
            if (obj != 0 || child != 0) return;
            // Studio just came to the front: put the layer back on top right away
            if (e == 3) { foreach (var o in live.Values) o.Follow(); return; }
            if (e == 0x800B) { if (live.TryGetValue(h, out var o)) o.Move(); }
            else if (live.ContainsKey(h) || Native.IsFloatingPanel(h, found)) Tick();
        };
        var hooked = new Dictionary<int, IntPtr[]>();
        timer.Tick += (_, _) =>
        {
            foreach (var h in found) { Native.GetWindowThreadProcessId(h, out int p); if (!hooked.ContainsKey(p)) hooked[p] = new[] { Native.SetWinEventHook(3, 3, IntPtr.Zero, onEvent, p, 0, 0), Native.SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, onEvent, p, 0, 0), Native.SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, onEvent, p, 0, 0) }; }
        };
        // the moving gradient: 20 steps a second while Studio is in front, 8 otherwise, none when it is minimized
        var moving2 = new System.Windows.Forms.Timer { Interval = 50 };
        moving2.Tick += (_, _) =>
        {
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out int front);
            moving2.Interval = !live.Values.Any(o => o.Animated) ? 250 : hooked.ContainsKey(front) || args.Contains("--front") ? 50 : 125;
            foreach (var o in live.Values) o.Animate();
        };
        timer.Start(); moving2.Start();
        Application.Run();
        foreach (var k in hooked.Values.SelectMany(x => x)) Native.UnhookWinEvent(k);
        GC.KeepAlive(onEvent);
    }
}

/// Where Studio's panels are, in pixels from the window's top left corner.
sealed class Layout
{
    public Size Size; public float Scale; public List<Rectangle> Panels = new(), Bars = new(), Open = new(), Toolbars = new();
    public string Key => $"{Size}|{Scale}|{string.Join(",", Panels.Concat(Bars))}|{string.Join(",", Open.Concat(Toolbars))}";
    public StudioPanels Shape => new() { Width = Size.Width, Height = Size.Height, Scale = Scale, Panels = Panels, Bars = Bars, Open = Open, Toolbars = Toolbars };

    public static Layout Read(IntPtr main, bool floating = false)
    {
        var m = Native.Inside(main);
        var o = new Layout { Size = new Size(m.R - m.L, m.B - m.T), Scale = Native.GetDpiForWindow(main) / 96f };
        float s = o.Scale; int W = o.Size.Width, H = o.Size.Height;
        var rects = new Dictionary<IntPtr, Rectangle>();
        Native.EnumChildWindows(main, (h, _) =>
        {
            if (Native.IsWindowVisible(h) && Native.GetWindowRect(h, out var r))
                rects[h] = Rectangle.FromLTRB(r.L - m.L, r.T - m.T, r.R - m.L, r.B - m.T);
            return true;
        }, IntPtr.Zero);
        foreach (var (h, c) in rects)
        {
            if (!rects.TryGetValue(Native.GetAncestor(h, 1), out var p)) p = new Rectangle(0, 0, W, H);
            int dx = c.X - p.X, dy = c.Y - p.Y;
            // a docked panel: 1px frame and a title strip above the content
            if (dx == 1 && Math.Abs(dy - 24 * s) <= 3 && Math.Abs(p.Width - 2 - c.Width) <= 2 && !o.Panels.Contains(p)) o.Panels.Add(p);
            // some panels (Output) draw their own content: recognised by a child one pixel taller than its frame
            else if (dx == 0 && dy == 0 && c.Width == p.Width && c.Height == p.Height + 1 && (c.Width < W || floating) && !o.Panels.Contains(p)) o.Panels.Add(p);
            else if (c.X == 0 && c.Width == W && c.Y <= 40 * s && c.Height < 150 * s && !o.Bars.Contains(c)) o.Bars.Add(c);
            else if (c.X == 0 && c.Width == W && c.Bottom >= H - 2 && c.Height <= 45 * s && !o.Bars.Contains(c)) o.Bars.Add(c);
        }
        if (floating) o.Bars.Clear();
        // the document area (3D view or script) is a stack of same-size windows that holds no panels, with a tab strip on top
        var docs = floating ? new List<Rectangle>() : rects.Where(k => rects.TryGetValue(Native.GetAncestor(k.Key, 1), out var q) && q == k.Value).Select(k => k.Value).Distinct()
            .Where(d => d.Height > 150 * s && d.Width > 200 * s && !o.Panels.Concat(o.Bars).Any(x => x.IntersectsWith(d))).ToList();
        int strip = (int)Math.Round(26 * s);
        foreach (var d in docs.Where(d => !docs.Any(x => x != d && x.Contains(d)))) o.Open.Add(Rectangle.FromLTRB(d.X, d.Y + strip, d.Right, d.Bottom));
        foreach (var r in rects.Values)
            if (r.Height <= 48 * s && r.Height > 20 * s && o.Open.Any(d => Math.Abs(r.Y - d.Y) <= 4 && r.Width >= d.Width - 8 && r.Width <= d.Width) && !o.Toolbars.Contains(r)) o.Toolbars.Add(r);
        o.Panels = o.Panels.Select(p => Rectangle.Intersect(p, new Rectangle(0, 0, W, H))).GroupBy(p => (p.X, p.Y, p.Width, p.Height / 4)).Select(x => x.First()).ToList();
        // outermost bars only
        o.Bars = o.Bars.Where(b => !o.Bars.Any(x => x != b && x.Contains(b) && x.Height > b.Height)).OrderBy(b => b.Y).ToList();
        return o;
    }
}

/// A picture Windows can show directly. Kept between frames so moving the gradient only copies pixels.
sealed class Canvas : IDisposable
{
    public readonly int Width, Height; public readonly IntPtr Dc; readonly IntPtr bitmap, old, bits;
    public Canvas(int w, int h) { Width = w; Height = h; (Dc, bitmap, old, bits) = Native.CreateCanvas(w, h); }
    public void Draw(StudioThemeFrames f) { for (int y = 0; y < Height; y++) Marshal.Copy(f.Row(y), 0, bits + y * Width * 4, Width); }
    public Bitmap Copy() { using var b = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppPArgb, bits); return new Bitmap(b); }
    public void Dispose() => Native.FreeCanvas(Dc, bitmap, old);
}

sealed class Overlay : NativeWindow, IDisposable
{
    readonly IntPtr studio; readonly bool floating; Canvas canvas; StudioThemeFrames frames; public static StudioTheme Theme; Layout drawn, waiting; readonly Stopwatch waited = new(); Point at; bool shown;
    public Overlay(IntPtr h, bool isFloating)
    {
        studio = h; floating = isFloating;
        // layered + click-through + never activates + not in Alt-Tab.
        // Not owned by Studio's window: that would make both programs share one mouse and keyboard queue, and Studio feels slow
        CreateHandle(new CreateParams { Caption = "Studio red layer", Style = unchecked((int)0x80000000), ExStyle = 0x80000 | 0x20 | 0x8000000 | 0x80 });
    }
    /// Only the position, so it is quick enough to run for every step of a drag.
    public void Move()
    {
        if (!shown || Native.IsIconic(studio)) return;
        var r = Native.Inside(studio); var p = new Point(r.L, r.T);
        if (p == at) return;
        Native.SetWindowPos(Handle, IntPtr.Zero, p.X, p.Y, 0, 0, 0x10 | 0x1 | 0x4 | 0x4000); at = p;
    }
    public bool Follow()
    {
        if (Native.IsIconic(studio)) { if (shown) { Native.ShowWindow(Handle, 0); shown = false; } return false; }
        var r = Native.Inside(studio); var p = new Point(r.L, r.T);
        var l = Layout.Read(studio, floating); bool busy = p != at, draw = drawn == null || l.Size != drawn.Size;
        if (!draw && l.Key != drawn.Key)
        {
            // Studio rebuilds panels in steps: wait until the new arrangement holds still, so half-built ones never show
            if (waiting?.Key != l.Key) { waiting = l; waited.Restart(); }
            draw = waited.ElapsedMilliseconds >= (l.Open.Count == 0 && drawn.Open.Count > 0 ? 600 : 45); busy = true;
        }
        else if (!draw) waiting = null;
        if (draw) { frames = new StudioThemeFrames(l.Shape, Theme); at = p; Show(); Native.CutOut(Handle, l); drawn = l; waiting = null; busy = true; }
        // directly above Studio, so its menus, dialogs and floating windows stay on top of the layer
        var above = Native.GetWindow(studio, 3);
        if (above != Handle || p != at || !shown)
        {
            if (above != IntPtr.Zero && (Native.GetWindowLong(above, -20) & 8) != 0) above = IntPtr.Zero;
            // no activation, keep size, show, don't wait for Studio if it is busy
            uint f = 0x10 | 0x1 | 0x40 | 0x4000 | (above == Handle ? 0x4u : 0u);
            Native.SetWindowPos(Handle, above == Handle ? IntPtr.Zero : above, p.X, p.Y, 0, 0, f); at = p; shown = true;
        }
        return busy;
    }
    public bool Animated => shown && frames != null && frames.Animated;
    public void Animate() { if (Animated && !Native.IsIconic(studio)) Show(); }
    public void Repaint() => drawn = null;
    void Show()
    {
        if (canvas == null || canvas.Width != frames.Width || canvas.Height != frames.Height) { canvas?.Dispose(); canvas = new Canvas(frames.Width, frames.Height); }
        // the clock and the screen position are shared, so dragged-out panels match the main window
        frames.Compose(Environment.TickCount64 / 1000.0, at.X, Screen.PrimaryScreen.Bounds.Width);
        canvas.Draw(frames); Native.Push(Handle, canvas, at);
    }
    public void Dispose() { DestroyHandle(); canvas?.Dispose(); canvas = null; }
}

static class Native
{
    public static string ProcessName = "RobloxStudioBeta";
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    public struct RECT { public int L, T, R, B; }
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Point p, ref Size s, IntPtr src, ref Point sp, int key, ref BLEND b, int f);

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point p);
    public static RECT Inside(IntPtr h)
    {
        GetClientRect(h, out var r); var p = Point.Empty; ClientToScreen(h, ref p);
        return new RECT { L = p.X, T = p.Y, R = p.X + r.R, B = p.Y + r.B };
    }
    public static bool StudioRunning(int pid)
    {
        var all = Process.GetProcessesByName(ProcessName);
        try { return all.Any(p => pid == 0 || p.Id == pid); } finally { foreach (var p in all) p.Dispose(); }
    }
    public static List<IntPtr> StudioWindows(int pid)
    {
        var ids = Process.GetProcessesByName(ProcessName).Select(p => { using (p) return p.Id; }).Where(i => pid == 0 || i == pid).ToHashSet();
        var o = new List<IntPtr>(); if (ids.Count == 0) return o;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out int p);
            if (!ids.Contains(p) || !IsWindowVisible(h)) return true;
            var c = new StringBuilder(80); GetClassName(h, c, 80); var t = new StringBuilder(300); GetWindowText(h, t, 300);
            if (c.ToString().StartsWith("Qt") && t.ToString().EndsWith("- Roblox Studio")) o.Add(h);
            return true;
        }, IntPtr.Zero);
        return o;
    }
    public delegate void EventProc(IntPtr hook, uint e, IntPtr h, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, EventProc p, int pid, int thread, uint f);
    [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr k);
    /// A panel dragged out of Studio: a tool window with a title, owned by Studio's main window. Menus, tooltips and dialogs are not.
    public static bool IsFloatingPanel(IntPtr h, List<IntPtr> studios)
    {
        if (studios == null || !studios.Contains(GetWindow(h, 4)) || !IsWindowVisible(h) || (GetWindowLong(h, -16) & 0xC00000) != 0xC00000) return false;
        var c = new StringBuilder(80); GetClassName(h, c, 80); var s = c.ToString();
        return s.StartsWith("Qt") && s.Contains("QWindowTool") && !s.Contains("ToolTip");
    }
    public static List<IntPtr> FloatingPanels(List<IntPtr> studios)
    {
        var o = new List<IntPtr>(); if (studios.Count == 0) return o;
        EnumWindows((h, _) => { if (IsFloatingPanel(h, studios)) o.Add(h); return true; }, IntPtr.Zero);
        return o;
    }
    public static Bitmap Capture(IntPtr h)
    {
        GetWindowRect(h, out var r); var b = new Bitmap(r.R - r.L, r.B - r.T, PixelFormat.Format32bppRgb);
        using var g = Graphics.FromImage(b); var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); return b;
    }
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr d, IntPtr a, IntPtr b, int mode);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    /// Leaves a real hole over the 3D view or script. Even a fully see-through layer there makes Windows blend every frame Studio draws.
    public static void CutOut(IntPtr h, Layout l)
    {
        var all = CreateRectRgn(0, 0, l.Size.Width, l.Size.Height);
        void Add(Rectangle r, int mode) { var x = CreateRectRgn(r.Left, r.Top, r.Right, r.Bottom); CombineRgn(all, all, x, mode); DeleteObject(x); }
        foreach (var r in l.Open) Add(r, 4);
        foreach (var r in l.Toolbars) Add(r, 2);
        SetWindowRgn(h, all, false);   // Windows owns the region from here on
    }
    [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important, Colors; }
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref INFO i, uint usage, out IntPtr bits, IntPtr section, uint offset);
    public static (IntPtr, IntPtr, IntPtr, IntPtr) CreateCanvas(int w, int h)
    {
        var i = new INFO { Size = 40, Width = w, Height = -h, Planes = 1, Bits = 32 };
        IntPtr dc = CreateCompatibleDC(IntPtr.Zero), b = CreateDIBSection(dc, ref i, 0, out var bits, IntPtr.Zero, 0);
        if (b == IntPtr.Zero) { DeleteDC(dc); throw new OutOfMemoryException("Could not create the layer's picture"); }
        return (dc, b, SelectObject(dc, b), bits);
    }
    public static void FreeCanvas(IntPtr dc, IntPtr bitmap, IntPtr old) { SelectObject(dc, old); DeleteObject(bitmap); DeleteDC(dc); }
    public static void Push(IntPtr h, Canvas c, Point at)
    {
        var size = new Size(c.Width, c.Height); var zero = Point.Empty; var bl = new BLEND { Alpha = 255, Format = 1 };
        UpdateLayeredWindow(h, IntPtr.Zero, ref at, ref size, c.Dc, ref zero, 0, ref bl, 2);
    }
}
