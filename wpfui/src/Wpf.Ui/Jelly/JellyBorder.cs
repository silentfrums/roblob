using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Wpf.Ui.Jelly;

namespace Wpf.Ui.Controls;

public class JellyBorder : Border
{
    private static readonly (string Name, byte Alpha)[] TextColors = { ("TextFillColorPrimary", 255), ("TextFillColorSecondary", 232), ("TextFillColorTertiary", 210), ("TextOnAccentFillColorPrimary", 255) };

    public static readonly DependencyProperty PaintProperty = DependencyProperty.Register(nameof(Paint), typeof(Color?), typeof(JellyBorder), new PropertyMetadata(null, (d, _) => ((JellyBorder)d)._jelly?.InvalidateVisual()));
    public Color? Paint { get => (Color?)GetValue(PaintProperty); set => SetValue(PaintProperty, value); }

    public bool OwnColor { get; set; }

    private static readonly System.Collections.Generic.Dictionary<Color, ResourceDictionary> Words = new();
    private ResourceDictionary? _words;
    private Color _wordColor;
    private readonly JellySurface _jelly;
    private readonly MatrixTransform _carry = new();

    public JellyBorder()
    {
        _jelly = new JellySurface(this);
        AddVisualChild(_jelly);
        IsEnabledChanged += (_, _) => _jelly.InvalidateVisual();
        Loaded += (_, _) =>
        {
            if (Plain) return;
            if (Child is not null) Child.RenderTransform = _carry;
            if (TemplatedParent is ButtonBase) SetValue(TextElement.FontWeightProperty, FontWeights.Bold);
            Dress();
        };
    }

    private static bool Plain => SystemParameters.HighContrast;

    internal bool Clickable => TemplatedParent is ButtonBase or ComboBox or Thumb or NavigationItem;

    internal Color JellyColor
    {
        get
        {
            if (Paint is { } own) return own;
            if (OwnColor && Background is SolidColorBrush b) return b.Color;
            if (OwnColor && Background is GradientBrush g && g.GradientStops.Count > 0) return g.GradientStops[0].Color;
            return TemplatedParent switch
            {
                ToggleSwitch or CheckBox => ((System.Windows.Controls.Primitives.ToggleButton)TemplatedParent).IsChecked == true ? Hot : Well,
                System.Windows.Controls.Primitives.ToggleButton { IsChecked: true } or Button { Appearance: Common.ControlAppearance.Primary } or Thumb or ProgressBar => Hot,
                Snackbar { Appearance: Common.ControlAppearance.Success } => Color.FromRgb(30, 152, 72),
                TextBoxBase or ComboBox or System.Windows.Controls.PasswordBox => Well,
                ButtonBase or NavigationItem or Snackbar => Red,
                _ => Deep
            };
        }
    }

    private static Color Red => JellyTheme.Main;
    private static Color Hot => JellyTheme.Shade(255, 92, 74);
    private static Color Deep => JellyTheme.Shade(200, 20, 28);
    private static Color Well => JellyTheme.Shade(104, 6, 18);

    internal void Dress()
    {
        if (Plain || TemplatedParent is not FrameworkElement owner || owner is CheckBox or ToggleSwitch or Thumb) return;
        var text = JellyTheme.TextOn(JellyColor);
        if (_words is not null && _wordColor == text && owner.Resources.MergedDictionaries.Contains(_words)) return;
        if (_words is not null) owner.Resources.MergedDictionaries.Remove(_words);
        if (!Words.TryGetValue(text, out var words))
        {
            words = new ResourceDictionary();
            foreach (var (name, alpha) in TextColors) { var c = Color.FromArgb(alpha, text.R, text.G, text.B); var brush = new SolidColorBrush(c); brush.Freeze(); words[name] = c; words[name + "Brush"] = brush; }
            Words[text] = words;
        }
        _words = words; _wordColor = text; owner.Resources.MergedDictionaries.Add(words);
    }

    public void Push(Vector force) => _jelly.Push(force);

    internal void Follow()
    {
        Matrix m = _jelly.Carry(), old = _carry.Matrix; var end = new Point(ActualWidth, ActualHeight);
        if (_jelly.Awake && (m.Transform(default(Point)) - old.Transform(default(Point))).Length < .12 && (m.Transform(end) - old.Transform(end)).Length < .12) return;
        _carry.Matrix = m;
    }

    protected override int VisualChildrenCount => _jelly is null ? base.VisualChildrenCount : base.VisualChildrenCount + 1;
    protected override Visual GetVisualChild(int index) => _jelly is null ? base.GetVisualChild(index) : index == 0 ? _jelly : base.GetVisualChild(index - 1);

    protected override Size MeasureOverride(Size constraint)
    {
        _jelly.Measure(constraint);
        return base.MeasureOverride(constraint);
    }

    protected override Size ArrangeOverride(Size size)
    {
        var result = base.ArrangeOverride(size);
        _jelly.Visibility = Plain ? Visibility.Collapsed : Visibility.Visible;
        _jelly.Arrange(new Rect(size));
        return result;
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Plain) base.OnRender(dc);
        else dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == BackgroundProperty) _jelly?.InvalidateVisual();
    }

    protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); _jelly.Enter(e.GetPosition(this)); }
    protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); _jelly.Leave(); }
    protected override void OnPreviewMouseMove(MouseEventArgs e) { base.OnPreviewMouseMove(e); _jelly.Move(e.GetPosition(this)); }
    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnPreviewMouseLeftButtonDown(e); _jelly.Press(e.GetPosition(this)); }
    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnPreviewMouseLeftButtonUp(e); _jelly.Release(); }
}
