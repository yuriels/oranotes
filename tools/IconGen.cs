using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace OraNotes.Tools
{
    internal static class IconGen
    {
        private static readonly Color Ink = Color.FromArgb(0x0D, 0x0F, 0x2C);
        private static readonly Color Paper = Color.FromArgb(0xF2, 0xF3, 0xF7);
        private static readonly Color Violet = Color.FromArgb(0x59, 0x48, 0xF6);
        private static readonly Color Cyan = Color.FromArgb(0x1A, 0xB6, 0xC9);
        private static readonly Color Yellow = Color.FromArgb(0xFF, 0xD4, 0x47);

        private static readonly int[] Sizes = new int[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

        public static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            string outIco = args.Length > 0 ? args[0] : "oranotes.ico";
            string outPreview = args.Length > 1 ? args[1] : "icon-preview.png";
            try
            {
                WriteIco(outIco);
                WritePreview(outPreview);
                Console.WriteLine("ICON OK " + outIco + " " + new FileInfo(outIco).Length + " bytes");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("ICON FAIL " + ex);
                return 1;
            }
        }

        private static Bitmap Render(int s)
        {
            return OraNotes.BrandMark.Render(s);
        }

        private static byte[] BuildDib(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            Rectangle rect = new Rectangle(0, 0, w, h);
            BitmapData data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] pixels = new byte[w * h * 4];
            try
            {
                for (int y = 0; y < h; y++)
                {
                    IntPtr row = new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride);
                    Marshal.Copy(row, pixels, y * w * 4, w * 4);
                }
            }
            finally { bmp.UnlockBits(data); }

            int maskStride = ((w + 31) / 32) * 4;
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                // BITMAPINFOHEADER
                bw.Write((int)40);
                bw.Write((int)w);
                bw.Write((int)(h * 2));
                bw.Write((short)1);
                bw.Write((short)32);
                bw.Write((int)0);
                bw.Write((int)(w * h * 4));
                bw.Write((int)0);
                bw.Write((int)0);
                bw.Write((int)0);
                bw.Write((int)0);
                // XOR 位图（自下而上，BGRA）
                for (int y = h - 1; y >= 0; y--) bw.Write(pixels, y * w * 4, w * 4);
                // AND 掩码与透明像素保持一致
                byte[] mask = new byte[maskStride * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (pixels[((h - 1 - y) * w + x) * 4 + 3] == 0)
                            mask[y * maskStride + x / 8] |= (byte)(0x80 >> (x % 8));
                bw.Write(mask);
                bw.Flush();
                return ms.ToArray();
            }
        }

        private static void WriteIco(string path)
        {
            int n = Sizes.Length;
            byte[][] frames = new byte[n][];
            for (int i = 0; i < n; i++)
            {
                using (Bitmap bmp = Render(Sizes[i])) frames[i] = BuildDib(bmp);
            }
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write((short)0);
                bw.Write((short)1);
                bw.Write((short)n);
                int offset = 6 + 16 * n;
                for (int i = 0; i < n; i++)
                {
                    int s = Sizes[i];
                    bw.Write((byte)(s >= 256 ? 0 : s));
                    bw.Write((byte)(s >= 256 ? 0 : s));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((short)1);
                    bw.Write((short)32);
                    bw.Write((int)frames[i].Length);
                    bw.Write((int)offset);
                    offset += frames[i].Length;
                }
                for (int i = 0; i < n; i++) bw.Write(frames[i]);
            }
        }

        private static void WritePreview(string path)
        {
            BrandAssets.Write(path);
        }
    }
}
