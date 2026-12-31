using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace OraNotes
{
    internal enum ButtonKind
    {
        Primary,
        Danger,
        Outline,
        Ghost,
        DarkGhost
    }

    /// <summary>溯风 · 轻纸按钮：轻圆角、1px 细线、统一高度与状态。</summary>
    internal class SufButton : Control
    {
        private ButtonKind kind;
        private string icon;
        private bool hover;
        private bool pressed;
        private float hoverAmount;
        private readonly Timer hoverTimer = new Timer();

        private void AnimateHover()
        {
            if (!SystemInformation.IsMenuAnimationEnabled) { hoverAmount = hover ? 1f : 0f; Invalidate(); return; }
            hoverTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) hoverTimer.Dispose();
            base.Dispose(disposing);
        }

        public SufButton(string text, ButtonKind kind, string icon)
        {
            this.kind = kind;
            this.icon = icon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick | ControlStyles.StandardClick, false);
            hoverTimer.Interval = 16;
            hoverTimer.Tick += delegate {
                float target = hover && Enabled ? 1f : 0f;
                hoverAmount += (target - hoverAmount) * 0.35f;
                if (Math.Abs(target - hoverAmount) < 0.02f) { hoverAmount = target; hoverTimer.Stop(); }
                Invalidate();
            };
            Text = text;
            Font = Sufeng.Body(8.75f, true);
            Cursor = Cursors.Hand;
            TabStop = true;
            BackColor = Sufeng.Paper;
            ForeColor = Sufeng.Ink;
        }

        public ButtonKind Kind { get { return kind; } set { kind = value; Invalidate(); } }
        public string IconName { get { return icon; } set { icon = value; Invalidate(); } }

        public void SetKind(ButtonKind k) { kind = k; Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { hover = true; AnimateHover(); Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; AnimateHover(); Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { pressed = true; Focus(); Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (Enabled && pressed && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            {
                pressed = false;
                Invalidate();
                OnClick(EventArgs.Empty);
            }
            else { pressed = false; Invalidate(); }
            base.OnMouseUp(e);
        }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Sufeng.BeginPaint(g);
            Rectangle r = ClientRectangle;
            Sufeng.Fill(g, BackColor, r);
            Color bg = Color.Empty, fg = Sufeng.Ink, border = Color.Empty;
            bool fill = true;
            switch (kind)
            {
                case ButtonKind.Primary:
                    fill = true;
                    bg = !Enabled ? Sufeng.Paper2 : (pressed ? Sufeng.VioletPressed : (hover ? Sufeng.VioletDeep : Sufeng.Violet));
                    fg = !Enabled ? Sufeng.MutedLight : Sufeng.White;
                    break;
                case ButtonKind.Danger:
                    fill = true;
                    bg = !Enabled ? Sufeng.Paper2 : (pressed ? Sufeng.CoralFillPressed : (hover ? Sufeng.CoralFillHover : Sufeng.CoralFill));
                    fg = !Enabled ? Sufeng.MutedLight : Sufeng.White;
                    break;
                case ButtonKind.Outline:
                    fill = true;
                    bg = hover || pressed ? Sufeng.Selected : (Focused ? Sufeng.Selected : Sufeng.Card);
                    border = hover || Focused ? Sufeng.Violet : Sufeng.FieldLine;
                    fg = hover || Focused ? Sufeng.AccentText : Sufeng.Ink;
                    break;
                case ButtonKind.Ghost:
                    fill = hover || pressed;
                    bg = pressed ? Sufeng.Paper2 : Sufeng.Hover;
                    border = Color.Empty;
                    fg = hover || pressed ? Sufeng.Ink : Sufeng.Muted;
                    break;
                default: // DarkGhost
                    fill = hover || pressed;
                    bg = pressed ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(30, 255, 255, 255);
                    border = Color.FromArgb(48, 255, 255, 255);
                    fg = Sufeng.White;
                    break;
            }
            if (Enabled && !pressed)
            {
                if (kind == ButtonKind.Primary) bg = Sufeng.Blend(Sufeng.Violet, Sufeng.VioletDeep, hoverAmount);
                if (kind == ButtonKind.Danger) bg = Sufeng.Blend(Sufeng.CoralFill, Sufeng.CoralFillHover, hoverAmount);
                if (kind == ButtonKind.Outline) bg = Sufeng.Blend(Sufeng.Card, Sufeng.Selected, Focused ? 1f : hoverAmount);
            }
            if (pressed && Enabled) r = new Rectangle(r.X + 1, r.Y + 1, Math.Max(1, r.Width - 2), Math.Max(1, r.Height - 2));
            int rad = Sufeng.S(Sufeng.RadControl);
            if (fill) Sufeng.FillRound(g, bg, r, rad);
            if (border != Color.Empty) Sufeng.FrameRound(g, border, r, rad);
            if (!Enabled) fg = Sufeng.MutedLight;
            if (Focused && kind != ButtonKind.Primary && kind != ButtonKind.Danger)
            {
                Sufeng.FrameRound(g, Sufeng.WithAlpha(Sufeng.Violet, 110), new Rectangle(r.X - 1, r.Y - 1, r.Width + 1, r.Height + 1), Sufeng.S(Sufeng.RadControl) + 1);
            }

            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Font f = Font;
            int tw = Sufeng.TextW(g, Text, f);
            int iconSize = icon != null ? Sufeng.S(13) : 0;
            int gap = icon != null && Text.Length > 0 ? Sufeng.S(5) : 0;
            int total = iconSize + gap + tw;
            int x = r.X + Math.Max(0, (r.Width - total) / 2);
            if (icon != null)
            {
                float iy = r.Y + (r.Height - iconSize) / 2f;
                Icons.Draw(g, icon, new RectangleF(x, iy, iconSize, iconSize), fg, Sufeng.SF(1.5f));
                x += iconSize + gap;
            }
            if (Text.Length > 0)
            {
                Rectangle tr = new Rectangle(x, r.Y, r.Right - x, r.Height);
                Sufeng.Text(g, Text, f, tr, fg, Sufeng.FSingleVC | TextFormatFlags.Left);
            }
        }
    }

    internal class SufengColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder { get { return Sufeng.Line; } }
        public override Color MenuItemBorder { get { return Sufeng.Selected; } }
        public override Color MenuItemSelected { get { return Sufeng.Selected; } }
        public override Color MenuItemSelectedGradientBegin { get { return Sufeng.Selected; } }
        public override Color MenuItemSelectedGradientEnd { get { return Sufeng.Selected; } }
        public override Color MenuItemPressedGradientBegin { get { return Sufeng.Selected; } }
        public override Color MenuItemPressedGradientEnd { get { return Sufeng.Selected; } }
        public override Color ToolStripDropDownBackground { get { return Sufeng.Card; } }
        public override Color ImageMarginGradientBegin { get { return Sufeng.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Sufeng.Card; } }
        public override Color ImageMarginGradientEnd { get { return Sufeng.Card; } }
        public override Color SeparatorDark { get { return Sufeng.Divider; } }
        public override Color SeparatorLight { get { return Sufeng.Divider; } }
        public override Color ToolStripBorder { get { return Sufeng.Line; } }
    }

    internal class SufengMenuRenderer : ToolStripProfessionalRenderer
    {
        public SufengMenuRenderer() : base(new SufengColorTable()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            Sufeng.Fill(e.Graphics, Sufeng.Card, new Rectangle(Point.Empty, e.ToolStrip.Size));
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width, e.ToolStrip.Height);
            Sufeng.Frame(e.Graphics, Sufeng.Line, r);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled) return;
            Rectangle r = new Rectangle(Sufeng.S(4), 1, e.Item.Width - Sufeng.S(8), e.Item.Height - 2);
            if (e.Item.Pressed || e.Item.Selected) Sufeng.FillRound(e.Graphics, Sufeng.Selected, r, Sufeng.S(Sufeng.RadBadge));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled) e.TextColor = Sufeng.MutedLight;
            else e.TextColor = Sufeng.Ink;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            Sufeng.HLine(e.Graphics, Sufeng.Divider, Sufeng.S(10), e.Item.Width - Sufeng.S(10), y);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle b = e.ImageRectangle;
            int sz = Sufeng.S(12);
            int x = b.X + (b.Width - sz) / 2;
            int y = e.Item.Height / 2 - sz / 2;
            Icons.Draw(e.Graphics, "check", new RectangleF(x, y, sz, sz), Sufeng.Violet, Sufeng.SF(1.7f));
        }
    }

    internal static class MenuStyle
    {
        public static ContextMenuStrip Create()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new SufengMenuRenderer();
            m.BackColor = Sufeng.Card;
            m.ForeColor = Sufeng.Ink;
            m.Font = Sufeng.Body(9f, false);
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            m.Padding = new Padding(0, Sufeng.S(5), 0, Sufeng.S(5));
            m.DropShadowEnabled = true;
            return m;
        }

        public static ToolStripMenuItem Item(string text, EventHandler onClick)
        {
            ToolStripMenuItem it = new ToolStripMenuItem(text);
            it.ForeColor = Sufeng.Ink;
            it.Padding = new Padding(Sufeng.S(2), Sufeng.S(6), Sufeng.S(12), Sufeng.S(6));
            it.AutoSize = true;
            if (onClick != null) it.Click += onClick;
            return it;
        }
    }
}
