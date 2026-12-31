using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace OraNotes
{
    internal static class LocalSendUi
    {
        public static string IconForDeviceType(string type)
        {
            switch ((type ?? "").ToLowerInvariant())
            {
                case "mobile": return "phone";
                case "web": return "globe";
                case "headless":
                case "server": return "server";
                default: return "laptop";
            }
        }

        public static string DeviceTypeLabel(string type)
        {
            switch ((type ?? "").ToLowerInvariant())
            {
                case "mobile": return "手机";
                case "web": return "浏览器";
                case "headless": return "无界面";
                case "server": return "服务器";
                default: return "电脑";
            }
        }

        public static void ShowEditMenu(TextBox box)
        {
            ContextMenuStrip m = MenuStyle.Create();
            ToolStripMenuItem cut = MenuStyle.Item("剪切", delegate { if (box.SelectionLength > 0) box.Cut(); });
            ToolStripMenuItem copy = MenuStyle.Item("复制", delegate { if (box.SelectionLength > 0) box.Copy(); });
            ToolStripMenuItem paste = MenuStyle.Item("粘贴", delegate { try { if (Clipboard.ContainsText()) box.Paste(); } catch { } });
            ToolStripMenuItem all = MenuStyle.Item("全选", delegate { box.SelectAll(); });
            m.Items.AddRange(new ToolStripItem[] { cut, copy, paste, new ToolStripSeparator(), all });
            m.Closed += delegate
            {
                try { box.BeginInvoke(new MethodInvoker(delegate { try { m.Dispose(); } catch { } })); } catch { try { m.Dispose(); } catch { } }
            };
            m.Show(Cursor.Position);
        }
    }

    // =====================================================================
    // 收到 LocalSend 文字：确认收下
    // =====================================================================
    internal class IncomingDialog : SufengDialog
    {
        private readonly LocalSendIncoming incoming;
        private SufButton btnReject;
        private SufButton btnAccept;
        public bool Accepted { get; private set; }

        public IncomingDialog(LocalSendIncoming inc) : base("收到 LocalSend 文字", "LOCALSEND / INCOMING", 448, 326)
        {
            incoming = inc ?? new LocalSendIncoming();
            int W = ClientSize.Width, H = ClientSize.Height;
            btnAccept = new SufButton("收下并复制", ButtonKind.Primary, "download");
            btnAccept.Bounds = new Rectangle(W - Sufeng.S(16) - Sufeng.S(104), H - Sufeng.S(48), Sufeng.S(104), Sufeng.S(32));
            btnReject = new SufButton("拒绝", ButtonKind.Ghost, null);
            btnReject.Bounds = new Rectangle(btnAccept.Left - Sufeng.S(8) - Sufeng.S(64), H - Sufeng.S(48), Sufeng.S(64), Sufeng.S(32));
            btnAccept.Click += delegate { Accepted = true; Close(); };
            btnReject.Click += delegate { Close(); };
            Controls.Add(btnAccept);
            Controls.Add(btnReject);
            UpdateCloseRect();
        }

        protected override bool HandleDialogKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !(ActiveControl is SufButton))
            {
                Accepted = true;
                Close();
                return true;
            }
            return false;
        }

        protected override void PaintBody(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            LocalSendIncoming inc = incoming;
            string alias = string.IsNullOrEmpty(inc.SenderAlias) ? "LocalSend 设备" : inc.SenderAlias;
            string detail = LocalSendUi.DeviceTypeLabel(inc.SenderDeviceType);
            if (!string.IsNullOrEmpty(inc.SenderModel)) detail = inc.SenderModel + " · " + detail;
            if (!string.IsNullOrEmpty(inc.SenderIp)) detail += " · " + inc.SenderIp;
            if (inc.FileCount > 1) detail += " · " + inc.FileCount + " 段文字";

            // 发送方信息条
            int iy = Sufeng.S(62);
            Rectangle iconBox = new Rectangle(Sufeng.S(16), iy, Sufeng.S(42), Sufeng.S(42));
            int rad = Sufeng.S(Sufeng.RadCard);
            Sufeng.FillRound(g, Sufeng.VioletSoft, iconBox, Sufeng.S(10));
            Sufeng.FrameRound(g, Sufeng.VioletLine, iconBox, Sufeng.S(10));
            float isz = Sufeng.SF(22);
            Icons.Draw(g, LocalSendUi.IconForDeviceType(inc.SenderDeviceType),
                new RectangleF(iconBox.X + (iconBox.Width - isz) / 2f, iconBox.Y + (iconBox.Height - isz) / 2f, isz, isz), Sufeng.AccentText, Sufeng.SF(1.55f));

            int tx = iconBox.Right + Sufeng.S(12);
            Sufeng.Text(g, alias, Sufeng.Body(10.5f, true), new Rectangle(tx, iy - Sufeng.S(1), W - tx - Sufeng.S(16), Sufeng.S(22)), Sufeng.Ink, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            Sufeng.Text(g, detail, Sufeng.Body(8.25f, false), new Rectangle(tx, iy + Sufeng.S(21), W - tx - Sufeng.S(16), Sufeng.S(18)), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);

            // 文字预览卡片
            int cardY = iy + Sufeng.S(54);
            int footerLine = H - Sufeng.S(58);
            Rectangle card = new Rectangle(Sufeng.S(16), cardY, W - Sufeng.S(32), Math.Max(Sufeng.S(40), footerLine - Sufeng.S(14) - cardY));
            Sufeng.FillRound(g, Sufeng.Card, card, rad);
            Sufeng.FrameRound(g, Sufeng.Line, card, rad);

            string preview = inc.Preview == null ? "" : inc.Preview;
            if (preview.Trim().Length == 0) preview = "（空文字）";
            Rectangle tr = new Rectangle(card.X + Sufeng.S(14), card.Y + Sufeng.S(10), card.Width - Sufeng.S(28), card.Height - Sufeng.S(20));
            Font ft = Sufeng.Body(9.25f, false);
            string shown = Sufeng.FitText(g, preview, ft, tr.Width, tr.Height, Sufeng.FWrap);
            Sufeng.Text(g, shown, ft, tr, preview == "（空文字）" ? Sufeng.MutedLight : Sufeng.Ink, Sufeng.FWrap);

            Sufeng.HLine(g, Sufeng.Divider, Sufeng.S(16), W - Sufeng.S(16), footerLine);
            Rectangle hr = new Rectangle(Sufeng.S(16), footerLine, btnReject.Left - Sufeng.S(8) - Sufeng.S(16), H - footerLine);
            Sufeng.Text(g, "收下后会复制到剪贴板，并记入剪贴板历史", Sufeng.Body(8.25f, false), hr, Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }

        public static bool Ask(LocalSendIncoming inc, Rectangle anchor, bool topMost)
        {
            IncomingDialog d = new IncomingDialog(inc);
            d.TopMost = topMost;
            SufengDialog.PositionFor(d, anchor);
            d.ShowDialog();
            bool ok = d.Accepted;
            d.Dispose();
            return ok;
        }
    }

    // =====================================================================
    // 发送到附近设备（LocalSend）
    // =====================================================================
    internal class SendDialog : SufengDialog
    {
        public string SentTo { get; private set; }

        private readonly LocalSendService service;
        private List<LocalSendPeer> peers = new List<LocalSendPeer>();
        private int peerScroll;
        private string selectedKey = "";
        private string hoverKey = "";
        private string errorText = "";
        private string infoText = "";
        private bool sending;
        private bool probing;
        private int probeSeq;

        private TextBox box;
        private Label hint;
        private TextBox manualBox;
        private Label manualHint;
        private SufButton btnSend;
        private SufButton btnCancel;
        private Timer timer;
        private bool lastScanning;

        private Rectangle boxCard, fillRect, section2Rect, refreshRect, listCard, manualCard, manualBtnRect;
        private const int VisibleRows = 4;

        public SendDialog(LocalSendService svc, string initialText) : base("发送到附近设备", "LOCALSEND / SEND", 500, 600)
        {
            service = svc;
            SentTo = "";
            int W = ClientSize.Width, H = ClientSize.Height;

            boxCard = Sufeng.SRect(16, 80, 468, 96);
            fillRect = Sufeng.SRect(338, 54, 146, 22);
            section2Rect = Sufeng.SRect(16, 192, 260, 22);
            refreshRect = Sufeng.SRect(412, 188, 72, 26);
            listCard = Sufeng.SRect(16, 222, 468, 196);
            manualCard = Sufeng.SRect(16, 458, 356, 32);
            manualBtnRect = Sufeng.SRect(380, 458, 60, 32);

            box = new TextBox();
            box.Multiline = true;
            box.AcceptsReturn = true;
            box.AcceptsTab = false;
            box.BorderStyle = BorderStyle.None;
            box.ScrollBars = ScrollBars.None;
            box.BackColor = Sufeng.Card;
            box.ForeColor = Sufeng.Ink;
            box.Font = Sufeng.Body(9.75f, false);
            box.MaxLength = AppStore.MaxTextLength;
            int pad = Sufeng.S(10);
            box.Bounds = new Rectangle(boxCard.X + pad, boxCard.Y + pad, boxCard.Width - pad * 2 - Sufeng.S(2), boxCard.Height - pad * 2);
            box.Text = initialText ?? "";
            box.TextChanged += delegate
            {
                if (hint != null) hint.Visible = box.TextLength == 0;
                if (errorText.Length > 0) errorText = "";
                UpdateButtons();
                Invalidate();
            };
            box.GotFocus += delegate { Invalidate(); };
            box.LostFocus += delegate { Invalidate(); };
            box.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Right) LocalSendUi.ShowEditMenu(box); };

            hint = new Label();
            hint.Text = "写下要发送的文字或链接…";
            hint.Font = Sufeng.Body(9.5f, false);
            hint.ForeColor = Sufeng.Placeholder;
            hint.BackColor = Sufeng.Card;
            hint.AutoSize = true;
            hint.Location = new Point(box.Left + Sufeng.S(2), box.Top + Sufeng.S(1));
            hint.Cursor = Cursors.IBeam;
            hint.Visible = box.TextLength == 0;
            hint.Click += delegate { box.Focus(); };

            manualBox = new TextBox();
            manualBox.BorderStyle = BorderStyle.None;
            manualBox.BackColor = Sufeng.Card;
            manualBox.ForeColor = Sufeng.Ink;
            manualBox.Font = Sufeng.Mono(8.25f, false);
            manualBox.Bounds = new Rectangle(manualCard.X + Sufeng.S(10), manualCard.Y + Sufeng.S(7), manualCard.Width - Sufeng.S(20), Sufeng.S(18));
            manualBox.TextChanged += delegate
            {
                if (manualHint != null) manualHint.Visible = manualBox.TextLength == 0;
                if (errorText.Length > 0) errorText = "";
                Invalidate();
            };
            manualBox.GotFocus += delegate { Invalidate(); };
            manualBox.LostFocus += delegate { Invalidate(); };
            manualBox.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Right) LocalSendUi.ShowEditMenu(manualBox); };

            manualHint = new Label();
            manualHint.Text = "输入设备 IP，例如 192.168.1.23";
            manualHint.Font = Sufeng.Body(8.25f, false);
            manualHint.ForeColor = Sufeng.Placeholder;
            manualHint.BackColor = Sufeng.Card;
            manualHint.AutoSize = true;
            manualHint.Location = new Point(manualCard.X + Sufeng.S(11), manualCard.Y + Sufeng.S(9));
            manualHint.Cursor = Cursors.IBeam;
            manualHint.Visible = manualBox.TextLength == 0;
            manualHint.Click += delegate { manualBox.Focus(); };

            btnSend = new SufButton("发送", ButtonKind.Primary, "send");
            btnSend.Bounds = new Rectangle(W - Sufeng.S(16) - Sufeng.S(96), H - Sufeng.S(50), Sufeng.S(96), Sufeng.S(32));
            btnCancel = new SufButton("取消", ButtonKind.Ghost, null);
            btnCancel.Bounds = new Rectangle(btnSend.Left - Sufeng.S(8) - Sufeng.S(64), H - Sufeng.S(50), Sufeng.S(64), Sufeng.S(32));
            btnSend.Click += delegate { TrySend(); };
            btnCancel.Click += delegate { Close(); };

            Controls.Add(box);
            Controls.Add(hint);
            hint.BringToFront();
            Controls.Add(manualBox);
            Controls.Add(manualHint);
            manualHint.BringToFront();
            Controls.Add(btnSend);
            Controls.Add(btnCancel);
            btnSend.Enabled = false;

            timer = new Timer();
            timer.Interval = 500;
            timer.Tick += delegate
            {
                bool sc = service != null && service.IsScanning;
                if (sc != lastScanning)
                {
                    lastScanning = sc;
                    Invalidate();
                }
            };
            UpdateCloseRect();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (service != null)
            {
                service.PeerUpdated += OnPeerUpdated;
            }
            ReloadPeers();
            box.Focus();
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
            lastScanning = service != null && service.IsScanning;
            if (service != null) service.Discover(true);
            timer.Start();
            UpdateButtons();
        }

        private void OnPeerUpdated(LocalSendPeer p)
        {
            try
            {
                if (IsDisposed || Disposing || !IsHandleCreated) return;
                BeginInvoke(new MethodInvoker(ReloadPeers));
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { timer.Stop(); timer.Dispose(); } catch { }
            if (service != null) service.PeerUpdated -= OnPeerUpdated;
            base.OnFormClosed(e);
        }

        private LocalSendPeer FindPeer(string key)
        {
            for (int i = 0; i < peers.Count; i++) if (peers[i].Key == key) return peers[i];
            return null;
        }

        private LocalSendPeer SelectedPeer()
        {
            LocalSendPeer p = FindPeer(selectedKey);
            return p != null && p.CanSend ? p : null;
        }

        private void ReloadPeers()
        {
            if (IsDisposed) return;
            List<LocalSendPeer> fresh = service != null ? service.GetPeers() : new List<LocalSendPeer>();
            peers = fresh;
            if (selectedKey.Length > 0 && FindPeer(selectedKey) == null) selectedKey = "";
            if (selectedKey.Length == 0)
            {
                for (int i = 0; i < peers.Count; i++)
                {
                    if (peers[i].CanSend) { selectedKey = peers[i].Key; break; }
                }
            }
            int maxScroll = Math.Max(0, peers.Count - VisibleRows);
            if (peerScroll > maxScroll) peerScroll = maxScroll;
            if (peerScroll < 0) peerScroll = 0;
            EnsureSelectedVisible();
            UpdateButtons();
            Invalidate();
        }

        private void EnsureSelectedVisible()
        {
            for (int i = 0; i < peers.Count; i++)
            {
                if (peers[i].Key == selectedKey)
                {
                    if (i < peerScroll) peerScroll = i;
                    if (i >= peerScroll + VisibleRows) peerScroll = i - VisibleRows + 1;
                    break;
                }
            }
            int maxScroll = Math.Max(0, peers.Count - VisibleRows);
            if (peerScroll > maxScroll) peerScroll = maxScroll;
            if (peerScroll < 0) peerScroll = 0;
        }

        private void UpdateButtons()
        {
            if (btnSend == null) return;
            string text = AppStore.NormalizeText(box != null ? box.Text : "");
            bool hasPeer = SelectedPeer() != null;
            bool canSend = !sending && !probing && service != null && service.IsRunning && text.Length > 0 && hasPeer;
            btnSend.Enabled = canSend;
            if (btnSend.Enabled) btnSend.Text = "发送";
        }

        private void TrySend()
        {
            if (sending) return;
            if (service == null || !service.IsRunning)
            {
                errorText = service != null && !string.IsNullOrEmpty(service.LastError) ? service.LastError : "LocalSend 服务未启动，请检查设置";
                Invalidate();
                return;
            }
            string text = AppStore.NormalizeText(box.Text);
            if (text.Length == 0)
            {
                errorText = "写点要发送的内容";
                box.Focus();
                Invalidate();
                return;
            }
            LocalSendPeer peer = SelectedPeer();
            if (peer == null)
            {
                errorText = peers.Count == 0 ? "还没有选择设备，请先刷新搜索或手动添加 IP" : "请选择一台可用的设备";
                Invalidate();
                return;
            }
            sending = true;
            errorText = "";
            infoText = "正在发送给「" + peer.Alias + "」… 等待对方收下";
            btnSend.Text = "发送中…";
            btnSend.Enabled = false;
            Invalidate();

            LocalSendPeer target = peer;
            string alias = peer.Alias;
            LocalSendService svc = service;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                bool ok = false;
                try { ok = svc.SendText(target, text, out err); }
                catch (Exception ex) { err = "发送失败：" + ex.Message; }
                try
                {
                    if (!IsDisposed && !Disposing && IsHandleCreated)
                        BeginInvoke(new MethodInvoker(delegate { OnSendDone(ok, err, alias); }));
                }
                catch { }
            });
        }

        private void OnSendDone(bool ok, string err, string alias)
        {
            if (IsDisposed) return;
            sending = false;
            infoText = "";
            btnSend.Text = "发送";
            if (ok)
            {
                SentTo = alias;
                Close();
                return;
            }
            errorText = err ?? "发送失败";
            UpdateButtons();
            Invalidate();
        }

        private void FillFromClipboard()
        {
            string raw = ClipboardHelper.ReadText();
            string text = AppStore.NormalizeText(raw);
            if (text.Length == 0)
            {
                errorText = "剪贴板里没有文字";
                Invalidate();
                return;
            }
            box.Text = text;
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
            errorText = "";
            box.Focus();
            Invalidate();
        }

        private void AddManual()
        {
            if (probing) return;
            string raw = (manualBox.Text ?? "").Trim();
            if (raw.Length == 0)
            {
                errorText = "请输入设备 IP，例如 192.168.1.23";
                manualBox.Focus();
                Invalidate();
                return;
            }
            string ip = raw;
            int port = LocalSendService.DefaultPort;
            int colon = raw.LastIndexOf(':');
            if (colon > 0)
            {
                ip = raw.Substring(0, colon).Trim();
                string ps = raw.Substring(colon + 1).Trim();
                if (!int.TryParse(ps, out port) || port <= 0 || port > 65535)
                {
                    errorText = "端口号不正确，应为 1–65535";
                    manualBox.Focus();
                    Invalidate();
                    return;
                }
            }
            System.Net.IPAddress addr;
            if (!System.Net.IPAddress.TryParse(ip, out addr) || addr.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                errorText = "请输入正确的 IPv4 地址，例如 192.168.1.23";
                manualBox.Focus();
                Invalidate();
                return;
            }
            probing = true;
            errorText = "";
            infoText = "正在连接 " + ip + ":" + port + "…";
            int seq = ++probeSeq;
            LocalSendService svc = service;
            btnSend.Enabled = false;
            Invalidate();
            string targetIp = ip;
            int targetPort = port;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                bool ok = false;
                try { ok = svc != null && svc.ProbePeer(targetIp, targetPort, out err); }
                catch (Exception ex) { err = "连接失败：" + ex.Message; }
                try
                {
                    if (!IsDisposed && !Disposing && IsHandleCreated)
                        BeginInvoke(new MethodInvoker(delegate { OnProbeDone(seq, ok, err, targetIp, targetPort); }));
                }
                catch { }
            });
        }

        private void OnProbeDone(int seq, bool ok, string err, string ip, int port)
        {
            if (IsDisposed || seq != probeSeq) return;
            probing = false;
            infoText = "";
            if (!ok)
            {
                errorText = err ?? "无法连接到设备";
                UpdateButtons();
                Invalidate();
                return;
            }
            manualBox.Text = "";
            errorText = "";
            ReloadPeers();
            for (int i = 0; i < peers.Count; i++)
            {
                if (peers[i].Ip == ip && peers[i].Port == port)
                {
                    selectedKey = peers[i].Key;
                    break;
                }
            }
            EnsureSelectedVisible();
            UpdateButtons();
            Invalidate();
        }

        private void DoRefresh()
        {
            if (service == null) return;
            errorText = "";
            service.Discover(true);
            lastScanning = service.IsScanning;
            ReloadPeers();
        }

        protected override bool HandleDialogKey(KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                if (btnSend.Enabled) TrySend();
                return true;
            }
            if (e.KeyCode == Keys.F5)
            {
                DoRefresh();
                return true;
            }
            if (e.KeyCode == Keys.Enter && manualBox.Focused)
            {
                AddManual();
                return true;
            }
            return false;
        }

        private Rectangle RowRect(int visibleIndex)
        {
            int x = listCard.X + Sufeng.S(8);
            int y = listCard.Y + Sufeng.S(8) + visibleIndex * Sufeng.S(44);
            return new Rectangle(x, y, listCard.Width - Sufeng.S(16), Sufeng.S(42));
        }

        private string HitAt(Point p)
        {
            if (fillRect.Contains(p)) return "fill";
            if (refreshRect.Contains(p)) return "refresh";
            if (manualBtnRect.Contains(p)) return "manual";
            if (listCard.Contains(p))
            {
                for (int i = 0; i < VisibleRows; i++)
                {
                    int idx = peerScroll + i;
                    if (idx >= peers.Count) break;
                    if (RowRect(i).Contains(p)) return "peer:" + idx;
                }
            }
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
            else Cursor = Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverKey.Length > 0) { hoverKey = ""; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.Y < HeaderH)
            {
                base.OnMouseDown(e);
                return;
            }
            string k = HitAt(e.Location);
            if (k.Length == 0) return;
            if (k == "fill") FillFromClipboard();
            else if (k == "refresh") DoRefresh();
            else if (k == "manual") AddManual();
            else if (k.StartsWith("peer:"))
            {
                int idx;
                if (int.TryParse(k.Substring(5), out idx) && idx >= 0 && idx < peers.Count)
                {
                    selectedKey = peers[idx].Key;
                    errorText = "";
                    UpdateButtons();
                    Invalidate();
                }
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (peers.Count <= VisibleRows) return;
            if (!listCard.Contains(e.Location)) return;
            int maxScroll = Math.Max(0, peers.Count - VisibleRows);
            int ns = peerScroll - Math.Sign(e.Delta);
            ns = Math.Max(0, Math.Min(maxScroll, ns));
            if (ns != peerScroll)
            {
                peerScroll = ns;
                Invalidate();
            }
        }

        protected override void PaintBody(Graphics g)
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            int rad = Sufeng.S(Sufeng.RadCard);
            PaintSection(g, 58, "发送内容");
            bool fillHover = hoverKey == "fill";
            Font fl = Sufeng.Body(8.25f, true);
            string fillLabel = "填入当前剪贴板";
            Rectangle fr = fillRect;
            if (fillHover) Sufeng.FillRound(g, Sufeng.Selected, fr, Sufeng.S(Sufeng.RadBadge));
            Sufeng.Text(g, fillLabel, fl, new Rectangle(fr.X, fr.Y, fr.Width - Sufeng.S(2), fr.Height), Sufeng.AccentText, Sufeng.FSingleRight | TextFormatFlags.VerticalCenter);

            Sufeng.FillRound(g, Sufeng.Card, boxCard, rad);
            Sufeng.FrameRound(g, box.Focused ? Sufeng.Violet : Sufeng.FieldLine, boxCard, rad);

            PaintSection(g, 192, "附近设备");
            // 刷新按钮
            bool refHover = hoverKey == "refresh";
            Sufeng.FillRound(g, refHover ? Sufeng.Selected : Sufeng.Card, refreshRect, Sufeng.S(Sufeng.RadControl));
            Sufeng.FrameRound(g, refHover ? Sufeng.Violet : Sufeng.FieldLine, refreshRect, Sufeng.S(Sufeng.RadControl));
            Color refFg = refHover ? Sufeng.AccentText : Sufeng.Ink;
            int riw = Sufeng.S(11);
            Font rf = Sufeng.Body(8.25f, true);
            int rtw = Sufeng.TextW(g, "刷新", rf);
            int rx = refreshRect.X + (refreshRect.Width - (riw + Sufeng.S(4) + rtw)) / 2;
            Icons.Draw(g, "refresh", new RectangleF(rx, refreshRect.Y + (refreshRect.Height - riw) / 2f, riw, riw), refFg, Sufeng.SF(1.35f));
            Sufeng.Text(g, "刷新", rf, new Rectangle(rx + riw + Sufeng.S(4), refreshRect.Y, rtw + Sufeng.S(4), refreshRect.Height), refFg, Sufeng.FSingleVC);
            bool scanning = service != null && service.IsScanning;
            string countLabel = scanning ? "搜索中" : (peers.Count > 0 ? peers.Count + " 台在线" : "");
            if (countLabel.Length > 0)
            {
                Sufeng.Text(g, countLabel, Sufeng.Body(8.25f, false), new Rectangle(Sufeng.S(160), 188, refreshRect.X - Sufeng.S(168), Sufeng.S(26)),
                    scanning ? Sufeng.Cyan : Sufeng.Muted, Sufeng.FSingleRight | TextFormatFlags.VerticalCenter);
            }

            // 设备列表
            Sufeng.FillRound(g, Sufeng.Card, listCard, rad);
            Sufeng.FrameRound(g, Sufeng.Line, listCard, rad);
            if (peers.Count == 0) PaintEmptyDevices(g);
            else
            {
                for (int i = 0; i < VisibleRows; i++)
                {
                    int idx = peerScroll + i;
                    if (idx >= peers.Count) break;
                    PaintPeerRow(g, peers[idx], RowRect(i), "peer:" + idx);
                }
                if (peers.Count > VisibleRows)
                {
                    int trackY = listCard.Y + Sufeng.S(10);
                    int trackH = listCard.Height - Sufeng.S(20);
                    int thumbH = Math.Max(Sufeng.S(18), trackH * VisibleRows / peers.Count);
                    int maxScroll = peers.Count - VisibleRows;
                    int thumbY = trackY + (int)Math.Round((double)(trackH - thumbH) * peerScroll / Math.Max(1, maxScroll));
                    Sufeng.FillRound(g, Sufeng.Paper2, new Rectangle(listCard.Right - Sufeng.S(7), trackY, Sufeng.S(3), trackH), Sufeng.S(2));
                    Sufeng.FillRound(g, Sufeng.LineStrong, new Rectangle(listCard.Right - Sufeng.S(7), thumbY, Sufeng.S(3), thumbH), Sufeng.S(2));
                }
            }

            // 手动连接
            PaintSection(g, 432, "手动连接");
            Sufeng.FillRound(g, Sufeng.Card, manualCard, Sufeng.S(Sufeng.RadControl));
            Sufeng.FrameRound(g, manualBox.Focused ? Sufeng.Violet : Sufeng.FieldLine, manualCard, Sufeng.S(Sufeng.RadControl));
            bool mHover = hoverKey == "manual";
            Sufeng.FillRound(g, mHover ? Sufeng.Selected : Sufeng.Card, manualBtnRect, Sufeng.S(Sufeng.RadControl));
            Sufeng.FrameRound(g, mHover ? Sufeng.Violet : Sufeng.FieldLine, manualBtnRect, Sufeng.S(Sufeng.RadControl));
            Color mFg = (mHover || probing) ? Sufeng.AccentText : Sufeng.Ink;
            Font mf = Sufeng.Body(8.5f, true);
            string mLabel = probing ? "…" : "连接";
            Sufeng.Text(g, mLabel, mf, manualBtnRect, probing ? Sufeng.Muted : mFg, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);

            // 底栏
            int footerLine = H - Sufeng.S(58);
            Sufeng.HLine(g, Sufeng.Divider, Sufeng.S(16), W - Sufeng.S(16), footerLine);
            Rectangle hr = new Rectangle(Sufeng.S(16), footerLine, Math.Max(0, btnCancel.Left - Sufeng.S(8) - Sufeng.S(16)), H - footerLine);
            if (errorText.Length > 0)
                Sufeng.Text(g, errorText, Sufeng.Body(8.25f, false), hr, Sufeng.CoralDeep, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            else if (infoText.Length > 0)
                Sufeng.Text(g, infoText, Sufeng.Body(8.25f, false), hr, Sufeng.AccentText, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            else if (SelectedPeer() == null)
                Sufeng.Text(g, peers.Count == 0 ? "正在搜索附近设备，也可在下方手动输入 IP" : "请选择一台附近设备", Sufeng.Body(8.25f, false), hr, Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            else
                Sufeng.Text(g, "Ctrl+Enter 发送 · F5 刷新", Sufeng.Body(8f, false), hr, Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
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

        private void PaintEmptyDevices(Graphics g)
        {
            int W = listCard.Width;
            int cx = listCard.X + W / 2;
            bool running = service != null && service.IsRunning;
            bool scanning = service != null && service.IsScanning;
            int box = Sufeng.S(40);
            Rectangle ib = new Rectangle(cx - box / 2, listCard.Y + Sufeng.S(16), box, box);
            Sufeng.FillRound(g, Sufeng.Paper, ib, Sufeng.S(10));
            Sufeng.FrameRound(g, Sufeng.Line, ib, Sufeng.S(10));
            float isz = Sufeng.SF(20);
            Icons.Draw(g, running ? "wifi" : "globe", new RectangleF(ib.X + (box - isz) / 2f, ib.Y + (box - isz) / 2f, isz, isz),
                running ? Sufeng.Violet : Sufeng.Muted, Sufeng.SF(1.5f));

            string title;
            if (!running) title = "LocalSend 服务未启动";
            else if (scanning) title = "正在搜索局域网内的 LocalSend 设备…";
            else title = "暂未发现附近的 LocalSend 设备";
            int y = ib.Bottom + Sufeng.S(10);
            Sufeng.Text(g, title, Sufeng.Body(9.5f, true), new Rectangle(listCard.X + Sufeng.S(12), y, W - Sufeng.S(24), Sufeng.S(20)), Sufeng.Ink, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);

            string desc;
            if (!running)
            {
                desc = service != null && !string.IsNullOrEmpty(service.LastError) ? service.LastError : "请确认设置中已开启 LocalSend 兼容";
            }
            else
            {
                desc = scanning ? "请在对方设备上打开 LocalSend，并保持与本机在同一 Wi-Fi / 局域网"
                    : "点击右上角「刷新」重新搜索，或在下方手动输入对方 IP";
            }
            Sufeng.Text(g, desc, Sufeng.Body(8.25f, false), new Rectangle(listCard.X + Sufeng.S(14), y + Sufeng.S(22), W - Sufeng.S(28), Sufeng.S(20)), running ? Sufeng.Muted : Sufeng.CoralDeep, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Sufeng.Text(g, "UDP 224.0.0.167 : 53317  ·  HTTP : 53317", Sufeng.Mono(8f, false), new Rectangle(listCard.X + Sufeng.S(10), y + Sufeng.S(46), W - Sufeng.S(20), Sufeng.S(18)), Sufeng.MutedLight, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);
        }

        private void PaintPeerRow(Graphics g, LocalSendPeer p, Rectangle r, string key)
        {
            bool selected = p.Key == selectedKey;
            bool hover = hoverKey == key;
            int r8 = Sufeng.S(Sufeng.RadControl);
            Sufeng.FillRound(g, selected ? Sufeng.Selected : (hover ? Sufeng.Hover : Sufeng.Card), r, r8);
            if (selected) Sufeng.FrameRound(g, Sufeng.Violet, r, r8);
            else if (hover) Sufeng.FrameRound(g, Sufeng.LineStrong, r, r8);

            int iszBox = Sufeng.S(28);
            Rectangle ib = new Rectangle(r.X + Sufeng.S(8), r.Y + (r.Height - iszBox) / 2, iszBox, iszBox);
            Sufeng.FillRound(g, selected ? Sufeng.Card : Sufeng.Paper, ib, Sufeng.S(Sufeng.RadBadge));
            Sufeng.FrameRound(g, selected ? Sufeng.VioletLine : Sufeng.Line, ib, Sufeng.S(Sufeng.RadBadge));
            float isz = Sufeng.SF(15);
            Icons.Draw(g, LocalSendUi.IconForDeviceType(p.DeviceType),
                new RectangleF(ib.X + (iszBox - isz) / 2f, ib.Y + (iszBox - isz) / 2f, isz, isz),
                selected ? Sufeng.AccentText : Sufeng.Muted, Sufeng.SF(1.4f));

            int checkBox = Sufeng.S(16);
            int rightEdge = r.Right - Sufeng.S(10);
            Rectangle chk = new Rectangle(rightEdge - checkBox, r.Y + (r.Height - checkBox) / 2, checkBox, checkBox);
            if (selected)
            {
                Sufeng.FillRound(g, Sufeng.Violet, chk, Sufeng.S(5));
                Icons.Draw(g, "check", new RectangleF(chk.X + Sufeng.SF(2f), chk.Y + Sufeng.SF(2f), checkBox - Sufeng.S(4), checkBox - Sufeng.S(4)), Sufeng.White, Sufeng.SF(1.7f));
            }
            else
            {
                Sufeng.FillRound(g, Sufeng.Card, chk, Sufeng.S(5));
                Sufeng.FrameRound(g, hover ? Sufeng.Violet : Sufeng.FieldLine, chk, Sufeng.S(5));
            }

            // 协议标签：低调的灰蓝小标签
            string proto = (p.Protocol ?? "http").ToUpperInvariant();
            Font pf = Sufeng.Mono(8f, true);
            int pw = Sufeng.TextW(g, proto, pf) + Sufeng.S(12);
            Rectangle pr = new Rectangle(chk.X - Sufeng.S(8) - pw, r.Y + (r.Height - Sufeng.S(18)) / 2, pw, Sufeng.S(18));
            Sufeng.FillRound(g, proto == "HTTPS" ? Sufeng.Paper2 : Sufeng.Card, pr, Sufeng.S(6));
            Sufeng.FrameRound(g, Sufeng.Line, pr, Sufeng.S(6));
            Sufeng.Text(g, proto, pf, pr, proto == "HTTPS" ? Sufeng.Muted : Sufeng.MutedLight, Sufeng.FSingleCenter | TextFormatFlags.VerticalCenter);

            int tx = ib.Right + Sufeng.S(10);
            int tw = pr.X - Sufeng.S(8) - tx;
            Sufeng.Text(g, p.Alias, Sufeng.Body(9.25f, true), new Rectangle(tx, r.Y + Sufeng.S(5), tw, Sufeng.S(17)), Sufeng.Ink, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
            string model = string.IsNullOrEmpty(p.DeviceModel) ? LocalSendUi.DeviceTypeLabel(p.DeviceType) : p.DeviceModel;
            string sub = model + " · " + p.AddressText;
            Sufeng.Text(g, sub, Sufeng.Body(8f, false), new Rectangle(tx, r.Y + Sufeng.S(22), tw, Sufeng.S(15)), Sufeng.Muted, Sufeng.FSingleVC | TextFormatFlags.EndEllipsis);
        }
    }
}

