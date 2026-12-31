using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace OraNotes
{
    /// <summary>溯风对话框基类：墨色标题条、黄色方块、1px 外框，可拖动、可点右上角关闭。</summary>
    internal abstract class SufengDialog : Form
    {
        protected string DialogTitle;
        protected string DialogMono;
        protected int HeaderH;
        protected Rectangle CloseRect;
        private bool closeHover;
        private bool dragging;
        private Point dragOffset;

        protected SufengDialog(string title, string mono, int logicalW, int logicalH)
        {
            DialogTitle = title;
            DialogMono = mono;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Sufeng.S(logicalW), Sufeng.S(logicalH));
            BackColor = Sufeng.Paper;
            HeaderH = Sufeng.S(48);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
            UpdateCloseRect();
        }

        protected void UpdateCloseRect()
        {
            int bs = Sufeng.S(30);
            CloseRect = new Rectangle(ClientSize.Width - Sufeng.S(12) - bs, (HeaderH - bs) / 2, bs, bs);
        }

        public static void PositionFor(Form dlg, Rectangle anchorScreen)
        {
            Rectangle wa = Screen.FromRectangle(anchorScreen).WorkingArea;
            int x = anchorScreen.X + (anchorScreen.Width - dlg.Width) / 2;
            int y = anchorScreen.Y + (anchorScreen.Height - dlg.Height) / 2;
            if (y < wa.Top + 8) y = wa.Top + 8;
            if (x < wa.Left + 8) x = wa.Left + 8;
            if (x + dlg.Width > wa.Right - 8) x = wa.Right - 8 - dlg.Width;
            if (y + dlg.Height > wa.Bottom - 8) y = wa.Bottom - 8 - dlg.Height;
            dlg.Location = new Point(x, y);
        }

        protected bool NativeRound;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyWindowChrome();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated) UpdateWindowChrome();
        }

        private void ApplyWindowChrome()
        {
            if (!IsHandleCreated) return;
            NativeRound = Native.ApplyNativeRoundCorners(Handle);
        }

        private void UpdateWindowChrome()
        {
            NativeRound = Native.ApplyNativeRoundCorners(Handle);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 不擦背景：由 OnPaint 整面填充，避免闪烁
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            Sufeng.PaintWindow(e.Graphics, delegate(Graphics g) { PaintDialog(g, W, H); });
        }

        private void PaintDialog(Graphics g, int W, int H)
        {
            Sufeng.Fill(g, Sufeng.Paper, new Rectangle(0, 0, W, H));
            Sufeng.FillHeaderBand(g, W, HeaderH);

            int sq = Sufeng.S(8);
            int sx = Sufeng.S(16);
            int sy = (HeaderH - sq) / 2;
            Sufeng.FillRound(g, Sufeng.Yellow, new Rectangle(sx, sy, sq, sq), Sufeng.S(2));

            Font ft = Sufeng.Body(11f, true);
            int tx = sx + sq + Sufeng.S(9);
            Sufeng.Text(g, DialogTitle, ft, new Rectangle(tx, 0, W - tx - Sufeng.S(52), HeaderH), Sufeng.White, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);

            if (closeHover) Sufeng.FillRound(g, Color.FromArgb(30, 255, 255, 255), CloseRect, Sufeng.S(Sufeng.RadControl));
            float isz = Sufeng.SF(14f);
            Icons.Draw(g, "close", new RectangleF(CloseRect.X + (CloseRect.Width - isz) / 2f, CloseRect.Y + (CloseRect.Height - isz) / 2f, isz, isz),
                closeHover ? Sufeng.White : Sufeng.TextOnDark, Sufeng.SF(1.5f));

            PaintBody(g);
            if (NativeRound) Sufeng.FrameRound(g, Sufeng.LineStrong, new Rectangle(0, 0, W, H), Sufeng.S(Sufeng.RadWindow));
            else Sufeng.Frame(g, Sufeng.LineStrong, new Rectangle(0, 0, W, H));
        }

        protected abstract void PaintBody(Graphics g);

        protected virtual void OnCloseClicked() { Close(); }
        protected virtual void OnEscape() { Close(); }
        protected virtual bool HandleDialogKey(KeyEventArgs e) { return false; }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnEscape();
                return;
            }
            if (HandleDialogKey(e))
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y >= 0 && e.Y < HeaderH)
            {
                if (CloseRect.Contains(e.Location)) { OnCloseClicked(); return; }
                dragging = true;
                dragOffset = new Point(Cursor.Position.X - Left, Cursor.Position.Y - Top);
                Capture = true;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging)
            {
                Point p = Cursor.Position;
                Location = new Point(p.X - dragOffset.X, p.Y - dragOffset.Y);
                return;
            }
            if (e.Y >= 0 && e.Y < HeaderH)
            {
                bool now = CloseRect.Contains(e.Location);
                if (now != closeHover) { closeHover = now; Invalidate(CloseRect); }
                Cursor = now ? Cursors.Hand : Cursors.SizeAll;
            }
            else if (closeHover)
            {
                closeHover = false;
                Invalidate(CloseRect);
                Cursor = Cursors.Default;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging) { dragging = false; Capture = false; }
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (closeHover && !dragging) { closeHover = false; Invalidate(CloseRect); }
            base.OnMouseLeave(e);
        }
    }

    // =====================================================================
    // 编辑随记对话框
    // =====================================================================
    internal class EditorDialog : SufengDialog
    {
        private TextBox box;
        private Label hint;
        private SufButton btnCancel;
        private SufButton btnSave;
        private bool showError;
        public string ResultText { get; private set; }

        public EditorDialog(string initialText) : base("编辑随记", "EDIT NOTE", 460, 390)
        {
            ResultText = initialText ?? "";
            int W = ClientSize.Width, H = ClientSize.Height;
            int cardX = Sufeng.S(16), cardY = Sufeng.S(60);
            int cardW = W - Sufeng.S(32);
            int footerLine = H - Sufeng.S(62);
            int cardH = footerLine - Sufeng.S(14) - cardY;

            box = new TextBox();
            box.Multiline = true;
            box.AcceptsReturn = true;
            box.AcceptsTab = false;
            box.BorderStyle = BorderStyle.None;
            box.ScrollBars = ScrollBars.None;
            box.BackColor = Sufeng.Card;
            box.ForeColor = Sufeng.Ink;
            box.Font = Sufeng.Body(10.5f, false);
            box.MaxLength = AppStore.MaxTextLength;
            box.Text = initialText ?? "";
            int pad = Sufeng.S(10);
            box.Bounds = new Rectangle(cardX + pad, cardY + pad, cardW - pad * 2 - Sufeng.S(2), cardH - pad * 2);
            box.TextChanged += delegate
            {
                if (hint != null) hint.Visible = box.TextLength == 0;
                if (showError && box.TextLength > 0) { showError = false; Invalidate(); }
            };
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && e.Control) { e.Handled = true; e.SuppressKeyPress = true; Save(); }
            };
            box.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right) ShowEditMenu();
            };

            hint = new Label();
            hint.Text = "写点什么…  比如待办、灵感、电话、地址";
            hint.Font = Sufeng.Body(10f, false);
            hint.ForeColor = Sufeng.Placeholder;
            hint.BackColor = Sufeng.Card;
            hint.AutoSize = true;
            hint.Location = new Point(box.Left + Sufeng.S(2), box.Top + Sufeng.S(2));
            hint.Cursor = Cursors.IBeam;
            hint.Visible = box.TextLength == 0;
            hint.Click += delegate { box.Focus(); };

            btnSave = new SufButton("保存修改", ButtonKind.Primary, null);
            btnSave.Bounds = new Rectangle(W - Sufeng.S(16) - Sufeng.S(94), H - Sufeng.S(50), Sufeng.S(94), Sufeng.S(32));
            btnCancel = new SufButton("取消", ButtonKind.Ghost, null);
            btnCancel.Bounds = new Rectangle(btnSave.Left - Sufeng.S(8) - Sufeng.S(64), H - Sufeng.S(50), Sufeng.S(64), Sufeng.S(32));
            btnSave.Click += delegate { Save(); };
            btnCancel.Click += delegate { Close(); };

            Controls.Add(box);
            Controls.Add(hint);
            hint.BringToFront();
            Controls.Add(btnSave);
            Controls.Add(btnCancel);
            UpdateCloseRect();
        }

        private void ShowEditMenu()
        {
            ContextMenuStrip m = MenuStyle.Create();
            ToolStripMenuItem cut = MenuStyle.Item("剪切", delegate { if (box.SelectionLength > 0) box.Cut(); });
            ToolStripMenuItem copy = MenuStyle.Item("复制", delegate { if (box.SelectionLength > 0) box.Copy(); });
            ToolStripMenuItem paste = MenuStyle.Item("粘贴", delegate { try { if (Clipboard.ContainsText()) box.Paste(); } catch { } });
            ToolStripMenuItem all = MenuStyle.Item("全选", delegate { box.SelectAll(); });
            m.Items.AddRange(new ToolStripItem[] { cut, copy, paste, new ToolStripSeparator(), all });
            m.Show(Cursor.Position);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            box.Focus();
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }

        private void Save()
        {
            string text = AppStore.NormalizeText(box.Text);
            if (text.Length == 0)
            {
                showError = true;
                Invalidate();
                box.Focus();
                return;
            }
            ResultText = text;
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override bool HandleDialogKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && e.Control) { Save(); return true; }
            return false;
        }

        protected override void PaintBody(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int cardX = Sufeng.S(16), cardY = Sufeng.S(60);
            int footerLine = H - Sufeng.S(62);
            Rectangle card = new Rectangle(cardX, cardY, W - Sufeng.S(32), footerLine - Sufeng.S(14) - cardY);
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.Card, card, rad);
            Sufeng.FrameRound(g, box.Focused ? Sufeng.Violet : Sufeng.FieldLine, card, rad);
            Sufeng.HLine(g, Sufeng.Divider, Sufeng.S(16), W - Sufeng.S(16), footerLine);

            Rectangle hintRect = new Rectangle(Sufeng.S(16), footerLine, W - Sufeng.S(200), H - footerLine);
            if (showError)
                Sufeng.Text(g, "写点内容再保存", Sufeng.Body(8.5f, false), hintRect, Sufeng.Coral, Sufeng.FSingleVC);
            else
                Sufeng.Text(g, "Ctrl+Enter 保存 · Esc 取消", Sufeng.Body(8f, false), hintRect, Sufeng.Muted, Sufeng.FSingleVC);
        }
    }

    // =====================================================================
    // 确认对话框
    // =====================================================================
    internal class ConfirmDialog : SufengDialog
    {
        private string message;
        private string confirmText;
        private SufButton btnCancel;
        private SufButton btnOk;
        public bool Confirmed { get; private set; }

        public ConfirmDialog(string title, string mono, string message, string confirmText) : base(title, mono, 408, 224)
        {
            this.message = message ?? "";
            this.confirmText = confirmText;
            int W = ClientSize.Width, H = ClientSize.Height;
            btnOk = new SufButton(confirmText, ButtonKind.Danger, null);
            btnOk.Bounds = new Rectangle(W - Sufeng.S(18) - Sufeng.S(88), H - Sufeng.S(48), Sufeng.S(88), Sufeng.S(32));
            btnCancel = new SufButton("取消", ButtonKind.Ghost, null);
            btnCancel.Bounds = new Rectangle(btnOk.Left - Sufeng.S(8) - Sufeng.S(64), H - Sufeng.S(48), Sufeng.S(64), Sufeng.S(32));
            btnOk.Click += delegate { Confirmed = true; Close(); };
            btnCancel.Click += delegate { Close(); };
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            UpdateCloseRect();
        }

        protected override bool HandleDialogKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { Confirmed = true; Close(); return true; }
            return false;
        }

        protected override void PaintBody(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int footerLine = H - Sufeng.S(62);
            Rectangle card = new Rectangle(Sufeng.S(16), Sufeng.S(60), W - Sufeng.S(32), Math.Max(Sufeng.S(40), footerLine - Sufeng.S(12) - Sufeng.S(60)));
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.Card, card, rad);
            Sufeng.FrameRound(g, Sufeng.Line, card, rad);
            Rectangle mr = new Rectangle(card.X + Sufeng.S(14), card.Y + Sufeng.S(8), card.Width - Sufeng.S(28), card.Height - Sufeng.S(16));
            Font f = Sufeng.Body(9.25f, false);
            string text = Sufeng.FitText(g, message, f, mr.Width, mr.Height, Sufeng.FWrap);
            Sufeng.Text(g, text, f, mr, Sufeng.Ink, Sufeng.FWrap | TextFormatFlags.VerticalCenter);
            Sufeng.HLine(g, Sufeng.Divider, Sufeng.S(16), W - Sufeng.S(16), footerLine);
        }

        public static bool Ask(Form context, Rectangle anchor, string title, string mono, string message, string confirmText, bool topMost)
        {
            ConfirmDialog d = new ConfirmDialog(title, mono, message, confirmText);
            d.TopMost = topMost;
            PositionFor(d, anchor);
            // 不传 owner：主窗口在“仅桌面”模式下是 WorkerW 的子窗口，不能作为顶层对话框的 owner
            d.ShowDialog();
            bool ok = d.Confirmed;
            d.Dispose();
            return ok;
        }
    }

    // =====================================================================
    // 设置对话框
    // =====================================================================
    internal class SettingsDialog : SufengDialog
    {
        public AppSettings Draft { get; private set; }
        public string DataDir { get; private set; }
        public event EventHandler SaveRequested;
        public event EventHandler ResetLayoutRequested;
        public event EventHandler CheckUpdateRequested;

        private Rectangle optTopMost, optDesktop, themeLight, themeDark, closeTray, closeExit, chkMonitor, chkAutoSwitch, chkAutoStart, linkData, linkReset, linkUpdate;
        private Rectangle chkLocalSend, chkLocalSendAsk, lsStatusRect;
        private readonly LocalSendService localSendService;
        private readonly bool serviceEnabledAtOpen;
        private Rectangle[] chips;
        private static readonly int[] chipValues = new int[] { 50, 100, 200, 500 };
        private string hoverKey = "";
        private string footerNote = "";
        private int footerNoteUntil;
        private Timer noteTimer;
        private SufButton btnCancel;
        private SufButton btnSave;

        public SettingsDialog(AppSettings current, string dataDir, LocalSendService localSend, bool serviceEnabled) : base("设置", "SETTINGS / ORANOTES", 500, 800)
        {
            Draft = current.Copy();
            DataDir = dataDir;
            localSendService = localSend;
            serviceEnabledAtOpen = serviceEnabled;
            int W = ClientSize.Width, H = ClientSize.Height;
            optTopMost = Sufeng.SRect(16, 84, 468, 54);
            optDesktop = Sufeng.SRect(16, 144, 468, 54);
            themeLight = Sufeng.SRect(16, 238, 229, 54);
            themeDark = Sufeng.SRect(255, 238, 229, 54);
            closeTray = Sufeng.SRect(16, 332, 229, 54);
            closeExit = Sufeng.SRect(255, 332, 229, 54);
            chkMonitor = Sufeng.SRect(16, 420, 468, 28);
            chkAutoSwitch = Sufeng.SRect(16, 452, 468, 28);
            chkAutoStart = Sufeng.SRect(16, 670, 468, 28);
            chips = new Rectangle[4];
            for (int i = 0; i < 4; i++) chips[i] = Sufeng.SRect(112 + i * 56, 484, 50, 28);
            chkLocalSend = Sufeng.SRect(16, 550, 468, 28);
            chkLocalSendAsk = Sufeng.SRect(16, 582, 468, 28);
            lsStatusRect = Sufeng.SRect(16, 616, 468, 18);
            linkData = Sufeng.SRect(16, 706, 112, 28);
            linkReset = Sufeng.SRect(136, 706, 164, 28);
            linkUpdate = Sufeng.SRect(308, 706, 104, 28);

            btnSave = new SufButton("保存设置", ButtonKind.Primary, null);
            btnSave.Bounds = new Rectangle(W - Sufeng.S(16) - Sufeng.S(96), H - Sufeng.S(50), Sufeng.S(96), Sufeng.S(32));
            btnCancel = new SufButton("取消", ButtonKind.Ghost, null);
            btnCancel.Bounds = new Rectangle(btnSave.Left - Sufeng.S(8) - Sufeng.S(64), H - Sufeng.S(50), Sufeng.S(64), Sufeng.S(32));
            btnSave.Click += delegate { SaveAndClose(); };
            btnCancel.Click += delegate { Close(); };
            Controls.Add(btnSave);
            Controls.Add(btnCancel);
            noteTimer = new Timer();
            noteTimer.Interval = 2600;
            noteTimer.Tick += delegate { noteTimer.Stop(); footerNote = ""; Invalidate(); };
            UpdateCloseRect();
        }

        private void SaveAndClose()
        {
            if (SaveRequested != null) SaveRequested(this, EventArgs.Empty);
            Close();
        }

        protected override bool HandleDialogKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !(ActiveControl is SufButton)) { SaveAndClose(); return true; }
            return false;
        }

        private string HitAt(Point p)
        {
            if (optTopMost.Contains(p)) return "topmost";
            if (optDesktop.Contains(p)) return "desktop";
            if (themeLight.Contains(p)) return "theme:light";
            if (themeDark.Contains(p)) return "theme:dark";
            if (closeTray.Contains(p)) return "close:tray";
            if (closeExit.Contains(p)) return "close:exit";
            if (chkMonitor.Contains(p)) return "monitor";
            if (chkAutoSwitch.Contains(p)) return "autoswitch";
            if (chkAutoStart.Contains(p)) return "autostart";
            if (chkLocalSend.Contains(p)) return "localsend";
            if (chkLocalSendAsk.Contains(p)) return "localsendask";
            for (int i = 0; i < 4; i++) if (chips[i].Contains(p)) return "limit:" + chipValues[i];
            if (linkData.Contains(p)) return "link:data";
            if (linkReset.Contains(p)) return "link:reset";
            if (linkUpdate.Contains(p)) return "link:update";
            return "";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Y < HeaderH) return;
            string k = HitAt(e.Location);
            if (k != hoverKey)
            {
                hoverKey = k;
                Invalidate();
            }
            if (k != "") Cursor = Cursors.Hand;
            else if (e.Y >= HeaderH) Cursor = Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverKey != "") { hoverKey = ""; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.Y < HeaderH) { base.OnMouseDown(e); return; }
            string k = HitAt(e.Location);
            if (k == "") return;
            if (k == "topmost") Draft.Mode = AppSettings.ModeTopMost;
            else if (k == "desktop") Draft.Mode = AppSettings.ModeDesktop;
            else if (k == "theme:light") Draft.Theme = null;
            else if (k == "theme:dark") Draft.Theme = AppSettings.ThemeDark;
            else if (k == "close:tray") Draft.CloseAction = null;
            else if (k == "close:exit") Draft.CloseAction = AppSettings.CloseActionExit;
            else if (k == "monitor") Draft.Paused = !Draft.Paused;
            else if (k == "autoswitch") Draft.AutoSwitch = !Draft.AutoSwitch;
            else if (k == "autostart") Draft.AutoStart = !Draft.AutoStart;
            else if (k == "localsend") Draft.LocalSendEnabled = !Draft.LocalSendEnabled;
            else if (k == "localsendask") Draft.LocalSendAsk = !Draft.LocalSendAsk;
            else if (k.StartsWith("limit:")) Draft.HistoryLimit = int.Parse(k.Substring(6));
            else if (k == "link:data")
            {
                try
                {
                    Directory.CreateDirectory(DataDir);
                    Process.Start("explorer.exe", "\"" + DataDir + "\"");
                    ShowNote("已打开数据目录");
                }
                catch { ShowNote("无法打开数据目录"); }
            }
            else if (k == "link:reset")
            {
                if (ResetLayoutRequested != null) ResetLayoutRequested(this, EventArgs.Empty);
                ShowNote("已重置窗口位置与大小");
            }
            else if (k == "link:update")
            {
                if (CheckUpdateRequested != null) CheckUpdateRequested(this, EventArgs.Empty);
            }
            Invalidate();
        }

        private void ShowNote(string text)
        {
            footerNote = text;
            footerNoteUntil = Environment.TickCount + 2600;
            noteTimer.Stop();
            noteTimer.Start();
            Invalidate();
        }

        protected override void PaintBody(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;

            PaintSection(g, 60, "显示方式");
            PaintOption(g, optTopMost, "topmost", Draft.Mode == AppSettings.ModeTopMost, "浮动于所有窗口上方",
                "始终置顶，不会被其他窗口遮挡。", Sufeng.Violet);
            PaintOption(g, optDesktop, "desktop", Draft.Mode == AppSettings.ModeDesktop, "仅在桌面显示",
                "位于桌面层，被其他窗口盖住；按 Win+D 回到桌面时仍在。", Sufeng.Cyan);

            PaintSection(g, 212, "外观主题");
            PaintThemeCard(g, themeLight, "theme:light", Draft.EffectiveTheme == AppSettings.ThemeLight, "浅色", "冷纸浅底 · 清爽耐看");
            PaintThemeCard(g, themeDark, "theme:dark", Draft.EffectiveTheme == AppSettings.ThemeDark, "深色", "墨蓝深底 · 夜间护眼");

            PaintSection(g, 306, "关闭按钮");
            PaintOption(g, closeTray, "close:tray", Draft.EffectiveCloseAction == AppSettings.CloseActionTray, "最小化到托盘",
                "继续在后台运行，托盘图标可恢复", Sufeng.White);
            PaintOption(g, closeExit, "close:exit", Draft.EffectiveCloseAction == AppSettings.CloseActionExit, "退出程序",
                "完全关闭程序并停止监听", Sufeng.Coral);

            PaintSection(g, 396, "剪贴板同步");
            PaintCheck(g, chkMonitor, "monitor", !Draft.Paused, "监听剪贴板（复制文字后自动收录）");
            PaintCheck(g, chkAutoSwitch, "autoswitch", Draft.AutoSwitch, "复制时自动切回「剪贴板」页");
            PaintLimitRow(g);

            PaintSection(g, 526, "局域网同步");
            PaintCheckEx(g, chkLocalSend, "localsend", Draft.LocalSendEnabled, "启用 LocalSend 兼容（接收文字并自动复制到剪贴板）", true);
            PaintCheckEx(g, chkLocalSendAsk, "localsendask", Draft.LocalSendAsk, "接收前询问确认（关闭后自动收下）", Draft.LocalSendEnabled);
            PaintLocalSendStatus(g);

            PaintSection(g, 646, "启动与数据");
            PaintCheckEx(g, chkAutoStart, "autostart", Draft.AutoStart, "开机自动启动（登录后自动显示小框）", true);
            PaintLink(g, linkData, "link:data", "打开数据目录");
            PaintLink(g, linkReset, "link:reset", "重置窗口位置与大小");
            PaintLink(g, linkUpdate, "link:update", "检测更新");
            Sufeng.Text(g, "v" + AppInfo.Version, Sufeng.Mono(8f, false), new Rectangle(Sufeng.S(16), linkUpdate.Y, W - Sufeng.S(32), linkUpdate.Height), Sufeng.MutedLight, Sufeng.FSingleRight | TextFormatFlags.VerticalCenter);

            int footerLine = H - Sufeng.S(62);
            Sufeng.HLine(g, Sufeng.Divider, Sufeng.S(16), W - Sufeng.S(16), footerLine);
            Rectangle hr = new Rectangle(Sufeng.S(16), footerLine, W - Sufeng.S(240), H - footerLine);
            if (footerNote.Length > 0 && Environment.TickCount < footerNoteUntil)
                Sufeng.Text(g, footerNote, Sufeng.Body(8.5f, false), hr, Sufeng.AccentText, Sufeng.FSingleVC);
            else
                Sufeng.Text(g, "设置保存后立即生效 · 数据仅保存在本机", Sufeng.Body(8.25f, false), hr, Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }

        private void PaintThemeCard(Graphics g, Rectangle r, string key, bool selected, string title, string desc)
        {
            bool hover = hoverKey == key;
            bool darkPreview = key == "theme:dark";
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, selected ? Sufeng.Selected : (hover ? Sufeng.Hover : Sufeng.Card), r, rad);
            Sufeng.FrameRound(g, selected ? Sufeng.Violet : (hover ? Sufeng.LineStrong : Sufeng.Line), r, rad);
            int sw = Sufeng.S(34), sh = Sufeng.S(28);
            int sx = r.X + Sufeng.S(12), sy = r.Y + (r.Height - sh) / 2;
            Rectangle swr = new Rectangle(sx, sy, sw, sh);
            int r6 = Sufeng.S(Sufeng.RadBadge);
            int hh = Sufeng.S(9);
            // 迷你预览固定使用对应主题的色板，不受当前主题影响
            Color pvBg = darkPreview ? Color.FromArgb(0x13, 0x18, 0x22) : Color.FromArgb(0xF4, 0xF6, 0xFB);
            Color pvHeader = darkPreview ? Color.FromArgb(0x0E, 0x13, 0x20) : Color.FromArgb(0x1B, 0x23, 0x42);
            Color pvCard = darkPreview ? Color.FromArgb(0x1B, 0x22, 0x30) : Color.FromArgb(0xFF, 0xFF, 0xFF);
            Color pvBorder = darkPreview ? Color.FromArgb(0x3B, 0x48, 0x60) : Color.FromArgb(0xE2, 0xE7, 0xF0);
            Color pvAccent = darkPreview ? Color.FromArgb(0x7A, 0x75, 0xF2) : Color.FromArgb(0x5B, 0x55, 0xD6);
            GraphicsState st = g.Save();
            using (GraphicsPath clip = Sufeng.RoundPath(swr, r6))
            {
                g.SetClip(clip, CombineMode.Intersect);
                Sufeng.Fill(g, pvBg, swr);
                Sufeng.Fill(g, pvHeader, new Rectangle(swr.X, swr.Y, sw, hh));
                Sufeng.Fill(g, Sufeng.Yellow, new Rectangle(swr.X + Sufeng.S(4), swr.Y + Sufeng.S(3), Sufeng.S(3), Sufeng.S(3)));
                Rectangle card = new Rectangle(swr.X + Sufeng.S(4), swr.Y + hh + Sufeng.S(3), sw - Sufeng.S(8), sh - hh - Sufeng.S(7));
                Sufeng.FillRound(g, pvCard, card, Sufeng.S(2));
                Sufeng.FrameRound(g, pvBorder, card, Sufeng.S(2));
                Sufeng.FillRound(g, pvAccent, new Rectangle(swr.X + Sufeng.S(6), swr.Bottom - Sufeng.S(8), Sufeng.S(12), Sufeng.S(3)), Sufeng.S(1));
            }
            g.Restore(st);
            Sufeng.FrameRound(g, pvBorder, swr, r6);
            int tx = swr.Right + Sufeng.S(10);
            int tw = r.Right - tx - Sufeng.S(32);
            Font ft = Sufeng.Body(9.5f, true);
            Font fd = Sufeng.Body(8.25f, false);
            int lhT = Sufeng.LineH(g, ft), lhD = Sufeng.LineH(g, fd);
            int total = lhT + Sufeng.S(1) + lhD;
            int ty = r.Y + (r.Height - total) / 2;
            Sufeng.Text(g, title, ft, new Rectangle(tx, ty, tw, lhT + Sufeng.S(2)), selected ? Sufeng.AccentText : Sufeng.Ink, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            Sufeng.Text(g, desc, fd, new Rectangle(tx, ty + lhT + Sufeng.S(1), tw, lhD + Sufeng.S(2)), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            int ck = Sufeng.S(16);
            Rectangle ckr = new Rectangle(r.Right - Sufeng.S(12) - ck, r.Y + (r.Height - ck) / 2, ck, ck);
            if (selected)
            {
                Sufeng.FillRound(g, Sufeng.Violet, ckr, Sufeng.S(5));
                Icons.Draw(g, "check", new RectangleF(ckr.X + Sufeng.S(2), ckr.Y + Sufeng.S(2), ck - Sufeng.S(4), ck - Sufeng.S(4)), Sufeng.White, Sufeng.SF(1.7f));
            }
            else
            {
                Sufeng.FillRound(g, Sufeng.Card, ckr, Sufeng.S(5));
                Sufeng.FrameRound(g, hover ? Sufeng.Violet : Sufeng.FieldLine, ckr, Sufeng.S(5));
            }
        }

        private void PaintSection(Graphics g, int logicalY, string title)
        {
            int y = Sufeng.S(logicalY);
            int h = Sufeng.S(20);
            Font f = Sufeng.Body(9.25f, true);
            Sufeng.Text(g, title, f, new Rectangle(Sufeng.S(16), y, Sufeng.S(320), h), Sufeng.Muted, Sufeng.FSingleVC);
            int tw = Sufeng.TextW(g, title, f);
            int lx = Sufeng.S(16) + tw + Sufeng.S(12);
            Sufeng.HLine(g, Sufeng.Divider, lx, ClientSize.Width - Sufeng.S(16), y + h / 2);
        }

        private void PaintOption(Graphics g, Rectangle r, string key, bool selected, string title, string desc, Color accent)
        {
            bool hover = hoverKey == key;
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, selected ? Sufeng.Selected : (hover ? Sufeng.Hover : Sufeng.Card), r, rad);
            Sufeng.FrameRound(g, selected ? Sufeng.Violet : (hover ? Sufeng.LineStrong : Sufeng.Line), r, rad);
            int box = Sufeng.S(18);
            int bx = r.X + Sufeng.S(16), by = r.Y + (r.Height - box) / 2;
            if (selected)
            {
                Sufeng.FillRound(g, Sufeng.Violet, new Rectangle(bx, by, box, box), Sufeng.S(5));
                Icons.Draw(g, "check", new RectangleF(bx + Sufeng.S(2), by + Sufeng.S(2), box - Sufeng.S(4), box - Sufeng.S(4)), Sufeng.White, Sufeng.SF(1.7f));
            }
            else
            {
                Sufeng.FillRound(g, Sufeng.Card, new Rectangle(bx, by, box, box), Sufeng.S(5));
                Sufeng.FrameRound(g, hover ? Sufeng.Violet : Sufeng.FieldLine, new Rectangle(bx, by, box, box), Sufeng.S(5));
            }
            int tx = bx + box + Sufeng.S(12);
            int tw = r.Right - tx - Sufeng.S(14);
            Font ft = Sufeng.Body(9.75f, true);
            Font fd = Sufeng.Body(8.25f, false);
            int lhT = Sufeng.LineH(g, ft), lhD = Sufeng.LineH(g, fd);
            int total = lhT + Sufeng.S(1) + lhD;
            int ty = r.Y + (r.Height - total) / 2;
            Sufeng.Text(g, title, ft, new Rectangle(tx, ty, tw, lhT + Sufeng.S(2)), selected ? Sufeng.AccentText : Sufeng.Ink, Sufeng.FSingleVC);
            Sufeng.Text(g, desc, fd, new Rectangle(tx, ty + lhT + Sufeng.S(1), tw, lhD + Sufeng.S(2)), Sufeng.Muted, Sufeng.FSingleVC);
        }

        private void PaintCheck(Graphics g, Rectangle row, string key, bool on, string text)
        {
            PaintCheckEx(g, row, key, on, text, true);
        }

        private void PaintCheckEx(Graphics g, Rectangle row, string key, bool on, string text, bool enabled)
        {
            bool hover = enabled && hoverKey == key;
            int box = Sufeng.S(18);
            int bx = row.X + Sufeng.S(2), by = row.Y + (row.Height - box) / 2;
            if (hover) Sufeng.FillRound(g, Sufeng.Hover, new Rectangle(row.X - Sufeng.S(4), row.Y + Sufeng.S(1), row.Width + Sufeng.S(8), row.Height - Sufeng.S(2)), Sufeng.S(Sufeng.RadControl));
            if (on)
            {
                Sufeng.FillRound(g, enabled ? Sufeng.Violet : Sufeng.LineStrong, new Rectangle(bx, by, box, box), Sufeng.S(5));
                Icons.Draw(g, "check", new RectangleF(bx + Sufeng.S(2), by + Sufeng.S(2), box - Sufeng.S(4), box - Sufeng.S(4)), Sufeng.White, Sufeng.SF(1.7f));
            }
            else
            {
                Sufeng.FillRound(g, Sufeng.Card, new Rectangle(bx, by, box, box), Sufeng.S(5));
                Sufeng.FrameRound(g, hover ? Sufeng.Violet : (enabled ? Sufeng.FieldLine : Sufeng.Line), new Rectangle(bx, by, box, box), Sufeng.S(5));
            }
            Sufeng.Text(g, text, Sufeng.Body(9f, false), new Rectangle(bx + box + Sufeng.S(10), row.Y, row.Width - box - Sufeng.S(14), row.Height),
                enabled ? Sufeng.Ink : Sufeng.MutedLight, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }

        private void PaintLocalSendStatus(Graphics g)
        {
            string status;
            Color c = Sufeng.Muted;
            Color dot = Sufeng.LineStrong;
            if (!Draft.LocalSendEnabled)
            {
                status = "已关闭 · 不会监听局域网，也不会被附近设备发现";
            }
            else if (Draft.LocalSendEnabled != serviceEnabledAtOpen)
            {
                status = "保存后开启局域网服务（端口 " + LocalSendService.DefaultPort + "）";
                c = Sufeng.AccentText;
                dot = Sufeng.Violet;
            }
            else if (localSendService != null && localSendService.IsRunning)
            {
                status = "运行中 · 本机名称 " + Draft.EffectiveLocalSendAlias + " · 端口 " + localSendService.Port + " · 可接收附近设备发来的文字";
                c = Sufeng.SuccessText;
                dot = Sufeng.Success;
            }
            else
            {
                status = "服务未启动" + (localSendService != null && !string.IsNullOrEmpty(localSendService.LastError) ? "：" + localSendService.LastError : "");
                c = Sufeng.CoralDeep;
                dot = Sufeng.Coral;
            }
            int sq = Sufeng.S(6);
            int x = lsStatusRect.X + Sufeng.S(28);
            int y = lsStatusRect.Y + (lsStatusRect.Height - sq) / 2;
            Sufeng.FillEllipse(g, dot, new Rectangle(x, y, sq, sq));
            Sufeng.Text(g, status, Sufeng.Body(8.25f, false), new Rectangle(x + sq + Sufeng.S(7), lsStatusRect.Y, lsStatusRect.Right - x - sq - Sufeng.S(10), lsStatusRect.Height), c, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }

        private void PaintLimitRow(Graphics g)
        {
            Rectangle first = chips[0];
            Sufeng.Text(g, "最多保留", Sufeng.Body(9f, false), new Rectangle(Sufeng.S(16), first.Y, Sufeng.S(96), first.Height), Sufeng.Ink, Sufeng.FSingleVC);
            Font f = Sufeng.Mono(8.25f, true);
            for (int i = 0; i < 4; i++)
            {
                bool sel = Draft.HistoryLimit == chipValues[i];
                bool hover = hoverKey == "limit:" + chipValues[i];
                Rectangle r = chips[i];
                int rad = Sufeng.S(Sufeng.RadControl);
                Sufeng.FillRound(g, sel ? Sufeng.Violet : (hover ? Sufeng.Selected : Sufeng.Card), r, rad);
                Sufeng.FrameRound(g, sel ? Sufeng.Violet : (hover ? Sufeng.Violet : Sufeng.FieldLine), r, rad);
                Sufeng.Text(g, chipValues[i] + " 条", f, r, sel ? Sufeng.White : (hover ? Sufeng.AccentText : Sufeng.Ink), Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void PaintLink(Graphics g, Rectangle r, string key, string text)
        {
            bool hover = hoverKey == key;
            bool danger = key == "link:reset";
            int rad = Sufeng.S(Sufeng.RadControl);
            Sufeng.FillRound(g, hover ? (danger ? Sufeng.CoralSoft : Sufeng.Selected) : Sufeng.Card, r, rad);
            Sufeng.FrameRound(g, hover ? (danger ? Sufeng.Coral : Sufeng.Violet) : Sufeng.Line, r, rad);
            Color c = hover ? (danger ? Sufeng.CoralDeep : Sufeng.AccentText) : (danger ? Sufeng.CoralDeep : Sufeng.Ink);
            Sufeng.Text(g, text, Sufeng.Body(8.25f, false), r, c, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
        }
    }
}



