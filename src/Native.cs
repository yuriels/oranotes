using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace OraNotes
{
    internal static class Native
    {
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const int WM_HOTKEY = 0x0312;

        public const int GWL_STYLE = -16;
        public const int GWL_EXSTYLE = -20;
        public const long WS_CHILD = 0x40000000L;
        public const long WS_POPUP = 0x80000000L;
        public const long WS_EX_TOPMOST = 0x00000008L;
        public const long WS_EX_TOOLWINDOW = 0x00000080L;
        public const long WS_EX_APPWINDOW = 0x00040000L;

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;
        public const uint SWP_NOOWNERZORDER = 0x0200;

        public static readonly IntPtr HWND_TOP = IntPtr.Zero;
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

        public const int SW_HIDE = 0;
        public const int SW_SHOWNORMAL = 1;
        public const int SW_SHOW = 5;
        public const int SW_SHOWNA = 8;
        public const int SW_SHOWNOACTIVATE = 4;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")]
        public static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr GetParent(IntPtr hWnd);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")]
        public static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtr")]
        public static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr val);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hWnd, ref POINT pt);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT pt);

        /// <summary>找到承载桌面图标（SHELLDLL_DefView）的 WorkerW 窗口，把本应用挂进去即可待在桌面层。</summary>
        public static IntPtr FindDesktopHost()
        {
            try
            {
                IntPtr progman = FindWindow("Progman", null);
                if (progman != IntPtr.Zero)
                {
                    IntPtr res;
                    SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out res);
                }
                IntPtr host = IntPtr.Zero;
                EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    IntPtr def = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (def != IntPtr.Zero) { host = h; return false; }
                    return true;
                }, IntPtr.Zero);
                return host;
            }
            catch { return IntPtr.Zero; }
        }

        public static bool GetClientOrigin(IntPtr hWnd, out int x, out int y)
        {
            POINT pt = new POINT();
            pt.X = 0; pt.Y = 0;
            if (ClientToScreen(hWnd, ref pt))
            {
                x = pt.X; y = pt.Y;
                return true;
            }
            x = 0; y = 0;
            return false;
        }

        /// <summary>把顶层窗口变成桌面子窗口并摆到屏幕坐标 (screenX, screenY)。</summary>
        public static bool AttachToDesktop(IntPtr hwnd, IntPtr host, int screenX, int screenY, int w, int h, bool show, out int hostOriginX, out int hostOriginY)
        {
            hostOriginX = 0; hostOriginY = 0;
            if (host == IntPtr.Zero || !IsWindow(host)) return false;
            try
            {
                long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
                long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr((style & ~WS_POPUP & ~0x00C00000L) | WS_CHILD));
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr((ex & ~WS_EX_TOPMOST) | WS_EX_TOOLWINDOW));
                SetParent(hwnd, host);
                if (GetParent(hwnd) != host) return false;
                int ox, oy;
                if (!GetClientOrigin(host, out ox, out oy)) { ox = 0; oy = 0; }
                hostOriginX = ox; hostOriginY = oy;
                uint flags = SWP_NOACTIVATE | SWP_FRAMECHANGED | (show ? SWP_SHOWWINDOW : 0);
                return SetWindowPos(hwnd, HWND_TOP, screenX - ox, screenY - oy, w, h, flags);
            }
            catch { return false; }
        }

        /// <summary>在桌面层内移动 / 调整大小（不改变其在兄弟窗口中的层级）。</summary>
        public static bool MoveInDesktop(IntPtr hwnd, IntPtr host, int screenX, int screenY, int w, int h, bool show)
        {
            int ox, oy;
            if (!GetClientOrigin(host, out ox, out oy)) { ox = 0; oy = 0; }
            uint flags = SWP_NOACTIVATE | SWP_NOZORDER | (show ? SWP_SHOWWINDOW : 0);
            return SetWindowPos(hwnd, IntPtr.Zero, screenX - ox, screenY - oy, w, h, flags);
        }

        /// <summary>从桌面层脱离，恢复为顶层弹出窗口。</summary>
        public static bool DetachFromDesktop(IntPtr hwnd, int screenX, int screenY, int w, int h, bool topMost, bool show)
        {
            try
            {
                long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
                long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr((style & ~WS_CHILD) | WS_POPUP));
                ex = (ex & ~WS_EX_TOPMOST) | WS_EX_TOOLWINDOW;
                ex &= ~WS_EX_APPWINDOW;
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));
                SetParent(hwnd, IntPtr.Zero);
                uint flags = SWP_NOACTIVATE | SWP_FRAMECHANGED | (show ? SWP_SHOWWINDOW : 0);
                return SetWindowPos(hwnd, topMost ? HWND_TOPMOST : HWND_NOTOPMOST, screenX, screenY, w, h, flags);
            }
            catch { return false; }
        }

        /// <summary>顶层窗口中摆放并设置置顶状态。</summary>
        public static bool PlaceTopLevel(IntPtr hwnd, int screenX, int screenY, int w, int h, bool topMost, bool show)
        {
            uint flags = SWP_NOACTIVATE | (show ? SWP_SHOWWINDOW : 0);
            return SetWindowPos(hwnd, topMost ? HWND_TOPMOST : HWND_NOTOPMOST, screenX, screenY, w, h, flags);
        }

        // ------------------------------------------------------------------
        // 窗口圆角：Win11 交由 DWM 原生平滑圆角；Win10 不强行设置硬裁剪 Region（会产生锯齿），
        // 以干净的直角细边框呈现。悬浮球等圆形窗口仍使用 Region。
        // ------------------------------------------------------------------
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        /// <summary>请求系统原生圆角（Windows 11 22000+ 生效）；成功返回 true。</summary>
        public static bool ApplyNativeRoundCorners(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                int pref = 2; // DWMWCP_ROUND
                int hr = DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref pref, 4);
                return hr == 0;
            }
            catch { return false; }
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hwnd, IntPtr hRgn, bool bRedraw);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int ellipseW, int ellipseH);

        /// <summary>设置圆角窗口区域（用于悬浮球等圆形窗口；radiusPx<=0 时恢复矩形）。</summary>
        public static void SetWindowRoundRegion(IntPtr hwnd, int w, int h, int radiusPx)
        {
            if (hwnd == IntPtr.Zero || w <= 0 || h <= 0) return;
            try
            {
                if (radiusPx <= 0)
                {
                    SetWindowRgn(hwnd, IntPtr.Zero, true);
                    return;
                }
                int d = radiusPx * 2;
                IntPtr rgn = CreateRoundRectRgn(0, 0, w + 1, h + 1, d, d);
                if (rgn != IntPtr.Zero)
                {
                    if (SetWindowRgn(hwnd, rgn, true) == 0) DeleteObject(rgn);
                }
            }
            catch { }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr obj);
    }

    internal static class ClipboardHelper
    {
        /// <summary>读取剪贴板文本；没有文本时尝试文件列表（每行一个路径）。</summary>
        public static string ReadText()
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    IDataObject d = Clipboard.GetDataObject();
                    if (d != null)
                    {
                        string text = null;
                        if (d.GetDataPresent(DataFormats.UnicodeText)) text = d.GetData(DataFormats.UnicodeText) as string;
                        if (string.IsNullOrEmpty(text) && d.GetDataPresent(DataFormats.Text)) text = d.GetData(DataFormats.Text) as string;
                        if (string.IsNullOrEmpty(text) && d.GetDataPresent(DataFormats.FileDrop))
                        {
                            string[] files = d.GetData(DataFormats.FileDrop) as string[];
                            if (files == null)
                            {
                                StringCollection sc = d.GetData(DataFormats.FileDrop) as StringCollection;
                                if (sc != null) { files = new string[sc.Count]; sc.CopyTo(files, 0); }
                            }
                            if (files != null && files.Length > 0)
                            {
                                int n = Math.Min(files.Length, 30);
                                text = string.Join("\r\n", files, 0, n);
                            }
                        }
                        return text ?? "";
                    }
                    return "";
                }
                catch (ExternalException) { Thread.Sleep(25); }
                catch (Exception) { Thread.Sleep(25); }
            }
            return "";
        }

        public static bool SetText(string text)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    Clipboard.SetText(text ?? "", TextDataFormat.UnicodeText);
                    return true;
                }
                catch { Thread.Sleep(30); }
            }
            return false;
        }

        /// <summary>读取剪贴板当前所有者进程名，映射为简短友好的来源标签。</summary>
        public static string GetSourceApp()
        {
            try
            {
                IntPtr owner = Native.GetClipboardOwner();
                if (owner == IntPtr.Zero) return "";
                uint pid;
                Native.GetWindowThreadProcessId(owner, out pid);
                if (pid == 0) return "";
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return FriendlyName(p.ProcessName);
                }
            }
            catch { return ""; }
        }

        public static string FriendlyName(string proc)
        {
            if (string.IsNullOrEmpty(proc)) return "";
            switch (proc.ToLowerInvariant())
            {
                case "chrome": return "Chrome";
                case "msedge": return "Edge";
                case "firefox": return "Firefox";
                case "code": return "VS Code";
                case "explorer": return "资源管理器";
                case "winword": return "Word";
                case "excel": return "Excel";
                case "powerpnt": return "PowerPoint";
                case "notepad": return "记事本";
                case "wechat": return "微信";
                case "weixin": return "微信";
                case "qq": return "QQ";
                case "dingtalk": return "钉钉";
                case "feishu": return "飞书";
                case "lark": return "飞书";
                case "windowsterminal": return "终端";
                case "powershell": return "PowerShell";
                case "pwsh": return "PowerShell";
                case "cmd": return "命令提示符";
                case "idea64": return "IDEA";
                case "pycharm64": return "PyCharm";
                case "webstorm64": return "WebStorm";
                case "obsidian": return "Obsidian";
                case "typora": return "Typora";
                case "wps": return "WPS";
                case "acrord32": return "Acrobat";
                default:
                    if (proc.Length > 16) return proc.Substring(0, 16);
                    return proc;
            }
        }
    }

    internal static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Oranotes";

        public static string CommandFor(string exePath)
        {
            return "\"" + exePath + "\" --autostart";
        }

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k == null) return false;
                    return k.GetValue(ValueName) != null;
                }
            }
            catch { return false; }
        }

        public static bool SetEnabled(bool enabled, string exePath)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return false;
                    if (enabled) k.SetValue(ValueName, CommandFor(exePath));
                    else
                    {
                        try { k.DeleteValue(ValueName, false); } catch { }
                    }
                    return true;
                }
            }
            catch { return false; }
        }
    }
}
