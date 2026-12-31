using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

class TestUiDetails
{
    static BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
    static object Field(object o, string key) { return o.GetType().GetField(key, Flags).GetValue(o); }
    static object Call(object o, string key, params object[] args) { return o.GetType().GetMethod(key, Flags).Invoke(o, args); }
    static void Check(bool condition, string name) { if (!condition) throw new Exception(name); Console.WriteLine("PASS " + name); }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            string root = Path.GetFullPath(args[0]);
            string dir = Path.Combine(root, "build/ui-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"paused\":true,\"noLocalSend\":true,\"w\":340,\"h\":420}");
            Assembly a = Assembly.Load(File.ReadAllBytes(Path.Combine(root, "dist/OraNotes.exe")));
            object store = Activator.CreateInstance(a.GetType("OraNotes.AppStore"), new object[] { dir });
            using (Form form = (Form)Activator.CreateInstance(a.GetType("OraNotes.WidgetForm"), new object[] { store, Path.Combine(root, "dist/OraNotes.exe"), dir, true, false, null }))
            {
                Call(form, "CaptureClipboard", true);
                object data = store.GetType().GetProperty("Data").GetValue(store, null);
                Check(((System.Collections.IList)data.GetType().GetField("Clips").GetValue(data)).Count == 0, "paused initial capture ignored");
                Call(form, "SwitchTab", "notes", false);
                object composer = Field(form, "composer");
                TextBox box = (TextBox)Field(composer, "box");
                Control button = (Control)Field(composer, "btn");
                box.Text = "single click saved once";
                int clicks = 0; button.Click += delegate { clicks++; };
                Call(button, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                Call(button, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, 5, 5, 0));
                Check(clicks == 1 && box.TextLength == 0, "one click submits and clears input");
                MethodInfo style = typeof(Control).GetMethod("GetStyle", Flags);
                Check(!(bool)style.Invoke(button, new object[] { ControlStyles.StandardClick }), "framework duplicate click disabled");
                box.Text = "draft must survive";
                using (FileStream locked = new FileStream(Path.Combine(dir, "data.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
                    Call(composer, "Submit");
                Check(box.Text == "draft must survive", "failed save keeps composer content");
                Call(composer, "Submit");
                Check(box.TextLength == 0, "retry saves retained draft");
                ((NotifyIcon)Field(form, "tray")).Dispose();
            }
            Console.WriteLine("UI regression checks passed");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e.Message); if (e.InnerException != null) Console.WriteLine(e.InnerException.Message); return 1; }
    }
}
