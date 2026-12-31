using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace OraNotes
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string dataDir = null;
            bool noAutostart = false;
            bool debugLog = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--data-dir" && i + 1 < args.Length) { dataDir = args[++i]; }
                else if (a == "--no-autostart") { noAutostart = true; }
                else if (a == "--debug-log") { debugLog = true; }
            }
            bool customDir = !string.IsNullOrEmpty(dataDir);
            if (customDir)
            {
                try { dataDir = Path.GetFullPath(dataDir); } catch { }
                // 自定义数据目录（测试 / 便携）默认不改动系统开机启动项
                if (!noAutostart) noAutostart = true;
            }
            else dataDir = AppStore.DefaultDataDir();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Sufeng.InitScale();

            string suffix = customDir ? "." + StableHash(dataDir) : "";
            string mutexName = "Local\\Oranotes.SingleInstance" + suffix;
            string eventName = "Local\\Oranotes.ShowEvent" + suffix;

            bool createdNew;
            Mutex mutex = new Mutex(true, mutexName, out createdNew);
            EventWaitHandle showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, eventName);
            if (!createdNew)
            {
                try { showEvent.Set(); } catch { }
                return 0;
            }

            AppStore store = new AppStore(dataDir);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                try { File.AppendAllText(Path.Combine(dataDir, "error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + e.Exception + Environment.NewLine, Encoding.UTF8); }
                catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                try { File.AppendAllText(Path.Combine(dataDir, "error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [unhandled] " + e.ExceptionObject + Environment.NewLine, Encoding.UTF8); }
                catch { }
            };

            string exePath = Application.ExecutablePath;
            try
            {
                WidgetForm form = new WidgetForm(store, exePath, dataDir, noAutostart, debugLog, showEvent);
                Application.Run(form);
            }
            catch (Exception ex)
            {
                try { File.AppendAllText(Path.Combine(dataDir, "error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [fatal] " + ex + Environment.NewLine, Encoding.UTF8); }
                catch { }
                return 1;
            }
            finally
            {
                try { showEvent.Dispose(); } catch { }
                try { mutex.ReleaseMutex(); } catch { }
                try { mutex.Dispose(); } catch { }
            }
            return 0;
        }

        private static string StableHash(string text)
        {
            unchecked
            {
                uint h = 2166136261;
                for (int i = 0; i < text.Length; i++) { h ^= text[i]; h *= 16777619; }
                return h.ToString("X8");
            }
        }
    }
}
