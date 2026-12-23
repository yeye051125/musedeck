using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;

namespace MuseLaunchpad
{
    /// <summary>
    /// Restores a Muse instance that hid itself to the notification area.
    /// Raw ShowWindow on such an instance exposes an unpainted shell; invoking
    /// the app's own tray icon runs its real restore path and repaints WebView.
    /// </summary>
    internal static class MuseTrayActivator
    {
        static readonly string[] OverflowNames = { "显示隐藏的图标", "Show hidden icons" };

        static Condition TrayIconCondition()
        {
            return new AndCondition(
                new PropertyCondition(AutomationElement.NameProperty, "Muse"),
                new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"));
        }

        static AutomationElement FindMuseTrayIcon()
        {
            return AutomationElement.RootElement.FindFirst(TreeScope.Descendants, TrayIconCondition());
        }

        static bool OpenOverflowIfNeeded()
        {
            try
            {
                var root = AutomationElement.RootElement;
                foreach (var name in OverflowNames)
                {
                    var cond = new AndCondition(
                        new PropertyCondition(AutomationElement.NameProperty, name),
                        new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton"));
                    var button = root.FindFirst(TreeScope.Descendants, cond);
                    if (button == null) continue;
                    var invoke = button.GetCurrentPattern(InvokePattern.Pattern) as InvokePattern;
                    if (invoke == null) continue;
                    invoke.Invoke();
                    Thread.Sleep(320);
                    return true;
                }
            }
            catch { }
            return false;
        }

        static bool TargetRestored(Process target)
        {
            try
            {
                target.Refresh();
                return !target.HasExited && target.MainWindowHandle != IntPtr.Zero;
            }
            catch { return false; }
        }

        static bool WaitRestored(Process target, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                if (TargetRestored(target)) return true;
                Thread.Sleep(35);
            }
            return TargetRestored(target);
        }

        public static bool Restore(Process target)
        {
            if (target == null) return false;
            try
            {
                bool opened = false;
                var icons = AutomationElement.RootElement.FindAll(TreeScope.Descendants, TrayIconCondition());
                if (icons == null || icons.Count == 0)
                {
                    opened = OpenOverflowIfNeeded();
                    if (!opened) return false;
                    icons = AutomationElement.RootElement.FindAll(TreeScope.Descendants, TrayIconCondition());
                }
                if (icons == null || icons.Count == 0) return false;
                foreach (AutomationElement icon in icons)
                {
                    try
                    {
                        var invoke = icon.GetCurrentPattern(InvokePattern.Pattern) as InvokePattern;
                        if (invoke == null) continue;
                        invoke.Invoke();
                        if (WaitRestored(target, 1100)) return true;
                    }
                    catch { }
                }
                // If the flyout was opened only to discover that none of the icons
                // belonged to this instance, leave it closed again.
                if (opened) OpenOverflowIfNeeded();
                return false;
            }
            catch (Exception ex)
            {
                AppPaths.Log("WARN", "官方托盘恢复调用失败: " + ex.Message);
                return false;
            }
        }
    }
}
