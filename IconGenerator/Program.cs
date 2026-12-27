using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace IconGenerator
{
    class Program
    {
        static void Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : AppDomain.CurrentDomain.BaseDirectory;
            Console.WriteLine($"Generating icons in {outDir}...");

            int[] sizes = new int[] { 256, 128, 96, 80, 72, 64, 48, 32, 24, 16 };
            var pngBytesList = new List<byte[]>();

            foreach (int size in sizes)
            {
                using var bmp = RenderIcon(size);
                using var ms = new MemoryStream();
                bmp.Save(ms, ImageFormat.Png);
                pngBytesList.Add(ms.ToArray());
            }

            // Save large preview PNG
            using (var preview = RenderIcon(512))
            {
                string previewPath = Path.Combine(outDir, "roblob_preview.png");
                preview.Save(previewPath, ImageFormat.Png);
                Console.WriteLine($"Saved preview to {previewPath}");
            }

            // Save Bloxstrap.png (256x256)
            using (var png256 = RenderIcon(256))
            {
                string pngPath = Path.Combine(outDir, "Bloxstrap.png");
                png256.Save(pngPath, ImageFormat.Png);
                Console.WriteLine($"Saved {pngPath}");
            }

            // Write multi-resolution .ico
            byte[] icoBytes = CreateIco(sizes, pngBytesList);
            string icoPath = Path.Combine(outDir, "Bloxstrap.ico");
            File.WriteAllBytes(icoPath, icoBytes);
            Console.WriteLine($"Saved {icoPath} ({icoBytes.Length} bytes)");

            string resIconPath = Path.Combine(outDir, "Resources", "IconFishstrap.ico");
            if (Directory.Exists(Path.GetDirectoryName(resIconPath)!))
            {
                File.WriteAllBytes(resIconPath, icoBytes);
                Console.WriteLine($"Saved {resIconPath}");
            }

            string resIconBloxstrapPath = Path.Combine(outDir, "Resources", "IconBloxstrap.ico");
            if (Directory.Exists(Path.GetDirectoryName(resIconBloxstrapPath)!))
            {
                File.WriteAllBytes(resIconBloxstrapPath, icoBytes);
                Console.WriteLine($"Saved {resIconBloxstrapPath}");
            }
        }

        // Yellow smiley face. Everything is a fraction of the size, so it stays readable at 16px.
        static Bitmap RenderIcon(int size)
        {
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float S(float fraction) => size * fraction;

            var face = new RectangleF(S(0.04f), S(0.04f), S(0.92f), S(0.92f));
            var ink = Color.FromArgb(255, 74, 46, 8);

            using (var brush = new LinearGradientBrush(new RectangleF(0, 0, size, size),
                Color.FromArgb(255, 255, 226, 74), Color.FromArgb(255, 255, 190, 20), LinearGradientMode.Vertical))
            {
                g.FillEllipse(brush, face);
            }

            using (var edge = new Pen(Color.FromArgb(255, 214, 140, 10), Math.Max(1f, S(0.03f))))
                g.DrawEllipse(edge, face);

            using (var eyes = new SolidBrush(ink))
            {
                g.FillEllipse(eyes, S(0.28f), S(0.27f), S(0.13f), S(0.21f));
                g.FillEllipse(eyes, S(0.59f), S(0.27f), S(0.13f), S(0.21f));
            }

            using (var mouth = new Pen(ink, Math.Max(1.4f, S(0.075f))) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(mouth, S(0.24f), S(0.28f), S(0.52f), S(0.50f), 20, 140);

            return bmp;
        }

        static byte[] CreateIco(int[] sizes, List<byte[]> pngImages)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms);

            int count = sizes.Length;

            bw.Write((ushort)0);
            bw.Write((ushort)1);
            bw.Write((ushort)count);

            int offset = 6 + (16 * count);

            for (int i = 0; i < count; i++)
            {
                int s = sizes[i];
                byte[] data = pngImages[i];

                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)data.Length);
                bw.Write((uint)offset);

                offset += data.Length;
            }

            for (int i = 0; i < count; i++)
            {
                bw.Write(pngImages[i]);
            }

            return ms.ToArray();
        }
    }
}
