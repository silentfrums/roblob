using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

using Wpf.Ui.Controls;

namespace Bloxstrap.UI.Elements.Controls
{
    public class JellyPad : Grid
    {
        private const double Ball = 28;
        private readonly Border[] _layers = { new(), new(), new() };
        private readonly Grid _ball = new() { Width = Ball, Height = Ball, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        private readonly JellyBorder _jelly = new() { CornerRadius = new CornerRadius(12), Background = Brushes.White, Margin = new Thickness(2.5) };
        private readonly TranslateTransform _place = new();
        private Point _want, _now; private Vector _speed; private bool _moving, _placed; private TimeSpan _last;

        public bool Area { get; set; }

        public double Step { get; set; } = .01;

        public event Action<double, double>? Moved;

        public JellyPad()
        {
            Focusable = true; Cursor = Cursors.Hand; Background = Brushes.Transparent; FocusVisualStyle = null;
            foreach (var layer in _layers) Children.Add(layer);
            Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), BorderThickness = new Thickness(1.5), IsHitTestVisible = false });
            _ball.Children.Add(new Border { CornerRadius = new CornerRadius(Ball / 2), Background = Brushes.White, Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = .5 } });
            _ball.Children.Add(_jelly); _ball.RenderTransform = _place; Children.Add(_ball);
            SizeChanged += (_, _) => { Shape(); _now = Target; Put(); };
            Unloaded += (_, _) => Stop();
            GotKeyboardFocus += (_, _) => _ball.Opacity = .85; LostKeyboardFocus += (_, _) => _ball.Opacity = 1;
        }

        public void Paint(params Brush[] brushes) { for (int i = 0; i < _layers.Length; i++) _layers[i].Background = i < brushes.Length ? brushes[i] : null; }

        public void Set(double x, double y, Color ball)
        {
            _want = new Point(x, Area ? y : .5); ball.A = 255; _jelly.Paint = ball;
            if (!_placed) { _now = Target; Put(); }
            else if ((Target - _now).Length > .05) Start();
        }

        private void Shape()
        {
            double r = Area ? 14 : ActualHeight / 2;
            foreach (var x in Children.OfType<Border>()) x.CornerRadius = new CornerRadius(r);
        }

        private Point Target => new(_want.X * Math.Max(0, ActualWidth - (Area ? 0 : Ball)) + (Area ? 0 : Ball / 2), _want.Y * ActualHeight);
        private void Put() { _placed = ActualWidth > 0; _place.X = _now.X - Ball / 2; _place.Y = _now.Y - Ball / 2; }

        private void Start() { if (_moving || !IsLoaded) { if (!IsLoaded) { _now = Target; Put(); } return; } _moving = true; _last = default; CompositionTarget.Rendering += Frame; }
        private void Stop() { if (_moving) CompositionTarget.Rendering -= Frame; _moving = false; }

        private void Frame(object? sender, EventArgs e)
        {
            var time = ((RenderingEventArgs)e).RenderingTime; double dt = _last == default ? .016 : Math.Min(.04, (time - _last).TotalSeconds); if (dt <= 0) return; _last = time;
            double root = IsMouseCaptured ? 62 : 24, loose = IsMouseCaptured ? 1 : .62; var before = _speed;
            for (int i = 0; i < 4; i++) { _speed += ((Target - _now) * root * root - _speed * 2 * loose * root) * dt / 4; _now += _speed * dt / 4; }
            Put(); _jelly.Push((before - _speed) * .12);
            if ((Target - _now).Length < .05 && _speed.Length < 2) { _now = Target; _speed = default; Put(); Stop(); }
        }

        private void Read(MouseEventArgs e)
        {
            var p = e.GetPosition(this); double x = Area ? p.X / ActualWidth : (p.X - Ball / 2) / Math.Max(1, ActualWidth - Ball);
            Moved?.Invoke(Math.Clamp(x, 0, 1), Math.Clamp(p.Y / ActualHeight, 0, 1));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { Focus(); CaptureMouse(); Read(e); _jelly.Push(new Vector(0, 160)); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Read(e); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { ReleaseMouseCapture(); _jelly.Push(new Vector(0, -220)); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            double big = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1, x = 0, y = 0;
            switch (e.Key)
            {
                case Key.Right: x = big; break;
                case Key.Left: x = -big; break;
                case Key.Up: if (Area) y = -big; else x = big; break;
                case Key.Down: if (Area) y = big; else x = -big; break;
                case Key.PageUp: x = 10; break;
                case Key.PageDown: x = -10; break;
                case Key.Home when !Area: x = -1 / Step; break;
                case Key.End when !Area: x = 1 / Step; break;
                default: return;
            }
            e.Handled = true; Moved?.Invoke(Math.Clamp(_want.X + x * Step, 0, 1), Math.Clamp(_want.Y + y * Step, 0, 1));
        }
    }
}
