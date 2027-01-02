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
        // ------------------------------------------------------------------
        // Tray and exit choices
        // ------------------------------------------------------------------
        public void ActivateFromSecondInstance()
        {
            RestoreFromTray();
            AppPaths.Log("INFO", "检测到第二实例启动，已唤回现有 MuseDeck 窗口");
            ShowNotice(Loc.T("MuseDeck 已在运行，已唤回现有窗口", "MuseDeck is already running. Brought the existing window back."));
        }

        void RestoreFromTray()
        {
            if (!Visible)
            {
                Rectangle restore = hiddenBounds.Width >= 300 && hiddenBounds.Height >= 120 ? hiddenBounds : Bounds;
                if (state.MiniMode) restore = MiniBoundsFrom(restore);
                fxTo = restore; fxFrom = TrayBoundsFrom(restore); hiddenBounds = restore;
                minimumBeforeHide = state.MiniMode ? new Size(360, 128) : new Size(720, 620); MinimumSize = Size.Empty;
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                Bounds = fxFrom; Opacity = 1; morphVeil = 1; windowFxTime = 0; windowFx = WindowFx.RestoreTray;
                Show(); listReveal.Snap(.35); listReveal.Target = 1;
            }
            else if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        void HideAnimated()
        {
            BeginHideToTray();
        }

        void BuildTrayMenu()
        {
            trayMenu.Items.Clear();
            if (views.Count == 0) { var none = new ToolStripMenuItem("（还没有账号）") { Enabled = false }; trayMenu.Items.Add(none); }
            foreach (var v in views)
            {
                string id = v.Account.Id; var st = StatusOf(id);
                string mark = st == InstanceStatus.Running ? (id == selectedId ? "● " : "◉ ") : st == InstanceStatus.Starting ? "◌ " : st == InstanceStatus.Crashed ? "! " : "○ ";
                string suffix = st == InstanceStatus.Running ? (id == selectedId ? Loc.T("当前已打开", "Open · current") : Loc.T("后台在线 · 唤回", "Online · recall")) : st == InstanceStatus.Starting ? Loc.T("正在启动…", "Starting…") : st == InstanceStatus.Crashed ? Loc.T("启动异常 · 重试", "Launch issue · retry") : Loc.T("未启动 · 打开", "Asleep · open");
                var item = new ToolStripMenuItem(mark + v.Account.DisplayName + (v.Account.Pinned ? " ★" : "") + "   " + suffix);
                if (st == InstanceStatus.Running && id == selectedId) item.Font = new Font(fStatus, FontStyle.Bold);
                item.Click += delegate { var ign = ActivateAsync(id); };
                trayMenu.Items.Add(item);
            }
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("显示多开框", null, delegate { RestoreFromTray(); });
            trayMenu.Items.Add("平铺在线的官方窗口", null, delegate { TileWindows(); });
            trayMenu.Items.Add("最小化全部官方窗口", null, delegate { MinimizeAllWindows(); });
            trayMenu.Items.Add("诊断与状态…", null, delegate { RestoreFromTray(); var ign = ShowDiagnosticsAsync(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出全部账号…", null, delegate { ExitAllFromTray(); });
            Loc.Menu(trayMenu);
        }

        void ExitAllFromTray()
        {
            if (ClosePolicy.RequiresStopAllConfirmation(WarmCount, true) && !ConfirmStopAll()) return;
            exitStopsInstances = true;
            if (Visible && windowFx != WindowFx.Exit) BeginExitAnimation(true);
            else FinalizeExit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && !allowNativeClose && !finalCleanupDone && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.TaskManagerClosing)
            {
                e.Cancel = true;
                if (windowFx == WindowFx.Exit || windowFx == WindowFx.HideToTray || closeSheetOpen) return;
                if (WarmCount > 0)
                {
                    OpenCloseSheet();
                }
                else BeginExitAnimation(false);
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { frame.Dispose(); tray.Dispose(); manager.Dispose(); } catch { }
                if (logo != null) logo.Dispose();
                foreach (var f in new[] { fTitle, fSubtitle, fName, fStatus, fSmall, fTiny, fNum, fButton, fPill, fEmptyTitle, fEmptySub, fSheetTitle, fSheetSub }) { try { f.Dispose(); } catch { } }
            }
            base.Dispose(disposing);
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (Visible && WindowState == FormWindowState.Normal && !state.MiniMode && windowFx == WindowFx.None && !closeSheetOpen)
            {
                state.LauncherLeft = Left; state.LauncherTop = Top;
            }
        }
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            if (Visible && WindowState == FormWindowState.Normal && !state.MiniMode && windowFx == WindowFx.None && !closeSheetOpen)
            {
                state.LauncherLeft = Left; state.LauncherTop = Top; state.LauncherWidth = ClientSize.Width; state.LauncherHeight = ClientSize.Height;
                SaveState();
            }
        }

    }
}
