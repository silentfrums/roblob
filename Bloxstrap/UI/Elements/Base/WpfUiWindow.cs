using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

using Windows.Win32.Foundation;
using Windows.Win32;

using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Jelly;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;

namespace Bloxstrap.UI.Elements.Base
{
    public abstract class WpfUiWindow : UiWindow
    {
        #region Drag Variables
        private bool _isManualDrag;
        private System.Drawing.Point _dragStartMousePos;
        private System.Drawing.Point _dragStartWindowPos;
        private DateTime _hitTime = DateTime.Now;
        private readonly int _dragDelay = 10;
        #endregion

        private readonly IThemeService _themeService = new ThemeService();

        private static readonly string[] _plainWindows = { "CustomDialog", "TerminalDialog", "TwentyFiveDialog", "MenuContainer" };

        private static IEnumerable<(string, Color)> JellyColors()
        {
            var text = JellyTheme.TextOn(JellyTheme.Shade(160, 12, 24)); bool white = text == Colors.White;
            Color Text(byte alpha) => Color.FromArgb(alpha, text.R, text.G, text.B);
            foreach (var (name, alpha) in new (string, byte)[] { ("Primary", 255), ("Secondary", 232), ("Tertiary", 210), ("Disabled", 130) }) yield return ("TextFillColor" + name, Text(alpha));
            foreach (var name in new[] { "Primary", "Secondary", "Tertiary" }) yield return ("AccentTextFillColor" + name, white ? Color.FromRgb(255, 224, 184) : text);
            var on = JellyTheme.TextOn(JellyTheme.Shade(255, 92, 74)); yield return ("TextOnAccentFillColorPrimary", on); yield return ("TextOnAccentFillColorSecondary", on);
            yield return ("ControlStrokeColorTertiary", Color.FromArgb(220, 255, 240, 238));
            yield return ("SystemFillColorSolidNeutralBackground", JellyTheme.Shade(150, 10, 22)); yield return ("SolidBackgroundFillColorBase", JellyTheme.Shade(104, 6, 18)); yield return ("SolidBackgroundFillColorSecondary", JellyTheme.Shade(60, 0, 10, 130));
            yield return ("SolidBackgroundFillColorTertiary", JellyTheme.Shade(104, 6, 18)); yield return ("SolidBackgroundFillColorQuarternary", JellyTheme.Shade(120, 8, 20));
        }

        static WpfUiWindow()
        {
            EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Page), LoadedEvent, new RoutedEventHandler((sender, _) =>
            {
                var page = (System.Windows.Controls.Page)sender;
                if (GetWindow(page) is WpfUiWindow window && JellyBackdrop.GetOn(window)) { Dress(page.Resources); _pages.RemoveAll(x => !x.TryGetTarget(out var p) || p == page); _pages.Add(new(page)); }
            }));
            JellyTheme.Settled += () =>
            {
                Accent.Apply(JellyTheme.Main, App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Dark ? ThemeType.Dark : ThemeType.Light);
                _applied = (App.Settings.Prop.Theme.GetFinal(), JellyTheme.Main);
                foreach (var window in Application.Current.Windows.OfType<WpfUiWindow>().Where(JellyBackdrop.GetOn)) Dress(window.Resources);
                foreach (var one in _pages) if (one.TryGetTarget(out var page)) Dress(page.Resources);
            };
        }

        private static readonly List<WeakReference<System.Windows.Controls.Page>> _pages = new();

        private static (Enums.Theme, Color)? _applied;
        private static ResourceDictionary? _dress;
        private static Color _dressColor;

        private static void Dress(ResourceDictionary resources)
        {
            if (SystemParameters.HighContrast) return;
            if (_dress is null || _dressColor != JellyTheme.Main)
            {
                _dress = new ResourceDictionary { ["JellyDress"] = true };
                _dressColor = JellyTheme.Main;

                foreach (var (name, color) in JellyColors())
                {
                    var brush = new SolidColorBrush(color);
                    brush.Freeze();
                    _dress[name] = color;
                    _dress[name + "Brush"] = brush;
                }
            }

            if (resources.MergedDictionaries.Contains(_dress))
                return;

            var old = resources.MergedDictionaries.FirstOrDefault(x => x.Contains("JellyDress"));
            if (old is not null)
                resources.MergedDictionaries.Remove(old);

            resources.MergedDictionaries.Add(_dress);
        }

        public WpfUiWindow()
        {
            JellyBackdrop.SetOn(this, !_plainWindows.Contains(GetType().Name));
            JellyTheme.Set(JellyColor.Read(App.Settings.Prop.JellyColor)?.ToColor() ?? JellyTheme.Standard);
            if (JellyBackdrop.GetOn(this)) Dress(Resources);

            ApplyTheme();
        }

        public void ApplyTheme(bool useAcrylic = true)
        {
            const int customThemeIndex = 2; // index for CustomTheme merged dictionary

            var theme = App.Settings.Prop.Theme.GetFinal();
            bool same = _applied == (theme, JellyTheme.Main);
            _applied = (theme, JellyTheme.Main);

            if (!same)
            {
                _themeService.SetTheme(theme == Enums.Theme.Dark ? ThemeType.Dark : ThemeType.Light);
                Accent.Apply(JellyTheme.Main, theme == Enums.Theme.Dark ? ThemeType.Dark : ThemeType.Light);
            }

            this.Resources["MainWindowBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));

            //if (App.Settings.Prop.UseAcrylicBackground && useAcrylic)
            //{
            //    this.WindowStyle = WindowStyle.None;

            //    if (!AllowsTransparency)
            //        this.AllowsTransparency = true;

            //    this.ExtendsContentIntoTitleBar = true;
            //    this.WindowBackdropType = BackgroundType.Acrylic;

            //    byte opacity = App.Settings.Prop.AcrylicBackgroundOpacity;

            //    if (App.Settings.Prop.Theme.GetFinal() == Enums.Theme.Light)
            //        this.Resources["MainWindowBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(opacity, 250, 250, 250));
            //    else
            //        this.Resources["MainWindowBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(opacity, 32, 32, 32));
            //}
            //else
            //{
            //    this.ExtendsContentIntoTitleBar = true;
            //    this.WindowBackdropType = BackgroundType.Mica;

            //    this.Resources["MainWindowBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            //}

            // there doesn't seem to be a way to query the name for merged dictionaries
            if (!same)
                Application.Current.Resources.MergedDictionaries[customThemeIndex] = new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/Style/{Enum.GetName(theme)}.xaml") };

#if QA_BUILD
            this.BorderBrush = System.Windows.Media.Brushes.Red;
            this.BorderThickness = new Thickness(4);
#endif
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            if (App.Settings.Prop.WPFSoftwareRender || App.LaunchSettings.NoGPUFlag.Active)
            {
                if (PresentationSource.FromVisual(this) is HwndSource hwndSource)
                    hwndSource.CompositionTarget.RenderMode = RenderMode.SoftwareOnly;
            }

            base.OnSourceInitialized(e);
        }

        #region Acrylic Drag Logic
        // basically, the default acrylic implementation is horrible as it causes a crap ton of lag (on windows 10) when the window is moved
        // the reason afaik is due to the window being redrawn every single time it moves, which is a no no
        // so, we're going to do the window moving ourselves.
        // the drag delay is controlled by the _dragDelay variable (wow). any variable between 5 and 15 should work good.
        // 5 should not cause that much lag but i'm going to keep it at that for now
        protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            // skip if acrylic is not on
            if (!App.Settings.Prop.UseAcrylicBackground)
            {
                base.OnPreviewMouseLeftButtonDown(e);
                return;
            }

            if (e.ClickCount > 1)
            {
                base.OnPreviewMouseLeftButtonDown(e);
                return;
            }

            var clickedElement = e.OriginalSource as DependencyObject;
            bool isTitleBarClick = false;

            while (clickedElement != null)
            {
                if (clickedElement is System.Windows.Controls.Button || clickedElement is Button)
                {
                    base.OnPreviewMouseLeftButtonDown(e);
                    return;
                }

                if (clickedElement is TitleBar)
                {
                    isTitleBarClick = true;
                    break;
                }
                clickedElement = VisualTreeHelper.GetParent(clickedElement);
            }

            if (isTitleBarClick)
            {
                _isManualDrag = true;

                PInvoke.GetCursorPos(out _dragStartMousePos);

                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                PInvoke.GetWindowRect((HWND)hwnd, out RECT rect);
                _dragStartWindowPos = new System.Drawing.Point { X = rect.left, Y = rect.top };

                this.CaptureMouse();
                e.Handled = true;
                return;
            }

            base.OnPreviewMouseLeftButtonDown(e);
        }

        protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (_isManualDrag)
            {
                _isManualDrag = false;
                this.ReleaseMouseCapture();
                e.Handled = true;
            }
            base.OnPreviewMouseLeftButtonUp(e);
        }

        protected override void OnPreviewMouseMove(MouseEventArgs e)
        {
            if (_isManualDrag && this.IsMouseCaptured)
            {
                if ((DateTime.Now - _hitTime).TotalMilliseconds < _dragDelay)
                    return;

                _hitTime = DateTime.Now;

                PInvoke.GetCursorPos(out System.Drawing.Point pt);

                int deltaX = pt.X - _dragStartMousePos.X;
                int deltaY = pt.Y - _dragStartMousePos.Y;

                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                PInvoke.GetWindowRect((HWND)hwnd, out Windows.Win32.Foundation.RECT rect);

                int width = rect.right - rect.left;
                int height = rect.bottom - rect.top;

                PInvoke.MoveWindow((HWND)hwnd, _dragStartWindowPos.X + deltaX, _dragStartWindowPos.Y + deltaY, width, height, true);
            }
            base.OnPreviewMouseMove(e);
        }
        #endregion
    }
}
