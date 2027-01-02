using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MuseLaunchpad
{
    internal sealed partial class LauncherForm : Form
    {
        void TryAutoRetryCrashed()
        {
            if (!state.AutoRetry) return;
            foreach (var v in views.ToList())
            {
                string id = v.Account.Id;
                if (StatusOf(id) != InstanceStatus.Crashed || autoRetried.Contains(id)) continue;
                int ran = manager.LastRunSeconds(id);
                if (ran < 0 || ran > 12) continue;
                autoRetried.Add(id);
                int? code = manager.LastExitCodeOf(id);
                AppPaths.Log("WARN", "启动早期异常，自动重试一次 " + v.Account.DisplayName + " runtime=" + ran + "s exitCode=" + code);
                ShowNotice(v.Account.DisplayName + " 启动异常，正在自动重试一次…");
                var ign = ActivateAsync(id, true);
            }
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        void SyncForegroundSelection()
        {
            if (!Visible || WindowState == FormWindowState.Minimized) return;
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle) return;
            foreach (var v in views)
                if (StatusOf(v.Account.Id) == InstanceStatus.Running && manager.WindowOf(v.Account.Id) == fg && selectedId != v.Account.Id)
                {
                    SelectOnly(v.Account.Id); Touch(v); SaveState(); ResetSelectionBar(); Invalidate();
                }
        }

        void TryHibernateIdle()
        {
            if (state.IdleMinutes <= 0 || !Visible) return;
            IntPtr fg = GetForegroundWindow();
            DateTime threshold = DateTime.UtcNow.AddMinutes(-state.IdleMinutes);
            foreach (var v in views.ToList())
            {
                string id = v.Account.Id;
                if (StatusOf(id) != InstanceStatus.Running || v.Account.Pinned || id == selectedId || manager.WindowOf(id) == fg) continue;
                if (v.Account.LastUsedUtc > threshold) continue;
                AppPaths.Log("INFO", "后台闲置休眠 " + v.Account.DisplayName + " idleMinutes=" + state.IdleMinutes);
                pendingBring.Remove(id); manager.Stop(id);
                ShowNotice(v.Account.DisplayName + " 后台闲置 " + state.IdleMinutes + " 分钟，已自动休眠释放内存");
            }
        }

        void CapturePlacements()
        {
            foreach (var v in views)
            {
                if (StatusOf(v.Account.Id) != InstanceStatus.Running) continue;
                WindowPlacement p;
                if (!manager.CapturePlacement(v.Account.Id, out p) || p == null) continue;
                var old = v.Account.Window;
                if (old == null || old.Left != p.Left || old.Top != p.Top || old.Width != p.Width || old.Height != p.Height || old.Maximized != p.Maximized)
                {
                    v.Account.Window = p; placementDirty = true;
                }
            }
        }

        void OnManagerChanged()
        {
            Invalidate();
        }

        void RefreshMemory()
        {
            if (Interlocked.Exchange(ref memoryBusy, 1) != 0) return;
            int[] pids = manager.ActiveRootPids();
            if (pids.Length == 0) { memoryMb = -1; Interlocked.Exchange(ref memoryBusy, 0); return; }
            Task.Run(delegate
            {
                try { memoryMb = InstanceManager.GetTreeMemoryMb(pids); }
                catch { }
                finally { Interlocked.Exchange(ref memoryBusy, 0); }
            });
        }

    }
}
