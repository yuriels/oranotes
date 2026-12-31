using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace OraNotes
{
    /// <summary>检测更新对话框：检查 GitHub Releases / 清单接口，展示更新说明，下载安装包并可运行安装程序。</summary>
    internal class UpdateDialog : SufengDialog
    {
        private enum UiState { Checking, Latest, Available, Downloading, Ready, Error }

        private UiState state = UiState.Checking;
        private UpdateInfo info;
        private string errorText = "";
        private bool downloadFailed;
        private readonly string customUrl;
        private volatile bool cancelFlag;
        private bool closed;
        private int opSeq;
        private long dlBytes, dlTotal;
        private string installerPath = "";
        private Timer uiTimer;
        private bool pulse;
        private SufButton btnPrimary, btnGhost, btnClose;
        private readonly Rectangle iconBox;

        /// <summary>用户在对话框内点击了「运行安装包」并成功启动安装程序，主窗口应退出。</summary>
        public bool LaunchInstaller { get; private set; }

        public UpdateDialog(string updateUrl) : base("检测更新", "UPDATE / CHECK", 500, 440)
        {
            customUrl = updateUrl ?? "";
            iconBox = Sufeng.SRect(20, 62, 58, 58);
            int W = ClientSize.Width, H = ClientSize.Height;
            int by = H - Sufeng.S(50);
            btnClose = new SufButton("关闭", ButtonKind.Ghost, null);
            btnClose.Bounds = new Rectangle(W - Sufeng.S(16) - Sufeng.S(64), by, Sufeng.S(64), Sufeng.S(32));
            btnGhost = new SufButton("打开发布页", ButtonKind.Outline, "external");
            btnGhost.Bounds = new Rectangle(btnClose.Left - Sufeng.S(8) - Sufeng.S(104), by, Sufeng.S(104), Sufeng.S(32));
            btnPrimary = new SufButton("重新检查", ButtonKind.Primary, null);
            btnPrimary.Click += delegate { PrimaryAction(); };
            btnGhost.Click += delegate { OpenPage(); };
            btnClose.Click += delegate { CloseAction(); };
            Controls.Add(btnPrimary);
            Controls.Add(btnGhost);
            Controls.Add(btnClose);
            UpdateCloseRect();
            uiTimer = new Timer();
            uiTimer.Interval = 90;
            uiTimer.Tick += delegate { OnUiTick(); };
            UpdateButtons();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            uiTimer.Start();
            StartCheck();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closed = true;
            cancelFlag = true;
            try { uiTimer.Stop(); uiTimer.Dispose(); } catch { }
            base.OnFormClosed(e);
        }

        protected override void OnEscape()
        {
            CloseAction();
        }

        protected override bool HandleDialogKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !(ActiveControl is SufButton))
            {
                if (btnPrimary.Visible && btnPrimary.Enabled) PrimaryAction();
                return true;
            }
            return false;
        }

        private void UpdateButtons()
        {
            bool showPrimary = true, showGhost = false;
            bool primaryEnabled = true;
            string pText = "重新检查", pIcon = "refresh";
            ButtonKind pKind = ButtonKind.Primary;
            string cText = "关闭";
            bool hasPage = info != null && !string.IsNullOrEmpty(info.PageUrl);
            bool hasDl = info != null && !string.IsNullOrEmpty(info.DownloadUrl);
            switch (state)
            {
                case UiState.Checking:
                    pText = "检查中…"; pIcon = "refresh"; primaryEnabled = false;
                    break;
                case UiState.Latest:
                    pText = "重新检查"; pIcon = "refresh"; showGhost = hasPage;
                    break;
                case UiState.Available:
                    if (hasDl) { pText = "下载并安装"; pIcon = "download"; showGhost = hasPage; }
                    else { pText = "打开发布页"; pIcon = "external"; showGhost = false; }
                    break;
                case UiState.Downloading:
                    pText = "下载中…"; pIcon = "download"; primaryEnabled = false; cText = "取消下载";
                    break;
                case UiState.Ready:
                    pText = "运行安装包"; pIcon = "play"; showGhost = false;
                    break;
                case UiState.Error:
                    pText = downloadFailed ? "重试下载" : "重试"; pIcon = "refresh"; showGhost = (!downloadFailed) && hasPage;
                    break;
            }
            btnPrimary.Kind = pKind;
            btnPrimary.Text = pText;
            btnPrimary.IconName = pIcon;
            btnPrimary.Enabled = primaryEnabled;
            btnPrimary.Visible = showPrimary;
            btnGhost.Visible = showGhost;
            btnClose.Text = cText;

            int right = ClientSize.Width - Sufeng.S(16);
            int h = Sufeng.S(32);
            int by = ClientSize.Height - Sufeng.S(50);
            int gap = Sufeng.S(8);
            int x = right;
            int closeW = Sufeng.S(cText.Length > 2 ? 84 : 64);
            x -= closeW;
            btnClose.Bounds = new Rectangle(x, by, closeW, h);
            x -= gap;
            if (showGhost)
            {
                int gw = Sufeng.S(104);
                x -= gw;
                btnGhost.Bounds = new Rectangle(x, by, gw, h);
                x -= gap;
            }
            if (showPrimary)
            {
                int pw;
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    int tw = Sufeng.TextW(g, pText, Sufeng.Body(9.25f, false));
                    pw = Math.Max(Sufeng.S(88), tw + Sufeng.S(36));
                }
                x -= pw;
                btnPrimary.Bounds = new Rectangle(x, by, pw, h);
            }
        }

        private string SourceUrl()
        {
            return string.IsNullOrEmpty(customUrl) ? AppInfo.DefaultUpdateUrl : customUrl.Trim();
        }

        private string SourceLabel()
        {
            if (string.IsNullOrEmpty(customUrl)) return "GitHub Releases";
            try { return new Uri(SourceUrl()).Host; }
            catch { return "自定义更新源"; }
        }

        private void Post(MethodInvoker action)
        {
            if (closed || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(action); } catch { }
        }

        private void StartCheck()
        {
            opSeq++;
            int seq = opSeq;
            cancelFlag = false;
            info = null;
            errorText = "";
            downloadFailed = false;
            installerPath = "";
            state = UiState.Checking;
            Interlocked.Exchange(ref dlBytes, 0L);
            Interlocked.Exchange(ref dlTotal, 0L);
            UpdateButtons();
            Invalidate();
            string url = SourceUrl();
            Thread t = new Thread(delegate()
            {
                string err;
                UpdateInfo res = UpdateChecker.Fetch(url, 8000, out err);
                Post(delegate()
                {
                    if (closed || seq != opSeq) return;
                    if (res == null)
                    {
                        state = UiState.Error;
                        errorText = err ?? "检查更新失败";
                        downloadFailed = false;
                    }
                    else if (UpdateChecker.IsNewer(AppInfo.CurrentVersion, res.Version))
                    {
                        info = res;
                        state = UiState.Available;
                    }
                    else
                    {
                        info = res;
                        state = UiState.Latest;
                    }
                    UpdateButtons();
                    Invalidate();
                });
            });
            t.IsBackground = true;
            t.Name = "oranotes-update-check";
            t.Start();
        }

        private void StartDownload()
        {
            if (info == null || string.IsNullOrEmpty(info.DownloadUrl)) return;
            opSeq++;
            int seq = opSeq;
            cancelFlag = false;
            errorText = "";
            downloadFailed = false;
            state = UiState.Downloading;
            Interlocked.Exchange(ref dlBytes, 0L);
            Interlocked.Exchange(ref dlTotal, info.DownloadSize);
            UpdateButtons();
            Invalidate();
            UpdateInfo cur = info;
            string dest = UpdateChecker.DefaultDownloadPath(cur);
            Thread t = new Thread(delegate()
            {
                string err;
                bool ok = UpdateChecker.DownloadInstaller(cur, dest, delegate(long got, long total)
                {
                    Interlocked.Exchange(ref dlBytes, got);
                    if (total > 0) Interlocked.Exchange(ref dlTotal, total);
                }, delegate { return cancelFlag || seq != opSeq; }, out err);
                Post(delegate()
                {
                    if (closed || seq != opSeq) return;
                    if (ok)
                    {
                        installerPath = dest;
                        state = UiState.Ready;
                    }
                    else
                    {
                        state = UiState.Error;
                        errorText = err ?? "下载失败";
                        downloadFailed = true;
                    }
                    UpdateButtons();
                    Invalidate();
                });
            });
            t.IsBackground = true;
            t.Name = "oranotes-update-download";
            t.Start();
        }

        private void CloseAction()
        {
            if (state == UiState.Downloading)
            {
                cancelFlag = true;
                opSeq++;
                state = UiState.Available;
                UpdateButtons();
                Invalidate();
                return;
            }
            Close();
        }

        private void PrimaryAction()
        {
            switch (state)
            {
                case UiState.Latest:
                    StartCheck();
                    break;
                case UiState.Available:
                    if (info != null && !string.IsNullOrEmpty(info.DownloadUrl)) StartDownload();
                    else OpenPage();
                    break;
                case UiState.Ready:
                    RunInstaller();
                    break;
                case UiState.Error:
                    if (downloadFailed && info != null && !string.IsNullOrEmpty(info.DownloadUrl)) StartDownload();
                    else StartCheck();
                    break;
                default:
                    break;
            }
        }

        private void OpenPage()
        {
            string url = info != null ? info.PageUrl : "";
            if (string.IsNullOrEmpty(url)) url = AppInfo.ReleasesPageUrl;
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        private void RunInstaller()
        {
            if (string.IsNullOrEmpty(installerPath) || !File.Exists(installerPath))
            {
                state = UiState.Error;
                downloadFailed = false;
                errorText = "安装包文件已被移除，请重新下载";
                UpdateButtons();
                Invalidate();
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(installerPath) { UseShellExecute = true });
                LaunchInstaller = true;
                Close();
            }
            catch (Exception ex)
            {
                state = UiState.Error;
                downloadFailed = false;
                errorText = "无法运行安装包：" + ex.Message;
                UpdateButtons();
                Invalidate();
            }
        }

        private void OnUiTick()
        {
            if (closed) return;
            if (state == UiState.Downloading) Invalidate();
            if (state == UiState.Checking || state == UiState.Downloading)
            {
                bool np = ((Environment.TickCount / 450) % 2) == 0;
                if (np != pulse) { pulse = np; Invalidate(); }
            }
            else if (pulse)
            {
                pulse = false;
            }
        }

        private static string DatePart(string iso)
        {
            if (string.IsNullOrEmpty(iso)) return "";
            return iso.Length >= 10 ? iso.Substring(0, 10) : iso;
        }

        protected override void PaintBody(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int footerLine = H - Sufeng.S(58);
            bool busy = state == UiState.Checking || state == UiState.Downloading;

            string icon = "refresh";
            Color accent = Sufeng.AccentText;
            Color iconBg = Sufeng.VioletSoft;
            Color iconLine = Sufeng.VioletLine;
            string title, sub, third;
            switch (state)
            {
                case UiState.Checking:
                    icon = "refresh"; accent = Sufeng.AccentText; iconBg = Sufeng.VioletSoft; iconLine = Sufeng.VioletLine;
                    title = "正在检查更新…";
                    sub = "正在连接更新服务器";
                    third = "当前版本 v" + AppInfo.Version + " · " + SourceLabel();
                    break;
                case UiState.Latest:
                    icon = "check"; accent = Sufeng.Success; iconBg = Sufeng.SuccessSoft; iconLine = Sufeng.SuccessLine;
                    title = "已是最新版本";
                    sub = "当前版本 v" + AppInfo.Version;
                    third = "最新版本 v" + (info != null ? info.VersionText : AppInfo.Version) + (info != null && DatePart(info.PublishedAt).Length > 0 ? " · 发布于 " + DatePart(info.PublishedAt) : "");
                    break;
                case UiState.Available:
                {
                    icon = "download"; accent = Sufeng.AccentText; iconBg = Sufeng.VioletSoft; iconLine = Sufeng.VioletLine;
                    title = "发现新版本 v" + info.VersionText;
                    sub = "当前版本 v" + AppInfo.Version;
                    bool hasDl = !string.IsNullOrEmpty(info.DownloadUrl);
                    string size = info.DownloadSize > 0 ? "安装包 " + UpdateChecker.FormatSize(info.DownloadSize) : (hasDl ? "安装包可下载" : "暂无直链安装包，请前往发布页下载");
                    string pub = DatePart(info.PublishedAt);
                    third = size + (pub.Length > 0 ? " · 发布于 " + pub : "") + " · " + SourceLabel();
                    break;
                }
                case UiState.Downloading:
                    icon = "download"; accent = Sufeng.AccentText; iconBg = Sufeng.VioletSoft; iconLine = Sufeng.VioletLine;
                    title = "正在下载安装包";
                    sub = "v" + (info != null ? info.VersionText : "") + " · 下载中，请稍候";
                    third = "安装包保存在临时目录，可随时取消";
                    break;
                case UiState.Ready:
                    icon = "check"; accent = Sufeng.Success; iconBg = Sufeng.SuccessSoft; iconLine = Sufeng.SuccessLine;
                    title = "安装包已就绪";
                    sub = "v" + (info != null ? info.VersionText : "") + " 安装包已下载完成";
                    third = "点击「运行安装包」完成更新";
                    break;
                default:
                    icon = "close"; accent = Sufeng.Coral; iconBg = Sufeng.CoralSoft; iconLine = Sufeng.DangerLine;
                    title = downloadFailed ? "下载安装包失败" : "检查更新失败";
                    sub = downloadFailed ? "安装包没有下载完整，可以重试或打开发布页" : "暂时无法获取更新信息，请稍后重试";
                    third = "当前版本 v" + AppInfo.Version + " · " + SourceLabel();
                    break;
            }

            // 左上图标卡
            Sufeng.FillRound(g, iconBg, iconBox, Sufeng.S(Sufeng.RadCard));
            Sufeng.FrameRound(g, iconLine, iconBox, Sufeng.S(Sufeng.RadCard));
            float isz = Sufeng.SF(26);
            Icons.Draw(g, icon, new RectangleF(iconBox.X + (iconBox.Width - isz) / 2f, iconBox.Y + (iconBox.Height - isz) / 2f, isz, isz), accent, Sufeng.SF(1.8f));

            int tx = iconBox.Right + Sufeng.S(14);
            int tw = W - tx - Sufeng.S(18);
            Sufeng.Text(g, title, Sufeng.Body(11.5f, true), new Rectangle(tx, Sufeng.S(62), tw, Sufeng.S(24)), Sufeng.Ink, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            Sufeng.Text(g, sub, Sufeng.Body(8.5f, false), new Rectangle(tx, Sufeng.S(88), tw, Sufeng.S(20)), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            Sufeng.Text(g, third, Sufeng.Body(8f, false), new Rectangle(tx, Sufeng.S(108), tw, Sufeng.S(18)), Sufeng.MutedLight, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);

            Rectangle content = new Rectangle(Sufeng.S(20), Sufeng.S(146), W - Sufeng.S(40), Math.Max(0, footerLine - Sufeng.S(16) - Sufeng.S(146)));

            if (state == UiState.Checking)
            {
                PaintInfoCard(g, content, "更新来源", "更新地址：" + SourceUrl() + "\n\n正在获取版本信息，检查过程不会上传任何本机数据。", Sufeng.Violet, false);
            }
            else if (state == UiState.Available)
            {
                string notes = info.Notes ?? "";
                if (notes.Trim().Length == 0) notes = "（本次发布未填写更新说明）";
                PaintInfoCard(g, content, "更新说明", notes.Trim(), Sufeng.AccentText, false);
            }
            else if (state == UiState.Latest)
            {
                string txt = "你正在使用最新版本，无需更新。\n\n当前版本  v" + AppInfo.Version
                    + "\n更新源  " + (string.IsNullOrEmpty(customUrl) ? "GitHub Releases" : SourceUrl());
                if (info != null && DatePart(info.PublishedAt).Length > 0) txt += "\n最新发布日期  " + DatePart(info.PublishedAt);
                PaintInfoCard(g, content, "版本信息", txt, Sufeng.Success, false);
            }
            else if (state == UiState.Ready)
            {
                string txt = "安装程序会自动关闭当前 oranotes 并替换为新版本；\n剪贴板记录、随记与设置都会保留。\n\n安装包位置：\n" + installerPath;
                PaintInfoCard(g, content, "安装包就绪", txt, Sufeng.Success, false);
            }
            else if (state == UiState.Error)
            {
                PaintInfoCard(g, content, "错误信息", errorText, Sufeng.Coral, false);
            }
            else if (state == UiState.Downloading)
            {
                PaintDownloadCard(g, content);
            }

            Sufeng.HLine(g, Sufeng.Divider, Sufeng.S(16), W - Sufeng.S(16), footerLine);
            string foot = "oranotes v" + AppInfo.Version + " · 更新后可继续保留全部本机数据";
            Sufeng.Text(g, foot, Sufeng.Body(8.25f, false), new Rectangle(Sufeng.S(16), footerLine, W - Sufeng.S(32), H - footerLine), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }

        private void PaintInfoCard(Graphics g, Rectangle r, string label, string text, Color accent, bool mutedText)
        {
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.Card, r, rad);
            Sufeng.FrameRound(g, Sufeng.Line, r, rad);
            int lx = r.X + Sufeng.S(14), ly = r.Y + Sufeng.S(10);
            Sufeng.FillEllipse(g, accent, new Rectangle(lx, ly + Sufeng.S(6), Sufeng.S(6), Sufeng.S(6)));
            Font fl = Sufeng.Body(8.5f, true);
            Sufeng.Text(g, label, fl, new Rectangle(lx + Sufeng.S(12), ly, r.Width - Sufeng.S(26), Sufeng.S(18)), Sufeng.Ink, Sufeng.FSingleVC);
            Rectangle tr = new Rectangle(lx, r.Y + Sufeng.S(32), r.Width - Sufeng.S(28), Math.Max(0, r.Height - Sufeng.S(42)));
            if (tr.Height <= 0 || tr.Width <= 0) return;
            Font ft = Sufeng.Body(8.75f, false);
            string shown = Sufeng.FitText(g, text ?? "", ft, tr.Width, tr.Height, Sufeng.FWrap);
            Sufeng.Text(g, shown, ft, tr, mutedText ? Sufeng.Muted : Sufeng.Ink, Sufeng.FWrap);
        }

        private void PaintDownloadCard(Graphics g, Rectangle r)
        {
            int rad = Sufeng.S(Sufeng.RadCard);
            Rectangle pr = new Rectangle(r.X, r.Y, r.Width, Sufeng.S(104));
            Sufeng.FillRound(g, Sufeng.Card, pr, rad);
            Sufeng.FrameRound(g, Sufeng.Line, pr, rad);
            long got = Interlocked.Read(ref dlBytes);
            long total = Interlocked.Read(ref dlTotal);
            double ratio = total > 0 ? Math.Max(0.0, Math.Min(1.0, (double)got / total)) : 0.0;
            Font fl = Sufeng.Body(9f, true);
            Sufeng.Text(g, "下载进度", fl, new Rectangle(pr.X + Sufeng.S(14), pr.Y + Sufeng.S(11), Sufeng.S(160), Sufeng.S(20)), Sufeng.Ink, Sufeng.FSingleVC);
            string pct = total > 0 ? ((int)Math.Round(ratio * 100.0)) + "%" : (got > 0 ? UpdateChecker.FormatSize(got) : "…");
            Sufeng.Text(g, pct, Sufeng.Mono(8.5f, true), new Rectangle(pr.X + Sufeng.S(14), pr.Y + Sufeng.S(11), pr.Width - Sufeng.S(28), Sufeng.S(20)), Sufeng.AccentText, Sufeng.FSingleRight | TextFormatFlags.VerticalCenter);
            Rectangle track = new Rectangle(pr.X + Sufeng.S(14), pr.Y + Sufeng.S(44), pr.Width - Sufeng.S(28), Sufeng.S(8));
            Sufeng.FillRound(g, Sufeng.Paper2, track, Sufeng.S(4));
            if (ratio > 0)
            {
                int fw = (int)Math.Round(track.Width * ratio);
                if (fw < Sufeng.S(6)) fw = Sufeng.S(6);
                Sufeng.FillRound(g, Sufeng.Violet, new Rectangle(track.X, track.Y, Math.Min(track.Width, fw), track.Height), Sufeng.S(4));
            }
            string bytes = total > 0
                ? UpdateChecker.FormatSize(got) + " / " + UpdateChecker.FormatSize(total) + " · 下载完成后点击「运行安装包」"
                : "正在获取文件…";
            Sufeng.Text(g, bytes, Sufeng.Body(8.25f, false), new Rectangle(pr.X + Sufeng.S(14), pr.Y + Sufeng.S(62), pr.Width - Sufeng.S(28), Sufeng.S(22)), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);

            Rectangle below = new Rectangle(r.X, pr.Bottom + Sufeng.S(10), r.Width, Math.Max(0, r.Bottom - pr.Bottom - Sufeng.S(10)));
            if (below.Height > 0)
            {
                Sufeng.FillRound(g, Sufeng.Card, below, rad);
                Sufeng.FrameRound(g, Sufeng.Line, below, rad);
                Font f = Sufeng.Body(8.25f, false);
                Rectangle tr = new Rectangle(below.X + Sufeng.S(14), below.Y + Sufeng.S(10), below.Width - Sufeng.S(28), below.Height - Sufeng.S(20));
                string tip = "安装包会保存在系统临时目录；下载完成后点击「运行安装包」即可启动安装程序，安装过程不会删除剪贴板记录、随记与设置。下载期间可随时点「取消下载」。";
                Sufeng.Text(g, Sufeng.FitText(g, tip, f, tr.Width, tr.Height, Sufeng.FWrap), f, tr, Sufeng.Muted, Sufeng.FWrap);
            }
        }
    }
}

