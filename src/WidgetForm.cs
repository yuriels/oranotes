using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace OraNotes
{
    internal class Hit
    {
        public string Key;
        public string Arg;
        public string Action;
        public Rectangle Rect;
        public Hit(string key, string arg, string action, Rectangle rect)
        {
            Key = key; Arg = arg; Action = action; Rect = rect;
        }
    }

    internal class ClipRowLayout
    {
        public Entry Entry;
        public Rectangle Row, Time, Text, BtnCopy, BtnPin, BtnDel;
    }

    internal class NoteLayout
    {
        public Entry Entry;
        public Rectangle Card, Text, Footer, BtnSend, BtnCopy, BtnEdit, BtnDel;
    }

    /// <summary>随记页顶部的行内输入框（多行 TextBox + 收下按钮）。</summary>
    internal class NoteComposer : Control
    {
        private TextBox box;
        private Label hint;
        private SufButton btn;
        private bool focused;
        private bool showEmptyError;
        public event Func<string, bool> Submitted;

        public NoteComposer()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Sufeng.Paper;

            box = new TextBox();
            box.Multiline = true;
            box.AcceptsReturn = true;
            box.AcceptsTab = false;
            box.BorderStyle = BorderStyle.None;
            box.ScrollBars = ScrollBars.None;
            box.BackColor = Sufeng.Card;
            box.ForeColor = Sufeng.Ink;
            box.Font = Sufeng.Body(9.5f, false);
            box.MaxLength = AppStore.MaxTextLength;

            hint = new Label();
            hint.Text = "记下此刻的想法…";
            hint.Font = Sufeng.Body(9.5f, false);
            hint.ForeColor = Sufeng.Placeholder;
            hint.BackColor = Sufeng.Card;
            hint.AutoSize = false;
            hint.AutoEllipsis = true;
            hint.Cursor = Cursors.IBeam;
            hint.Click += delegate { box.Focus(); };

            btn = new SufButton("保存", ButtonKind.Primary, null);
            btn.BackColor = Sufeng.Card;
            btn.Click += delegate { Submit(); };

            box.TextChanged += delegate
            {
                hint.Visible = box.TextLength == 0;
                Invalidate();
                if (showEmptyError && box.TextLength > 0) { showEmptyError = false; Invalidate(); }
            };
            box.GotFocus += delegate { focused = true; Invalidate(); };
            box.LostFocus += delegate { focused = false; Invalidate(); };
            box.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && e.Control) { e.Handled = true; e.SuppressKeyPress = true; Submit(); }
            };
            box.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    ContextMenuStrip m = MenuStyle.Create();
                    m.Items.Add(MenuStyle.Item("剪切", delegate { if (box.SelectionLength > 0) box.Cut(); }));
                    m.Items.Add(MenuStyle.Item("复制", delegate { if (box.SelectionLength > 0) box.Copy(); }));
                    m.Items.Add(MenuStyle.Item("粘贴", delegate { try { if (Clipboard.ContainsText()) box.Paste(); } catch { } }));
                    m.Items.Add(new ToolStripSeparator());
                    m.Items.Add(MenuStyle.Item("全选", delegate { box.SelectAll(); }));
                    m.Show(Cursor.Position);
                }
            };

            Controls.Add(box);
            Controls.Add(hint);
            hint.BringToFront();
            Controls.Add(btn);
            LayoutChildren();
        }

        public void FocusInput()
        {
            box.Focus();
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }

        public bool InputFocused { get { return box.Focused; } }

        public void ApplyTheme()
        {
            BackColor = Sufeng.Paper;
            box.BackColor = Sufeng.Card;
            box.ForeColor = Sufeng.Ink;
            hint.BackColor = Sufeng.Card;
            hint.ForeColor = Sufeng.Placeholder;
            btn.BackColor = Sufeng.Card;
            btn.ForeColor = Sufeng.Ink;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            int pad = Sufeng.S(12);
            int bh = Sufeng.S(28);
            box.Bounds = new Rectangle(pad, pad, Math.Max(1, W - pad * 2 - Sufeng.S(1)), Math.Max(Sufeng.S(32), H - pad * 3 - bh));
            hint.Bounds = new Rectangle(pad + Sufeng.S(2), pad + Sufeng.S(1), Math.Max(1, W - pad * 2 - Sufeng.S(4)), Sufeng.S(24));
            btn.Bounds = new Rectangle(W - pad - Sufeng.S(60), H - pad - bh, Sufeng.S(60), bh);
        }

        private void Submit()
        {
            string text = AppStore.NormalizeText(box.Text);
            if (text.Length == 0)
            {
                showEmptyError = true;
                Invalidate();
                box.Focus();
                return;
            }
            if (Submitted == null || !Submitted(text)) { box.Focus(); return; }
            box.Text = "";
            hint.Visible = true;
            showEmptyError = false;
            box.Focus();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Sufeng.BeginPaint(g);
            int W = ClientSize.Width, H = ClientSize.Height;
            Sufeng.Fill(g, BackColor, new Rectangle(0, 0, W, H));
            Rectangle card = new Rectangle(0, 0, W, H);
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.Card, card, rad);
            Sufeng.FrameRound(g, focused ? Sufeng.Violet : Sufeng.FieldLine, card, rad);
            int pad = Sufeng.S(12);
            Rectangle hintRect = new Rectangle(pad + Sufeng.S(2), H - pad - Sufeng.S(28), W - pad * 2 - Sufeng.S(72), Sufeng.S(28));
            if (showEmptyError)
                Sufeng.Text(g, "写点内容再保存", Sufeng.Body(8.25f, false), hintRect, Sufeng.Coral, Sufeng.FSingleVC);
            else
                Sufeng.Text(g, (box.TextLength == 0 ? "Ctrl + Enter 保存" : box.TextLength + " 字 · Ctrl+Enter"), Sufeng.Body(8f, false), hintRect, Sufeng.MutedLight, Sufeng.FSingleVC);
        }
    }

    internal class WidgetForm : Form
    {
        private const string BrandWord = "OraNotes";
        private const string TabClips = "clips";
        private const string TabNotes = "notes";
        private const int HeaderLogical = 56;
        private const int TabStripLogical = 48;
        private const int FooterLogical = 40;
        private const int FeaturedLogical = 148;

        private readonly AppStore store;
        private readonly string exePath;
        private readonly string dataDir;
        private readonly bool noAutostart;
        private readonly bool debugLog;
        private readonly string logPath;
        private readonly EventWaitHandle showEvent;

        private NotifyIcon tray;
        private Icon appIcon;
        private Timer pollTimer, animTimer, houseTimer, pulseTimer, trayClickTimer;

        private string tab = TabClips;
        private bool listening;
        private bool reallyExit;
        private bool firstShown;
        private bool layoutReady;
        private bool widgetShown = true;

        // 几何（像素）
        private int widgetW, widgetH;
        private int screenX, screenY;
        private IntPtr desktopHost = IntPtr.Zero;
        private bool desktopAttached;

        // 布局缓存
        private readonly List<Hit> hits = new List<Hit>();
        private readonly List<ClipRowLayout> clipRows = new List<ClipRowLayout>();
        private readonly List<NoteLayout> noteLayouts = new List<NoteLayout>();
        private Rectangle modeChipRect, hdrSendRect, hdrGearRect, hdrCollapseRect, hdrCloseRect;
        private Rectangle tabClipsRect, tabNotesRect, toolBtnRect, clearBtnRect;
        private Rectangle tabStripRect, bodyRect, footerRect, featRect, composerRect, resizeRect;
        private Rectangle activeScrollThumb, activeScrollTrack;
        private bool NativeRound;
        private int activeMaxScroll;
        private bool activeScrollForNotes;

        // 悬停
        private string hoverKey = "", hoverArg = "", hoverAction = "";
        private Point lastMouse;

        // 剪贴板
        private string lastClipRaw = null;
        private uint lastClipSeq;
        private string suppressText = null;
        private long suppressUntilTick;
        private string flashId = "";
        private long flashUntilTick;
        private bool pulseBright = true;
        private int scrollClips, scrollNotes;
        private string selectedNoteId = "";

        // 提示条
        private string toastText = "";
        private long toastUntilTick;
        private bool toastError;

        // 拖动 / 缩放 / 滚动条
        private bool dragging, resizing, scrollbarDrag;
        private Point dragStartCursor, resizeStartCursor;
        private int dragStartX, dragStartY, resizeStartW, resizeStartH;
        private int scrollDragStartY, scrollDragStartScroll;

        private NoteComposer composer;
        private bool settingsDialogOpen;
        private LocalSendService localSend;
        private EdgeBallForm ball;
        private bool ballVisible;
        private DateTime lastDateToday = DateTime.Today;

        public WidgetForm(AppStore store, string exePath, string dataDir, bool noAutostart, bool debugLog, EventWaitHandle showEvent)
        {
            Sufeng.InitScale();
            Sufeng.ApplyTheme(store.Settings.EffectiveTheme);
            this.store = store;
            this.exePath = exePath;
            this.dataDir = dataDir;
            this.noAutostart = noAutostart;
            this.debugLog = debugLog;
            this.showEvent = showEvent;
            this.logPath = Path.Combine(dataDir, "debug.log");
            this.listening = !store.Settings.Paused;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Sufeng.Paper;
            DoubleBuffered = true;
            Text = "oranotes";
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.Opaque, true);

            widgetW = Sufeng.S(store.Settings.W);
            widgetH = Sufeng.S(store.Settings.H);
            if (store.Settings.HasPos)
            {
                screenX = store.Settings.X;
                screenY = store.Settings.Y;
            }
            else
            {
                DefaultPosition(widgetW, widgetH, out screenX, out screenY);
            }
            ClampWidgetPosition();
            Location = new Point(screenX, screenY);
            Size = new Size(widgetW, widgetH);

            LoadAppIcon();
            BuildTray();
            trayClickTimer = new Timer();
            trayClickTimer.Interval = Math.Max(200, SystemInformation.DoubleClickTime - 60);
            trayClickTimer.Tick += delegate { trayClickTimer.Stop(); ToggleWidgetFromTray(); };

            composer = new NoteComposer();
            composer.Visible = false;
            composer.Submitted += HandleComposerSubmit;

            pollTimer = new Timer();
            pollTimer.Interval = 450;
            pollTimer.Tick += delegate { PollTick(); };
            animTimer = new Timer();
            animTimer.Interval = 33;
            animTimer.Tick += delegate { AnimTick(); };
            houseTimer = new Timer();
            houseTimer.Interval = 2000;
            houseTimer.Tick += delegate { HouseTick(); };
            pulseTimer = new Timer();
            pulseTimer.Interval = 650;
            pulseTimer.Tick += delegate
            {
                pulseBright = !pulseBright;
                if (widgetShown) Invalidate();
            };

            layoutReady = true;
            RebuildLayout();
            StartShowListener();
        }

        // ------------------------------------------------------------------
        // 日志
        // ------------------------------------------------------------------
        private void Log(string msg)
        {
            if (!debugLog) return;
            try { File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine, Encoding.UTF8); }
            catch { }
        }

        private static long NowMs() { return AppStore.NowMs(); }

        private bool TopMostMode { get { return store.Settings.Mode != AppSettings.ModeDesktop; } }

        // ------------------------------------------------------------------
        // 图标 / 托盘
        // ------------------------------------------------------------------
        private void LoadAppIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("oranotes.ico"))
                {
                    if (s != null) appIcon = new Icon(s);
                }
            }
            catch { appIcon = null; }
            if (appIcon == null)
            {
                try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { appIcon = null; }
            }
            if (appIcon == null) appIcon = SystemIcons.Application;
            Icon = appIcon;
        }

        private void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Icon = appIcon;
            tray.Text = "oranotes";
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { trayClickTimer.Stop(); trayClickTimer.Start(); }
            };
            tray.MouseDoubleClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) { trayClickTimer.Stop(); ToggleWidgetFromTray(); }
            };
            UpdateTrayText();
            RebuildTrayMenu();
            tray.Visible = true;
        }

        private void UpdateTrayText()
        {
            if (tray == null) return;
            try
            {
                string t = "oranotes · 剪贴 " + store.Data.Clips.Count + " · 随记 " + store.Data.Notes.Count + (listening ? "" : " · 已暂停") + ((localSend != null && localSend.IsRunning) ? " · 局域网" : "") + (ballVisible ? " · 悬浮球" : "");
                if (t.Length > 62) t = t.Substring(0, 62);
                tray.Text = t;
            }
            catch { }
        }

        private void RebuildTrayMenu()
        {
            if (tray == null) return;
            ContextMenuStrip m = MenuStyle.Create();
            string showText = widgetShown ? "隐藏小框到托盘" : (ballVisible ? "展开小框（收起悬浮球）" : "显示小框");
            ToolStripMenuItem show = MenuStyle.Item(showText, delegate { ToggleWidgetFromTray(); });
            show.Font = Sufeng.Body(9.25f, true);
            m.Items.Add(show);
            m.Items.Add(MenuStyle.Item("收起为悬浮球", delegate { CollapseToBall(); }));
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem mTop = MenuStyle.Item("浮动于所有窗口上方", delegate { SetMode(AppSettings.ModeTopMost); });
            mTop.Checked = TopMostMode;
            ToolStripMenuItem mDesk = MenuStyle.Item("仅在桌面显示", delegate { SetMode(AppSettings.ModeDesktop); });
            mDesk.Checked = !TopMostMode;
            m.Items.Add(mTop);
            m.Items.Add(mDesk);
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem mPause = MenuStyle.Item(listening ? "暂停剪贴板监听" : "恢复剪贴板监听", delegate { ToggleListening(); });
            mPause.Checked = !listening;
            m.Items.Add(mPause);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(MenuStyle.Item("新建随记", delegate { ShowFromSecondInstance(); SwitchTab(TabNotes, true); }));
            m.Items.Add(MenuStyle.Item("发送剪贴板内容…", delegate { ShowWidget(true); OpenSendDialog(GetDefaultSendText()); }));
            m.Items.Add(MenuStyle.Item("设置…", delegate { ShowWidget(true); OpenSettings(); }));
            m.Items.Add(MenuStyle.Item("检测更新…", delegate { ShowWidget(true); OpenUpdateDialog(WidgetScreenRect()); }));
            m.Items.Add(MenuStyle.Item("重置窗口位置与大小", delegate { ResetLayout(); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(MenuStyle.Item("退出 oranotes", delegate { ExitApp(); }));
            ContextMenuStrip old = tray.ContextMenuStrip;
            tray.ContextMenuStrip = m;
            if (old != null)
            {
                try { BeginInvoke(new MethodInvoker(delegate { try { old.Dispose(); } catch { } })); } catch { }
            }
        }

        private void ToggleWidgetFromTray()
        {
            if (widgetShown) HideWidget();
            else
            {
                HideBallInternal();
                ShowWidget(true);
                if (desktopAttached && tray != null)
                {
                    try { tray.ShowBalloonTip(1800, "oranotes", "小框在桌面层，按 Win+D 回到桌面即可看到。", ToolTipIcon.None); } catch { }
                }
            }
            RebuildTrayMenu();
        }

        // ------------------------------------------------------------------
        // 贴边悬浮球（临时隐藏）
        // ------------------------------------------------------------------
        private void EnsureBall()
        {
            if (ball != null && !ball.IsDisposed) return;
            ball = new EdgeBallForm();
            ball.RestoreRequested += delegate { ExpandFromBall(); };
            ball.HideRequested += delegate { HideBallInternal(); RebuildTrayMenu(); };
            ball.SendRequested += delegate { ExpandFromBall(); OpenSendDialog(GetDefaultSendText()); };
            ball.SettingsRequested += delegate { ExpandFromBall(); OpenSettings(); };
            ball.ExitRequested += delegate { ExitApp(); };
            ball.Moved += delegate(int x, int y)
            {
                AppSettings s = store.Settings;
                s.BallX = x; s.BallY = y; s.BallHasPos = true;
                store.SaveSettings();
            };
        }

        private void CollapseToBall()
        {
            if (!widgetShown && ballVisible) return;
            HideWidget();
            EnsureBall();
            AppSettings s = store.Settings;
            ballVisible = true;
            ball.ShowBall(TopMostMode, s.BallHasPos, s.BallX, s.BallY);
            Log("collapsed to edge ball topmost=" + TopMostMode);
            UpdateTrayText();
            RebuildTrayMenu();
        }

        private void HideBallInternal()
        {
            bool was = ballVisible;
            if (ball != null && !ball.IsDisposed) ball.HideBall();
            ballVisible = false;
            if (was) UpdateTrayText();
        }

        private void ExpandFromBall()
        {
            HideBallInternal();
            ShowWidget(true);
            RebuildTrayMenu();
            Log("expanded from edge ball");
        }

        // ------------------------------------------------------------------
        // 显示层：仅桌面 / 浮动置顶
        // ------------------------------------------------------------------
        private void DefaultPosition(int w, int h, out int x, out int y)
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            x = wa.Right - w - Sufeng.S(24);
            y = wa.Top + Sufeng.S(48);
        }

        private void ClampWidgetPosition()
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            // 整个小框都留在虚拟桌面范围内，避免关闭按钮、缩放角被拖出屏幕
            int minX = vs.Left;
            int maxX = Math.Max(minX, vs.Right - widgetW);
            if (screenX < minX) screenX = minX;
            if (screenX > maxX) screenX = maxX;
            int minY = vs.Top;
            int maxY = Math.Max(minY, vs.Bottom - widgetH);
            if (screenY < minY) screenY = minY;
            if (screenY > maxY) screenY = maxY;
        }

        private void MoveWidgetNative()
        {
            if (!IsHandleCreated) return;
            if (desktopAttached)
                Native.MoveInDesktop(Handle, desktopHost, screenX, screenY, widgetW, widgetH, widgetShown);
            else
                Native.PlaceTopLevel(Handle, screenX, screenY, widgetW, widgetH, TopMostMode, widgetShown);

        }

        private void ApplyWindowChrome()
        {
            if (!IsHandleCreated) return;
            NativeRound = Native.ApplyNativeRoundCorners(Handle);
        }

        private void ApplyModeNative(bool showWidget)
        {
            if (!IsHandleCreated) return;
            if (TopMostMode)
            {
                desktopAttached = false;
                desktopHost = IntPtr.Zero;
                Native.DetachFromDesktop(Handle, screenX, screenY, widgetW, widgetH, true, showWidget);
                Log("mode=topmost placed at " + screenX + "," + screenY + " topmost=" + Native.GetWindowLongPtr(Handle, Native.GWL_EXSTYLE).ToInt64().ToString("X"));
            }
            else
            {
                IntPtr host = Native.FindDesktopHost();
                int ox = 0, oy = 0;
                bool ok = host != IntPtr.Zero && Native.AttachToDesktop(Handle, host, screenX, screenY, widgetW, widgetH, showWidget, out ox, out oy);
                if (ok)
                {
                    desktopHost = host;
                    desktopAttached = true;
                    Log("mode=desktop attached host=0x" + host.ToString("X") + " origin=" + ox + "," + oy + " parent=0x" + Native.GetParent(Handle).ToString("X"));
                }
                else
                {
                    desktopAttached = false;
                    desktopHost = IntPtr.Zero;
                    Native.DetachFromDesktop(Handle, screenX, screenY, widgetW, widgetH, false, showWidget);
                    Log("mode=desktop attach failed; fallback non-topmost window");
                    ShowToast("未找到桌面层，已用普通窗口显示", true);
                }
            }
            if (showWidget)
            {
                if (ballVisible) HideBallInternal();
                widgetShown = true;
                // 用 ShowWindow 而不是仅靠 SWP_SHOWWINDOW，确保隐藏后切换模式时 WinForms 能收到 WM_SHOWWINDOW 并恢复子控件
                Native.ShowWindow(Handle, Native.SW_SHOWNA);
            }
            ApplyWindowChrome();
            RebuildLayout();
            if (showWidget) RaiseComposerOverlay();
            Invalidate();
            try { Update(); } catch { }
        }

        /// <summary>超长文本只取前 4000 字参与预览与高度测量，避免每次重绘测量整段长文。</summary>
        private static string Preview(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length > 4000 ? s.Substring(0, 4000) : s;
        }

        private void SetMode(string mode)
        {
            if (mode != AppSettings.ModeDesktop) mode = AppSettings.ModeTopMost;
            if (store.Settings.Mode == mode)
            {
                if (!widgetShown) ShowWidget(true);
                return;
            }
            store.Settings.Mode = mode;
            store.SaveSettings();
            ApplyModeNative(true);
            RebuildTrayMenu();
            ShowToast(TopMostMode ? "已切换：浮动于所有窗口上方" : "已切换：仅在桌面显示");
            Invalidate();
        }

        private void HideWidget()
        {
            widgetShown = false;
            UpdateComposerVisibility();
            if (IsHandleCreated) Native.ShowWindow(Handle, Native.SW_HIDE);
            Log("widget hidden");
        }

        private void ShowWidget(bool activate)
        {
            if (ballVisible) HideBallInternal();
            widgetShown = true;
            if (!IsHandleCreated) return;
            if (desktopAttached)
            {
                Native.ShowWindow(Handle, Native.SW_SHOWNA);
                Native.MoveInDesktop(Handle, desktopHost, screenX, screenY, widgetW, widgetH, true);
            }
            else
            {
                Native.PlaceTopLevel(Handle, screenX, screenY, widgetW, widgetH, TopMostMode, false);
                Native.ShowWindow(Handle, activate && TopMostMode ? Native.SW_SHOW : Native.SW_SHOWNA);
                if (activate && TopMostMode) { try { Native.SetForegroundWindow(Handle); } catch { } }
            }
            RebuildLayout();
            RaiseComposerOverlay();
            Invalidate();
        }

        private void HouseTick()
        {
            if (!TopMostMode)
            {
                bool lost = !desktopAttached || desktopHost == IntPtr.Zero || !Native.IsWindow(Handle) || !Native.IsWindow(desktopHost) || Native.GetParent(Handle) != desktopHost;
                if (lost)
                {
                    Log("desktop host lost; reattaching");
                    try
                    {
                        IntPtr host = Native.FindDesktopHost();
                        int ox = 0, oy = 0;
                        bool ok = host != IntPtr.Zero && Native.AttachToDesktop(Handle, host, screenX, screenY, widgetW, widgetH, widgetShown, out ox, out oy);
                        if (ok) { desktopHost = host; desktopAttached = true; Log("reattached host=0x" + host.ToString("X")); }
                        else { desktopAttached = false; }
                    }
                    catch (Exception ex) { Log("reattach error: " + ex.Message); }
                }
            }
            if (ballVisible && ball != null && !ball.IsDisposed)
            {
                try { ball.HouseTick(TopMostMode); } catch (Exception ex) { Log("ball house error: " + ex.Message); }
            }
        }

        // ------------------------------------------------------------------
        // 剪贴板监听
        // ------------------------------------------------------------------
        private void CaptureClipboard(bool initial)
        {
            if (!listening) return;
            uint seq = Native.GetClipboardSequenceNumber();
            if (!initial && seq != 0 && seq == lastClipSeq) return;
            string raw = ClipboardHelper.ReadText();
            if (raw == null) raw = "";
            lastClipSeq = seq;
            if (suppressText != null)
            {
                if (NowMs() <= suppressUntilTick && string.Equals(AppStore.NormalizeText(raw), suppressText, StringComparison.Ordinal))
                {
                    lastClipRaw = raw;
                    suppressText = null;
                    Log("clipboard write-back ignored (own copy)");
                    return;
                }
                if (NowMs() > suppressUntilTick) suppressText = null;
            }
            if (lastClipRaw != null && string.Equals(raw, lastClipRaw, StringComparison.Ordinal)) return;
            lastClipRaw = raw;
            string norm = AppStore.NormalizeText(raw);
            if (norm.Length == 0) return;

            string source = ClipboardHelper.GetSourceApp();
            bool isNew;
            Entry e = store.AddClip(raw, source, NowMs(), out isNew);
            if (e == null) return;
            if (!store.SaveData()) { ShowToast("保存失败，内容暂留内存，请检查磁盘", true); RebuildLayout(); return; }
            flashId = e.Id;
            flashUntilTick = NowMs() + 900;
            EnsureAnim();
            scrollClips = 0;
            if (store.Settings.AutoSwitch && tab != TabClips && !composer.InputFocused)
                SwitchTab(TabClips, false);
            RebuildLayout();
            UpdateTrayText();
            Log("clip captured initial=" + initial + " new=" + isNew + " len=" + e.Text.Length + " source=" + e.Source + " clips=" + store.Data.Clips.Count + " tab=" + tab);
            if (widgetShown) Invalidate();
        }

        private void PollTick()
        {
            if (listening) CaptureClipboard(false);
            long now = NowMs();
            if (toastText.Length > 0 && now >= toastUntilTick)
            {
                toastText = "";
                if (widgetShown) Invalidate();
            }
            if (DateTime.Today != lastDateToday)
            {
                lastDateToday = DateTime.Today;
                if (widgetShown) Invalidate();
            }
        }

        private void ToggleListening()
        {
            listening = !listening;
            store.Settings.Paused = !listening;
            store.SaveSettings();
            if (listening)
            {
                lastClipRaw = ClipboardHelper.ReadText();
                lastClipSeq = Native.GetClipboardSequenceNumber();
                ShowToast("已恢复剪贴板监听");
            }
            else ShowToast("已暂停剪贴板监听");
            Log("listening=" + listening);
            RebuildTrayMenu();
            RebuildLayout();
            UpdateTrayText();
            Invalidate();
        }

        private bool SetClipboardSafely(string text)
        {
            if (text == null) return false;
            suppressText = AppStore.NormalizeText(text);
            suppressUntilTick = NowMs() + 1800;
            bool ok = ClipboardHelper.SetText(text);
            if (!ok)
            {
                suppressText = null;
                return false;
            }
            lastClipRaw = text;
            lastClipSeq = Native.GetClipboardSequenceNumber();
            if (lastClipSeq != 0) suppressText = null;
            return true;
        }

        private void CopyToClipboard(string text, string okMessage)
        {
            if (text == null) return;
            if (!SetClipboardSafely(text))
            {
                ShowToast("复制失败：剪贴板被其他程序占用", true);
                return;
            }
            ShowToast(okMessage ?? "已复制到剪贴板");
        }

        // ------------------------------------------------------------------
        // LocalSend 局域网同步
        // ------------------------------------------------------------------
        private void EnsureLocalSendIdentity()
        {
            AppSettings s = store.Settings;
            bool changed = false;
            if (string.IsNullOrEmpty(s.LocalSendAlias))
            {
                s.LocalSendAlias = s.EffectiveLocalSendAlias;
                changed = true;
            }
            if (string.IsNullOrEmpty(s.LocalSendFingerprint))
            {
                s.LocalSendFingerprint = LocalSendService.NewFingerprint();
                changed = true;
            }
            if (changed) store.SaveSettings();
        }

        private void StartLocalSend()
        {
            StopLocalSend();
            EnsureLocalSendIdentity();
            if (!store.Settings.LocalSendEnabled)
            {
                UpdateTrayText();
                return;
            }
            LocalSendService svc = new LocalSendService(store.Settings.EffectiveLocalSendAlias, store.Settings.LocalSendFingerprint,
                LocalSendService.DefaultPort, true, Log);
            svc.ApproveIncoming = ApproveLocalSendIncoming;
            svc.TextReceived += OnLocalSendTextReceived;
            localSend = svc;
            try { svc.Start(); }
            catch (Exception ex) { Log("localsend start error: " + ex.Message); }
            Log("localsend start running=" + svc.IsRunning + " port=" + svc.Port + " err=" + svc.LastError);
            UpdateTrayText();
        }

        private void StopLocalSend()
        {
            LocalSendService svc = localSend;
            localSend = null;
            if (svc == null) return;
            try
            {
                svc.ApproveIncoming = null;
                svc.TextReceived -= OnLocalSendTextReceived;
                svc.Dispose();
            }
            catch { }
        }

        private bool ApproveLocalSendIncoming(LocalSendIncoming inc)
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return false;
            try
            {
                if (InvokeRequired) return (bool)Invoke(new Func<LocalSendIncoming, bool>(ApproveLocalSendOnUi), inc);
                return ApproveLocalSendOnUi(inc);
            }
            catch { return false; }
        }

        private bool ApproveLocalSendOnUi(LocalSendIncoming inc)
        {
            if (IsDisposed || inc == null) return false;
            if (!store.Settings.LocalSendAsk)
            {
                Log("localsend incoming auto-accepted from=" + inc.SenderAlias);
                return true;
            }
            Log("localsend incoming ask from=" + inc.SenderAlias + " bytes=" + inc.TotalSize);
            if (!TopMostMode && tray != null)
            {
                try { tray.ShowBalloonTip(1800, "oranotes", "收到 LocalSend 请求，请在桌面确认。", ToolTipIcon.None); } catch { }
            }
            bool ok = IncomingDialog.Ask(inc, WidgetScreenRect(), TopMostMode);
            RaiseComposerOverlay();
            return ok;
        }

        private void OnLocalSendTextReceived(LocalSendIncoming inc)
        {
            try
            {
                if (IsDisposed || Disposing || !IsHandleCreated) return;
                BeginInvoke(new Action<LocalSendIncoming>(HandleLocalSendText), inc);
            }
            catch { }
        }

        private void HandleLocalSendText(LocalSendIncoming inc)
        {
            if (inc == null || IsDisposed) return;
            string text = AppStore.NormalizeText(inc.Text);
            if (text.Length == 0) return;
            string alias = string.IsNullOrEmpty(inc.SenderAlias) ? "局域网设备" : inc.SenderAlias;
            if (alias.Length > 18) alias = alias.Substring(0, 18);
            bool copied = SetClipboardSafely(text);
            string source = "LocalSend · " + alias;

            bool isNew;
            Entry e = store.AddClip(text, source, NowMs(), out isNew);
            if (e != null)
            {
                if (!store.SaveData()) { ShowToast("保存失败，内容暂留内存，请检查磁盘", true); RebuildLayout(); return; }
                flashId = e.Id;
                flashUntilTick = NowMs() + 1200;
                EnsureAnim();
                scrollClips = 0;
                if (store.Settings.AutoSwitch && tab != TabClips && !composer.InputFocused)
                    SwitchTab(TabClips, false);
                RebuildLayout();
                UpdateTrayText();
            }
            string msg;
            if (copied) msg = "已收到「" + alias + "」的文字 · 已复制到剪贴板";
            else msg = "已收到「" + alias + "」的文字并记入历史，但复制到剪贴板失败";
            if (widgetShown)
            {
                ShowToast(msg, !copied);
                Invalidate();
            }
            else if (tray != null)
            {
                try
                {
                    tray.ShowBalloonTip(2400, "oranotes",
                        copied ? ("已收到「" + alias + "」的文字并复制到剪贴板") : ("已收到「" + alias + "」的文字，但复制失败"),
                        ToolTipIcon.None);
                }
                catch { }
            }
            Log("localsend received alias=" + alias + " len=" + text.Length + " copied=" + copied + " new=" + isNew);
        }

        private string GetDefaultSendText()
        {
            try
            {
                string cur = AppStore.NormalizeText(ClipboardHelper.ReadText());
                if (cur.Length > 0) return cur;
            }
            catch { }
            if (store.Data.Clips.Count > 0) return store.Data.Clips[0].Text;
            return "";
        }

        private void OpenSendDialog(string initialText)
        {
            if (!store.Settings.LocalSendEnabled)
            {
                ShowToast("请先在设置中开启 LocalSend 兼容", true);
                OpenSettings();
                return;
            }
            if (localSend == null) StartLocalSend();
            SendDialog dlg = new SendDialog(localSend, initialText ?? "");
            dlg.TopMost = TopMostMode;
            SufengDialog.PositionFor(dlg, WidgetScreenRect());
            dlg.ShowDialog();
            string sent = dlg.SentTo;
            dlg.Dispose();
            if (!string.IsNullOrEmpty(sent))
            {
                ShowToast("已发送到「" + sent + "」");
                Log("localsend sent to=" + sent);
            }
            RaiseComposerOverlay();
            if (widgetShown) Invalidate();
        }

        // ------------------------------------------------------------------
        // 交互动画 / 提示条
        // ------------------------------------------------------------------
        private void EnsureAnim()
        {
            if (!animTimer.Enabled) animTimer.Start();
        }

        private void AnimTick()
        {
            long now = NowMs();
            bool keep = false;
            if (flashId.Length > 0)
            {
                if (now < flashUntilTick) keep = true;
                else flashId = "";
            }
            if (toastText.Length > 0)
            {
                if (now < toastUntilTick) keep = true;
                else toastText = "";
            }
            if (widgetShown) Invalidate();
            if (!keep) animTimer.Stop();
        }

        private void ShowToast(string text)
        {
            ShowToast(text, false);
        }

        private void ShowToast(string text, bool error)
        {
            toastText = text ?? "";
            toastError = error;
            toastUntilTick = NowMs() + 1900;
            EnsureAnim();
            if (widgetShown) Invalidate();
        }

        // ------------------------------------------------------------------
        // 随记操作
        // ------------------------------------------------------------------
        private bool HandleComposerSubmit(string text)
        {
            bool isNew;
            Entry e;
            if (!store.SaveNewNote(text, "manual", NowMs(), out e, out isNew))
            {
                ShowToast("保存失败，输入内容已保留", true);
                return false;
            }
            selectedNoteId = e.Id;
            scrollNotes = 0;
            ShowToast(isNew ? "随记已保存" : "已定位到相同随记");
            UpdateTrayText(); RebuildLayout(); Invalidate();
            return true;
        }

        private void UndoRemoval()
        {
            if (!store.CanUndo) { ShowToast("没有可撤销的删除操作"); return; }
            if (!store.UndoRemoval()) { ShowToast("恢复失败，请稍后重试", true); return; }
            ShowToast("已撤销上一次删除或清空");
            RebuildLayout(); UpdateTrayText(); Invalidate();
        }

        private void ExportActive()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "导出当前列表";
                dialog.Filter = "纯文本 (*.txt)|*.txt";
                dialog.FileName = "OraNotes-" + (tab == TabClips ? "剪贴板" : "随记") + "-" + DateTime.Now.ToString("yyyyMMdd") + ".txt";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    StringBuilder text = new StringBuilder();
                    foreach (Entry entry in tab == TabClips ? store.Data.Clips : store.Data.Notes)
                    {
                        text.AppendLine(Sufeng.FormatTime(entry.At, true));
                        text.AppendLine(entry.Text); text.AppendLine();
                    }
                    File.WriteAllText(dialog.FileName, text.ToString(), new UTF8Encoding(true));
                    ShowToast("已导出为文本文件");
                }
                catch { ShowToast("导出失败，请检查保存位置", true); }
            }
        }

        private void UpdateTrayMenuLabelOnly()
        {
            // 托盘菜单的勾选与计数只在菜单重建时体现；这里仅刷新托盘提示文本
            UpdateTrayText();
        }

        private void PinClip(Entry clip)
        {
            if (clip == null) return;
            bool isNew;
            Entry n;
            if (!store.SaveNewNote(clip.Text, "clip", NowMs(), out n, out isNew)) { ShowToast("保存失败，请稍后重试", true); return; }
            ShowToast(isNew ? "已存为随记" : "这条已经在随记里了");
            UpdateTrayText();
            RebuildLayout();
            Invalidate();
        }

        private void DeleteClip(string id)
        {
            if (!store.RemoveAndSave(true, id)) { ShowToast("删除未保存，请重试", true); return; }
            if (flashId == id) flashId = "";
            ShowToast("已删除 · Ctrl+Shift+Z 撤销");
            UpdateTrayText();
            RebuildLayout();
            Invalidate();
        }

        private void DeleteNoteDirect(string id)
        {
            if (!store.RemoveAndSave(false, id)) { ShowToast("删除未保存，请重试", true); return; }
            if (selectedNoteId == id) selectedNoteId = "";
            ShowToast("已删除 · Ctrl+Shift+Z 撤销");
            UpdateTrayText();
            RebuildLayout();
            Invalidate();
        }

        private void DeleteNoteWithConfirm(Entry note)
        {
            if (note == null) return;
            string preview = note.Text.Length > 60 ? note.Text.Substring(0, 60).Replace("\n", " ") + "…" : note.Text.Replace("\n", " ");
            bool ok = ConfirmDialog.Ask(this, WidgetScreenRect(), "删除随记", "CONFIRM / DELETE",
                "删除这条随记？可撤销最近一次删除。\n\n「" + preview + "」", "删除", TopMostMode);
            RaiseComposerOverlay();
            if (ok) DeleteNoteDirect(note.Id);
        }

        private void ClearActiveWithConfirm()
        {
            bool clips = tab == TabClips;
            int count = clips ? store.Data.Clips.Count : store.Data.Notes.Count;
            if (count <= 0) return;
            string title = clips ? "清空剪贴板历史" : "清空全部随记";
            string msg = clips
                ? "将清空全部 " + count + " 条剪贴板历史，随记不会受影响。可用 Ctrl+Shift+Z 撤销最近一次操作。"
                : "将清空全部 " + count + " 条随记，可用 Ctrl+Shift+Z 撤销最近一次操作。";
            bool ok = ConfirmDialog.Ask(this, WidgetScreenRect(), title, "CONFIRM / CLEAR", msg, "清空", TopMostMode);
            RaiseComposerOverlay();
            if (!ok) return;
            if (!store.RemoveAndSave(clips, null)) { ShowToast("清空未保存，请重试", true); return; }
            if (clips)
            {
                scrollClips = 0;
                flashId = "";
                ShowToast("已清空剪贴板历史");
            }
            else
            {
                scrollNotes = 0;
                selectedNoteId = "";
                ShowToast("已清空全部随记");
            }
            UpdateTrayText();
            RebuildLayout();
            Invalidate();
        }

        private Rectangle WidgetScreenRect()
        {
            return new Rectangle(screenX, screenY, widgetW, widgetH);
        }

        private void OpenEditor(Entry note)
        {
            if (note == null) return;
            EditorDialog dlg = new EditorDialog(note.Text);
            dlg.TopMost = TopMostMode;
            SufengDialog.PositionFor(dlg, WidgetScreenRect());
            DialogResult dr = dlg.ShowDialog();
            string result = dlg.ResultText;
            dlg.Dispose();
            RaiseComposerOverlay();
            if (dr == DialogResult.OK)
            {
                if (store.UpdateNote(note.Id, result, NowMs()))
                {
                    if (!store.SaveData()) { ShowToast("保存失败，内容暂留内存，请检查磁盘", true); RebuildLayout(); return; }
                    selectedNoteId = note.Id;
                    scrollNotes = 0;
                    ShowToast("随记已更新");
                    UpdateTrayText();
                    RebuildLayout();
                    Invalidate();
                }
            }
        }

        private void OpenSettings()
        {
            EnsureLocalSendIdentity();
            SettingsDialog dlg = new SettingsDialog(store.Settings, dataDir, localSend, store.Settings.LocalSendEnabled);
            dlg.TopMost = TopMostMode;
            SufengDialog.PositionFor(dlg, WidgetScreenRect());
            dlg.ResetLayoutRequested += delegate { ResetLayout(); };
            dlg.SaveRequested += delegate { ApplySettingsFromDialog(dlg.Draft); };
            dlg.CheckUpdateRequested += delegate { OpenUpdateDialog(new Rectangle(dlg.Left, dlg.Top, dlg.Width, dlg.Height)); };
            settingsDialogOpen = true;
            try { dlg.ShowDialog(); }
            finally { settingsDialogOpen = false; }
            dlg.Dispose();
            RaiseComposerOverlay();
            Invalidate();
        }

        private void OpenUpdateDialog(Rectangle anchor)
        {
            UpdateDialog dlg = new UpdateDialog(store.Settings.UpdateUrl);
            dlg.TopMost = TopMostMode;
            SufengDialog.PositionFor(dlg, anchor);
            dlg.ShowDialog();
            bool launch = dlg.LaunchInstaller;
            dlg.Dispose();
            if (!settingsDialogOpen) RaiseComposerOverlay();
            Invalidate();
            if (launch) ExitApp();
        }

        private void ApplySettingsFromDialog(AppSettings next)
        {
            if (next == null) return;
            AppSettings old = store.Settings.Copy();
            next.Normalize();
            // 窗口几何由主窗口实时维护（设置对话框打开期间可能点过“重置窗口位置与大小”），不能用草稿覆盖
            next.X = store.Settings.X; next.Y = store.Settings.Y;
            next.W = store.Settings.W; next.H = store.Settings.H;
            next.HasPos = store.Settings.HasPos;
            if (string.IsNullOrEmpty(next.LocalSendFingerprint)) next.LocalSendFingerprint = store.Settings.LocalSendFingerprint;
            if (string.IsNullOrEmpty(next.LocalSendAlias)) next.LocalSendAlias = store.Settings.EffectiveLocalSendAlias;
            store.ApplySettings(next);
            EnsureLocalSendIdentity();

            if (!noAutostart)
            {
                if (next.AutoStart)
                {
                    if (!AutoStart.SetEnabled(true, exePath)) ShowToast("无法写入开机启动项，请检查系统权限", true);
                }
                else if (old.AutoStart || AutoStart.IsEnabled()) AutoStart.SetEnabled(false, exePath);
            }

            if (old.Paused != next.Paused)
            {
                listening = !next.Paused;
                if (listening)
                {
                    lastClipRaw = ClipboardHelper.ReadText();
                    lastClipSeq = Native.GetClipboardSequenceNumber();
                }
            }
            bool modeChanged = old.Mode != next.Mode;
            bool themeChanged = old.EffectiveTheme != next.EffectiveTheme;
            if (themeChanged)
            {
                Sufeng.ApplyTheme(next.EffectiveTheme);
                BackColor = Sufeng.Paper;
                composer.ApplyTheme();
                ApplyWindowChrome();
                if (ball != null && !ball.IsDisposed) ball.RefreshTheme();
            }
            if (modeChanged) ApplyModeNative(true);
            if (old.LocalSendEnabled != next.LocalSendEnabled || old.LocalSendAlias != next.LocalSendAlias || old.LocalSendFingerprint != next.LocalSendFingerprint)
                StartLocalSend();
            RebuildTrayMenu();
            RebuildLayout();
            UpdateTrayText();
            if (modeChanged) ShowToast(TopMostMode ? "已切换：浮动于所有窗口上方" : "已切换：仅在桌面显示");
            else if (themeChanged) ShowToast(next.EffectiveTheme == AppSettings.ThemeDark ? "已切换主题：深色" : "已切换主题：浅色");
            else ShowToast("设置已保存");
            Invalidate();
        }

        // ------------------------------------------------------------------
        // 窗口位置 / 大小
        // ------------------------------------------------------------------
        private void SaveGeometry()
        {
            AppSettings s = store.Settings;
            s.X = screenX; s.Y = screenY;
            s.W = Math.Max(AppSettings.MinW, Math.Min(AppSettings.MaxW, (int)Math.Round(widgetW / Sufeng.Scale)));
            s.H = Math.Max(AppSettings.MinH, Math.Min(AppSettings.MaxH, (int)Math.Round(widgetH / Sufeng.Scale)));
            s.HasPos = true;
            store.SaveSettings();
            Log("geometry saved x=" + s.X + " y=" + s.Y + " w=" + s.W + " h=" + s.H);
        }

        private void ResetLayout()
        {
            widgetW = Sufeng.S(AppSettings.DefaultW);
            widgetH = Sufeng.S(AppSettings.DefaultH);
            DefaultPosition(widgetW, widgetH, out screenX, out screenY);
            ClampWidgetPosition();
            scrollClips = 0; scrollNotes = 0;
            MoveWidgetNative();
            AppSettings s = store.Settings;
            s.X = screenX; s.Y = screenY; s.W = AppSettings.DefaultW; s.H = AppSettings.DefaultH; s.HasPos = true;
            store.SaveSettings();
            RebuildLayout();
            Invalidate();
            Log("layout reset x=" + screenX + " y=" + screenY + " w=" + widgetW + " h=" + widgetH);
        }

        // ------------------------------------------------------------------
        // 布局计算
        // ------------------------------------------------------------------
        private void AddClippedHit(string key, string arg, string action, Rectangle r, int clipTop, int clipBottom, int W)
        {
            Rectangle vis = Rectangle.Intersect(r, new Rectangle(0, clipTop, W, Math.Max(0, clipBottom - clipTop)));
            if (vis.Width > 0 && vis.Height > 0) hits.Add(new Hit(key, arg, action, vis));
        }

        private void GetFeatureButtons(Rectangle feat, out Rectangle bCopy, out Rectangle bPin, out Rectangle bDel)
        {
            int bh = Sufeng.S(28);
            int y = feat.Bottom - Sufeng.S(10) - bh;
            int gap = Sufeng.S(6);
            bDel = new Rectangle(feat.Right - Sufeng.S(10) - Sufeng.S(48), y, Sufeng.S(48), bh);
            bPin = new Rectangle(bDel.X - gap - Sufeng.S(92), y, Sufeng.S(92), bh);
            bCopy = new Rectangle(bPin.X - gap - Sufeng.S(60), y, Sufeng.S(60), bh);
        }

        private void LayoutClips(Graphics g, int W, int H)
        {
            int bx = Sufeng.S(16), bw = W - Sufeng.S(32);
            int by = bodyRect.Y;
            if (store.Data.Clips.Count == 0)
            {
                scrollClips = 0;
                activeMaxScroll = 0;
                return;
            }
            featRect = new Rectangle(bx, by + Sufeng.S(12), bw, Sufeng.S(FeaturedLogical));
            Entry top = store.Data.Clips[0];
            hits.Add(new Hit("feat", top.Id, "body", featRect));
            Rectangle bCopy, bPin, bDel;
            GetFeatureButtons(featRect, out bCopy, out bPin, out bDel);
            hits.Add(new Hit("feat", top.Id, "copy", bCopy));
            hits.Add(new Hit("feat", top.Id, "pin", bPin));
            hits.Add(new Hit("feat", top.Id, "del", bDel));

            int histY = featRect.Bottom + Sufeng.S(14);
            int rowsTop = histY + Sufeng.S(24);
            int rowH = Sufeng.S(64);
            int vpBottom = footerRect.Y;
            int rows = store.Data.Clips.Count - 1;
            int totalBottom = rowsTop + rows * rowH + Sufeng.S(6);
            int maxScroll = Math.Max(0, totalBottom - vpBottom);
            scrollClips = Math.Max(0, Math.Min(scrollClips, maxScroll));
            activeMaxScroll = maxScroll;
            activeScrollForNotes = false;
            for (int i = 0; i < rows; i++)
            {
                Entry e = store.Data.Clips[i + 1];
                int ry = rowsTop + i * rowH - scrollClips;
                ClipRowLayout rl = new ClipRowLayout();
                rl.Entry = e;
                rl.Row = new Rectangle(0, ry, W, rowH);
                int cy = ry + rowH / 2;
                int bs = Sufeng.S(28);
                rl.Time = new Rectangle(Sufeng.S(16), ry, Sufeng.S(40), rowH);
                rl.BtnDel = new Rectangle(W - Sufeng.S(14) - bs, cy - bs / 2, bs, bs);
                rl.BtnPin = new Rectangle(rl.BtnDel.X - Sufeng.S(2) - bs, cy - bs / 2, bs, bs);
                rl.BtnCopy = new Rectangle(rl.BtnPin.X - Sufeng.S(2) - bs, cy - bs / 2, bs, bs);
                rl.Text = new Rectangle(Sufeng.S(62), ry + Sufeng.S(8), Math.Max(0, rl.BtnCopy.X - Sufeng.S(8) - Sufeng.S(62)), rowH - Sufeng.S(16));
                clipRows.Add(rl);
                AddClippedHit("clip", e.Id, "body", rl.Row, rowsTop, vpBottom, W);
                AddClippedHit("clip", e.Id, "copy", rl.BtnCopy, rowsTop, vpBottom, W);
                AddClippedHit("clip", e.Id, "pin", rl.BtnPin, rowsTop, vpBottom, W);
                AddClippedHit("clip", e.Id, "del", rl.BtnDel, rowsTop, vpBottom, W);
            }
            if (maxScroll > 0) ComputeScrollbar(W, rowsTop, vpBottom, maxScroll, rowsTop + rows * rowH + Sufeng.S(6) - rowsTop, scrollClips);
        }

        private void LayoutNotes(Graphics g, int W, int H)
        {
            int bx = Sufeng.S(16), bw = W - Sufeng.S(32);
            int by = bodyRect.Y;
            composerRect = new Rectangle(bx, by + Sufeng.S(12), bw, Sufeng.S(120));
            int listTop = composerRect.Bottom + Sufeng.S(12);
            int vpBottom = footerRect.Y;

            int count = store.Data.Notes.Count;
            if (count == 0)
            {
                scrollNotes = 0;
                activeMaxScroll = 0;
                int eh = Math.Max(0, vpBottom - listTop - Sufeng.S(2));
                if (eh > 0) hits.Add(new Hit("empty:focus", "", "", new Rectangle(bx, listTop, bw, eh)));
                return;
            }
            int cardX = bx, cardW = bw;
            Font f = Sufeng.Body(9.5f, false);
            int lh = Sufeng.LineH(g, f);
            int maxTextH = lh * 5 + Sufeng.S(2);
            int[] textHs = new int[count];
            int[] cardHs = new int[count];
            int totalGap = 0;
            for (int i = 0; i < count; i++)
            {
                string txt = Preview(store.Data.Notes[i].Text);
                int fullH = TextRenderer.MeasureText(g, txt, f, new Size(Math.Max(Sufeng.S(40), cardW - Sufeng.S(28)), int.MaxValue), Sufeng.FWrap).Height;
                int th = Math.Min(fullH, maxTextH);
                if (th < lh) th = lh;
                textHs[i] = th;
                cardHs[i] = Sufeng.S(12) + th + Sufeng.S(8) + Sufeng.S(24) + Sufeng.S(8);
                totalGap += cardHs[i] + (i > 0 ? Sufeng.S(8) : 0);
            }
            int contentBottom = listTop + totalGap + Sufeng.S(8);
            int maxScroll = Math.Max(0, contentBottom - vpBottom);
            scrollNotes = Math.Max(0, Math.Min(scrollNotes, maxScroll));
            activeMaxScroll = maxScroll;
            activeScrollForNotes = true;
            int y = listTop - scrollNotes;
            for (int i = 0; i < count; i++)
            {
                Entry e = store.Data.Notes[i];
                NoteLayout nl = new NoteLayout();
                nl.Entry = e;
                nl.Card = new Rectangle(cardX, y, cardW, cardHs[i]);
                nl.Text = new Rectangle(cardX + Sufeng.S(14), y + Sufeng.S(12), cardW - Sufeng.S(28), textHs[i]);
                nl.Footer = new Rectangle(cardX + Sufeng.S(14), y + cardHs[i] - Sufeng.S(8) - Sufeng.S(24), cardW - Sufeng.S(28), Sufeng.S(24));
                int bw2 = Sufeng.S(36);
                nl.BtnDel = new Rectangle(nl.Footer.Right - bw2, nl.Footer.Y, bw2, Sufeng.S(24));
                nl.BtnEdit = new Rectangle(nl.BtnDel.X - Sufeng.S(2) - bw2, nl.Footer.Y, bw2, Sufeng.S(24));
                nl.BtnCopy = new Rectangle(nl.BtnEdit.X - Sufeng.S(2) - bw2, nl.Footer.Y, bw2, Sufeng.S(24));
                nl.BtnSend = new Rectangle(nl.BtnCopy.X - Sufeng.S(2) - bw2, nl.Footer.Y, bw2, Sufeng.S(24));
                noteLayouts.Add(nl);
                AddClippedHit("note", e.Id, "body", nl.Card, listTop, vpBottom, W);
                AddClippedHit("note", e.Id, "send", nl.BtnSend, listTop, vpBottom, W);
                AddClippedHit("note", e.Id, "copy", nl.BtnCopy, listTop, vpBottom, W);
                AddClippedHit("note", e.Id, "edit", nl.BtnEdit, listTop, vpBottom, W);
                AddClippedHit("note", e.Id, "del", nl.BtnDel, listTop, vpBottom, W);
                y += cardHs[i] + Sufeng.S(8);
            }
            if (maxScroll > 0) ComputeScrollbar(W, listTop, vpBottom, maxScroll, totalGap + Sufeng.S(8), scrollNotes);
        }

        private void ComputeScrollbar(int W, int vpTop, int vpBottom, int maxScroll, int contentSpan, int scroll)
        {
            int vpH = Math.Max(1, vpBottom - vpTop);
            int trackH = Math.Max(Sufeng.S(20), vpH - Sufeng.S(8));
            int thumbH = (int)Math.Round((double)trackH * vpH / Math.Max(vpH + 1, contentSpan));
            int minThumb = Sufeng.S(26);
            if (thumbH < minThumb) thumbH = minThumb;
            if (thumbH > trackH) thumbH = trackH;
            int ty = vpTop + Sufeng.S(4);
            int thumbY = ty + (int)Math.Round((double)(trackH - thumbH) * scroll / Math.Max(1, maxScroll));
            activeScrollTrack = new Rectangle(W - Sufeng.S(10), ty, Sufeng.S(6), trackH);
            activeScrollThumb = new Rectangle(activeScrollTrack.X, thumbY, activeScrollTrack.Width, thumbH);
        }

        // ------------------------------------------------------------------
        // 随记输入区：直接嵌入主窗口，随页面切换显示 / 隐藏
        // ------------------------------------------------------------------
        private void UpdateComposerAttachment()
        {
            if (!layoutReady) return;
            if (composer.Parent != this)
            {
                composer.Dock = DockStyle.None;
                Controls.Add(composer);
            }
            if (composerRect.Width > 0 && composerRect.Height > 0) composer.Bounds = composerRect;
            UpdateComposerVisibility();
        }

        private void UpdateComposerVisibility()
        {
            composer.Visible = widgetShown && tab == TabNotes && layoutReady;
        }

        private void RaiseComposerOverlay() { }

        private void FocusComposerInput()
        {
            composer.FocusInput();
        }

        private void RebuildLayout()
        {
            if (!layoutReady) return;
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            widgetW = W; widgetH = H;
            hits.Clear();
            clipRows.Clear();
            noteLayouts.Clear();
            activeMaxScroll = 0;
            activeScrollThumb = Rectangle.Empty;
            activeScrollTrack = Rectangle.Empty;
            activeScrollForNotes = (tab == TabNotes);

            int headerH = Sufeng.S(HeaderLogical);
            tabStripRect = new Rectangle(0, headerH, W, Sufeng.S(TabStripLogical));
            int footerH = Sufeng.S(FooterLogical);
            footerRect = new Rectangle(0, H - footerH, W, footerH);
            bodyRect = new Rectangle(0, headerH + Sufeng.S(TabStripLogical), W, H - headerH - Sufeng.S(TabStripLogical) - footerH);
            resizeRect = new Rectangle(W - Sufeng.S(16), H - Sufeng.S(16), Sufeng.S(16), Sufeng.S(16));

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                int iconBtn = Sufeng.S(28);
                // 右上角从左到右：收起为悬浮球、设置、关闭窗口
                hdrCloseRect = new Rectangle(W - Sufeng.S(8) - iconBtn, (headerH - iconBtn) / 2, iconBtn, iconBtn);
                hdrCollapseRect = new Rectangle(hdrCloseRect.X - iconBtn, hdrCloseRect.Y, iconBtn, iconBtn);
                hdrGearRect = new Rectangle(hdrCollapseRect.X - Sufeng.S(2) - iconBtn, hdrCollapseRect.Y, iconBtn, iconBtn);
                int sendH = Sufeng.S(28);
                int sendW = Sufeng.S(8) + Sufeng.S(12) + Sufeng.S(5) + Sufeng.TextW(g, "发送", Sufeng.Body(8.25f, true)) + Sufeng.S(10);
                hdrSendRect = new Rectangle(hdrGearRect.X - Sufeng.S(8) - sendW, (headerH - sendH) / 2, sendW, sendH);
                Font ft = Sufeng.Display(12f);
                int brandTrack = 0;
                int brandRight = Sufeng.S(48) + Sufeng.TrackedTextW(g, BrandWord, ft, brandTrack);
                bool tm = TopMostMode;
                string chipText = tm ? "浮动置顶" : "仅桌面";
                int chipW = Sufeng.S(7) + Sufeng.S(12) + Sufeng.S(4) + Sufeng.TextW(g, chipText, Sufeng.Body(8.25f, true)) + Sufeng.S(8);
                int chipX = brandRight + Sufeng.S(10);
                int maxChipRight = hdrSendRect.X - Sufeng.S(6);
                if (chipX + chipW > maxChipRight) chipW = Sufeng.S(28);
                modeChipRect = new Rectangle(chipX, (headerH - Sufeng.S(28)) / 2, chipW, Sufeng.S(28));
                hits.Add(new Hit("hdr:mode", "", "", modeChipRect));
                hits.Add(new Hit("hdr:send", "", "", hdrSendRect));
                hits.Add(new Hit("hdr:gear", "", "", hdrGearRect));
                hits.Add(new Hit("hdr:collapse", "", "", hdrCollapseRect));
                hits.Add(new Hit("hdr:close", "", "", hdrCloseRect));

                int ty = tabStripRect.Y;
                tabClipsRect = new Rectangle(Sufeng.S(8), ty, Sufeng.S(108), Sufeng.S(TabStripLogical));
                tabNotesRect = new Rectangle(Sufeng.S(116), ty, Sufeng.S(88), Sufeng.S(TabStripLogical));
                hits.Add(new Hit("tab:clips", "", "", tabClipsRect));
                hits.Add(new Hit("tab:notes", "", "", tabNotesRect));

                string toolText = tab == TabClips ? (listening ? "暂停" : "继续") : "新建";
                int toolW = Sufeng.S(10) + Sufeng.S(11) + Sufeng.S(5) + Sufeng.TextW(g, toolText, Sufeng.Body(8.5f, true)) + Sufeng.S(10);
                toolBtnRect = new Rectangle(W - Sufeng.S(16) - toolW, ty + (Sufeng.S(TabStripLogical) - Sufeng.S(28)) / 2, toolW, Sufeng.S(28));
                hits.Add(new Hit("tool:primary", "", "", toolBtnRect));

                string clearText = tab == TabClips ? "清空剪贴" : "清空随记";
                int clearW = Sufeng.TextW(g, clearText, Sufeng.Body(8.25f, false)) + Sufeng.S(20);
                clearBtnRect = new Rectangle(W - Sufeng.S(16) - clearW, footerRect.Y + Sufeng.S(6), clearW, footerRect.Height - Sufeng.S(12));
                int activeCount = tab == TabClips ? store.Data.Clips.Count : store.Data.Notes.Count;
                if (activeCount > 0) hits.Add(new Hit("footer:clear", "", "", clearBtnRect));

                if (tab == TabClips)
                {
                    LayoutClips(g, W, H);
                }
                else
                {
                    LayoutNotes(g, W, H);
                }
            }
            UpdateComposerAttachment();
        }

        private Hit FindHit(Point p)
        {
            for (int i = hits.Count - 1; i >= 0; i--)
            {
                if (hits[i].Rect.Contains(p)) return hits[i];
            }
            return null;
        }

        private void SetHover(Hit h)
        {
            string k = h != null ? h.Key : "";
            string a = h != null ? h.Arg : "";
            string ac = h != null ? h.Action : "";
            if (k != hoverKey || a != hoverArg || ac != hoverAction)
            {
                hoverKey = k; hoverArg = a; hoverAction = ac;
                if (widgetShown) Invalidate();
            }
        }

        private void SwitchTab(string newTab, bool focusComposer)
        {
            if (newTab != TabNotes) newTab = TabClips;
            if (tab == newTab)
            {
                if (focusComposer && newTab == TabNotes) FocusComposerInput();
                return;
            }
            tab = newTab;
            hoverKey = ""; hoverArg = ""; hoverAction = "";
            if (tab != TabNotes) { try { if (ActiveControl != null) ActiveControl = null; } catch { } }
            RebuildLayout();
            Log("switch tab=" + tab);
            if (widgetShown) Invalidate();
            if (focusComposer && tab == TabNotes) FocusComposerInput();
        }

        // ------------------------------------------------------------------
        // 命中动作
        // ------------------------------------------------------------------
        private void ExecuteHit(Hit h)
        {
            switch (h.Key)
            {
                case "hdr:mode":
                    SetMode(TopMostMode ? AppSettings.ModeDesktop : AppSettings.ModeTopMost);
                    break;
                case "hdr:send":
                    OpenSendDialog(GetDefaultSendText());
                    break;
                case "hdr:gear":
                    OpenSettings();
                    break;
                case "hdr:collapse":
                    CollapseToBall();
                    break;
                case "hdr:close":
                    HandleCloseButton();
                    break;
                case "tab:clips":
                    SwitchTab(TabClips, false);
                    break;
                case "tab:notes":
                    SwitchTab(TabNotes, false);
                    break;
                case "tool:primary":
                    if (tab == TabClips) ToggleListening();
                    else SwitchTab(TabNotes, true);
                    break;
                case "footer:clear":
                    ClearActiveWithConfirm();
                    break;
                case "empty:focus":
                    FocusComposerInput();
                    break;
                case "feat":
                {
                    Entry top = store.FindClip(h.Arg);
                    if (top == null) break;
                    if (h.Action == "copy" || h.Action == "body") CopyToClipboard(top.Text, "已复制到剪贴板");
                    else if (h.Action == "pin") PinClip(top);
                    else if (h.Action == "del") DeleteClip(top.Id);
                    break;
                }
                case "clip":
                {
                    Entry c = store.FindClip(h.Arg);
                    if (c == null) break;
                    if (h.Action == "copy" || h.Action == "body") CopyToClipboard(c.Text, "已复制到剪贴板");
                    else if (h.Action == "pin") PinClip(c);
                    else if (h.Action == "del") DeleteClip(c.Id);
                    break;
                }
                case "note":
                {
                    Entry n = store.FindNote(h.Arg);
                    if (n == null) break;
                    if (h.Action == "body")
                    {
                        selectedNoteId = n.Id;
                        RebuildLayout();
                        Invalidate();
                    }
                    else if (h.Action == "copy") CopyToClipboard(n.Text, "已复制随记到剪贴板");
                    else if (h.Action == "send") OpenSendDialog(n.Text);
                    else if (h.Action == "edit") OpenEditor(n);
                    else if (h.Action == "del") DeleteNoteWithConfirm(n);
                    break;
                }
                default:
                    break;
            }
        }

        private void HandleCloseButton()
        {
            if (store.Settings.EffectiveCloseAction == AppSettings.CloseActionExit)
            {
                ExitApp();
                return;
            }
            HideWidget();
            HideBallInternal();
            RebuildTrayMenu();
            Log("window close -> minimized to tray");
        }

        private void ExitApp()
        {
            reallyExit = true;
            Close();
        }

        // ------------------------------------------------------------------
        // 第二实例唤起
        // ------------------------------------------------------------------
        private void StartShowListener()
        {
            if (showEvent == null) return;
            Thread t = new Thread(delegate()
            {
                try
                {
                    while (true)
                    {
                        showEvent.WaitOne();
                        try
                        {
                            if (IsDisposed || !IsHandleCreated) break;
                            BeginInvoke(new MethodInvoker(ShowFromSecondInstance));
                        }
                        catch { break; }
                    }
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void ShowFromSecondInstance()
        {
            HideBallInternal();
            ShowWidget(true);
            RebuildTrayMenu();
            ShowToast("oranotes 已在运行");
            if (tab == TabNotes) FocusComposerInput();
            Invalidate();
        }

        // ------------------------------------------------------------------
        // 生命周期
        // ------------------------------------------------------------------
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                bool ok = Native.AddClipboardFormatListener(Handle);
                Log("AddClipboardFormatListener ok=" + ok + " err=" + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            }
            catch (Exception ex) { Log("AddClipboardFormatListener error: " + ex.Message); }
            ApplyWindowChrome();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 不擦背景：由 OnPaint 整面填充，避免闪烁
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (firstShown) return;
            firstShown = true;
            Log("shown mode=" + store.Settings.Mode + " pos=" + screenX + "," + screenY + " size=" + widgetW + "x" + widgetH + " scale=" + Sufeng.Scale);
            ApplyModeNative(true);
            pollTimer.Start();
            pulseTimer.Start();
            houseTimer.Start();
            if (!noAutostart && store.Settings.AutoStart)
            {
                try { AutoStart.SetEnabled(true, exePath); } catch { }
            }
            CaptureClipboard(true);
            StartLocalSend();
            UpdateTrayText();
            RebuildTrayMenu();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!layoutReady) return;
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            widgetW = W; widgetH = H;
            if (IsHandleCreated) NativeRound = Native.ApplyNativeRoundCorners(Handle);
            RebuildLayout();
            if (widgetShown) Invalidate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!reallyExit)
            {
                e.Cancel = true;
                HideWidget();
                HideBallInternal();
                RebuildTrayMenu();
                return;
            }
            try { SaveGeometry(); } catch { }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopLocalSend();
            try { pollTimer.Stop(); animTimer.Stop(); houseTimer.Stop(); pulseTimer.Stop(); trayClickTimer.Stop(); } catch { }
            try { if (IsHandleCreated) Native.RemoveClipboardFormatListener(Handle); } catch { }
            try { if (ball != null) { ball.Dispose(); ball = null; } } catch { }
            try { if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; } } catch { }
            Log("closed");
            base.OnFormClosed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_CLIPBOARDUPDATE)
            {
                if (listening) CaptureClipboard(false);
                else Log("clipboard update ignored (paused)");
            }
            base.WndProc(ref m);
        }

        // ------------------------------------------------------------------
        // 鼠标 / 键盘
        // ------------------------------------------------------------------
        private void FocusWidget()
        {
            try { if (ActiveControl != null) ActiveControl = null; } catch { }
            try { Focus(); } catch { }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                ShowContextMenuForPoint(e.Location);
                RaiseComposerOverlay();
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            FocusWidget();
            RaiseComposerOverlay();
            if (resizeRect.Contains(e.Location))
            {
                resizing = true;
                resizeStartCursor = Cursor.Position;
                resizeStartW = widgetW;
                resizeStartH = widgetH;
                Capture = true;
                return;
            }
            int W = ClientSize.Width;
            if (activeMaxScroll > 0 && e.X >= W - Sufeng.S(12) && e.Y >= bodyRect.Y && e.Y < footerRect.Y)
            {
                if (activeScrollThumb.Contains(e.Location))
                {
                    scrollbarDrag = true;
                    scrollDragStartY = Cursor.Position.Y;
                    scrollDragStartScroll = activeScrollForNotes ? scrollNotes : scrollClips;
                    Capture = true;
                    return;
                }
                if (activeScrollTrack.Contains(e.Location))
                {
                    int usable = Math.Max(1, activeScrollTrack.Height - activeScrollThumb.Height);
                    float ratio = (float)(e.Y - activeScrollTrack.Y - activeScrollThumb.Height / 2) / usable;
                    if (ratio < 0f) ratio = 0f;
                    if (ratio > 1f) ratio = 1f;
                    int ns = (int)Math.Round(ratio * activeMaxScroll);
                    if (activeScrollForNotes) scrollNotes = ns; else scrollClips = ns;
                    RebuildLayout();
                    Invalidate();
                    return;
                }
            }
            Hit h = FindHit(e.Location);
            if (h != null) { ExecuteHit(h); return; }
            if (e.Y < Sufeng.S(HeaderLogical))
            {
                dragging = true;
                dragStartCursor = Cursor.Position;
                dragStartX = screenX;
                dragStartY = screenY;
                Capture = true;
                return;
            }
            if (tab == TabNotes && selectedNoteId.Length > 0)
            {
                selectedNoteId = "";
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            lastMouse = e.Location;
            if (dragging)
            {
                Point cur = Cursor.Position;
                screenX = dragStartX + (cur.X - dragStartCursor.X);
                screenY = dragStartY + (cur.Y - dragStartCursor.Y);
                MoveWidgetNative();
                return;
            }
            if (resizing)
            {
                Point cur = Cursor.Position;
                int nw = resizeStartW + (cur.X - resizeStartCursor.X);
                int nh = resizeStartH + (cur.Y - resizeStartCursor.Y);
                Rectangle vs = SystemInformation.VirtualScreen;
                int maxW = Math.Min(Sufeng.S(AppSettings.MaxW), Math.Max(Sufeng.S(AppSettings.MinW), vs.Right - screenX));
                int maxH = Math.Min(Sufeng.S(AppSettings.MaxH), Math.Max(Sufeng.S(AppSettings.MinH), vs.Bottom - screenY));
                nw = Math.Max(Sufeng.S(AppSettings.MinW), Math.Min(maxW, nw));
                nh = Math.Max(Sufeng.S(AppSettings.MinH), Math.Min(maxH, nh));
                if (nw != widgetW || nh != widgetH)
                {
                    widgetW = nw; widgetH = nh;
                    MoveWidgetNative();
                }
                return;
            }
            if (scrollbarDrag)
            {
                int curY = Cursor.Position.Y;
                int usable = Math.Max(1, activeScrollTrack.Height - activeScrollThumb.Height);
                double delta = (double)(curY - scrollDragStartY) * activeMaxScroll / usable;
                int ns = Math.Max(0, Math.Min(activeMaxScroll, scrollDragStartScroll + (int)Math.Round(delta)));
                if (activeScrollForNotes)
                {
                    if (ns != scrollNotes) { scrollNotes = ns; RebuildLayout(); Invalidate(); }
                }
                else
                {
                    if (ns != scrollClips) { scrollClips = ns; RebuildLayout(); Invalidate(); }
                }
                return;
            }
            Hit h = FindHit(e.Location);
            SetHover(h);
            if (resizeRect.Contains(e.Location)) Cursor = Cursors.SizeNWSE;
            else if (h != null) Cursor = Cursors.Hand;
            else if (e.Y < Sufeng.S(HeaderLogical)) Cursor = Cursors.SizeAll;
            else Cursor = Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging)
            {
                dragging = false;
                Capture = false;
                ClampWidgetPosition();
                MoveWidgetNative();
                SaveGeometry();
                Invalidate();
            }
            else if (resizing)
            {
                resizing = false;
                Capture = false;
                SaveGeometry();
                RebuildLayout();
                Invalidate();
            }
            else if (scrollbarDrag)
            {
                scrollbarDrag = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!dragging && !resizing && !scrollbarDrag)
            {
                SetHover(null);
                Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button != MouseButtons.Left) return;
            Hit h = FindHit(e.Location);
            if (h != null && h.Key == "note" && (h.Action == "body" || h.Action == "edit"))
            {
                Entry n = store.FindNote(h.Arg);
                if (n != null) OpenEditor(n);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (activeMaxScroll <= 0) return;
            int notches = e.Delta / 120;
            if (notches == 0) notches = e.Delta > 0 ? 1 : -1;
            int step = Sufeng.S(56);
            int delta = -notches * step;
            if (tab == TabClips)
            {
                int ns = Math.Max(0, Math.Min(activeMaxScroll, scrollClips + delta));
                if (ns != scrollClips) { scrollClips = ns; RebuildLayout(); Invalidate(); }
            }
            else
            {
                int ns = Math.Max(0, Math.Min(activeMaxScroll, scrollNotes + delta));
                if (ns != scrollNotes) { scrollNotes = ns; RebuildLayout(); Invalidate(); }
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Control && e.Shift && e.KeyCode == Keys.Z) { UndoRemoval(); e.SuppressKeyPress = true; return; }
            if (e.Control && e.Shift && e.KeyCode == Keys.E) { ExportActive(); e.SuppressKeyPress = true; return; }
            if (e.Control && e.KeyCode == Keys.D1) { SwitchTab(TabClips, false); e.Handled = true; return; }
            if (e.Control && e.KeyCode == Keys.D2) { SwitchTab(TabNotes, true); e.Handled = true; return; }
            if (e.Control && e.KeyCode == Keys.Tab) { SwitchTab(tab == TabClips ? TabNotes : TabClips, tab == TabClips); e.Handled = true; return; }
            if (e.Control && e.KeyCode == Keys.N) { SwitchTab(TabNotes, true); e.Handled = true; return; }
            base.OnKeyDown(e);
        }

        // ------------------------------------------------------------------
        // 右键菜单
        // ------------------------------------------------------------------
        private void ShowContextMenuForPoint(Point p)
        {
            Hit h = FindHit(p);
            ContextMenuStrip m = MenuStyle.Create();
            if (h != null && h.Key == "clip" && store.FindClip(h.Arg) != null)
            {
                string id = h.Arg;
                m.Items.Add(MenuStyle.Item("复制", delegate { Entry c = store.FindClip(id); if (c != null) CopyToClipboard(c.Text, "已复制到剪贴板"); }));
                m.Items.Add(MenuStyle.Item("发送到附近设备…", delegate { Entry c = store.FindClip(id); if (c != null) OpenSendDialog(c.Text); }));
                m.Items.Add(MenuStyle.Item("存为随记", delegate { Entry c = store.FindClip(id); if (c != null) PinClip(c); }));
                m.Items.Add(MenuStyle.Item("删除这条", delegate { DeleteClip(id); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(MenuStyle.Item("清空剪贴板历史…", delegate { ClearActiveWithConfirm(); }));
            }
            else if (h != null && h.Key == "feat" && store.FindClip(h.Arg) != null)
            {
                Entry top = store.FindClip(h.Arg);
                string id = top.Id;
                m.Items.Add(MenuStyle.Item("复制", delegate { Entry c = store.FindClip(id); if (c != null) CopyToClipboard(c.Text, "已复制到剪贴板"); }));
                m.Items.Add(MenuStyle.Item("发送到附近设备…", delegate { Entry c = store.FindClip(id); if (c != null) OpenSendDialog(c.Text); }));
                m.Items.Add(MenuStyle.Item("存为随记", delegate { Entry c = store.FindClip(id); if (c != null) PinClip(c); }));
                m.Items.Add(MenuStyle.Item("删除这条", delegate { DeleteClip(id); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(MenuStyle.Item("清空剪贴板历史…", delegate { ClearActiveWithConfirm(); }));
            }
            else if (h != null && h.Key == "note" && store.FindNote(h.Arg) != null)
            {
                string id = h.Arg;
                m.Items.Add(MenuStyle.Item("复制", delegate { Entry n = store.FindNote(id); if (n != null) CopyToClipboard(n.Text, "已复制随记到剪贴板"); }));
                m.Items.Add(MenuStyle.Item("发送到附近设备…", delegate { Entry n = store.FindNote(id); if (n != null) OpenSendDialog(n.Text); }));
                m.Items.Add(MenuStyle.Item("编辑随记", delegate { Entry n = store.FindNote(id); if (n != null) OpenEditor(n); }));
                m.Items.Add(MenuStyle.Item("删除随记", delegate { Entry n = store.FindNote(id); if (n != null) DeleteNoteWithConfirm(n); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(MenuStyle.Item("清空随记…", delegate { ClearActiveWithConfirm(); }));
            }
            else
            {
                m.Items.Add(MenuStyle.Item(widgetShown ? "隐藏到托盘" : "显示小框", delegate { ToggleWidgetFromTray(); }));
                m.Items.Add(MenuStyle.Item("收起为悬浮球", delegate { CollapseToBall(); }));
                m.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem mTop = MenuStyle.Item("浮动于所有窗口上方", delegate { SetMode(AppSettings.ModeTopMost); });
                mTop.Checked = TopMostMode;
                ToolStripMenuItem mDesk = MenuStyle.Item("仅在桌面显示", delegate { SetMode(AppSettings.ModeDesktop); });
                mDesk.Checked = !TopMostMode;
                m.Items.Add(mTop);
                m.Items.Add(mDesk);
                m.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem mPause = MenuStyle.Item(listening ? "暂停剪贴板监听" : "恢复剪贴板监听", delegate { ToggleListening(); });
                mPause.Checked = !listening;
                m.Items.Add(mPause);
                m.Items.Add(MenuStyle.Item("发送剪贴板内容…", delegate { OpenSendDialog(GetDefaultSendText()); }));
                m.Items.Add(MenuStyle.Item("设置…", delegate { OpenSettings(); }));
                m.Items.Add(MenuStyle.Item("检测更新…", delegate { OpenUpdateDialog(WidgetScreenRect()); }));
                m.Items.Add(MenuStyle.Item("重置窗口位置与大小", delegate { ResetLayout(); }));
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add(MenuStyle.Item("退出 oranotes", delegate { ExitApp(); }));
            }
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem undo = MenuStyle.Item("撤销删除 / 清空    Ctrl+Shift+Z", delegate { UndoRemoval(); });
            undo.Enabled = store.CanUndo;
            m.Items.Add(undo);
            m.Items.Add(MenuStyle.Item("导出当前列表…    Ctrl+Shift+E", delegate { ExportActive(); }));
            m.Closed += delegate
            {
                try { BeginInvoke(new MethodInvoker(delegate { try { m.Dispose(); } catch { } })); } catch { }
            };
            m.Show(Cursor.Position);
        }

        // ------------------------------------------------------------------
        // 绘制
        // ------------------------------------------------------------------
        protected override void OnPaint(PaintEventArgs e)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W <= 0 || H <= 0) return;
            Sufeng.PaintWindow(e.Graphics, delegate(Graphics g)
            {
                Sufeng.Fill(g, Sufeng.Paper, new Rectangle(0, 0, W, H));
                PaintHeader(g);
                PaintTabs(g);
                if (tab == TabClips) PaintClipsBody(g);
                else PaintNotesBody(g);
                PaintFooter(g);
                if (toastText.Length > 0 && NowMs() < toastUntilTick) PaintToast(g);
                if (NativeRound) Sufeng.FrameRound(g, Sufeng.LineStrong, new Rectangle(0, 0, W, H), Sufeng.S(Sufeng.RadWindow));
                else Sufeng.Frame(g, Sufeng.LineStrong, new Rectangle(0, 0, W, H));
            });
        }

        private void PaintHeader(Graphics g)
        {
            int W = ClientSize.Width, hh = Sufeng.S(HeaderLogical);
            Sufeng.Fill(g, Sufeng.Card, new Rectangle(0, 0, W, hh));
            int logoSize = Sufeng.S(24);
            BrandMark.Draw(g, new RectangleF(Sufeng.S(16), (hh - logoSize) / 2f, logoSize, logoSize), true, Color.White);
            Font ft = Sufeng.Display(12f);
            int tx = Sufeng.S(48);
            Sufeng.TrackedText(g, BrandWord, ft, new Rectangle(tx, 0, Sufeng.S(160), hh), Sufeng.Ink, 0, Sufeng.FSingleVC);

            bool tm = TopMostMode;
            bool chipHover = hoverKey == "hdr:mode";
            Rectangle chip = modeChipRect;
            int rad = Sufeng.S(Sufeng.RadControl);
            Sufeng.FillRound(g, chipHover ? Sufeng.Selected : Sufeng.Paper, chip, rad);
            Sufeng.FrameRound(g, chipHover ? Sufeng.VioletLine : Sufeng.Line, chip, rad);
            float isz = Sufeng.SF(12);
            Icons.Draw(g, tm ? "pin" : "desktop", new RectangleF(chip.X + Sufeng.S(7), chip.Y + (chip.Height - isz) / 2f, isz, isz), Sufeng.AccentText, Sufeng.SF(1.4f));
            if (chip.Width > Sufeng.S(40)) Sufeng.Text(g, tm ? "浮动置顶" : "仅桌面", Sufeng.Body(8.25f, true), new Rectangle(chip.X + Sufeng.S(23), chip.Y, Math.Max(0, chip.Width - Sufeng.S(25)), chip.Height), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);

            // 局域网发送按钮：轻底色与品牌色图标
            bool sendHover = hoverKey == "hdr:send";
            Rectangle sb = hdrSendRect;
            Sufeng.FillRound(g, sendHover ? Sufeng.Selected : Sufeng.Paper, sb, rad);
            Sufeng.FrameRound(g, sendHover ? Sufeng.VioletLine : Sufeng.Line, sb, rad);
            Color sendFg = Sufeng.AccentText;
            float sendIsz = Sufeng.SF(11);
            Icons.Draw(g, "send", new RectangleF(sb.X + Sufeng.S(10), sb.Y + (sb.Height - sendIsz) / 2f, sendIsz, sendIsz), sendFg, Sufeng.SF(1.35f));
            Sufeng.Text(g, "发送", Sufeng.Body(8.25f, true), new Rectangle(sb.X + Sufeng.S(10) + Sufeng.S(11) + Sufeng.S(5), sb.Y, Math.Max(0, sb.Width - Sufeng.S(28)), sb.Height), sendFg, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);

            PaintHeaderIcon(g, "tune", hdrGearRect, "hdr:gear", false);
            PaintHeaderIcon(g, "collapse", hdrCollapseRect, "hdr:collapse", false);
            PaintHeaderIcon(g, "close", hdrCloseRect, "hdr:close", true);
        }

        private void PaintHeaderIcon(Graphics g, string icon, Rectangle r, string key, bool danger)
        {
            bool hover = hoverKey == key;
            Color ic = hover ? (danger ? Sufeng.CoralDeep : Sufeng.AccentText) : Sufeng.Muted;
            if (hover) Sufeng.FillRound(g, danger ? Sufeng.CoralSoft : Sufeng.Selected, r, Sufeng.S(Sufeng.RadControl));
            float isz = Sufeng.SF(14);
            Icons.Draw(g, icon, new RectangleF(r.X + (r.Width - isz) / 2f, r.Y + (r.Height - isz) / 2f, isz, isz), ic, Sufeng.SF(1.5f));
        }

        private void PaintTabs(Graphics g)
        {
            int W = ClientSize.Width;
            Rectangle strip = tabStripRect;
            Sufeng.Fill(g, Sufeng.Card, strip);
            Sufeng.HLine(g, Sufeng.Line, 0, W, strip.Bottom - 1);
            PaintTab(g, tabClipsRect, TabClips, "剪贴板", store.Data.Clips.Count);
            PaintTab(g, tabNotesRect, TabNotes, "随记", store.Data.Notes.Count);
            bool th = hoverKey == "tool:primary";
            string toolText = tab == TabClips ? (listening ? "暂停" : "继续") : "新建";
            string toolIcon = tab == TabClips ? (listening ? "pause" : "play") : "plus";
            PaintMiniButton(g, toolBtnRect, toolIcon, toolText, th);
        }

        private void PaintTab(Graphics g, Rectangle r, string tabId, string title, int count)
        {
            bool active = tab == tabId;
            bool hover = hoverKey == ("tab:" + tabId);
            int rad = Sufeng.S(Sufeng.RadControl);
            if (!active && hover) Sufeng.FillRound(g, Sufeng.Hover, new Rectangle(r.X + Sufeng.S(4), r.Y + Sufeng.S(5), r.Width - Sufeng.S(8), r.Height - Sufeng.S(10)), rad);
            if (active)
            {
                Sufeng.FillRound(g, Sufeng.VioletSoft, new Rectangle(r.X + Sufeng.S(4), r.Y + Sufeng.S(6), r.Width - Sufeng.S(8), r.Height - Sufeng.S(12)), rad);
            }
            Font ft = Sufeng.Body(9.5f, true);
            string t = title;
            int tw = Sufeng.TextW(g, t, ft);
            int x = r.X + Sufeng.S(12);
            Sufeng.Text(g, t, ft, new Rectangle(x, r.Y, tw + Sufeng.S(2), r.Height), active ? Sufeng.AccentText : (hover ? Sufeng.Ink : Sufeng.Muted), Sufeng.FSingleVC);
            string num = count > 99 ? "99+" : count.ToString();
            Font fm = Sufeng.Mono(8f, false);
            int nw = Math.Max(Sufeng.S(18), Sufeng.TextW(g, num, fm) + Sufeng.S(10));
            Rectangle badge = new Rectangle(x + tw + Sufeng.S(6), r.Y + (r.Height - Sufeng.S(18)) / 2, nw, Sufeng.S(18));
            Sufeng.FillRound(g, active ? Sufeng.Card : Sufeng.Paper2, badge, Sufeng.S(Sufeng.RadBadge));
            Sufeng.Text(g, num, fm, badge, active ? Sufeng.AccentText : Sufeng.Muted, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
        }

        private void PaintMiniButton(Graphics g, Rectangle r, string icon, string text, bool hover)
        {
            int rad = Sufeng.S(Sufeng.RadControl);
            Sufeng.FillRound(g, hover ? Sufeng.Selected : Sufeng.Card, r, rad);
            Sufeng.FrameRound(g, hover ? Sufeng.Violet : Sufeng.FieldLine, r, rad);
            Color fg = hover ? Sufeng.AccentText : Sufeng.Ink;
            Font f = Sufeng.Body(8.25f, true);
            int iw = Sufeng.S(11), gap = Sufeng.S(5);
            int tw = Sufeng.TextW(g, text, f);
            int x = r.X + (r.Width - (iw + gap + tw)) / 2;
            Icons.Draw(g, icon, new RectangleF(x, r.Y + (r.Height - iw) / 2f, iw, iw), fg, Sufeng.SF(1.35f));
            Sufeng.Text(g, text, f, new Rectangle(x + iw + gap, r.Y, r.Right - (x + iw + gap), r.Height), fg, Sufeng.FSingleVC | TextFormatFlags.Left);
        }

        private void PaintFooter(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            Rectangle f = footerRect;
            Sufeng.Fill(g, Sufeng.Card, f);
            Sufeng.HLine(g, Sufeng.Line, 0, W, f.Y);
            int top = f.Y + 1;
            int mid = top + (H - top) / 2;
            Color dot = listening ? Sufeng.Success : Sufeng.MutedLight;
            Sufeng.FillEllipse(g, dot, new Rectangle(Sufeng.S(16), mid - Sufeng.S(3), Sufeng.S(6), Sufeng.S(6)));
            string status;
            if (tab == TabClips)
                status = listening ? "正在记录剪贴板 · 仅存本机" : "剪贴板记录已暂停";
            else
                status = listening ? ("已保存在本机 · " + store.Data.Notes.Count + " 条随记") : ("已暂停监听 · " + store.Data.Notes.Count + " 条随记");
            int sx = Sufeng.S(16) + Sufeng.S(6) + Sufeng.S(7);
            int sr = clearBtnRect.X - Sufeng.S(4);
            Sufeng.Text(g, status, Sufeng.Body(8.25f, false), new Rectangle(sx, top, Math.Max(0, sr - sx), H - top), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            int activeCount = tab == TabClips ? store.Data.Clips.Count : store.Data.Notes.Count;
            if (activeCount > 0)
            {
                bool ch = hoverKey == "footer:clear";
                int rad = Sufeng.S(Sufeng.RadBadge);
                if (ch) Sufeng.FillRound(g, Sufeng.CoralSoft, clearBtnRect, rad);
                string ct = tab == TabClips ? "清空剪贴" : "清空随记";
                Sufeng.Text(g, ct, Sufeng.Body(8.25f, false), clearBtnRect, ch ? Sufeng.CoralDeep : Sufeng.Muted, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
            }
            using (Pen p = new Pen(Sufeng.LineStrong, 1f))
            {
                int rx = W - 4, ry = H - 4;
                g.DrawLine(p, rx - Sufeng.S(7), ry - Sufeng.S(1), rx - Sufeng.S(1), ry - Sufeng.S(7));
                g.DrawLine(p, rx - Sufeng.S(4), ry - Sufeng.S(1), rx - Sufeng.S(1), ry - Sufeng.S(4));
            }
        }

        private void PaintToast(Graphics g)
        {
            Font f = Sufeng.Body(8.5f, false);
            int tw = Math.Min(Sufeng.TextW(g, toastText, f), ClientSize.Width - Sufeng.S(72));
            int bw = tw + Sufeng.S(42), bh = Sufeng.S(32);
            int x = (ClientSize.Width - bw) / 2;
            int y = footerRect.Y - bh - Sufeng.S(12);
            if (SystemInformation.IsMenuAnimationEnabled)
            {
                float t = Math.Min(1f, Math.Max(0f, (1900 - (toastUntilTick - NowMs())) / 180f));
                y += (int)(Sufeng.S(10) * (1f - t) * (1f - t));
            }
            Rectangle tr = new Rectangle(x, y, bw, bh);
            Sufeng.FillRound(g, Sufeng.HeaderInk, tr, Sufeng.S(Sufeng.RadControl));
            if (Sufeng.DarkMode) Sufeng.FrameRound(g, Sufeng.LineStrong, tr, Sufeng.S(Sufeng.RadControl));
            Sufeng.FillEllipse(g, toastError ? Sufeng.Coral : Sufeng.Success, new Rectangle(x + Sufeng.S(13), y + (bh - Sufeng.S(6)) / 2, Sufeng.S(6), Sufeng.S(6)));
            Sufeng.Text(g, toastText, f, new Rectangle(x + Sufeng.S(27), y, bw - Sufeng.S(38), bh), Sufeng.White, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }

        private void PaintSmallButton(Graphics g, Rectangle r, string text, string icon, int style, bool hover)
        {
            int rad = Sufeng.S(Sufeng.RadControl);
            Color fg = Sufeng.Ink;
            if (style == 1)
            {
                Sufeng.FillRound(g, hover ? Sufeng.VioletDeep : Sufeng.Violet, r, rad);
                fg = Sufeng.White;
            }
            else if (style == 0)
            {
                Sufeng.FillRound(g, hover ? Sufeng.Selected : Sufeng.Card, r, rad);
                Sufeng.FrameRound(g, hover ? Sufeng.Violet : Sufeng.FieldLine, r, rad);
                fg = hover ? Sufeng.AccentText : Sufeng.Ink;
            }
            else
            {
                if (hover) Sufeng.FillRound(g, Sufeng.CoralSoft, r, rad);
                fg = hover ? Sufeng.CoralDeep : Sufeng.Muted;
            }
            Font f = Sufeng.Body(8.25f, true);
            int iw = icon != null ? Sufeng.S(11) : 0;
            int gap = icon != null ? Sufeng.S(4) : 0;
            int tw = Sufeng.TextW(g, text, f);
            int x = r.X + Math.Max(Sufeng.S(2), (r.Width - (iw + gap + tw)) / 2);
            if (icon != null)
            {
                float iy = r.Y + (r.Height - iw) / 2f;
                Icons.Draw(g, icon, new RectangleF(x, iy, iw, iw), fg, Sufeng.SF(1.35f));
                x += iw + gap;
            }
            Sufeng.Text(g, text, f, new Rectangle(x, r.Y, r.Right - x, r.Height), fg, Sufeng.FSingleVC | TextFormatFlags.Left);
        }

        // ---------------- 剪贴板页 ----------------
        private void PaintClipsBody(Graphics g)
        {
            int W = ClientSize.Width;
            if (store.Data.Clips.Count == 0)
            {
                PaintClipsEmpty(g);
                return;
            }
            // 先画列表行（TextRenderer 不受 GDI+ 裁剪区约束），再用不透明底色覆盖列表上方区域，
            // 最后画精选卡片与历史标题，从而得到干净的滚动裁剪效果。
            int hy = featRect.Bottom + Sufeng.S(14);
            int histCount = store.Data.Clips.Count - 1;
            int rowsTop = hy + Sufeng.S(24);
            Rectangle viewport = new Rectangle(0, rowsTop, W, Math.Max(0, footerRect.Y - rowsTop));
            if (histCount > 0 && viewport.Height > 0)
            {
                for (int i = 0; i < clipRows.Count; i++)
                {
                    ClipRowLayout rl = clipRows[i];
                    if (rl.Row.Bottom <= viewport.Top || rl.Row.Top >= viewport.Bottom) continue;
                    PaintClipRow(g, rl, W);
                }
            }
            Sufeng.Fill(g, Sufeng.Paper, new Rectangle(0, bodyRect.Y, W, Math.Max(0, rowsTop - bodyRect.Y)));

            Entry top = store.Data.Clips[0];
            long now = NowMs();
            float strength = 0f;
            if (flashId == top.Id && now < flashUntilTick)
            {
                float rem = (flashUntilTick - now) / 900f;
                strength = Math.Max(0f, Math.Min(1f, rem));
            }
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.Blend(Sufeng.Card, Sufeng.VioletSoft, strength), featRect, rad);
            Sufeng.FrameRound(g, Sufeng.Blend(Sufeng.Line, Sufeng.VioletLine, strength), featRect, rad);
            Sufeng.FillRoundLeftAccent(g, Sufeng.Violet, featRect, Sufeng.S(3), rad);

            int innerX = featRect.X + Sufeng.S(14);
            int innerR = featRect.Right - Sufeng.S(12);
            int labelY = featRect.Y + Sufeng.S(12);
            Font fl = Sufeng.Body(8.75f, true);
            string lab = "最新剪贴";
            Sufeng.Text(g, lab, fl, new Rectangle(innerX, labelY, Sufeng.S(80), Sufeng.S(18)), Sufeng.Muted, Sufeng.FSingleVC);
            int lw = Sufeng.TextW(g, lab, fl);
            string meta = Sufeng.FormatTime(top.At, true);
            if (!string.IsNullOrEmpty(top.Source)) meta += " · " + top.Source;
            int metaX = innerX + lw + Sufeng.S(14);
            Sufeng.Text(g, meta, Sufeng.Body(8.25f, false), new Rectangle(metaX, labelY, Math.Max(0, innerR - metaX), Sufeng.S(18)), Sufeng.MutedLight, Sufeng.FSingleRight | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            Font ftxt = Sufeng.Body(9.5f, false);
            Rectangle tr = new Rectangle(innerX, featRect.Y + Sufeng.S(40), innerR - innerX, Sufeng.S(56));
            string shown = Sufeng.FitText(g, Preview(top.Text), ftxt, tr.Width, tr.Height, Sufeng.FWrap);
            Sufeng.Text(g, shown, ftxt, tr, Sufeng.Ink, Sufeng.FWrap);

            Rectangle bCopy, bPin, bDel;
            GetFeatureButtons(featRect, out bCopy, out bPin, out bDel);
            bool featHover = hoverKey == "feat";
            PaintSmallButton(g, bCopy, "复制", "copy", 0, featHover && hoverAction == "copy");
            PaintSmallButton(g, bPin, "存为随记", "bookmark", 1, featHover && hoverAction == "pin");
            PaintSmallButton(g, bDel, "删除", null, 2, featHover && hoverAction == "del");

            Font hf = Sufeng.Body(9f, true);
            int hx = Sufeng.S(16);
            Sufeng.Text(g, "历史", hf, new Rectangle(hx, hy, Sufeng.S(40), Sufeng.S(20)), Sufeng.Ink, Sufeng.FSingleVC);
            int hw = Sufeng.TextW(g, "历史", hf);
            if (histCount > 0) Sufeng.Text(g, histCount + " 条", Sufeng.Body(8f, false), new Rectangle(hx + hw + Sufeng.S(6), hy, Sufeng.S(80), Sufeng.S(20)), Sufeng.MutedLight, Sufeng.FSingleVC);
            if (histCount == 0)
            {
                Sufeng.Text(g, "新的复制会依次排在这里。", Sufeng.Body(8.5f, false), new Rectangle(Sufeng.S(16), hy + Sufeng.S(26), W - Sufeng.S(32), Sufeng.S(24)), Sufeng.MutedLight, Sufeng.FSingleVC | TextFormatFlags.Left);
                return;
            }
            if (activeMaxScroll > 0) PaintScrollbar(g);
        }

        private void PaintClipRow(Graphics g, ClipRowLayout rl, int W)
        {
            Entry e = rl.Entry;
            bool hov = hoverKey == "clip" && hoverArg == e.Id;
            Rectangle rowCard = new Rectangle(Sufeng.S(8), rl.Row.Y + Sufeng.S(3), W - Sufeng.S(16), rl.Row.Height - Sufeng.S(6));
            Sufeng.FillRound(g, hov ? Sufeng.Selected : Sufeng.Card, rowCard, Sufeng.S(Sufeng.RadControl));
            DateTime local = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(e.At).ToLocalTime();
            bool today = local.Date == DateTime.Today;
            string t1 = local.ToString("HH:mm");
            string t2 = today ? "今天" : local.ToString("MM-dd");
            Font fm = Sufeng.Mono(8.25f, false), fm2 = Sufeng.Body(8f, false);
            int lh1 = Sufeng.LineH(g, fm), lh2 = Sufeng.LineH(g, fm2);
            int ty = rl.Row.Y + (rl.Row.Height - (lh1 + lh2 + Sufeng.S(1))) / 2;
            Sufeng.Text(g, t1, fm, new Rectangle(Sufeng.S(16), ty, Sufeng.S(42), lh1 + Sufeng.S(2)), Sufeng.Ink, Sufeng.FSingleVC);
            Sufeng.Text(g, t2, fm2, new Rectangle(Sufeng.S(16), ty + lh1 + Sufeng.S(1), Sufeng.S(42), lh2 + Sufeng.S(2)), Sufeng.MutedLight, Sufeng.FSingleVC);

            Font ft = Sufeng.Body(9.25f, false);
            string shown = Sufeng.FitText(g, Preview(e.Text), ft, rl.Text.Width, rl.Text.Height, Sufeng.FWrap);
            Sufeng.Text(g, shown, ft, rl.Text, Sufeng.Ink, Sufeng.FWrap);

            if (hov)
            {
                PaintIconAction(g, rl.BtnCopy, "copy", hoverKey == "clip" && hoverArg == e.Id && hoverAction == "copy", false);
                PaintIconAction(g, rl.BtnPin, "bookmark", hoverKey == "clip" && hoverArg == e.Id && hoverAction == "pin", false);
                PaintIconAction(g, rl.BtnDel, "trash", hoverKey == "clip" && hoverArg == e.Id && hoverAction == "del", true);
            }
            else if (!string.IsNullOrEmpty(e.Source))
            {
                int sx = W - Sufeng.S(14) - Sufeng.S(88);
                Sufeng.Text(g, e.Source, Sufeng.Body(8f, false), new Rectangle(sx, rl.Row.Y, Sufeng.S(88), rl.Row.Height), Sufeng.MutedLight, Sufeng.FSingleRight | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

        }

        private void PaintIconAction(Graphics g, Rectangle r, string icon, bool active, bool danger)
        {
            int rad = Sufeng.S(Sufeng.RadControl);
            if (active)
            {
                Sufeng.FillRound(g, danger ? Sufeng.CoralSoft : Sufeng.Selected, r, rad);
                Sufeng.FrameRound(g, danger ? Sufeng.Coral : Sufeng.Violet, r, rad);
            }
            Color c = active ? (danger ? Sufeng.CoralDeep : Sufeng.AccentText) : (danger ? Sufeng.Coral : Sufeng.Muted);
            float isz = Sufeng.SF(14);
            Icons.Draw(g, icon, new RectangleF(r.X + (r.Width - isz) / 2f, r.Y + (r.Height - isz) / 2f, isz, isz), c, Sufeng.SF(1.45f));
        }

        private void PaintScrollbar(Graphics g)
        {
            if (activeScrollThumb.IsEmpty) return;
            int r = activeScrollTrack.Width / 2;
            Sufeng.FillRound(g, Sufeng.Paper2, activeScrollTrack, r);
            bool hot = scrollbarDrag || activeScrollThumb.Contains(lastMouse);
            Sufeng.FillRound(g, hot ? Sufeng.Violet : Sufeng.LineStrong, activeScrollThumb, r);
        }

        private void PaintClipsEmpty(Graphics g)
        {
            int W = ClientSize.Width;
            int cy = bodyRect.Y + Math.Max(Sufeng.S(24), (bodyRect.Height - Sufeng.S(200)) / 2);
            int box = Sufeng.S(56);
            Rectangle ib = new Rectangle((W - box) / 2, cy, box, box);
            Sufeng.FillRound(g, Sufeng.Card, ib, Sufeng.S(12));
            Sufeng.FrameRound(g, Sufeng.Line, ib, Sufeng.S(12));
            float isz = Sufeng.SF(26);
            Icons.Draw(g, "clipboard", new RectangleF(ib.X + (box - isz) / 2f, ib.Y + (box - isz) / 2f, isz, isz), Sufeng.AccentText, Sufeng.SF(1.6f));

            int y = ib.Bottom + Sufeng.S(22);
            Sufeng.Text(g, "还没有剪贴内容", Sufeng.Body(10.5f, true), new Rectangle(0, y, W, Sufeng.S(26)), Sufeng.Ink, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
            y += Sufeng.S(30);
            Font fd = Sufeng.Body(8.75f, false);
            string desc = "复制文字，灵感就在这里。\n剪贴内容自动记录，随时找回。";
            int dh = TextRenderer.MeasureText(g, desc, fd, new Size(Math.Max(40, W - Sufeng.S(40)), int.MaxValue), Sufeng.FWrap).Height;
            Sufeng.Text(g, desc, fd, new Rectangle(Sufeng.S(20), y, W - Sufeng.S(40), dh + Sufeng.S(4)), Sufeng.Muted, Sufeng.FWrap | TextFormatFlags.HorizontalCenter);
            y += dh + Sufeng.S(16);
            Sufeng.Text(g, listening ? "试试 Ctrl + C 复制一段文字" : "点击右上方「继续」开始记录", Sufeng.Body(8f, false), new Rectangle(Sufeng.S(20), y, W - Sufeng.S(40), Sufeng.S(18)), Sufeng.MutedLight, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
        }

        // ---------------- 随记页 ----------------
        private void PaintNotesBody(Graphics g)
        {
            int W = ClientSize.Width;
            int listTop = composerRect.Bottom + Sufeng.S(12);
            int vpBottom = footerRect.Y;
            if (store.Data.Notes.Count == 0)
            {
                int y = listTop + Sufeng.S(26);
                int box = Sufeng.S(52);
                Rectangle ib = new Rectangle((W - box) / 2, y, box, box);
                Sufeng.FillRound(g, Sufeng.Card, ib, Sufeng.S(12));
                Sufeng.FrameRound(g, Sufeng.Line, ib, Sufeng.S(12));
                float isz = Sufeng.SF(24);
                Icons.Draw(g, "note", new RectangleF(ib.X + (box - isz) / 2f, ib.Y + (box - isz) / 2f, isz, isz), Sufeng.AccentText, Sufeng.SF(1.6f));
                y = ib.Bottom + Sufeng.S(18);
                Sufeng.Text(g, "还没有随记", Sufeng.Body(10.5f, true), new Rectangle(0, y, W, Sufeng.S(24)), Sufeng.Ink, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
                y += Sufeng.S(28);
                Font fd = Sufeng.Body(8.75f, false);
                string desc = "在上面记下想法，按 Ctrl + Enter 保存。\n也可以将剪贴内容存为随记。";
                int dh = TextRenderer.MeasureText(g, desc, fd, new Size(Math.Max(40, W - Sufeng.S(40)), int.MaxValue), Sufeng.FWrap).Height;
                Sufeng.Text(g, desc, fd, new Rectangle(Sufeng.S(20), y, W - Sufeng.S(40), dh + Sufeng.S(4)), Sufeng.Muted, Sufeng.FWrap | TextFormatFlags.HorizontalCenter);
                return;
            }
            Rectangle viewport = new Rectangle(0, listTop, W, Math.Max(0, vpBottom - listTop));
            if (viewport.Height <= 0) return;
            // 先画卡片，再用不透明底色盖住列表上方（含标签栏）并重画标签栏，实现无闪烁裁剪
            for (int i = 0; i < noteLayouts.Count; i++)
            {
                NoteLayout nl = noteLayouts[i];
                if (nl.Card.Bottom <= viewport.Top || nl.Card.Top >= viewport.Bottom) continue;
                PaintNoteCard(g, nl);
            }
            Sufeng.Fill(g, Sufeng.Paper, new Rectangle(0, tabStripRect.Y, W, Math.Max(0, listTop - tabStripRect.Y)));
            PaintTabs(g);
            if (activeMaxScroll > 0) PaintScrollbar(g);
        }

        private void PaintNoteCard(Graphics g, NoteLayout nl)
        {
            Entry e = nl.Entry;
            bool selected = selectedNoteId == e.Id;
            bool cardHover = hoverKey == "note" && hoverArg == e.Id;
            bool fromClip = e.Origin == "clip";
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.Card, nl.Card, rad);
            Sufeng.FrameRound(g, selected ? Sufeng.Violet : (cardHover ? Sufeng.LineStrong : Sufeng.Line), nl.Card, rad);

            Font ft = Sufeng.Body(9.5f, false);
            string shown = Sufeng.FitText(g, Preview(e.Text), ft, nl.Text.Width, nl.Text.Height, Sufeng.FWrap);
            Sufeng.Text(g, shown, ft, nl.Text, Sufeng.Ink, Sufeng.FWrap);

            DateTime local = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(e.At).ToLocalTime();
            string timeStr = local.Year == DateTime.Today.Year ? local.ToString("MM-dd HH:mm") : local.ToString("yy-MM-dd HH:mm");
            Font fm = Sufeng.Mono(8f, false);
            int fx = nl.Footer.X, fr = nl.BtnSend.X - Sufeng.S(6);
            int fh = nl.Footer.Height;
            Sufeng.Text(g, timeStr, fm, new Rectangle(fx, nl.Footer.Y, Math.Max(Sufeng.S(72), fr - fx), fh), Sufeng.MutedLight, Sufeng.FSingleVC);
            int tw = Sufeng.TextW(g, timeStr, fm);
            int ox = fx + tw + Sufeng.S(8);
            if (ox < fr - Sufeng.S(24))
            {
                Sufeng.FillEllipse(g, fromClip ? Sufeng.Cyan : Sufeng.Violet, new Rectangle(ox, nl.Footer.Y + (fh - Sufeng.S(5)) / 2, Sufeng.S(5), Sufeng.S(5)));
                Sufeng.Text(g, fromClip ? "来自剪贴板" : "手动记录", Sufeng.Body(8f, false), new Rectangle(ox + Sufeng.S(9), nl.Footer.Y, fr - (ox + Sufeng.S(9)), fh), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            }
            PaintNoteAction(g, nl.BtnSend, "发送", "send", e.Id, false);
            PaintNoteAction(g, nl.BtnCopy, "复制", "copy", e.Id, false);
            PaintNoteAction(g, nl.BtnEdit, "编辑", "edit", e.Id, false);
            PaintNoteAction(g, nl.BtnDel, "删除", "del", e.Id, true);
        }

        private void PaintNoteAction(Graphics g, Rectangle r, string text, string action, string id, bool danger)
        {
            bool active = hoverKey == "note" && hoverArg == id && hoverAction == action;
            if (active) Sufeng.FillRound(g, danger ? Sufeng.CoralSoft : Sufeng.Hover, r, Sufeng.S(Sufeng.RadBadge));
            Color c = active ? (danger ? Sufeng.CoralDeep : Sufeng.AccentText) : (danger ? Sufeng.Coral : Sufeng.Muted);
            Sufeng.Text(g, text, Sufeng.Body(8.25f, false), r, c, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
        }
    }
}






