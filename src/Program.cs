using System;
using System.Threading;
using System.Windows.Forms;

namespace MuseLaunchpad
{
    internal static class Program
    {
        // Test isolation: MUSEDECK_TEST_INSTANCE=<id> gives a separate
        // single-instance identity so an isolated test copy never wakes or
        // adopts the real running MuseDeck. Unset in normal use.
        static string InstanceSuffix()
        {
            string id = Environment.GetEnvironmentVariable("MUSEDECK_TEST_INSTANCE");
            if (string.IsNullOrWhiteSpace(id)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char c in id.Trim()) if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
            return sb.Length == 0 ? "" : "." + sb.ToString();
        }
        static string MutexName { get { return "Local\\MuseDeck.SingleInstance.v1" + InstanceSuffix(); } }
        static string ActivateEventName { get { return "Local\\MuseDeck.ActivateExisting.v1" + InstanceSuffix(); } }

        static void SignalExisting()
        {
            // The first instance may still be creating its form; retry briefly.
            for (int i = 0; i < 16; i++)
            {
                try
                {
                    using (var ev = EventWaitHandle.OpenExisting(ActivateEventName))
                    {
                        ev.Set();
                        return;
                    }
                }
                catch { Thread.Sleep(80); }
            }
        }

        [STAThread]
        private static void Main()
        {
            bool created;
            using (var mutex = new Mutex(true, MutexName, out created))
            {
                if (!created) { SignalExisting(); return; }
                using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName))
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e) { AppPaths.Log("ERROR", "界面异常: " + e.Exception); };
                    var form = new LauncherForm();
                    var listener = new Thread(delegate()
                    {
                        while (true)
                        {
                            try
                            {
                                activate.WaitOne();
                                if (form.IsDisposed) break;
                                if (form.IsHandleCreated) form.BeginInvoke((Action)delegate { form.ActivateFromSecondInstance(); });
                            }
                            catch { break; }
                        }
                    });
                    listener.IsBackground = true;
                    listener.Name = "MuseDeck second-instance listener";
                    listener.Start();
                    try { Application.Run(form); }
                    catch (Exception ex) { AppPaths.Log("ERROR", "致命异常: " + ex); }
                }
            }
        }
    }
}
