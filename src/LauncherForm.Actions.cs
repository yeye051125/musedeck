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
        async void HandleTitleAction(string id)
        {
            if (id == "close") { Close(); return; }
            if (id == "min") { WindowState = FormWindowState.Minimized; return; }
            if (id == "max") { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; Invalidate(); return; }
            if (id == "search")
            {
                bool open = searchAnim.Target < .5;
                if (!open) { if (searchBox.Focused) SelectOnly(selectedId); Focus(); searchBox.Visible = false; }
                searchAnim.Target = open ? 1 : 0;
                if (!open) { searchQuery = ""; RestoreSearchPlaceholder(); selectionBarInit = false; }
                else BeginInvoke((Action)delegate
                {
                    searchPlaceholder = false; searchBox.Text = ""; searchBox.ForeColor = TextMain;
                    searchBox.Visible = true; searchBox.Bounds = new Rectangle(86, TitleHeight + 111, Math.Max(100, ClientSize.Width - 174), 24); searchBox.Focus();
                });
                Invalidate(); return;
            }
            if (id == "topmost") { state.AlwaysOnTop = !state.AlwaysOnTop; TopMost = state.AlwaysOnTop; SaveState(); ShowNotice(state.AlwaysOnTop ? "多开框已置顶，不会挡住官方窗口内部操作" : "已取消多开框置顶"); return; }
            if (id == "mini") { ToggleMini(); return; }
            if (id == "layout") { TileWindows(); return; }
            if (id == "lang") { ToggleLanguage(); return; }
            if (id == "update") { var ign = CheckForUpdatesAsync(true); return; }
            if (id == "more") { ShowToolsMenu(); return; }
            await Task.FromResult(0);
        }

        void RestoreSearchPlaceholder()
        {
            searchPlaceholder = true; searchQuery = "";
            searchBox.ForeColor = Color.FromArgb(153, 168, 190); searchBox.Text = Loc.T("搜索名称或标签…", "Search name or tag…"); selectionBarInit = false;
        }

        void ToggleLanguage()
        {
            state.Language = Loc.English ? "zh" : "en";
            Loc.SetLanguage(state.Language);
            Text = Loc.T("MuseDeck · Muse 多开框", "MuseDeck");
            tray.Text = "MuseDeck";
            if (searchPlaceholder) RestoreSearchPlaceholder();
            notice = ""; noticeAlpha.Snap(0); SaveState();
            ShowNotice(Loc.T("界面已切换为中文", "Interface language: English"));
            Invalidate();
        }

        void ToggleMini()
        {
            if (windowFx == WindowFx.MiniCollapse || windowFx == WindowFx.MiniExpand)
            {
                morphVeil = Math.Max(morphVeil, .82);
                // Reverse from the current on-screen bounds and velocity; never jump to the other endpoint first.
                if (windowFx == WindowFx.MiniCollapse)
                {
                    state.MiniMode = false; fxFrom = Bounds; fxTo = normalBounds; windowFx = WindowFx.MiniExpand; windowFxTime = 0;
                }
                else
                {
                    state.MiniMode = true; fxFrom = Bounds; fxTo = MiniBoundsFrom(normalBounds); windowFx = WindowFx.MiniCollapse; windowFxTime = 0;
                }
                Invalidate(); return;
            }
            if (!state.MiniMode)
            {
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                normalBounds = Bounds;
                state.LauncherLeft = Left; state.LauncherTop = Top; state.LauncherWidth = ClientSize.Width; state.LauncherHeight = ClientSize.Height;
                state.MiniMode = true; searchAnim.Target = 0; searchBox.Visible = false;
                MinimumSize = Size.Empty; fxFrom = Bounds; fxTo = MiniBoundsFrom(Bounds); windowFxTime = 0; windowFx = WindowFx.MiniCollapse; morphVeil = 1;
            }
            else
            {
                state.MiniMode = false; MinimumSize = Size.Empty;
                fxFrom = Bounds;
                fxTo = normalBounds.Width >= 720 && normalBounds.Height >= 620 ? normalBounds : new Rectangle(Bounds.X + Bounds.Width / 2 - 430, Bounds.Y + Bounds.Height / 2 - 382, 860, 764);
                if (!Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(fxTo))) fxTo = new Rectangle(120, 80, 860, 764);
                windowFxTime = 0; windowFx = WindowFx.MiniExpand; morphVeil = 1;
            }
            selectionBarInit = false; Invalidate();
        }

        List<AccountView> WarmViews() { return views.Where(v => StatusOf(v.Account.Id) == InstanceStatus.Running).ToList(); }
        void TileWindows()
        {
            var warm = WarmViews();
            if (warm.Count == 0) { ShowNotice("当前没有可整理的在线官方窗口"); return; }
            Screen targetScreen = Screen.FromHandle(manager.WindowOf(warm[0].Account.Id) != IntPtr.Zero ? manager.WindowOf(warm[0].Account.Id) : Handle);
            Rectangle work = targetScreen.WorkingArea;
            int cols = (int)Math.Ceiling(Math.Sqrt(warm.Count)), rows = (int)Math.Ceiling(warm.Count / (double)cols);
            int gap = 8;
            int cw = (work.Width - gap * (cols + 1)) / cols, ch = (work.Height - gap * (rows + 1)) / rows;
            for (int i = 0; i < warm.Count; i++)
            {
                int col = i % cols, row = i / cols;
                manager.MoveWindowTo(warm[i].Account.Id, work.Left + gap + col * (cw + gap), work.Top + gap + row * (ch + gap), cw, ch, false);
                warm[i].Account.Window = new WindowPlacement { Left = work.Left + gap + col * (cw + gap), Top = work.Top + gap + row * (ch + gap), Width = cw, Height = ch };
            }
            placementDirty = true; ShowNotice("已平铺 " + warm.Count + " 个独立官方窗口，位置会分别记住");
        }
        void CascadeWindows()
        {
            var warm = WarmViews(); if (warm.Count == 0) { ShowNotice("当前没有可整理的在线官方窗口"); return; }
            Rectangle work = Screen.FromHandle(manager.WindowOf(warm[0].Account.Id) != IntPtr.Zero ? manager.WindowOf(warm[0].Account.Id) : Handle).WorkingArea;
            int cw = Math.Min(1248, work.Width - 100), ch = Math.Min(880, work.Height - 100); int ox = work.Left + Math.Max(20, (work.Width - cw) / 2), oy = work.Top + Math.Max(20, (work.Height - ch) / 2);
            for (int i = 0; i < warm.Count; i++)
            {
                int x = Math.Min(work.Right - cw, ox + i * 34), y = Math.Min(work.Bottom - ch, oy + i * 30);
                manager.MoveWindowTo(warm[i].Account.Id, x, y, cw, ch, false);
                warm[i].Account.Window = new WindowPlacement { Left = x, Top = y, Width = cw, Height = ch };
            }
            placementDirty = true; ShowNotice("已层叠 " + warm.Count + " 个官方窗口");
        }
        void MinimizeAllWindows()
        {
            int n = 0; foreach (var v in WarmViews()) if (manager.MinimizeWindow(v.Account.Id)) n++;
            ShowNotice(n > 0 ? "已最小化 " + n + " 个官方窗口，点账号即可逐个唤回" : "当前没有可最小化的官方窗口");
        }
        void CenterSelectedWindow()
        {
            string id = selectedId; if (string.IsNullOrEmpty(id) || StatusOf(id) != InstanceStatus.Running) { ShowNotice("先打开一个在线账号再居中它"); return; }
            var v = ViewOf(id); IntPtr h = manager.WindowOf(id); Screen sc = Screen.FromHandle(h != IntPtr.Zero ? h : Handle); var r = sc.WorkingArea;
            int ww = Math.Min(v.Account.Window != null && v.Account.Window.Width >= 400 ? v.Account.Window.Width : 1248, r.Width - 40), hh = Math.Min(v.Account.Window != null && v.Account.Window.Height >= 300 ? v.Account.Window.Height : 880, r.Height - 40);
            int x = r.Left + (r.Width - ww) / 2, y = r.Top + (r.Height - hh) / 2;
            manager.MoveWindowTo(id, x, y, ww, hh, false); v.Account.Window = new WindowPlacement { Left = x, Top = y, Width = ww, Height = hh }; placementDirty = true; ShowNotice("已将 " + v.Account.DisplayName + " 的官方窗口居中");
        }

        bool IsUpdateSuppressed(string version)
        {
            return UpdatePolicy.IsSuppressed(version, state.SkippedUpdateVersion, state.SnoozeUpdateVersion, state.UpdateSnoozeUntilUtc, DateTime.UtcNow);
        }

        async Task AutoCheckUpdatesAsync()
        {
            await Task.Delay(3200);
            if (exiting) return;
            if (state.LastUpdateCheckUtc.HasValue && DateTime.UtcNow - state.LastUpdateCheckUtc.Value < TimeSpan.FromHours(12)) return;
            await CheckForUpdatesAsync(false);
        }

        async Task CheckForUpdatesAsync(bool manual)
        {
            if (updateChecking)
            {
                if (manual) ShowNotice(Loc.T("正在检查更新，请稍候…", "Checking for updates, please wait…"));
                return;
            }
            updateChecking = true; updateSpinner = 0; Invalidate();
            if (manual) ShowNotice(Loc.T("正在检查更新…", "Checking for updates…"));
            UpdateCheckResult result;
            try { result = await Task.Run(delegate { return UpdateService.CheckLatest(); }); }
            catch (Exception ex) { result = new UpdateCheckResult { Error = ex.Message }; }
            updateChecking = false;
            if (result.Success) { state.LastUpdateCheckUtc = DateTime.UtcNow; SaveState(); }
            if (exiting) return;
            if (!result.Success)
            {
                Invalidate();
                if (manual)
                {
                    string msg = Loc.T("暂时无法连接 GitHub Releases。\n\n", "Could not reach GitHub Releases.\n\n") + result.Error
                        + Loc.T("\n\n你可以手动打开：\n", "\n\nYou can open the releases page manually:\n") + AppInfo.ReleasesPage;
                    using (var d = new InfoDialog(Loc.T("检查更新失败", "Update check failed"), msg, 620, 300)) d.ShowDialog(this);
                }
                return;
            }
            if (!result.Available)
            {
                availableUpdateVersion = null; availableRelease = null; Invalidate();
                if (manual)
                {
                    string msg = Loc.T("当前版本 v" + AppInfo.Version + " 已经是最新正式版。\n\n检查来源：GitHub Releases\n", "You are running the latest stable version, v" + AppInfo.Version + ".\n\nSource: GitHub Releases\n") + AppInfo.ReleasesPage;
                    using (var d = new InfoDialog(Loc.T("已是最新版", "You're up to date"), msg, 600, 280)) d.ShowDialog(this);
                }
                return;
            }
            availableUpdateVersion = result.Release.Version; availableRelease = result.Release; Invalidate();
            bool suppressed = IsUpdateSuppressed(result.Release.Version);
            if (!manual)
            {
                if (suppressed || autoUpdatePrompted) return;
                if (!Visible || WindowState == FormWindowState.Minimized || closeSheetOpen) return;
                autoUpdatePrompted = true;
            }
            UpdateChoice choice = UpdateChoice.None;
            using (var d = new UpdateDialog(result.Release)) { d.ShowDialog(this); choice = d.Choice; }
            if (choice == UpdateChoice.OpenGitHub)
            {
                state.SnoozeUpdateVersion = result.Release.Version; state.UpdateSnoozeUntilUtc = UpdatePolicy.SnoozeUntil(DateTime.UtcNow); SaveState();
                try
                {
                    Process.Start(new ProcessStartInfo(result.Release.HtmlUrl) { UseShellExecute = true });
                    ShowNotice(Loc.T("已在浏览器打开 GitHub Release 页面，下载最新安装包即可更新", "Opened the GitHub release in your browser. Download the latest package to update."));
                }
                catch (Exception ex) { ShowNotice(Loc.T("无法打开浏览器：", "Could not open the browser: ") + ex.Message); }
            }
            else if (choice == UpdateChoice.Later)
            {
                state.SnoozeUpdateVersion = result.Release.Version; state.UpdateSnoozeUntilUtc = UpdatePolicy.SnoozeUntil(DateTime.UtcNow); SaveState();
                ShowNotice(Loc.T("已选择稍后提醒：24 小时内不再自动提示 v" + result.Release.Version, "Remind me later: v" + result.Release.Version + " will not be auto-prompted for 24 hours."));
            }
            else if (choice == UpdateChoice.Skip)
            {
                state.SkippedUpdateVersion = result.Release.Version; state.SnoozeUpdateVersion = ""; state.UpdateSnoozeUntilUtc = null; SaveState();
                ShowNotice(Loc.T("已跳过 v" + result.Release.Version + "，这个版本不会再自动提示", "Skipped v" + result.Release.Version + ". This version will not be auto-prompted again."));
            }
            Invalidate();
        }

    }
}
