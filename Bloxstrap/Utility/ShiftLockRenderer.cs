using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Bloxstrap.Utility
{
    /// <summary>
    /// Draws shift lock cursors. The settings preview and the file Roblox loads both come from here,
    /// so what the preview shows is pixel for pixel what gets installed.
    /// </summary>
    public static class ShiftLockRenderer
    {
        public const int MinSize = 8;
        public const int MaxSize = 128;
        public const int RobloxDefaultSize = 32;

        // Roblox draws the cursor at the image's own pixel size, so resizing means resizing the image
        public static BitmapSource Render(ShiftLockStyle style, ShiftLockColor color, int size, BitmapSource? customImage = null)
        {
            size = Math.Clamp(size, MinSize, MaxSize);

            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);

            using (DrawingContext dc = visual.RenderOpen())
            {
                if (style == ShiftLockStyle.CustomImage)
                {
                    if (customImage is not null)
                        DrawImage(dc, customImage, size);
                }
                else
                {
                    // shapes are described on a 100x100 canvas
                    dc.PushTransform(new ScaleTransform(size / 100.0, size / 100.0));
                    DrawShape(dc, style, new SolidColorBrush(GetColor(color)));
                    dc.Pop();
                }
            }

            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        public static byte[] EncodePng(BitmapSource image)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));

            using var stream = new MemoryStream();
            encoder.Save(stream);
            return stream.ToArray();
        }

        /// <returns>null if the file is missing or isn't an image</returns>
        public static BitmapSource? LoadImage(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return null;

                // read it all up front so the file isn't kept locked
                using var stream = new MemoryStream(File.ReadAllBytes(path));
                var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                frame.Freeze();
                return frame;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine("ShiftLockRenderer::LoadImage", $"Could not load image: {ex.Message}");
                return null;
            }
        }

        public static Color GetColor(ShiftLockColor color) => color switch
        {
            ShiftLockColor.Red => Color.FromRgb(255, 64, 64),
            ShiftLockColor.Orange => Color.FromRgb(255, 150, 40),
            ShiftLockColor.Yellow => Color.FromRgb(255, 221, 51),
            ShiftLockColor.Green => Color.FromRgb(70, 230, 100),
            ShiftLockColor.Cyan => Color.FromRgb(60, 220, 255),
            ShiftLockColor.Pink => Color.FromRgb(255, 120, 200),
            ShiftLockColor.Purple => Color.FromRgb(175, 110, 255),
            _ => Colors.White
        };

        private static void DrawImage(DrawingContext dc, BitmapSource image, int size)
        {
            double scale = Math.Min((double)size / image.PixelWidth, (double)size / image.PixelHeight);
            double width = image.PixelWidth * scale;
            double height = image.PixelHeight * scale;

            dc.DrawImage(image, new Rect((size - width) / 2, (size - height) / 2, width, height));
        }

        private static void DrawShape(DrawingContext dc, ShiftLockStyle style, Brush brush)
        {
            switch (style)
            {
                case ShiftLockStyle.Dot:
                    DrawOutlined(dc, new EllipseGeometry(new Point(50, 50), 40, 40), brush);
                    break;

                case ShiftLockStyle.Crosshair:
                    DrawStroked(dc, Geometry.Parse("M 50,10 V 90 M 10,50 H 90"), brush);
                    break;

                case ShiftLockStyle.OpenCrosshair:
                    DrawStroked(dc, Geometry.Parse("M 50,10 V 32 M 50,68 V 90 M 10,50 H 32 M 68,50 H 90"), brush);
                    break;

                case ShiftLockStyle.Ring:
                    DrawStroked(dc, new EllipseGeometry(new Point(50, 50), 39, 39), brush);
                    break;

                case ShiftLockStyle.RingDot:
                    DrawStroked(dc, new EllipseGeometry(new Point(50, 50), 39, 39), brush);
                    DrawOutlined(dc, new EllipseGeometry(new Point(50, 50), 8, 8), brush);
                    break;

                case ShiftLockStyle.Heart:
                    DrawOutlined(dc, Geometry.Parse("M 50,88 C 20,64 8,48 8,32 C 8,18 19,10 30,10 C 39,10 46,15 50,23 C 54,15 61,10 70,10 C 81,10 92,18 92,32 C 92,48 80,64 50,88 Z"), brush);
                    break;

                case ShiftLockStyle.Smiley:
                    DrawSmiley(dc);
                    break;

                default:
                    // stand-in for Roblox's own cursor, only used when the real file can't be read
                    DrawStroked(dc, Geometry.Parse("M 50,8 V 18 M 50,82 V 92 M 8,50 H 18 M 82,50 H 92"), brush);
                    DrawStroked(dc, new EllipseGeometry(new Point(50, 50), 31, 31), brush);
                    break;
            }
        }

        // the dark outline keeps the cursor visible on bright backgrounds
        private static readonly Brush OutlineBrush = CreateFrozenBrush(Color.FromArgb(190, 0, 0, 0));

        private static void DrawOutlined(DrawingContext dc, Geometry geometry, Brush fill)
        {
            dc.DrawGeometry(null, new Pen(OutlineBrush, 14) { LineJoin = PenLineJoin.Round }, geometry);
            dc.DrawGeometry(fill, null, geometry);
        }

        private static void DrawStroked(DrawingContext dc, Geometry geometry, Brush stroke)
        {
            dc.DrawGeometry(null, new Pen(OutlineBrush, 20), geometry);
            dc.DrawGeometry(null, new Pen(stroke, 9), geometry);
        }

        private static void DrawSmiley(DrawingContext dc)
        {
            Brush ink = CreateFrozenBrush(Color.FromRgb(70, 45, 10));

            dc.DrawEllipse(CreateFrozenBrush(Color.FromRgb(255, 212, 40)), new Pen(ink, 6), new Point(50, 50), 45, 45);
            dc.DrawEllipse(ink, null, new Point(34, 40), 6, 9);
            dc.DrawEllipse(ink, null, new Point(66, 40), 6, 9);
            dc.DrawGeometry(null, new Pen(ink, 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                Geometry.Parse("M 26,60 C 34,80 66,80 74,60"));
        }

        private static Brush CreateFrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }
    }
}
