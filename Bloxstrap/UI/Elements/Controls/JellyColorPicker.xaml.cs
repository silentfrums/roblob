using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

using Wpf.Ui.Jelly;

namespace Bloxstrap.UI.Elements.Controls
{
    public partial class JellyColorPicker : UserControl
    {
        private const int MostSaved = 7;
        private JellyColor _color = new(0, .86, .93, 1);
        private string _format = "Hex";
        private bool _open;
        private Point _grab;
        private bool _dragged;

        private readonly Border TriggerDot = new() { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), BorderBrush = Brushes.White, BorderThickness = new Thickness(2) };
        private readonly TextBlock TriggerText = new() { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly Wpf.Ui.Controls.Button Trigger = new() { Width = 200, Padding = new Thickness(8, 6, 8, 6) };

        private static List<string> Colors => App.Settings.Prop.JellySwatches;

        public JellyColorPicker()
        {
            InitializeComponent();
            Trigger.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { TriggerDot, TriggerText } };
            Trigger.Click += OnToggle; AutomationProperties.SetName(Trigger, "Jelly color"); Row.InnerContent = Trigger;
            _color = JellyColor.Read(App.Settings.Prop.JellyColor) ?? _color;

            AreaPad.Moved += (x, y) => Change(_color with { S = x, V = 1 - y });
            HuePad.Moved += (x, _) => Change(_color with { H = Math.Min(359.9, x * 360) });
            SolidPad.Moved += (x, _) => Change(_color with { A = .3 + x * .7 });

            var rainbow = new LinearGradientBrush { EndPoint = new Point(1, 0) };
            for (int i = 0; i <= 6; i++) rainbow.GradientStops.Add(new GradientStop(new JellyColor(i * 60 % 360, 1, 1, 1).ToColor(), i / 6.0));
            HuePad.Paint(rainbow);

            FormatButton.Content = _format; Show(); ShowSaved();
        }

        private void Change(JellyColor color)
        {
            _color = color; App.Settings.Prop.JellyColor = color.ToHex();
            JellyTheme.Set(color.ToColor()); Show(); MarkSaved();
        }

        private void Show()
        {
            var solid = _color with { A = 1 }; var pure = new JellyColor(_color.H, 1, 1, 1).ToColor(); var now = solid.ToColor();
            AreaPad.Paint(new SolidColorBrush(pure), new LinearGradientBrush(System.Windows.Media.Colors.White, Color.FromArgb(0, 255, 255, 255), 0), new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), System.Windows.Media.Colors.Black, 90));
            SolidPad.Paint(Checks, new LinearGradientBrush(Color.FromArgb(70, now.R, now.G, now.B), now, 0));
            AreaPad.Set(_color.S, 1 - _color.V, now); HuePad.Set(_color.H / 360, .5, pure); SolidPad.Set(Math.Clamp((_color.A - .3) / .7, 0, 1), .5, now);
            SolidText.Text = $"{Math.Round(_color.A * 100)}%"; TriggerDot.Background = new SolidColorBrush(now); TriggerText.Text = _color.ToHex();
            Input.Text = _color.Write(_format);

            var text = JellyTheme.TextOn(now); double ratio = JellyTheme.Contrast(text, now);
            Note.Text = $"Words on it: {(ratio >= 4.5 ? "easy to read" : ratio >= 3 ? "fine to read" : "a bit hard to read")} ({ratio.ToString("0.0", CultureInfo.InvariantCulture)} : 1)";
        }

        private static readonly Brush Checks = new DrawingBrush(new GeometryDrawing(Brushes.Gray, null, Geometry.Parse("M0,0 H1 V2 H2 V1 H0 Z"))) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 11, 11), ViewportUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 2, 2), ViewboxUnits = BrushMappingMode.Absolute };

        internal void OnToggle(object sender, RoutedEventArgs e)
        {
            _open = !_open; Fold.Visibility = Visibility.Visible;
            Panel.Measure(new Size(ActualWidth, double.PositiveInfinity)); double full = Panel.DesiredSize.Height;
            var grow = new DoubleAnimation(_open ? full : 0, TimeSpan.FromMilliseconds(_open ? 420 : 200)) { EasingFunction = _open ? new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut } : new CubicEase() };
            grow.Completed += (_, _) => { if (!_open) Fold.Visibility = Visibility.Collapsed; };
            Fold.BeginAnimation(HeightProperty, grow); Fold.BeginAnimation(OpacityProperty, new DoubleAnimation(_open ? 1 : 0, TimeSpan.FromMilliseconds(180)));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _open) { OnToggle(this, e); Trigger.Focus(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        #region text
        private void OnFormat(object sender, RoutedEventArgs e)
        {
            _format = JellyColor.Formats[(Array.IndexOf(JellyColor.Formats, _format) + 1) % JellyColor.Formats.Length];
            FormatButton.Content = _format; Input.Text = _color.Write(_format);
            Input.BeginAnimation(OpacityProperty, new DoubleAnimation(.2, 1, TimeSpan.FromMilliseconds(220)));
        }

        private bool Submit()
        {
            if (Input.Text == _color.Write(_format)) return true;
            if (JellyColor.Read(Input.Text, _color.H) is not { } color) return false;
            Change(color with { A = Math.Max(.3, color.A) }); return true;
        }

        private void OnInputKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Input.Text = _color.Write(_format); e.Handled = true; }
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (Submit()) Input.SelectAll(); else Note.Text = "That is not a color. Try something like #2F6BFF.";
        }

        private void OnInputLeave(object sender, KeyboardFocusChangedEventArgs e) { if (!Submit()) Show(); }
        #endregion

        private void OnDropper(object sender, RoutedEventArgs e)
        {
            var picker = new ScreenPicker(); picker.ShowDialog();
            if (picker.Picked is { } c) Change(JellyColor.FromRgb(c.R / 255.0, c.G / 255.0, c.B / 255.0, _color.A, _color.H));
        }

        #region saved colors
        private void OnSave(object sender, RoutedEventArgs e)
        {
            string hex = _color.ToHex(); Colors.Remove(hex); Colors.Insert(0, hex);
            if (Colors.Count > MostSaved) Colors.RemoveRange(MostSaved, Colors.Count - MostSaved);
            ShowSaved(); ((Button)Saved.Children[0]).Focus();
        }

        private void ShowSaved()
        {
            Saved.Children.Clear();
            foreach (string hex in Colors)
            {
                if (JellyColor.Read(hex) is not { } color) continue;
                var solid = (color with { A = 1 }).ToColor();
                var blob = new Button { Style = (Style)Resources["Blob"], Tag = hex, Background = new SolidColorBrush(solid), ToolTip = $"{hex}\nDrag to move, right click to remove" };
                AutomationProperties.SetName(blob, $"Saved color {hex}");
                blob.Click += (_, _) => { if (!_dragged && JellyColor.Read(hex, _color.H) is { } c) Change(c with { A = Math.Max(.3, c.A) }); };
                blob.MouseRightButtonUp += (_, e) => { Remove(hex); e.Handled = true; };
                blob.PreviewMouseLeftButtonDown += (_, e) => { _grab = e.GetPosition(Saved); _dragged = false; };
                blob.PreviewMouseMove += (_, e) => Drag(blob, e);
                blob.PreviewKeyDown += (_, e) => OnBlobKey(hex, e);
                Saved.Children.Add(blob);
            }
            MarkSaved();
        }

        private void MarkSaved()
        {
            string hex = _color.ToHex();
            foreach (Button blob in Saved.Children) blob.BorderBrush = (string)blob.Tag == hex ? Brushes.White : Brushes.Transparent;
        }

        private void Remove(string hex) { Colors.Remove(hex); ShowSaved(); }

        private void Drag(Button blob, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(Saved); if (Math.Abs(p.X - _grab.X) < 8 && !_dragged) return;
            _dragged = true; int from = Saved.Children.IndexOf(blob), to = Math.Clamp((int)(p.X / 42), 0, Saved.Children.Count - 1);
            if (from < 0 || from == to) return;
            var other = (Button)Saved.Children[from + Math.Sign(to - from)]; Saved.Children.Remove(other); Saved.Children.Insert(from, other);
            Colors.Clear(); Colors.AddRange(Saved.Children.Cast<Button>().Select(x => (string)x.Tag));
        }

        private void OnBlobKey(string hex, KeyEventArgs e)
        {
            int at = Colors.IndexOf(hex), step = e.SystemKey == Key.Right ? 1 : e.SystemKey == Key.Left ? -1 : 0;
            if (e.Key is Key.Delete or Key.Back) { Remove(hex); at = Math.Min(at, Colors.Count - 1); }
            else if (step != 0 && at + step >= 0 && at + step < Colors.Count) { Colors.RemoveAt(at); at += step; Colors.Insert(at, hex); ShowSaved(); }
            else return;
            e.Handled = true; if (at >= 0) ((Button)Saved.Children[at]).Focus();
        }
        #endregion
    }
}
