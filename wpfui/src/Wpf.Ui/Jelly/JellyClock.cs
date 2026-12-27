using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Wpf.Ui.Jelly;

internal interface IJelly
{
    Window? Window { get; }
    bool Step(double dt, Vector push);
}

internal static class JellyClock
{
    private sealed class Seen { public Point At; public Vector Speed, Kick; }

    private static readonly List<IJelly> All = new();
    private static readonly Dictionary<Window, Seen> Windows = new();
    private static readonly Stopwatch Watch = Stopwatch.StartNew();
    private static double _last;
    private static bool _on;

    public static long Ticks { get; private set; }
    public static bool Resting => !_on;

    // windows only wakes up every 15 ms without this, looks choppy
    [System.Runtime.InteropServices.DllImport("winmm.dll")] private static extern uint timeBeginPeriod(uint ms);
    [System.Runtime.InteropServices.DllImport("winmm.dll")] private static extern uint timeEndPeriod(uint ms);

    public static void Add(IJelly jelly)
    {
        if (!All.Contains(jelly)) All.Add(jelly);
        if (jelly.Window is { } w && !Windows.ContainsKey(w))
        {
            Windows[w] = new Seen { At = new Point(w.Left, w.Top) };
            w.LocationChanged += OnWindow;
        }
        Wake();
    }

    public static void Remove(IJelly jelly)
    {
        All.Remove(jelly);
        foreach (var w in Windows.Keys.Where(w => All.All(x => x.Window != w)).ToList()) { w.LocationChanged -= OnWindow; Windows.Remove(w); }
        if (All.Count == 0) Stop();
    }

    public static void Kick(Window window, Vector speed)
    {
        if (!Windows.TryGetValue(window, out var seen)) return;
        seen.Kick += speed; Wake();
    }

    private static bool _paint, _text;

    public static void Repaint(bool text = false)
    {
        _text |= text;
        if (_paint) return;
        _paint = true;
        Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, new Action(PaintAll));
    }

    private static void PaintAll()
    {
        bool text = _text; _paint = _text = false;
        foreach (var jelly in All.ToArray())
        {
            if (jelly is JellySurface s && text) s.Dress();
            if (jelly is JellySurface { Seen: false } far) far.Stale = true;
            else (jelly as UIElement)?.InvalidateVisual();
        }
    }

    private static void OnWindow(object? sender, EventArgs e) => Wake();

    public static void Wake()
    {
        if (_on || All.Count == 0) return;
        _last = Watch.Elapsed.TotalSeconds; _on = true; CompositionTarget.Rendering += OnFrame; timeBeginPeriod(1);
    }

    private static void Stop()
    {
        if (!_on) return;
        CompositionTarget.Rendering -= OnFrame; _on = false; timeEndPeriod(1);
    }

    private static void OnFrame(object? sender, EventArgs e)
    {
        double now = Watch.Elapsed.TotalSeconds, dt = now - _last;
        if (dt < .0075) return;
        _last = now; dt = Math.Min(.04, dt); Ticks++;

        bool awake = false; var push = new Dictionary<Window, Vector>(); var kick = new Dictionary<Window, Vector>();
        foreach (var (w, seen) in Windows)
        {
            var at = new Point(w.Left, w.Top); var speed = (at - seen.At) / dt;
            if (double.IsNaN(speed.X) || speed.Length > 9000) speed = default;
            speed = seen.Speed + (speed - seen.Speed) * .5;
            push[w] = seen.Speed - speed; kick[w] = seen.Kick; seen.Kick = default;
            awake |= speed.Length > 3; seen.At = at; seen.Speed = speed.Length > 3 ? speed : default;
        }
        foreach (var jelly in All.ToArray())
        {
            var p = jelly.Window is { } w && push.TryGetValue(w, out var a) ? jelly is JellySurface ? a : a + kick[w] : default;
            awake |= jelly.Step(dt, p);
        }

        JellySurface.Busy = All.Count(x => x is JellySurface { Awake: true });
        foreach (var a in All.OfType<JellySurface>().Where(x => x.Awake || x.Bumped).ToList())
        {
            if (now > a.NextNear) { a.NextNear = now + .15; a.Near = All.OfType<JellySurface>().Where(b => a != b && a.Window == b.Window && a.Close(b)).ToArray(); }
            foreach (var b in a.Near) awake |= a.Bump(b);
        }
        if (!awake) Stop();
    }
}
