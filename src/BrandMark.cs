using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace OraNotes
{
    // One vector master for the executable, tray, title bar and floating ball.
    internal static class BrandMark
    {
        public static readonly Color Violet = Color.FromArgb(0x60, 0x50, 0xDC);
        public static readonly Color Mint = Color.FromArgb(0xA8, 0xEE, 0xD1);
        public const string RingSvg = "M44 23H60L77 40V59C77 71 69 79 57 79H44C32 79 24 71 24 59V43C24 31 32 23 44 23Z M44 36C39 36 37 39 37 44V58C37 63 40 66 45 66H56C61 66 64 63 64 58V44C64 39 61 36 56 36Z";
        public const string FoldSvg = "M60 23L77 40H65C62 40 60 38 60 35Z";
        public const string TileSvg = "<rect x=\"3\" y=\"3\" width=\"94\" height=\"94\" rx=\"25\" fill=\"#6050DC\"/>";

        private static GraphicsPath Rounded(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddArc(x, y, r * 2, r * 2, 180, 90);
            p.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90);
            p.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90);
            p.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Draw(Graphics g, RectangleF bounds, bool tile, Color ink)
        {
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(bounds.X, bounds.Y);
                g.ScaleTransform(bounds.Width / 100f, bounds.Height / 100f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (tile)
                    using (GraphicsPath p = Rounded(3, 3, 94, 94, 25))
                    using (SolidBrush b = new SolidBrush(Violet)) g.FillPath(b, p);
                using (GraphicsPath p = new GraphicsPath(FillMode.Alternate))
                using (SolidBrush b = new SolidBrush(tile ? Color.White : ink))
                {
                    p.StartFigure();
                    p.AddLine(44, 23, 60, 23); p.AddLine(60, 23, 77, 40); p.AddLine(77, 40, 77, 59);
                    p.AddBezier(77, 59, 77, 71, 69, 79, 57, 79); p.AddLine(57, 79, 44, 79);
                    p.AddBezier(44, 79, 32, 79, 24, 71, 24, 59); p.AddLine(24, 59, 24, 43);
                    p.AddBezier(24, 43, 24, 31, 32, 23, 44, 23); p.CloseFigure();
                    p.StartFigure();
                    p.AddBezier(44, 36, 39, 36, 37, 39, 37, 44); p.AddLine(37, 44, 37, 58);
                    p.AddBezier(37, 58, 37, 63, 40, 66, 45, 66); p.AddLine(45, 66, 56, 66);
                    p.AddBezier(56, 66, 61, 66, 64, 63, 64, 58); p.AddLine(64, 58, 64, 44);
                    p.AddBezier(64, 44, 64, 39, 61, 36, 56, 36); p.CloseFigure();
                    g.FillPath(b, p);
                }
                using (GraphicsPath p = new GraphicsPath())
                using (SolidBrush b = new SolidBrush(tile ? Mint : ink))
                {
                    p.AddLine(60, 23, 77, 40); p.AddLine(77, 40, 65, 40);
                    p.AddBezier(65, 40, 62, 40, 60, 38, 60, 35); p.CloseFigure();
                    g.FillPath(b, p);
                }
            }
            finally { g.Restore(state); }
        }

        public static Bitmap Render(int size)
        {
            // Supersampling keeps the 16/20/24px tray assets legible and rounded.
            int high = size < 256 ? size * 4 : size * 2;
            using (Bitmap master = new Bitmap(high, high, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(master))
                {
                    g.Clear(Color.Transparent);
                    Draw(g, new RectangleF(0, 0, high, high), true, Color.White);
                }
                Bitmap result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.CompositingMode = CompositingMode.SourceCopy;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    using (ImageAttributes attrs = new ImageAttributes())
                    {
                        attrs.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(master, new Rectangle(0, 0, size, size), 0, 0, high, high, GraphicsUnit.Pixel, attrs);
                    }
                }
                return result;
            }
        }

        public static string Svg(bool monochrome)
        {
            return (monochrome ? "" : TileSvg) + "<path fill=\"" + (monochrome ? "#6050DC" : "#FFFFFF") + "\" fill-rule=\"evenodd\" d=\"" + RingSvg + "\"/><path fill=\"" + (monochrome ? "#6050DC" : "#A8EED1") + "\" d=\"" + FoldSvg + "\"/>";
        }
    }
}
