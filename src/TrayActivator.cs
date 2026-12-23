using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MuseLaunchpad
{
    /// <summary>
    /// Restores the exact Muse instance that hid itself to the notification area.
    /// H.NotifyIcon owns a per-process hidden message window. Its tray callback
    /// (WM_USER+1 with WM_LBUTTONUP) runs the official restore path directly:
    /// no tray overflow UI, no guessing between multiple "Muse" icons, no raw
    /// ShowWindow on an unpainted shell.
    /// </summary>
    internal static class MuseTrayActivator
    {
        const int WM_LBUTTONUP = 0x0202;
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        static IntPtr FindNotifyWindow(int pid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint p; GetWindowThreadProcessId(h, out p);
                if ((int)p != pid) return true;
                var cls = new StringBuilder(256); GetClassName(h, cls, 256);
                if (cls.ToString().StartsWith("H.NotifyIcon_", StringComparison.Ordinal)) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        static IntPtr FindVisibleMain(int pid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint p; GetWindowThreadProcessId(h, out p);
                if ((int)p != pid || !IsWindowVisible(h)) return true;
                RECT r; GetWindowRect(h, out r);
                if (r.Right - r.Left > 500 && r.Bottom - r.Top > 400) { found = h; return false; }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        public static bool Restore(Process target)
        {
            if (target == null) return false;
            try
            {
                int pid = target.Id;
                IntPtr notify = FindNotifyWindow(pid);
                if (notify == IntPtr.Zero)
                {
                    AppPaths.Log("WARN", "未找到官方实例的托盘回调窗口 PID=" + pid);
                    return false;
                }
                if (!target.Responding)
                {
                    AppPaths.Log("WARN", "官方实例 UI 暂不响应，跳过托盘回调 PID=" + pid);
                    return false;
                }
                // H.NotifyIcon registers its tray callback as WM_USER (0x0400),
                // wParam = icon cookie 0, lParam = mouse event. Send exactly one
                // left-button-up event and wait for the official restore to paint.
                IntPtr result;
                IntPtr sent = SendMessageTimeout(notify, 0x0400, IntPtr.Zero, new IntPtr(WM_LBUTTONUP), 0x0002, 1200, out result);
                if (sent == IntPtr.Zero)
                {
                    AppPaths.Log("WARN", "官方托盘回调超时 PID=" + pid + " err=" + Marshal.GetLastWin32Error());
                    return false;
                }
                var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 1800)
                {
                    if (FindVisibleMain(pid) != IntPtr.Zero)
                    {
                        AppPaths.Log("INFO", "官方托盘回调成功 PID=" + pid + " elapsed=" + sw.ElapsedMilliseconds + "ms");
                        return true;
                    }
                    System.Threading.Thread.Sleep(25);
                }
                return FindVisibleMain(pid) != IntPtr.Zero;
            }
            catch (Exception ex)
            {
                AppPaths.Log("WARN", "官方托盘恢复调用失败: " + ex.Message);
                return false;
            }
        }
    }
}
