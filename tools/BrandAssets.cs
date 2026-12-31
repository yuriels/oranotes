using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using OraNotes;

internal static class BrandAssets
{
    private static readonly Color Ink = Color.FromArgb(0x21, 0x25, 0x3B);
    private static GraphicsPath Wordmark()
    {
        GraphicsPath p = new GraphicsPath();
        using (FontFamily f = new FontFamily("Segoe UI"))
            p.AddString("OraNotes", f, (int)FontStyle.Bold, 68, new PointF(126, 17), StringFormat.GenericTypographic);
        return p;
    }
    private static string N(float n) { return n.ToString("0.###", CultureInfo.InvariantCulture); }
    private static string PathData(GraphicsPath p)
    {
        StringBuilder s = new StringBuilder();
        PointF[] pts = p.PathPoints; byte[] types = p.PathTypes;
        for (int i = 0; i < pts.Length; i++)
        {
            int kind = types[i] & 7;
            if (kind == 0) s.Append("M" + N(pts[i].X) + " " + N(pts[i].Y));
            else if (kind == 1) s.Append("L" + N(pts[i].X) + " " + N(pts[i].Y));
            else if (kind == 3)
            {
                s.Append("C" + N(pts[i].X) + " " + N(pts[i].Y) + " " + N(pts[i + 1].X) + " " + N(pts[i + 1].Y) + " " + N(pts[i + 2].X) + " " + N(pts[i + 2].Y));
                i += 2;
            }
            if ((types[i] & 128) != 0) s.Append("Z");
        }
        return s.ToString();
    }
    private static void SvgFile(string path, string viewBox, string body)
    {
        File.WriteAllText(path, "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"" + viewBox + "\" role=\"img\" aria-label=\"OraNotes\">" + body + "</svg>", new UTF8Encoding(false));
    }
    private static void Lockup(Graphics g, float x, float y, float scale, bool dark)
    {
        GraphicsState saved = g.Save();
        g.TranslateTransform(x, y); g.ScaleTransform(scale, scale);
        BrandMark.Draw(g, new RectangleF(0, 0, 100, 100), true, Color.White);
        using (GraphicsPath p = Wordmark())
        using (SolidBrush b = new SolidBrush(dark ? Color.White : Ink)) g.FillPath(b, p);
        g.Restore(saved);
    }
    private static void Label(Graphics g, string text, float x, float y, float size, Color color, bool bold)
    {
        using (Font f = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (SolidBrush b = new SolidBrush(color)) g.DrawString(text, f, b, x, y);
    }
    public static void Write(string previewPath)
    {
        string dir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(previewPath)), "brand");
        Directory.CreateDirectory(dir);
        SvgFile(Path.Combine(dir, "oranotes-symbol.svg"), "0 0 100 100", BrandMark.Svg(false));
        SvgFile(Path.Combine(dir, "oranotes-symbol-mono.svg"), "0 0 100 100", BrandMark.Svg(true));
        using (GraphicsPath p = Wordmark())
        {
            string data = PathData(p);
            foreach (bool dark in new[] { false, true })
            {
                string suffix = dark ? "dark" : "light";
                SvgFile(Path.Combine(dir, "oranotes-logo-" + suffix + ".svg"), "0 0 450 100", BrandMark.Svg(false) + "<path fill=\"" + (dark ? "#FFFFFF" : "#21253B") + "\" fill-rule=\"evenodd\" d=\"" + data + "\"/>");
                using (Bitmap png = new Bitmap(1800, 400))
                using (Graphics g = Graphics.FromImage(png))
                {
                    g.Clear(Color.Transparent); g.SmoothingMode = SmoothingMode.AntiAlias;
                    Lockup(g, 0, 0, 4, dark);
                    png.Save(Path.Combine(dir, "oranotes-logo-" + suffix + ".png"), ImageFormat.Png);
                }
            }
        }
        foreach (int size in new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256, 512, 1024 })
            using (Bitmap icon = BrandMark.Render(size)) icon.Save(Path.Combine(dir, "oranotes-icon-" + size + ".png"), ImageFormat.Png);
        using (Bitmap board = new Bitmap(1200, 820))
        using (Graphics g = Graphics.FromImage(board))
        {
            g.Clear(Color.FromArgb(0xF6, 0xF7, 0xFC)); g.SmoothingMode = SmoothingMode.AntiAlias;
            Label(g, "OraNotes / Brand identity", 56, 38, 21, Ink, true);
            Label(g, "折页成 O，随手留住灵感", 56, 76, 16, Color.FromArgb(105, 112, 132), false);
            BrandMark.Draw(g, new RectangleF(58, 150, 226, 226), true, Color.White);
            Lockup(g, 360, 185, 1.6f, false);
            Label(g, "O 字母轮廓  /  纸页折角  /  一处薄荷绿", 363, 370, 17, Color.FromArgb(105, 112, 132), false);
            using (SolidBrush b = new SolidBrush(Ink)) g.FillRectangle(b, 0, 460, 1200, 360);
            Lockup(g, 56, 500, 1, true);
            Label(g, "桌面 · 托盘 · 悬浮球", 680, 499, 16, Color.FromArgb(180, 187, 205), false);
            int xx = 680;
            foreach (int size in new[] { 16, 24, 32, 48, 64 })
            {
                using (Bitmap icon = BrandMark.Render(size)) g.DrawImageUnscaled(icon, xx, 550 + (64 - size) / 2);
                Label(g, size.ToString(), xx, 632, 13, Color.FromArgb(180, 187, 205), false);
                xx += size + 34;
            }
            Color[] colors = { BrandMark.Violet, BrandMark.Mint, Color.White };
            string[] labels = { "#6050DC", "#A8EED1", "#FFFFFF" };
            for (int i = 0; i < colors.Length; i++)
            {
                using (SolidBrush b = new SolidBrush(colors[i])) g.FillEllipse(b, 60 + i * 176, 710, 24, 24);
                Label(g, labels[i], 96 + i * 176, 710, 15, Color.White, false);
            }
            board.Save(previewPath, ImageFormat.Png);
            board.Save(Path.Combine(dir, "brand-preview.png"), ImageFormat.Png);
        }
        File.WriteAllText(Path.Combine(dir, "README.txt"), "OraNotes — Folded O\r\n主标识：O 字母与折角纸页。紫色 #6050DC / 薄荷绿 #A8EED1。\r\nlogo-light 用于浅色背景；logo-dark 为白色字标，用于深色背景。PNG 均为透明底，SVG 字标已转路径，无需安装字体。\r\n图标保留圆角外的透明区域；勿添加文字、拉伸、旋转或改变折角比例。最小使用尺寸 16 px。\r\n生成源：src/BrandMark.cs、tools/IconGen.cs、tools/BrandAssets.cs；运行 build.ps1 可重建全部资产。\r\n", new UTF8Encoding(true));
    }
}
