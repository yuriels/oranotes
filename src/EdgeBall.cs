using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OraNotes
{
    /// <summary>
    /// 贴边悬浮球：小框临时收起后留在屏幕左/右边缘的小圆球。
    /// 单击展开小框；上下拖动后松手自动吸附到最近的屏幕边缘并记住位置；右键弹出菜单。
    /// 浮动置顶模式下为顶层置顶窗口，仅桌面模式下挂到桌面层（与主窗口一致）。
    /// </summary>
    internal class EdgeBallForm : Form
    {
        public const int BallLogical = 56;

        public event Action RestoreRequested;
        public event Action HideRequested;
        public event Action SendRequested;
        public event Action SettingsRequested;
        public event Action ExitRequested;
        public event Action<int, int> Moved;

        private int size;
        private int ballX, ballY;
        private bool visible;
        private bool everShown;
        private bool topMostNow;
        private bool attached;
        private IntPtr host = IntPtr.Zero;
        private bool hover;
        private bool dragging, dragMoved;
        private Point dragStartCursor;
        private int dragStartX, dragStartY;

        public EdgeBallForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = false;
            Text = "oranotes";
            BackColor = Sufeng.Paper;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Opaque | ControlStyles.Selectable, true);
            size = Sufeng.S(BallLogical);
            Size = new Size(size, size);
            Location = new Point(-32000, -32000);
            Cursor = Cursors.Hand;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public bool BallVisible { get { return visible; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyChrome();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated) Native.SetWindowRoundRegion(Handle, Width, Height, Math.Min(Width, Height) / 2);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Opaque 样式下不擦背景，由 OnPaint 整面绘制
        }

        private void ApplyChrome()
        {
            if (!IsHandleCreated) return;
            Native.SetWindowRoundRegion(Handle, Width, Height, Math.Min(Width, Height) / 2);
        }

        private bool TryAttachDesktop()
        {
            IntPtr h = Native.FindDesktopHost();
            if (h == IntPtr.Zero) return false;
            int ox, oy;
            bool ok = Native.AttachToDesktop(Handle, h, ballX, ballY, size, size, true, out ox, out oy);
            if (ok) { host = h; attached = true; }
            return ok;
        }

        /// <summary>显示悬浮球并贴到某个屏幕的左右边缘。</summary>
        public void ShowBall(bool topMostMode, bool hasSavedPos, int savedX, int savedY)
        {
            size = Sufeng.S(BallLogical);
            if (Width != size || Height != size) Size = new Size(size, size);
            if (hasSavedPos)
            {
                Rectangle wa = Screen.FromPoint(new Point(savedX + size / 2, savedY + size / 2)).WorkingArea;
                int sx, sy;
                BallGeometry.Snap(savedX, savedY, size, wa.Left, wa.Top, wa.Width, wa.Height, out sx, out sy);
                ballX = sx; ballY = sy;
            }
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                ballX = wa.Right - size;
                ballY = wa.Top + (wa.Height - size) / 2;
            }
            topMostNow = topMostMode;
            visible = true;
            Location = new Point(ballX, ballY);
            if (!everShown)
            {
                everShown = true;
                Show();
            }
            if (topMostMode)
            {
                attached = false;
                host = IntPtr.Zero;
                Native.DetachFromDesktop(Handle, ballX, ballY, size, size, true, true);
                Native.PlaceTopLevel(Handle, ballX, ballY, size, size, true, true);
                Native.ShowWindow(Handle, Native.SW_SHOWNA);
            }
            else
            {
                if (!TryAttachDesktop())
                {
                    attached = false;
                    host = IntPtr.Zero;
                    Native.DetachFromDesktop(Handle, ballX, ballY, size, size, false, true);
                    Native.ShowWindow(Handle, Native.SW_SHOWNA);
                }
            }
            ApplyChrome();
            Invalidate();
        }

        public void HideBall()
        {
            visible = false;
            dragging = false;
            dragMoved = false;
            if (IsHandleCreated) Native.ShowWindow(Handle, Native.SW_HIDE);
        }

        public void RefreshTheme()
        {
            if (!visible) return;
            ApplyChrome();
            Invalidate();
        }

        /// <summary>仅桌面模式下桌面层（WorkerW）丢失时由主窗口的 HouseTick 调用，重新挂回桌面层。</summary>
        public void HouseTick(bool topMostMode)
        {
            if (!visible || !IsHandleCreated) return;
            if (topMostMode)
            {
                if (attached)
                {
                    attached = false;
                    host = IntPtr.Zero;
                    ApplyChrome();
                    MoveNative();
                }
                return;
            }
            bool lost = !attached || host == IntPtr.Zero || !Native.IsWindow(Handle) || !Native.IsWindow(host) || Native.GetParent(Handle) != host;
            if (!lost) return;
            if (!TryAttachDesktop())
            {
                attached = false;
                host = IntPtr.Zero;
                Native.DetachFromDesktop(Handle, ballX, ballY, size, size, false, visible);
                Native.ShowWindow(Handle, Native.SW_SHOWNA);
            }
            ApplyChrome();
            Invalidate();
        }

        private void MoveNative()
        {
            if (!IsHandleCreated) return;
            if (attached) Native.MoveInDesktop(Handle, host, ballX, ballY, size, size, visible);
            else Native.PlaceTopLevel(Handle, ballX, ballY, size, size, topMostNow, visible);
        }

        private void ClampDragging()
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            int maxX = Math.Max(vs.Left, vs.Right - size);
            int maxY = Math.Max(vs.Top, vs.Bottom - size);
            if (ballX < vs.Left) ballX = vs.Left;
            if (ballX > maxX) ballX = maxX;
            if (ballY < vs.Top) ballY = vs.Top;
            if (ballY > maxY) ballY = maxY;
        }

        private void SnapCurrent()
        {
            Rectangle wa = Screen.FromPoint(new Point(ballX + size / 2, ballY + size / 2)).WorkingArea;
            int sx, sy;
            BallGeometry.Snap(ballX, ballY, size, wa.Left, wa.Top, wa.Width, wa.Height, out sx, out sy);
            ballX = sx; ballY = sy;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false;
            if (!dragging) Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                ShowBallMenu();
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragMoved = false;
                dragStartCursor = Cursor.Position;
                dragStartX = ballX;
                dragStartY = ballY;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            Point cur = Cursor.Position;
            int dx = cur.X - dragStartCursor.X;
            int dy = cur.Y - dragStartCursor.Y;
            if (!dragMoved && (Math.Abs(dx) >= 3 || Math.Abs(dy) >= 3)) dragMoved = true;
            if (dragMoved)
            {
                ballX = dragStartX + dx;
                ballY = dragStartY + dy;
                ClampDragging();
                MoveNative();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !dragging) return;
            dragging = false;
            Capture = false;
            if (!dragMoved)
            {
                if (RestoreRequested != null) RestoreRequested();
                return;
            }
            SnapCurrent();
            MoveNative();
            if (Moved != null) Moved(ballX, ballY);
            Invalidate();
        }

        private void ShowBallMenu()
        {
            ContextMenuStrip m = MenuStyle.Create();
            ToolStripMenuItem expand = MenuStyle.Item("展开小框", delegate { if (RestoreRequested != null) RestoreRequested(); });
            expand.Font = Sufeng.Body(9.25f, true);
            m.Items.Add(expand);
            m.Items.Add(MenuStyle.Item("隐藏到托盘", delegate { if (HideRequested != null) HideRequested(); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(MenuStyle.Item("发送剪贴板内容…", delegate { if (SendRequested != null) SendRequested(); }));
            m.Items.Add(MenuStyle.Item("设置…", delegate { if (SettingsRequested != null) SettingsRequested(); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(MenuStyle.Item("退出 oranotes", delegate { if (ExitRequested != null) ExitRequested(); }));
            m.Closed += delegate
            {
                try { BeginInvoke(new MethodInvoker(delegate { try { m.Dispose(); } catch { } })); } catch { }
            };
            m.Show(Cursor.Position);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int W = Width, H = Height;
            if (W <= 0 || H <= 0) return;
            Sufeng.PaintWindow(e.Graphics, delegate(Graphics g) { PaintBall(g, W, H); });
        }

        private void PaintBall(Graphics g, int W, int H)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            RectangleF disc = new RectangleF(1f, 1f, W - 2f, H - 2f);
            // 统一的纸面圆球：浅色为白底，深色为墨蓝底，主色小圆点作品牌标记
            using (SolidBrush b = new SolidBrush(Sufeng.Card)) g.FillEllipse(b, disc);
            using (Pen shade = new Pen(Color.FromArgb(Sufeng.DarkMode ? 46 : 18, 0x1A, 0x22, 0x38)))
                g.DrawArc(shade, new RectangleF(2.5f, 2.5f, W - 5f, H - 5f), 20f, 140f);
            using (Pen ring = new Pen(Sufeng.LineStrong, 1f)) g.DrawEllipse(ring, new RectangleF(0.8f, 0.8f, W - 1.8f, H - 1.8f));
            if (hover)
            {
                using (Pen glow = new Pen(Sufeng.Violet, 2f)) g.DrawEllipse(glow, new RectangleF(1.4f, 1.4f, W - 2.8f, H - 2.8f));
            }

            // 与软件图标使用同一矢量标识。
            int mark = Sufeng.S(42);
            BrandMark.Draw(g, new RectangleF((W - mark) / 2f, (H - mark) / 2f, mark, mark), false, Sufeng.DarkMode ? Sufeng.VioletLight : BrandMark.Violet);
        }
    }
}

