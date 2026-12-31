using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OraNotes
{
    /// <summary>溯风 · 轻纸设计语言：冷纸、墨蓝、克制的品牌紫与青岚，少量暖金点缀；细线与轻圆角，支持浅色 / 深色两套主题。</summary>
    internal static class Sufeng
    {
        public const string ThemeLight = "light";
        public const string ThemeDark = "dark";

        // 统一圆角 token（逻辑像素）
        public const int RadBadge = 6;
        public const int RadControl = 8;
        public const int RadCard = 10;
        public const int RadWindow = 14;

        /// <summary>当前是否为深色主题（由 ApplyTheme 设置，绘制时用于极少量按主题区分的细节）。</summary>
        public static bool DarkMode = false;

        public static Color Paper = Color.FromArgb(0xF4, 0xF6, 0xFB);
        public static Color Paper2 = Color.FromArgb(0xED, 0xF1, 0xF7);
        public static Color Card = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static Color White = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static Color Ice = Color.FromArgb(0xE8, 0xF4, 0xF6);
        public static Color Ink = Color.FromArgb(0x1A, 0x22, 0x38);
        public static Color Ink2 = Color.FromArgb(0x2A, 0x35, 0x58);
        public static Color HeaderInk = Color.FromArgb(0x1B, 0x23, 0x42);
        public static Color Muted = Color.FromArgb(0x4F, 0x5C, 0x75);
        public static Color MutedLight = Color.FromArgb(0x66, 0x73, 0x8A);
        public static Color Placeholder = Color.FromArgb(0x9A, 0xA5, 0xB8);
        public static Color Hover = Color.FromArgb(0xF5, 0xF7, 0xFB);
        public static Color Selected = Color.FromArgb(0xF3, 0xF2, 0xFD);
        public static Color Violet = Color.FromArgb(0x5B, 0x55, 0xD6);
        public static Color VioletDeep = Color.FromArgb(0x4D, 0x47, 0xC6);
        public static Color VioletPressed = Color.FromArgb(0x40, 0x3A, 0xB0);
        public static Color VioletLight = Color.FromArgb(0x8E, 0x89, 0xE6);
        public static Color AccentText = Color.FromArgb(0x4D, 0x47, 0xC6);
        public static Color VioletSoft = Color.FromArgb(0xEE, 0xED, 0xFB);
        public static Color VioletLine = Color.FromArgb(0xC9, 0xC5, 0xF5);
        public static Color Cyan = Color.FromArgb(0x24, 0x7A, 0x87);
        public static Color CyanBright = Color.FromArgb(0x5E, 0xB0, 0xBC);
        public static Color Yellow = Color.FromArgb(0xE3, 0xB2, 0x4C);
        public static Color YellowSoft = Color.FromArgb(0xFB, 0xF3, 0xE2);
        public static Color Coral = Color.FromArgb(0xC8, 0x44, 0x40);
        public static Color CoralDeep = Color.FromArgb(0xB0, 0x38, 0x34);
        public static Color CoralSoft = Color.FromArgb(0xFD, 0xED, 0xEC);
        public static Color CoralFill = Color.FromArgb(0xC8, 0x44, 0x40);
        public static Color CoralFillHover = Color.FromArgb(0xB0, 0x38, 0x34);
        public static Color CoralFillPressed = Color.FromArgb(0x93, 0x2D, 0x2A);
        public static Color Success = Color.FromArgb(0x2E, 0x9B, 0x70);
        public static Color SuccessText = Color.FromArgb(0x23, 0x7A, 0x58);
        public static Color SuccessSoft = Color.FromArgb(0xE9, 0xF6, 0xF0);
        public static Color SuccessLine = Color.FromArgb(0xC5, 0xE4, 0xD8);
        public static Color DangerLine = Color.FromArgb(0xF0, 0xCB, 0xC9);
        public static Color Line = Color.FromArgb(0xE2, 0xE7, 0xF0);
        public static Color Divider = Color.FromArgb(0xED, 0xF0, 0xF6);
        public static Color LineStrong = Color.FromArgb(0xCB, 0xD4, 0xE2);
        public static Color FieldLine = Color.FromArgb(0xCB, 0xD4, 0xE2);
        public static Color FieldHover = Color.FromArgb(0xAE, 0xB9, 0xCC);
        public static Color LineLight = Color.FromArgb(0x3A, 0x46, 0x64);
        public static Color TextOnDark = Color.FromArgb(0xF5, 0xF7, 0xFC);
        public static Color TextOnDarkMuted = Color.FromArgb(0xB4, 0xBE, 0xD6);
        public static Color TrackDark = Color.FromArgb(0x2E, 0x38, 0x58);

        /// <summary>按主题名载入调色板：浅色（默认）或深色；旧版保存的 sufeng / glass 一律回落到浅色。</summary>
        public static void ApplyTheme(string theme)
        {
            bool dark = string.Equals(theme, ThemeDark, StringComparison.OrdinalIgnoreCase);
            DarkMode = dark;
            Paper = dark ? Color.FromArgb(0x13, 0x18, 0x22) : Color.FromArgb(0xF4, 0xF6, 0xFB);
            Paper2 = dark ? Color.FromArgb(0x20, 0x27, 0x37) : Color.FromArgb(0xED, 0xF1, 0xF7);
            Card = dark ? Color.FromArgb(0x1B, 0x22, 0x30) : Color.FromArgb(0xFF, 0xFF, 0xFF);
            White = Color.FromArgb(0xFF, 0xFF, 0xFF);
            Ice = dark ? Color.FromArgb(0x1C, 0x39, 0x40) : Color.FromArgb(0xE8, 0xF4, 0xF6);
            Ink = dark ? Color.FromArgb(0xE9, 0xED, 0xF7) : Color.FromArgb(0x1A, 0x22, 0x38);
            Ink2 = dark ? Color.FromArgb(0xC7, 0xD0, 0xE3) : Color.FromArgb(0x2A, 0x35, 0x58);
            HeaderInk = dark ? Color.FromArgb(0x0E, 0x13, 0x20) : Color.FromArgb(0x1B, 0x23, 0x42);
            Muted = dark ? Color.FromArgb(0xA6, 0xB1, 0xC8) : Color.FromArgb(0x4F, 0x5C, 0x75);
            MutedLight = dark ? Color.FromArgb(0x84, 0x91, 0xAA) : Color.FromArgb(0x66, 0x73, 0x8A);
            Placeholder = dark ? Color.FromArgb(0x68, 0x75, 0x8E) : Color.FromArgb(0x9A, 0xA5, 0xB8);
            Hover = dark ? Color.FromArgb(0x24, 0x2C, 0x3E) : Color.FromArgb(0xF5, 0xF7, 0xFB);
            Selected = dark ? Color.FromArgb(0x27, 0x2A, 0x4A) : Color.FromArgb(0xF3, 0xF2, 0xFD);
            Violet = dark ? Color.FromArgb(0x62, 0x5C, 0xE2) : Color.FromArgb(0x5B, 0x55, 0xD6);
            VioletDeep = dark ? Color.FromArgb(0x74, 0x6E, 0xF0) : Color.FromArgb(0x4D, 0x47, 0xC6);
            VioletPressed = dark ? Color.FromArgb(0x51, 0x4B, 0xC8) : Color.FromArgb(0x40, 0x3A, 0xB0);
            VioletLight = dark ? Color.FromArgb(0xA6, 0xA2, 0xFF) : Color.FromArgb(0x8E, 0x89, 0xE6);
            AccentText = dark ? Color.FromArgb(0xB7, 0xB3, 0xFF) : Color.FromArgb(0x4D, 0x47, 0xC6);
            VioletSoft = dark ? Color.FromArgb(0x2A, 0x2B, 0x52) : Color.FromArgb(0xEE, 0xED, 0xFB);
            VioletLine = dark ? Color.FromArgb(0x4B, 0x4A, 0x85) : Color.FromArgb(0xC9, 0xC5, 0xF5);
            Cyan = dark ? Color.FromArgb(0x6C, 0xC7, 0xD4) : Color.FromArgb(0x24, 0x7A, 0x87);
            CyanBright = dark ? Color.FromArgb(0x7F, 0xD5, 0xE0) : Color.FromArgb(0x5E, 0xB0, 0xBC);
            Yellow = dark ? Color.FromArgb(0xE8, 0xBC, 0x62) : Color.FromArgb(0xE3, 0xB2, 0x4C);
            YellowSoft = dark ? Color.FromArgb(0x3A, 0x32, 0x22) : Color.FromArgb(0xFB, 0xF3, 0xE2);
            Coral = dark ? Color.FromArgb(0xF0, 0x89, 0x84) : Color.FromArgb(0xC8, 0x44, 0x40);
            CoralDeep = dark ? Color.FromArgb(0xFF, 0xA6, 0xA2) : Color.FromArgb(0xB0, 0x38, 0x34);
            CoralSoft = dark ? Color.FromArgb(0x3D, 0x25, 0x28) : Color.FromArgb(0xFD, 0xED, 0xEC);
            CoralFill = dark ? Color.FromArgb(0xCB, 0x4A, 0x46) : Color.FromArgb(0xC8, 0x44, 0x40);
            CoralFillHover = dark ? Color.FromArgb(0xDA, 0x5B, 0x57) : Color.FromArgb(0xB0, 0x38, 0x34);
            CoralFillPressed = dark ? Color.FromArgb(0xAE, 0x3B, 0x38) : Color.FromArgb(0x93, 0x2D, 0x2A);
            Success = dark ? Color.FromArgb(0x4F, 0xC7, 0x96) : Color.FromArgb(0x2E, 0x9B, 0x70);
            SuccessText = dark ? Color.FromArgb(0x78, 0xDC, 0xB5) : Color.FromArgb(0x23, 0x7A, 0x58);
            SuccessSoft = dark ? Color.FromArgb(0x1C, 0x3A, 0x31) : Color.FromArgb(0xE9, 0xF6, 0xF0);
            SuccessLine = dark ? Color.FromArgb(0x2E, 0x59, 0x4A) : Color.FromArgb(0xC5, 0xE4, 0xD8);
            DangerLine = dark ? Color.FromArgb(0x5C, 0x33, 0x36) : Color.FromArgb(0xF0, 0xCB, 0xC9);
            Line = dark ? Color.FromArgb(0x2B, 0x35, 0x48) : Color.FromArgb(0xE2, 0xE7, 0xF0);
            Divider = dark ? Color.FromArgb(0x24, 0x2D, 0x3E) : Color.FromArgb(0xED, 0xF0, 0xF6);
            LineStrong = dark ? Color.FromArgb(0x3B, 0x48, 0x60) : Color.FromArgb(0xCB, 0xD4, 0xE2);
            FieldLine = dark ? Color.FromArgb(0x39, 0x45, 0x5B) : Color.FromArgb(0xCB, 0xD4, 0xE2);
            FieldHover = dark ? Color.FromArgb(0x58, 0x67, 0x84) : Color.FromArgb(0xAE, 0xB9, 0xCC);
            LineLight = Color.FromArgb(0x3A, 0x46, 0x64);
            TextOnDark = Color.FromArgb(0xF5, 0xF7, 0xFC);
            TextOnDarkMuted = Color.FromArgb(0xB4, 0xBE, 0xD6);
            TrackDark = Color.FromArgb(0x2E, 0x38, 0x58);
        }

        /// <summary>开始整窗绘制：统一开启抗锯齿与高质量像素对齐，避免圆角与细线出现毛边。</summary>
        public static void BeginPaint(Graphics g)
        {
            if (g == null) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }

        /// <summary>整窗绘制入口：统一绘制质量后直接绘制到目标 Graphics。</summary>
        public static void PaintWindow(Graphics target, Action<Graphics> paint)
        {
            if (target == null || paint == null) return;
            BeginPaint(target);
            paint(target);
        }

        /// <summary>标题条底色：纯色墨蓝（不做装饰渐变），浅色与深色主题保持一致。</summary>
        public static void FillHeaderBand(Graphics g, int w, int h)
        {
            Fill(g, HeaderInk, new Rectangle(0, 0, w, h));
        }

        public const TextFormatFlags FSingle = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        public const TextFormatFlags FSingleVC = FSingle | TextFormatFlags.VerticalCenter;
        public const TextFormatFlags FSingleRight = FSingle | TextFormatFlags.Right;
        public const TextFormatFlags FSingleCenter = FSingle | TextFormatFlags.HorizontalCenter;
        public const TextFormatFlags FWrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        public static float Scale = 1f;

        public static int S(int v)
        {
            return (int)Math.Round(v * Scale);
        }

        public static float SF(float v)
        {
            return v * Scale;
        }

        public static Rectangle SRect(int x, int y, int w, int h)
        {
            return new Rectangle(S(x), S(y), S(w), S(h));
        }

        public static void InitScale()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    float dpi = g.DpiX;
                    float s = dpi / 96f;
                    if (s < 1f) s = 1f;
                    if (s > 3f) s = 3f;
                    Scale = s;
                }
            }
            catch { Scale = 1f; }
        }

        // ---------- 字体 ----------

        private static readonly Dictionary<string, Font> fontCache = new Dictionary<string, Font>();
        private static readonly List<GCHandle> fontPins = new List<GCHandle>();
        private static readonly List<PrivateFontCollection> fontCollections = new List<PrivateFontCollection>();
        private static FontFamily famDisplay;
        private static FontFamily famMono;
        private static string bodyFamily = "Microsoft YaHei UI";
        private static bool fontsInited;

        private static void EnsureFonts()
        {
            if (fontsInited) return;
            fontsInited = true;
            try
            {
                // 品牌字与等宽标签内嵌 SIL OFL 1.1 字体：Inter Display、JetBrains Mono
                byte[] display = ReadResource("InterDisplay-SemiBold.ttf");
                if (display != null) famDisplay = PickFamily(LoadFont(display), "Inter Display SemiBold", "Inter Display");
                byte[] mono = ReadResource("JetBrainsMono.ttf");
                if (mono != null) famMono = PickFamily(LoadFont(mono), "JetBrains Mono", "JetBrains Mono Medium");
                // 正文优先使用 Windows 自带的微软雅黑 UI：小字号中文字形清晰、ClearType 渲染成熟，可读性最好
                string[] installed = InstalledFamilyNames();
                if (HasFamily(installed, "Microsoft YaHei UI")) bodyFamily = "Microsoft YaHei UI";
                else if (HasFamily(installed, "Microsoft YaHei")) bodyFamily = "Microsoft YaHei";
                else if (HasFamily(installed, "Segoe UI")) bodyFamily = "Segoe UI";
            }
            catch { }
        }

        private static byte[] ReadResource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) return null;
                byte[] data = new byte[s.Length];
                int off = 0;
                while (off < data.Length)
                {
                    int n = s.Read(data, off, data.Length - off);
                    if (n <= 0) break;
                    off += n;
                }
                return data;
            }
        }

        private static FontFamily[] LoadFont(byte[] data)
        {
            GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
            fontPins.Add(pin);
            PrivateFontCollection pfc = new PrivateFontCollection();
            pfc.AddMemoryFont(pin.AddrOfPinnedObject(), data.Length);
            fontCollections.Add(pfc);
            return pfc.Families;
        }

        private static FontFamily PickFamily(FontFamily[] families, string exact, string alt)
        {
            if (families == null || families.Length == 0) return null;
            for (int i = 0; i < families.Length; i++)
                if (string.Equals(families[i].Name, exact, StringComparison.OrdinalIgnoreCase)) return families[i];
            for (int i = 0; i < families.Length; i++)
                if (string.Equals(families[i].Name, alt, StringComparison.OrdinalIgnoreCase)) return families[i];
            for (int i = 0; i < families.Length; i++)
                if (families[i].Name.IndexOf(exact, StringComparison.OrdinalIgnoreCase) >= 0) return families[i];
            return families[0];
        }

        private static string[] InstalledFamilyNames()
        {
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    string[] names = new string[ifc.Families.Length];
                    for (int i = 0; i < names.Length; i++) names[i] = ifc.Families[i].Name;
                    return names;
                }
            }
            catch { return new string[0]; }
        }

        private static bool HasFamily(string[] names, string name)
        {
            for (int i = 0; i < names.Length; i++)
                if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static Font MakeFont(string key, FontFamily fam, float pt, FontStyle style)
        {
            Font cached;
            if (fontCache.TryGetValue(key, out cached)) return cached;
            Font f = null;
            if (fam != null)
            {
                try
                {
                    FontStyle use = style;
                    if (!fam.IsStyleAvailable(use))
                    {
                        if (fam.IsStyleAvailable(FontStyle.Regular)) use = FontStyle.Regular;
                        else use = FontStyle.Bold;
                    }
                    f = new Font(fam, pt, use, GraphicsUnit.Point);
                }
                catch { f = null; }
            }
            if (f == null) f = new Font(bodyFamily, pt, style, GraphicsUnit.Point);
            fontCache[key] = f;
            return f;
        }

        /// <summary>品牌字 / 展示字：Inter Display SemiBold（SIL OFL 1.1）。</summary>
        public static Font Display(float pt)
        {
            EnsureFonts();
            if (famDisplay != null) return MakeFont("D" + pt.ToString("0.##", CultureInfo.InvariantCulture), famDisplay, pt, FontStyle.Regular);
            try { return new Font("Segoe UI", pt, FontStyle.Bold, GraphicsUnit.Point); }
            catch { return new Font(bodyFamily, pt, FontStyle.Bold, GraphicsUnit.Point); }
        }

        /// <summary>正文：系统微软雅黑 UI（优先保证小字号中文可读性；常规 / 粗体由系统字体提供，缺失时回落系统无衬线字体）。</summary>
        public static Font Body(float pt, bool bold)
        {
            EnsureFonts();
            if (pt < 8.25f) pt = 8.25f;
            Font c;
            string key = "B" + pt.ToString("0.##", CultureInfo.InvariantCulture) + (bold ? "b" : "");
            if (fontCache.TryGetValue(key, out c)) return c;
            Font f = null;
            try { f = new Font(bodyFamily, pt, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
            catch { f = null; }
            if (f == null)
            {
                try { f = new Font("Microsoft YaHei UI", pt, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
                catch { f = new Font("Microsoft YaHei", pt, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
            }
            fontCache[key] = f;
            return f;
        }

        /// <summary>等宽标签：JetBrains Mono。</summary>
        public static Font Mono(float pt, bool bold)
        {
            EnsureFonts();
            if (pt < 8f) pt = 8f;
            return MakeFont("M" + pt.ToString("0.##", CultureInfo.InvariantCulture) + (bold ? "b" : ""), famMono, pt, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        // ---------- 绘制辅助 ----------

        public static void Fill(Graphics g, Color c, Rectangle r)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, r);
        }

        public static void Frame(Graphics g, Color c, Rectangle r)
        {
            using (Pen p = new Pen(c, 1f)) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
        }

        /// <summary>生成圆角矩形路径（半径以像素计）。</summary>
        public static GraphicsPath RoundPath(Rectangle r, int radiusPx)
        {
            return RoundPath(new RectangleF(r.X, r.Y, r.Width, r.Height), (float)Math.Max(0, radiusPx));
        }

        /// <summary>生成圆角矩形路径（浮点坐标，使用三次贝塞尔近似四分之一圆，曲线更顺滑）。</summary>
        public static GraphicsPath RoundPath(RectangleF r, float radiusPx)
        {
            GraphicsPath p = new GraphicsPath();
            if (r.Width <= 0f || r.Height <= 0f) return p;
            float rad = Math.Min(Math.Max(0f, radiusPx), Math.Min(r.Width, r.Height) / 2f);
            if (rad <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }
            float d = rad * 2f;
            p.AddArc(r.X, r.Y, d, d, 180f, 90f);
            p.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            p.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
            p.CloseFigure();
            return p;
        }

        /// <summary>圆角实心填充；radiusPx 为像素半径（用 S(RadControl) 等换算）。</summary>
        public static void FillRound(Graphics g, Color c, Rectangle r, int radiusPx)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            if (radiusPx <= 0) { Fill(g, c, r); return; }
            SmoothingMode old = g.SmoothingMode;
            PixelOffsetMode oldPx = g.PixelOffsetMode;
            CompositingQuality oldCq = g.CompositingQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            using (GraphicsPath p = RoundPath(r, radiusPx))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
            g.SmoothingMode = old;
            g.PixelOffsetMode = oldPx;
            g.CompositingQuality = oldCq;
        }

        /// <summary>圆角 1px 描边（按半像素内缩绘制，边缘均匀不发虚）。</summary>
        public static void FrameRound(Graphics g, Color c, Rectangle r, int radiusPx)
        {
            if (r.Width <= 1 || r.Height <= 1) return;
            if (radiusPx <= 0) { Frame(g, c, r); return; }
            SmoothingMode old = g.SmoothingMode;
            PixelOffsetMode oldPx = g.PixelOffsetMode;
            CompositingQuality oldCq = g.CompositingQuality;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            RectangleF fr = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            using (GraphicsPath p = RoundPath(fr, Math.Max(0f, radiusPx - 0.5f)))
            using (Pen pen = new Pen(c, 1f))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPath(pen, p);
            }
            g.SmoothingMode = old;
            g.PixelOffsetMode = oldPx;
            g.CompositingQuality = oldCq;
        }

        /// <summary>在圆角矩形内部左侧画一条竖向强调条（自动裁掉超出圆角的部分）。</summary>
        public static void FillRoundLeftAccent(Graphics g, Color c, Rectangle r, int widthPx, int radiusPx)
        {
            if (widthPx <= 0 || r.Width <= 0 || r.Height <= 0) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            GraphicsState st = g.Save();
            using (GraphicsPath p = RoundPath(r, radiusPx))
            {
                g.SetClip(p, CombineMode.Intersect);
                Fill(g, c, new Rectangle(r.X, r.Y, widthPx, r.Height));
            }
            g.Restore(st);
            g.SmoothingMode = old;
        }

        public static void FillEllipse(Graphics g, Color c, Rectangle r)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, r);
            g.SmoothingMode = old;
        }

        public static void HLine(Graphics g, Color c, int x1, int x2, int y)
        {
            using (Pen p = new Pen(c, 1f)) g.DrawLine(p, x1, y, x2, y);
        }

        public static void VLine(Graphics g, Color c, int x, int y1, int y2)
        {
            using (Pen p = new Pen(c, 1f)) g.DrawLine(p, x, y1, x, y2);
        }

        public static void Text(Graphics g, string text, Font font, Rectangle rect, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text, font, rect, color, flags);
        }

        public static int TextW(Graphics g, string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue), FSingle).Width;
        }

        /// <summary>带字距的文本宽度（用于品牌字标）。</summary>
        public static int TrackedTextW(Graphics g, string text, Font font, int trackingPx)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            int w = 0;
            for (int i = 0; i < text.Length; i++)
            {
                w += TextRenderer.MeasureText(g, text.Substring(i, 1), font, new Size(int.MaxValue, int.MaxValue), FSingle).Width;
                if (i < text.Length - 1) w += trackingPx;
            }
            return w;
        }

        /// <summary>逐字绘制带字距的文本，基线一致、清晰锐利（用于品牌字标）。</summary>
        public static void TrackedText(Graphics g, string text, Font font, Rectangle rect, Color color, int trackingPx, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return;
            int x = rect.X;
            for (int i = 0; i < text.Length; i++)
            {
                string ch = text.Substring(i, 1);
                int cw = TextRenderer.MeasureText(g, ch, font, new Size(int.MaxValue, int.MaxValue), FSingle).Width;
                TextRenderer.DrawText(g, ch, font, new Rectangle(x, rect.Y, cw + 2, rect.Height), color, flags);
                x += cw + trackingPx;
            }
        }

        public static Size TextSize(Graphics g, string text, Font font, int width, TextFormatFlags flags)
        {
            return TextRenderer.MeasureText(g, text, font, new Size(width, int.MaxValue), flags);
        }

        public static int LineH(Graphics g, Font font)
        {
            return TextRenderer.MeasureText(g, "国Ag", font, new Size(int.MaxValue, int.MaxValue), FSingle).Height;
        }

        /// <summary>把文本裁剪到指定矩形内，超出时末尾加省略号。</summary>
        public static string FitText(Graphics g, string text, Font font, int width, int height, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text) || width <= 0 || height <= 0) return "";
            Size full = TextRenderer.MeasureText(g, text, font, new Size(width, int.MaxValue), flags);
            if (full.Height <= height) return text;
            int lo = 0, hi = text.Length, best = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                string cand = text.Substring(0, mid).TrimEnd() + "…";
                Size sz = TextRenderer.MeasureText(g, cand, font, new Size(width, int.MaxValue), flags);
                if (sz.Height <= height) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            if (best <= 0) return "…";
            return text.Substring(0, best).TrimEnd() + "…";
        }

        public static Color Blend(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color WithAlpha(Color c, int alpha)
        {
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            return Color.FromArgb(alpha, c.R, c.G, c.B);
        }

        // ---------- 时间格式 ----------

        public static string FormatTime(long utcMs, bool withDateIfOld)
        {
            DateTime local = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(utcMs).ToLocalTime();
            DateTime now = DateTime.Now;
            if (local.Date == now.Date) return local.ToString("HH:mm");
            if (withDateIfOld)
            {
                if (local.Year == now.Year) return local.ToString("MM-dd");
                return local.ToString("yy-MM-dd");
            }
            return local.ToString("HH:mm");
        }

        public static string FormatFullTime(long utcMs)
        {
            DateTime local = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(utcMs).ToLocalTime();
            return local.ToString("yyyy-MM-dd HH:mm");
        }
    }

    /// <summary>线性线条图标，16×16 网格，1px 细线风格。</summary>
    internal static class Icons
    {
        public static void Draw(Graphics g, string name, RectangleF box, Color color, float stroke)
        {
            float scale = Math.Min(box.Width, box.Height) / 16f;
            if (scale <= 0f) return;
            GraphicsState state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TranslateTransform(box.X, box.Y);
                g.ScaleTransform(scale, scale);
                float pw = stroke / scale;
                using (Pen p = new Pen(color, pw))
                using (SolidBrush b = new SolidBrush(color))
                {
                    p.StartCap = LineCap.Flat;
                    p.EndCap = LineCap.Flat;
                    p.LineJoin = LineJoin.Miter;
                    p.MiterLimit = 2.5f;
                    switch (name)
                    {
                        case "close":
                            g.DrawLine(p, 4.2f, 4.2f, 11.8f, 11.8f);
                            g.DrawLine(p, 11.8f, 4.2f, 4.2f, 11.8f);
                            break;
                        case "tune":
                            g.DrawLine(p, 2.4f, 4.2f, 13.6f, 4.2f);
                            g.DrawLine(p, 2.4f, 8f, 13.6f, 8f);
                            g.DrawLine(p, 2.4f, 11.8f, 13.6f, 11.8f);
                            g.FillRectangle(b, 4.6f, 2.8f, 2.8f, 2.8f);
                            g.FillRectangle(b, 9.4f, 6.6f, 2.8f, 2.8f);
                            g.FillRectangle(b, 6.2f, 10.4f, 2.8f, 2.8f);
                            break;
                        case "pin":
                            g.DrawLine(p, 4.6f, 2.8f, 11.4f, 2.8f);
                            g.DrawPolygon(p, new PointF[] {
                                new PointF(5.6f, 2.8f), new PointF(10.4f, 2.8f), new PointF(10.1f, 5.2f),
                                new PointF(11.9f, 8.1f), new PointF(4.1f, 8.1f), new PointF(5.9f, 5.2f) });
                            g.DrawLine(p, 8f, 8.1f, 8f, 13.6f);
                            break;
                        case "desktop":
                            g.DrawRectangle(p, 2.2f, 3f, 11.6f, 7.8f);
                            g.DrawLine(p, 8f, 10.8f, 8f, 13.4f);
                            g.DrawLine(p, 5.2f, 13.4f, 10.8f, 13.4f);
                            break;
                        case "bookmark":
                            g.DrawPolygon(p, new PointF[] {
                                new PointF(4.4f, 2.8f), new PointF(11.6f, 2.8f), new PointF(11.6f, 13.4f),
                                new PointF(8f, 10.5f), new PointF(4.4f, 13.4f) });
                            break;
                        case "copy":
                            g.DrawRectangle(p, 5.6f, 5.6f, 7.6f, 7.6f);
                            g.DrawLines(p, new PointF[] {
                                new PointF(10.4f, 5.6f), new PointF(10.4f, 2.8f), new PointF(2.8f, 2.8f),
                                new PointF(2.8f, 10.4f), new PointF(5.6f, 10.4f) });
                            break;
                        case "trash":
                            g.DrawLine(p, 2.8f, 4.4f, 13.2f, 4.4f);
                            g.DrawLines(p, new PointF[] { new PointF(6f, 4.4f), new PointF(6f, 2.8f), new PointF(10f, 2.8f), new PointF(10f, 4.4f) });
                            g.DrawLines(p, new PointF[] { new PointF(4.4f, 4.4f), new PointF(5.2f, 13.4f), new PointF(10.8f, 13.4f), new PointF(11.6f, 4.4f) });
                            g.DrawLine(p, 6.8f, 6.9f, 6.8f, 11.1f);
                            g.DrawLine(p, 9.2f, 6.9f, 9.2f, 11.1f);
                            break;
                        case "edit":
                            g.DrawPolygon(p, new PointF[] {
                                new PointF(2.8f, 13.2f), new PointF(3.5f, 10.1f), new PointF(10.6f, 3f),
                                new PointF(12.9f, 5.3f), new PointF(5.8f, 12.4f) });
                            g.DrawLine(p, 9.2f, 4.4f, 11.5f, 6.7f);
                            break;
                        case "plus":
                            g.DrawLine(p, 8f, 3.2f, 8f, 12.8f);
                            g.DrawLine(p, 3.2f, 8f, 12.8f, 8f);
                            break;
                        case "minus":
                            g.DrawLine(p, 3.2f, 8f, 12.8f, 8f);
                            break;
                        case "check":
                            g.DrawLines(p, new PointF[] { new PointF(2.8f, 8.3f), new PointF(6.4f, 11.9f), new PointF(13.2f, 4.6f) });
                            break;
                        case "pause":
                            g.FillRectangle(b, 4.3f, 3.4f, 2.6f, 9.2f);
                            g.FillRectangle(b, 9.1f, 3.4f, 2.6f, 9.2f);
                            break;
                        case "play":
                            g.FillPolygon(b, new PointF[] { new PointF(5f, 3.2f), new PointF(12.4f, 8f), new PointF(5f, 12.8f) });
                            break;
                        case "clipboard":
                            g.DrawRectangle(p, 3.4f, 3.2f, 9.2f, 10.2f);
                            g.DrawLines(p, new PointF[] { new PointF(6f, 3.2f), new PointF(6f, 2f), new PointF(10f, 2f), new PointF(10f, 3.2f) });
                            g.DrawLine(p, 5.8f, 7f, 10.2f, 7f);
                            g.DrawLine(p, 5.8f, 9.4f, 10.2f, 9.4f);
                            g.DrawLine(p, 5.8f, 11.6f, 8.6f, 11.6f);
                            break;
                        case "note":
                            g.DrawLines(p, new PointF[] {
                                new PointF(3.4f, 2.6f), new PointF(9.8f, 2.6f), new PointF(12.6f, 5.4f),
                                new PointF(12.6f, 13.4f), new PointF(3.4f, 13.4f), new PointF(3.4f, 2.6f) });
                            g.DrawLines(p, new PointF[] { new PointF(9.8f, 2.6f), new PointF(9.8f, 5.4f), new PointF(12.6f, 5.4f) });
                            g.DrawLine(p, 5.8f, 8.2f, 10.2f, 8.2f);
                            g.DrawLine(p, 5.8f, 10.6f, 9f, 10.6f);
                            break;
                        case "send":
                            g.DrawPolygon(p, new PointF[] {
                                new PointF(2.2f, 8.0f), new PointF(13.8f, 2.4f), new PointF(9.6f, 13.6f), new PointF(7.2f, 9.2f) });
                            g.DrawLine(p, 7.2f, 9.2f, 13.8f, 2.4f);
                            break;
                        case "refresh":
                            g.DrawArc(p, 2.6f, 2.6f, 10.8f, 10.8f, 35f, 290f);
                            g.DrawLines(p, new PointF[] { new PointF(9.6f, 5.0f), new PointF(12.3f, 5.0f), new PointF(12.3f, 2.3f) });
                            break;
                        case "wifi":
                            g.FillRectangle(b, 7.1f, 11.2f, 1.8f, 1.8f);
                            g.DrawArc(p, 5.3f, 9.4f, 5.4f, 5.4f, 225f, 90f);
                            g.DrawArc(p, 3.2f, 7.3f, 9.6f, 9.6f, 225f, 90f);
                            g.DrawArc(p, 1.1f, 5.2f, 13.8f, 13.8f, 225f, 90f);
                            break;
                        case "phone":
                            g.DrawRectangle(p, 4.8f, 2.2f, 6.4f, 11.6f);
                            g.DrawLine(p, 7.0f, 11.6f, 9.0f, 11.6f);
                            break;
                        case "laptop":
                            g.DrawRectangle(p, 3.2f, 3.6f, 9.6f, 6.4f);
                            g.DrawLines(p, new PointF[] {
                                new PointF(3.2f, 10.0f), new PointF(1.8f, 12.6f), new PointF(14.2f, 12.6f), new PointF(12.8f, 10.0f) });
                            break;
                        case "server":
                            g.DrawRectangle(p, 2.8f, 2.6f, 10.4f, 4.4f);
                            g.DrawRectangle(p, 2.8f, 9.0f, 10.4f, 4.4f);
                            g.FillRectangle(b, 4.8f, 4.2f, 1.4f, 1.4f);
                            g.FillRectangle(b, 4.8f, 10.6f, 1.4f, 1.4f);
                            g.DrawLine(p, 8.4f, 4.9f, 11.2f, 4.9f);
                            g.DrawLine(p, 8.4f, 11.3f, 11.2f, 11.3f);
                            break;
                        case "globe":
                            g.DrawEllipse(p, 2.4f, 2.4f, 11.2f, 11.2f);
                            g.DrawEllipse(p, 5.7f, 2.4f, 4.6f, 11.2f);
                            g.DrawLine(p, 2.4f, 8f, 13.6f, 8f);
                            g.DrawLine(p, 3.5f, 5.2f, 12.5f, 5.2f);
                            g.DrawLine(p, 3.5f, 10.8f, 12.5f, 10.8f);
                            break;
                        case "download":
                            g.DrawLine(p, 8f, 2.6f, 8f, 10.2f);
                            g.DrawLines(p, new PointF[] { new PointF(5.2f, 7.6f), new PointF(8f, 10.4f), new PointF(10.8f, 7.6f) });
                            g.DrawLines(p, new PointF[] { new PointF(3f, 11.2f), new PointF(3f, 13.4f), new PointF(13f, 13.4f), new PointF(13f, 11.2f) });
                            break;
                        case "orb":
                            g.DrawEllipse(p, 2.6f, 2.6f, 10.8f, 10.8f);
                            g.FillEllipse(b, 6.2f, 6.2f, 3.6f, 3.6f);
                            break;
                        case "collapse":
                            // 收起为贴边小球：向右收拢的箭头 + 边缘竖线
                            g.DrawLine(p, 2.6f, 8f, 9.6f, 8f);
                            g.DrawLines(p, new PointF[] { new PointF(6.6f, 5f), new PointF(9.8f, 8f), new PointF(6.6f, 11f) });
                            g.DrawLine(p, 12.8f, 3f, 12.8f, 13f);
                            break;
                        case "external":
                            g.DrawLines(p, new PointF[] { new PointF(8.8f, 2.8f), new PointF(2.8f, 2.8f), new PointF(2.8f, 13.2f), new PointF(13.2f, 13.2f), new PointF(13.2f, 10.6f) });
                            g.DrawLine(p, 7.2f, 8.8f, 13.4f, 2.6f);
                            g.DrawLines(p, new PointF[] { new PointF(9.6f, 2.6f), new PointF(13.4f, 2.6f), new PointF(13.4f, 6.4f) });
                            break;
                        default:
                            break;
                    }
                }
            }
            finally { g.Restore(state); }
        }
    }
}

