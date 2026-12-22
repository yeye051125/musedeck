using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MuseAccountSwitcher
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0)
            {
                string command = args[0].ToLowerInvariant();
                if (command == "--self-test")
                {
                    return SelfTest.Run();
                }
                if (command == "--status" || command == "--initialize" || command == "--switch-to" || command == "--help" || command == "--version")
                {
                    return RunCommandLine(args);
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                Log.Error("界面线程出现未处理错误", e.Exception);
                try
                {
                    MessageBox.Show("Muse 账号切换器遇到错误：\n" + e.Exception.Message, "Muse 账号选择", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch
                {
                }
            };
            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\MuseAccountSwitcher.Picker.Mutex.v1", out created))
            {
                if (!created)
                {
                    return 0;
                }
                try
                {
                    Application.Run(new PickerForm());
                }
                finally
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
            }
            return 0;
        }

        private static void Print(string text)
        {
            try
            {
                Console.OutputEncoding = new UTF8Encoding(false);
            }
            catch
            {
            }
            Console.WriteLine(text);
        }

        private static int RunCommandLine(string[] args)
        {
            string command = args[0].ToLowerInvariant();
            try
            {
                if (command == "--help")
                {
                    Print("Muse 账号切换器\n直接运行本程序打开账号选择界面。\n诊断参数：--status、--initialize、--switch-to <账号ID>、--self-test");
                    return 0;
                }
                if (command == "--version")
                {
                    Print("MuseAccountSwitcher 1.0.0");
                    return 0;
                }
                MuseController engine = new MuseController();
                if (command == "--status")
                {
                    SwitcherState state = engine.LoadState();
                    LiveInfo live = MuseController.ReadLiveInfo();
                    Print("状态目录：" + AppPaths.StateRoot);
                    Print("Muse 正在运行：" + (MuseController.IsMuseRunning() ? "是" : "否"));
                    Print("Muse 当前已登录：" + (live.IsSignedIn ? "是（尾号 " + live.UserId.Substring(Math.Max(0, live.UserId.Length - 4)) + "）" : "否"));
                    Print("上次选择账号：" + (state.ActiveAccountId ?? "无"));
                    foreach (AccountRecord account in state.Accounts)
                    {
                        string snapshot = AppPaths.ProfileDataDir(account.Id);
                        Print("- " + account.DisplayName + " | id=" + account.Id + " | 尾号=" + account.UserId.Substring(Math.Max(0, account.UserId.Length - 4)) + " | 快照=" + (Directory.Exists(snapshot) ? "有" : "无") + " | 上次使用=" + account.LastUsedUtc);
                    }
                    return 0;
                }
                if (command == "--initialize")
                {
                    SwitcherState state = engine.Initialize();
                    Print("初始化完成，共 " + state.Accounts.Count + " 个账号，上次选择 " + state.ActiveAccountId);
                    return 0;
                }
                if (command == "--switch-to")
                {
                    if (args.Length < 2)
                    {
                        Print("缺少账号 ID。");
                        return 2;
                    }
                    SwitchOutcome outcome = engine.SwitchTo(args[1], delegate(string message) { Print(message); });
                    Print(outcome.Message);
                    return outcome.Success ? 0 : 1;
                }
                return 2;
            }
            catch (Exception ex)
            {
                Log.Error("命令行操作失败", ex);
                Print("失败：" + ex.Message);
                return 1;
            }
        }
    }
}
