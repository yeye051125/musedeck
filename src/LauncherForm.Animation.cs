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
        void OnFrame(object sender, EventArgs e)
        {
            if (exiting) return;
            double now = clock.Elapsed.TotalSeconds;
            double dt = now - lastFrame;
            lastFrame = now;
            if (dt <= 0 || dt > 0.2) dt = 0.016;
            hoverAdd.Step(dt); hoverMode.Step(dt); scroll.Step(dt); addPress.Step(dt); modePress.Step(dt);
            searchAnim.Step(dt); noticeAlpha.Step(dt); selectionBar.Step(dt); listReveal.Step(dt);
            onlineMix.Step(dt); onlinePulse.Step(dt); titleGlow.Step(dt); modePulse.Step(dt);
            overlayAnim.Step(dt); sheetTrayHover.Step(dt); sheetExitHover.Step(dt); sheetCancelHover.Step(dt);
            sheetTrayPress.Step(dt); sheetExitPress.Step(dt); sheetCancelPress.Step(dt);
            bool anyStarting = false;
            foreach (var v in views)
            {
                v.Hover.Step(dt); v.Selected.Step(dt); v.Press.Step(dt); v.PinScale.Step(dt); v.IconScale.Step(dt); v.Pulse.Step(dt); v.RunMix.Step(dt);
                var nowStatus = StatusOf(v.Account.Id);
                if (nowStatus != v.LastStatus)
                {
                    v.LastStatus = nowStatus; v.RunMix.Target = nowStatus == InstanceStatus.Running ? 1 : 0;
                    if (nowStatus == InstanceStatus.Running)
                    {
                        v.Pulse.Snap(0); v.Pulse.Target = 1; v.IconScale.Snap(1.18); v.IconScale.Target = 1;
                    }
                }
                if (nowStatus == InstanceStatus.Starting) anyStarting = true;
            }
            int warmNow = WarmCount;
            if (lastWarmCount >= 0 && warmNow != lastWarmCount)
            {
                onlineMix.Target = warmNow > 0 ? 1 : 0; onlinePulse.Snap(1); onlinePulse.Target = 0;
            }
            lastWarmCount = warmNow;
            if (!string.IsNullOrEmpty(notice) && DateTime.UtcNow >= noticeUntil && noticeAlpha.Target != 0) noticeAlpha.Target = 0;
            if (noticeAlpha.Value < 0.02 && noticeAlpha.Target == 0 && !string.IsNullOrEmpty(notice)) notice = "";
            if (!StepWindowFx(dt)) return;
            if (closeSheetOpen && !string.IsNullOrEmpty(pendingCloseAction) && overlayAnim.Value < 0.025)
            {
                string action = pendingCloseAction; pendingCloseAction = null; closeSheetOpen = false; overlayAnim.Snap(0);
                foreach (var v in views) v.Hover.Target = 0;
                if (action == "tray") BeginHideToTray();
                else if (action == "exit") BeginExitAnimation(true);
            }
            if (Visible && !state.MiniMode && !closeSheetOpen)
            {
                bool showSearch = searchAnim.Target > 0.5 || searchAnim.Value > 0.12;
                if (searchBox.Visible != showSearch) searchBox.Visible = showSearch;
                if (showSearch)
                {
                    int sy = TitleHeight + 111;
                    var wanted = new Rectangle(86, sy, Math.Max(100, ClientSize.Width - 174), 24);
                    if (searchBox.Bounds != wanted) searchBox.Bounds = wanted;
                }
            }
            else if (searchBox.Visible) searchBox.Visible = false;
            if (anyStarting) spinner += dt * 4.2;
            if (updateChecking) updateSpinner += dt * 4.6;
            frameNo++;
            if (frameNo % 8 == 0)
            {
                if (manager.Poll()) OnManagerChanged();
                foreach (string id in pendingBring.ToList())
                {
                    var st = StatusOf(id);
                    if (st == InstanceStatus.Running)
                    {
                        pendingBring.Remove(id);
                        if (id == selectedId)
                        {
                            if (state.AutoMinimizeOthers) foreach (var o in views) if (o.Account.Id != id && StatusOf(o.Account.Id) == InstanceStatus.Running) manager.MinimizeWindow(o.Account.Id);
                            manager.BringToFront(id);
                            var v = ViewOf(id); if (v != null) ShowNotice(v.Account.DisplayName + " 已打开，之后点击卡片可随时唤回");
                        }
                    }
                    else if (st == InstanceStatus.Crashed || st == InstanceStatus.Stopped) pendingBring.Remove(id);
                }
                TryAutoRetryCrashed();
            }
            if (frameNo % 24 == 0)
            {
                SyncForegroundSelection();
                TryHibernateIdle();
                CapturePlacements();
            }
            if (placementDirty && (DateTime.UtcNow - lastPlacementSave).TotalMilliseconds > 1200)
            {
                SaveState(); placementDirty = false; lastPlacementSave = DateTime.UtcNow;
            }
            if (frameNo % 78 == 0) RefreshMemory();
            if ((Visible || windowFx != WindowFx.None) && WindowState != FormWindowState.Minimized) Invalidate();
        }

        Rectangle MiniBoundsFrom(Rectangle around)
        {
            int mw = 474, mh = 152;
            Rectangle r = new Rectangle(around.X + (around.Width - mw) / 2, around.Y + (around.Height - mh) / 2, mw, mh);
            Screen sc = Screen.FromRectangle(r); Rectangle work = sc.WorkingArea;
            r.X = Math.Max(work.Left, Math.Min(work.Right - r.Width, r.X)); r.Y = Math.Max(work.Top, Math.Min(work.Bottom - r.Height, r.Y));
            return r;
        }
        Rectangle TrayBoundsFrom(Rectangle around)
        {
            Rectangle work = Screen.FromRectangle(around).WorkingArea;
            int tw = 68, th = 36;
            return new Rectangle(work.Right - tw - 28, work.Bottom - th - 10, tw, th);
        }
        static Rectangle LerpRect(Rectangle a, Rectangle b, double t)
        {
            return new Rectangle(
                (int)Math.Round(a.X + (b.X - a.X) * t), (int)Math.Round(a.Y + (b.Y - a.Y) * t),
                (int)Math.Round(a.Width + (b.Width - a.Width) * t), (int)Math.Round(a.Height + (b.Height - a.Height) * t));
        }

        void BeginHideToTray()
        {
            if (windowFx == WindowFx.HideToTray) return;
            Rectangle from = Bounds; hiddenBounds = from;
            minimumBeforeHide = MinimumSize; MinimumSize = Size.Empty;
            fxFrom = from; fxTo = (WindowState == FormWindowState.Normal) ? TrayBoundsFrom(from) : from;
            windowFxTime = 0; windowFx = WindowFx.HideToTray; Opacity = 1; morphVeil = 0;
            AppPaths.Log("INFO", "最小化到托盘，在线=" + WarmCount);
        }

        void BeginExitAnimation(bool stopInstances)
        {
            if (finalCleanupDone || windowFx == WindowFx.Exit) return;
            exitStopsInstances = stopInstances;
            Rectangle from = Bounds; Rectangle to = from;
            if (WindowState == FormWindowState.Normal)
            {
                int dx = Math.Max(12, (int)(from.Width * .028)), dy = Math.Max(10, (int)(from.Height * .028));
                to = new Rectangle(from.X + dx, from.Y + dy, from.Width - dx * 2, from.Height - dy * 2);
            }
            fxFrom = from; fxTo = to; windowFxTime = 0; windowFx = WindowFx.Exit;
            AppPaths.Log("INFO", "关闭过渡开始");
        }

        void FinalizeExit()
        {
            if (finalCleanupDone) return;
            finalCleanupDone = true; exiting = true; allowNativeClose = true;
            UnregisterHotkeys(); frame.Stop(); pendingBring.Clear();
            // The window has already faded and shrunk; remove it from view before
            // synchronously stopping process trees so the final frame never hangs.
            Hide(); tray.Visible = false;
            // Only an explicitly confirmed "exit all accounts" stops the
            // managed Muse instances. A plain launcher exit leaves them
            // running; they are re-adopted on next launch via the run record.
            if (exitStopsInstances)
            {
                manager.StopAll();
                AppPaths.Log("INFO", "多开框退出全部账号并关闭");
            }
            else AppPaths.Log("INFO", "多开框退出，未停止官方实例");
            Close();
        }

        bool StepWindowFx(double dt)
        {
            if (windowFx == WindowFx.None) return true;
            windowFxTime += dt;
            if (windowFx == WindowFx.Startup)
            {
                double t = Fx.Clamp01(windowFxTime / .28), e = Fx.EaseOutCubic(t);
                Opacity = e;
                if (WindowState == FormWindowState.Normal) Location = new Point(fxStartLocation.X, fxStartLocation.Y + (int)Math.Round((1 - e) * 9));
                if (t >= 1) { windowFx = WindowFx.None; Opacity = 1; Location = fxStartLocation; }
            }
            else if (windowFx == WindowFx.HideToTray)
            {
                double t = Fx.Clamp01(windowFxTime / .26), e = Fx.EaseInCubic(t);
                Opacity = 1; morphVeil = e;
                if (fxFrom != fxTo) Bounds = LerpRect(fxFrom, fxTo, e);
                if (t >= 1)
                {
                    windowFx = WindowFx.None; Hide(); Bounds = hiddenBounds; MinimumSize = minimumBeforeHide; Opacity = 1; morphVeil = 0;
                    if (!trayHintShown)
                    {
                        trayHintShown = true;
                        try { tray.ShowBalloonTip(2200, "MuseDeck", "多开框已收起，官方账号和窗口继续在线。双击托盘图标即可恢复。", ToolTipIcon.Info); } catch { }
                    }
                }
            }
            else if (windowFx == WindowFx.RestoreTray)
            {
                double t = Fx.Clamp01(windowFxTime / .31), e = Fx.EaseOutQuint(t);
                Opacity = 1; morphVeil = Math.Pow(1 - t, 1.6);
                if (fxFrom != fxTo) Bounds = LerpRect(fxFrom, fxTo, e);
                if (t >= 1) { windowFx = WindowFx.None; Bounds = fxTo; MinimumSize = minimumBeforeHide; Opacity = 1; morphVeil = 0; }
            }
            else if (windowFx == WindowFx.Exit)
            {
                double t = Fx.Clamp01(windowFxTime / .24), e = Fx.EaseInCubic(t);
                Opacity = 1; morphVeil = Fx.Smooth(t);
                if (fxFrom != fxTo) Bounds = LerpRect(fxFrom, fxTo, e);
                if (t >= 1) { windowFx = WindowFx.None; FinalizeExit(); return false; }
            }
            else if (windowFx == WindowFx.MiniCollapse || windowFx == WindowFx.MiniExpand)
            {
                bool collapse = windowFx == WindowFx.MiniCollapse;
                double t = Fx.Clamp01(windowFxTime / (collapse ? .32 : .36));
                double e = collapse ? Fx.EaseInOutCubic(t) : Fx.EaseOutQuint(t);
                Bounds = LerpRect(fxFrom, fxTo, e);
                Opacity = 1;
                morphVeil = Math.Pow(1 - Fx.EaseOutCubic(t), 1.55);
                if (t >= 1)
                {
                    Bounds = fxTo; Opacity = 1; morphVeil = 0;
                    windowFx = WindowFx.None;
                    if (collapse) { MinimumSize = new Size(360, 128); SaveState(); ShowNotice("已收起为迷你悬浮条 · 点右上角展开"); }
                    else
                    {
                        MinimumSize = new Size(720, 620); SaveState(); selectionBarInit = false;
                        if (openSheetAfterExpand) { openSheetAfterExpand = false; OpenCloseSheet(); }
                        else ShowNotice("已展开完整多开框");
                    }
                }
            }
            return true;
        }

    }
}
