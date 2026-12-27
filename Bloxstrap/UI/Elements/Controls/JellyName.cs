using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using Wpf.Ui.Jelly;

namespace Bloxstrap.UI.Elements.Controls
{
    public class JellyName : Image
    {
        public JellyName()
        {
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Tint(); Loaded += (_, _) => { JellyTheme.Settled -= Tint; JellyTheme.Settled += Tint; Tint(); }; Unloaded += (_, _) => JellyTheme.Settled -= Tint;
        }

        private Color? _done;

        private void Tint()
        {
            var main = JellyTheme.Main; if (_done == main) return; _done = main;
            BitmapSource image = new BitmapImage(new Uri("pack://application:,,,/Resources/JellyName.png"));
            if (main != JellyTheme.Standard)
            {
                image = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0); int w = image.PixelWidth, h = image.PixelHeight; var p = new byte[w * h * 4]; image.CopyPixels(p, w * 4, 0);
                for (int i = 0; i < p.Length; i += 4)
                {
                    if (p[i + 3] == 0) continue;
                    double k = Math.Min(1, p[i + 2] / 236.0), white = Math.Clamp((Math.Min(p[i], p[i + 1]) - 34 * k) / 221, 0, 1);
                    byte One(byte c) => (byte)(c * k + (255 - c * k) * white);
                    p[i] = One(main.B); p[i + 1] = One(main.G); p[i + 2] = One(main.R);
                }
                image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, w * 4); image.Freeze();
            }
            Source = image;
        }
    }
}
