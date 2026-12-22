using System;
using System.Threading;
using System.Windows.Forms;

namespace MuseLaunchpad
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, "Local\\MuseLaunchpad.SingleInstance.v1", out created))
            {
                if (!created) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) { AppPaths.Log("ERROR", "界面异常: " + e.Exception); };
                try { Application.Run(new LauncherForm()); }
                catch (Exception ex) { AppPaths.Log("ERROR", "致命异常: " + ex); }
            }
        }
    }
}
