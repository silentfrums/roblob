using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Bloxstrap.UI.ViewModels;
using Rectangle = System.Drawing.Rectangle;

namespace Bloxstrap.UI.Elements.Controls
{
    /// <summary>A real picture of Studio with the theme drawn over it by the same code the real layer uses.</summary>
    public class StudioThemePreview : FrameworkElement
    {
        // the panels in Resources/StudioScene.png, which is half the size of a 1920x1032 Studio window
        private static StudioPanels Scene => new()
        {
            Width = 960, Height = 516, Scale = .5f,
            Bars = { R(0, 0, 1920, 127), R(0, 1000, 1920, 1032) },
            Panels = { R(0, 127, 279, 457), R(0, 458, 279, 790), R(0, 791, 958, 961), R(961, 791, 1920, 961), R(1565, 127, 1920, 585), R(1565, 586, 1920, 788) },
            Open = { R(283, 153, 1561, 785) }, Toolbars = { R(283, 153, 1561, 196) }
        };
        private static Rectangle R(int l, int t, int r, int b) => Rectangle.FromLTRB(l / 2, t / 2, r / 2, b / 2);

        private readonly BitmapImage _scene = new(new Uri("pack://application:,,,/Roblob;component/Resources/StudioScene.png"));
        private readonly WriteableBitmap _layer = new(960, 516, 96, 96, PixelFormats.Pbgra32, null);
        private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(33) };
        private StudioThemeFrames? _frames;
        private BitmapSource? _icons;
        private StudioThemeViewModel? _model;

        public StudioThemePreview()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            _timer.Tick += (_, _) => Draw();
            DataContextChanged += (_, _) =>
            {
                if (_model is not null) _model.ThemeChanged -= OnThemeChanged;
                _model = DataContext as StudioThemeViewModel;
                if (_model is not null) { _model.ThemeChanged += OnThemeChanged; Rebuild(); }
            };
            IsVisibleChanged += (_, _) => UpdateTimer();
            Unloaded += (_, _) => _timer.Stop();
        }

        private void OnThemeChanged(object? sender, EventArgs e) => Rebuild();

        private void Rebuild()
        {
            _frames = new StudioThemeFrames(Scene, _model!.Theme);
            _icons = LoadIcons("StudioSceneIcons.png", _model.Theme);
            Draw(); UpdateTimer(); InvalidateVisual();
        }

        private void UpdateTimer() { if (IsVisible && _frames?.Animated == true) _timer.Start(); else _timer.Stop(); }

        private void Draw()
        {
            if (_frames is null) return;
            _frames.Compose(Environment.TickCount64 / 1000.0, 0, _frames.Width);
            for (int y = 0; y < _frames.Height; y++)
                _layer.WritePixels(new Int32Rect(0, y, _frames.Width, 1), _frames.Row(y), _frames.Width * 4, 0);
        }

        /// <summary>Icons as they will look in Studio.</summary>
        public static BitmapSource LoadIcons(string resource, StudioTheme theme)
        {
            using var stream = Application.GetResourceStream(new Uri($"pack://application:,,,/Roblob;component/Resources/{resource}")).Stream;
            using var file = new System.Drawing.Bitmap(stream);
            using var image = file.Clone(new Rectangle(0, 0, file.Width, file.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var colors = theme.Colors.Select(x => StudioThemeColors.Find(x)!).ToArray();
            // every icon is colored by itself, like the real files
            int size = Math.Min(image.Width, image.Height), step = image.Width > image.Height ? size : 20;
            if (colors.Any())
                for (int at = 0; at + size <= Math.Max(image.Width, image.Height) + 4; at += step)
                {
                    var area = image.Width > image.Height ? new Rectangle(at, 0, size, size) : new Rectangle(0, at, size, Math.Min(step, image.Height - at));
                    using var one = image.Clone(area, image.PixelFormat);
                    StudioIcons.Recolor(one, colors);
                    using var g = System.Drawing.Graphics.FromImage(image);
                    g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                    g.DrawImage(one, area);
                }
            var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, image.PixelFormat);
            var source = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Bgra32, null, data.Scan0, data.Stride * image.Height, data.Stride);
            image.UnlockBits(data); source.Freeze();
            return source;
        }

        protected override Size MeasureOverride(Size available)
        {
            double w = double.IsInfinity(available.Width) ? 448 : available.Width;
            return new Size(w, Math.Round(w * 516 / 960));
        }

        protected override void OnRender(DrawingContext dc)
        {
            var area = new Rect(0, 0, ActualWidth, ActualHeight); double k = ActualWidth / 1920;
            dc.PushClip(new RectangleGeometry(area, 6, 6));
            dc.DrawImage(_scene, area);
            if (_icons is not null) dc.DrawImage(_icons, new Rect(1586 * k, 181 * k, 16 * k, 280 * k));
            dc.DrawImage(_layer, area);
            dc.Pop();
        }
    }

    public class StudioIconRow : Image
    {
        private StudioThemeViewModel? _model;
        private string? _shown;

        public StudioIconRow()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            DataContextChanged += (_, _) =>
            {
                if (_model is not null) _model.ThemeChanged -= Update;
                _model = DataContext as StudioThemeViewModel;
                if (_model is not null) { _model.ThemeChanged += Update; Update(null, EventArgs.Empty); }
            };
        }

        private void Update(object? sender, EventArgs e)
        {
            string key = string.Join(",", _model!.Theme.Colors); if (key == _shown) return;
            _shown = key; Source = StudioThemePreview.LoadIcons("StudioIconRow.png", _model.Theme);
        }
    }
}
