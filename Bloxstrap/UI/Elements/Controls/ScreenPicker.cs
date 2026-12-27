using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Forms = System.Windows.Forms;

namespace Bloxstrap.UI.Elements.Controls
{
    public class ScreenPicker : Window
    {
        private readonly BitmapSource _shot;
        private readonly Border _lens = new() { Width = 84, Height = 84, CornerRadius = new CornerRadius(42), BorderBrush = Brushes.White, BorderThickness = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        private readonly System.Drawing.Rectangle _area = Forms.SystemInformation.VirtualScreen;

        public Color? Picked { get; private set; }

        public ScreenPicker()
        {
            using var bitmap = new System.Drawing.Bitmap(_area.Width, _area.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var g = System.Drawing.Graphics.FromImage(bitmap)) g.CopyFromScreen(_area.Location, System.Drawing.Point.Empty, _area.Size);
            var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, _area.Width, _area.Height), ImageLockMode.ReadOnly, bitmap.PixelFormat);
            _shot = BitmapSource.Create(_area.Width, _area.Height, 96, 96, PixelFormats.Bgr32, null, data.Scan0, data.Stride * _area.Height, data.Stride); bitmap.UnlockBits(data); _shot.Freeze();

            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Cursor = Cursors.Cross; Background = Brushes.Black;
            Content = new Grid { Children = { new Image { Source = _shot, Stretch = Stretch.Fill }, _lens } };
            SourceInitialized += (_, _) =>
            {
                var scale = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
                Left = _area.X * scale.M11; Top = _area.Y * scale.M22; Width = _area.Width * scale.M11; Height = _area.Height * scale.M22;
            };
            MouseMove += (_, e) => Look(e.GetPosition(this));
            MouseLeftButtonDown += (_, e) => { Picked = At(e.GetPosition(this)); Close(); };
            MouseRightButtonDown += (_, _) => Close(); KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        }

        private (int X, int Y) Pixel(Point p) => ((int)Math.Clamp(p.X / ActualWidth * _area.Width, 0, _area.Width - 1), (int)Math.Clamp(p.Y / ActualHeight * _area.Height, 0, _area.Height - 1));

        private Color At(Point p) { var (x, y) = Pixel(p); var one = new byte[4]; _shot.CopyPixels(new Int32Rect(x, y, 1, 1), one, 4, 0); return Color.FromRgb(one[2], one[1], one[0]); }

        private void Look(Point p)
        {
            var (x, y) = Pixel(p); _lens.BorderBrush = new SolidColorBrush(At(p));
            var brush = new ImageBrush(_shot) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(x - 5, y - 5, 11, 11) }; RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor); _lens.Background = brush;
            _lens.Margin = new Thickness(p.X + (p.X > ActualWidth - 130 ? -104 : 20), p.Y + (p.Y > ActualHeight - 130 ? -104 : 20), 0, 0);
        }
    }
}
