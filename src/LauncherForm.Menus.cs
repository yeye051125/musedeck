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
        void ShowToolsMenu()
        {
            var m = DarkMenu();
            string updateLabel = !string.IsNullOrEmpty(availableUpdateVersion) && !IsUpdateSuppressed(availableUpdateVersion)
                ? Loc.T("检查更新（发现 v" + availableUpdateVersion + "）…", "Check for updates (v" + availableUpdateVersion + " available)…")
                : Loc.T("检查更新…", "Check for updates…");
            m.Items.Add(updateLabel, null, delegate { var ign = CheckForUpdatesAsync(true); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("诊断与状态…", null, delegate { var ign = ShowDiagnosticsAsync(); });
            m.Items.Add("检查官方版本兼容性", null, delegate { var ign = ShowCompatibilityAsync(); });
            m.Items.Add(new ToolStripSeparator());
            var layout = new ToolStripMenuItem("官方窗口布局");
            layout.DropDownItems.Add("平铺在线的官方窗口", null, delegate { TileWindows(); });
            layout.DropDownItems.Add("层叠排列", null, delegate { CascadeWindows(); });
            layout.DropDownItems.Add("居中当前账号窗口", null, delegate { CenterSelectedWindow(); });
            layout.DropDownItems.Add("最小化全部官方窗口", null, delegate { MinimizeAllWindows(); });
            m.Items.Add(layout);
            var idle = new ToolStripMenuItem("后台闲置自动休眠");
            int[] mins = { 0, 15, 30, 60 };
            string[] labels = { "关闭（默认）", "15 分钟", "30 分钟", "60 分钟" };
            for (int i = 0; i < mins.Length; i++) { int val = mins[i]; var it = new ToolStripMenuItem((state.IdleMinutes == val ? "✓  " : "     ") + labels[i]); it.Click += delegate { state.IdleMinutes = val; SaveState(); ShowNotice(val == 0 ? "已关闭后台闲置自动休眠" : "后台账号闲置 " + val + " 分钟且未固定时自动休眠"); }; idle.DropDownItems.Add(it); }
            m.Items.Add(idle);
            var retry = new ToolStripMenuItem((state.AutoRetry ? "✓  " : "     ") + "启动早期异常自动重试一次"); retry.Click += delegate { state.AutoRetry = !state.AutoRetry; SaveState(); ShowNotice(state.AutoRetry ? "已开启启动早期异常自动重试一次" : "已关闭自动重试"); }; m.Items.Add(retry);
            var multi = new ToolStripMenuItem((state.AutoMinimizeOthers ? "✓  " : "     ") + "切换账号时最小化其他官方窗口"); multi.Click += delegate { state.AutoMinimizeOthers = !state.AutoMinimizeOthers; SaveState(); ShowNotice(state.AutoMinimizeOthers ? "切换账号时会最小化其他在线官方窗口" : "切换账号时保留其他官方窗口原状"); }; m.Items.Add(multi);
            var hot = new ToolStripMenuItem((state.HotkeysEnabled ? "✓  " : "     ") + "全局快捷键 Ctrl+Alt+1…9 / M"); hot.Click += delegate { state.HotkeysEnabled = !state.HotkeysEnabled; if (state.HotkeysEnabled) { hotkeysRegistered = false; RegisterHotkeys(); } else UnregisterHotkeys(); SaveState(); ShowNotice(state.HotkeysEnabled ? "已开启全局快捷键" : "已关闭全局快捷键"); }; m.Items.Add(hot);
            var lang = new ToolStripMenuItem("Language / 语言");
            var zh = new ToolStripMenuItem((state.Language == "zh" ? "✓  " : "     ") + "中文"); zh.Click += delegate { if (state.Language != "zh") ToggleLanguage(); };
            var en = new ToolStripMenuItem((state.Language == "en" ? "✓  " : "     ") + "English"); en.Click += delegate { if (state.Language != "en") ToggleLanguage(); };
            lang.DropDownItems.Add(zh); lang.DropDownItems.Add(en); m.Items.Add(lang);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("打开多开框日志目录", null, delegate { OpenFolder(AppPaths.LogDir); });
            m.Items.Add("打开工作台数据目录", null, delegate { OpenFolder(AppPaths.LocalRoot); });
            Loc.Menu(m);
            m.Show(Cursor.Position);
        }
        void OpenFolder(string path) { try { Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true }); } catch { } }

        async Task ShowCompatibilityAsync()
        {
            string text = await Task.Run(delegate { bool c; string r = Maintenance.OfficialVersionCheck(out c); return r + "\n" + (c ? "OK" : "WARN"); });
            bool compatible = text.EndsWith("OK"); text = text.Substring(0, text.Length - (compatible ? 3 : 5));
            using (var d = new InfoDialog("官方更新兼容检查", text, 560, 270)) d.ShowDialog(this);
        }

        async Task ShowDiagnosticsAsync()
        {
            string report = BuildDiagnosticReport();
            string official = await Task.Run(delegate { bool c; string r = Maintenance.OfficialVersionCheck(out c); return r; });
            report += "\r\n\r\n" + official;
            using (var d = new DiagnosticsDialog(report)) d.ShowDialog(this);
        }

        string BuildDiagnosticReport()
        {
            if (Loc.English) return BuildEnglishDiagnosticReport();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("MuseDeck 诊断报告  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("程序版本：MuseDeck " + AppInfo.Version + " · Muse 多开框（官方窗口直启，无内嵌）");
            sb.AppendLine("多开运行副本：" + Maintenance.RuntimeVersion());
            sb.AppendLine("热账号上限：" + state.MaxWarm + "   在线：" + WarmCount + "   估算内存：" + (memoryMb >= 0 ? memoryMb + " MB" : "休眠"));
            sb.AppendLine("自动重试：" + (state.AutoRetry ? "开" : "关") + "   后台休眠：" + (state.IdleMinutes > 0 ? state.IdleMinutes + " 分钟" : "关") + "   全局快捷键：" + (state.HotkeysEnabled ? (hotkeysRegistered ? "已注册" : "部分未注册") : "关"));
            sb.AppendLine();
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i]; var st = StatusOf(v.Account.Id); string id = v.Account.Id;
                sb.AppendLine("【账号 " + (i + 1) + "】" + v.Account.DisplayName + (string.IsNullOrEmpty(v.Account.Tag) ? "" : "  [" + v.Account.Tag + "]") + (v.Account.Pinned ? "  ★固定" : ""));
                sb.AppendLine("  状态：" + StatusTextPlain(st) + "    PID：" + (manager.PidOf(id) > 0 ? manager.PidOf(id).ToString() : "-"));
                if (st == InstanceStatus.Running) sb.AppendLine("  本次运行：" + manager.UptimeSeconds(id) + " 秒    HWND：" + manager.WindowOf(id));
                if (st == InstanceStatus.Crashed) sb.AppendLine("  上次运行：" + manager.LastRunSeconds(id) + " 秒    退出码：" + (manager.LastExitCodeOf(id).HasValue ? manager.LastExitCodeOf(id).Value.ToString() : "未知") + "\r\n  错误：" + (manager.ErrorOf(id) ?? "未知"));
                sb.AppendLine("  标签：" + (string.IsNullOrEmpty(v.Account.Tag) ? "无" : v.Account.Tag) + "    备份：" + Maintenance.ListBackups(id).Count + " 份");
                if (v.Account.Window != null) sb.AppendLine("  官方窗口记忆：" + v.Account.Window.Left + "," + v.Account.Window.Top + "  " + v.Account.Window.Width + "×" + v.Account.Window.Height + (v.Account.Window.Maximized ? "  最大化" : ""));
                sb.AppendLine("  数据：" + AppPaths.ProfileDir(id));
            }
            sb.AppendLine();
            sb.AppendLine("日志：" + AppPaths.LogFile);
            return sb.ToString();
        }
        string BuildEnglishDiagnosticReport()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("MuseDeck diagnostic report  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Version: MuseDeck " + AppInfo.Version + " (native official windows, no embedding)");
            sb.AppendLine("Runtime: " + Maintenance.RuntimeVersion());
            sb.AppendLine("Warm limit: " + state.MaxWarm + "   Online: " + WarmCount + "   Estimated memory: " + (memoryMb >= 0 ? memoryMb + " MB" : "asleep"));
            sb.AppendLine("Auto-retry: " + (state.AutoRetry ? "on" : "off") + "   Idle sleep: " + (state.IdleMinutes > 0 ? state.IdleMinutes + " min" : "off") + "   Hotkeys: " + (state.HotkeysEnabled ? (hotkeysRegistered ? "registered" : "partially registered") : "off") + "   Language: " + state.Language);
            sb.AppendLine();
            for (int i = 0; i < views.Count; i++)
            {
                var v = views[i]; var st = StatusOf(v.Account.Id); string id = v.Account.Id;
                sb.AppendLine("[Account " + (i + 1) + "] " + v.Account.DisplayName + (string.IsNullOrEmpty(v.Account.Tag) ? "" : "  [" + v.Account.Tag + "]") + (v.Account.Pinned ? "  * pinned" : ""));
                sb.AppendLine("  State: " + (st == InstanceStatus.Running ? "official window open" : st == InstanceStatus.Starting ? "starting" : st == InstanceStatus.Crashed ? "launch issue" : "saved, asleep") + "   PID: " + (manager.PidOf(id) > 0 ? manager.PidOf(id).ToString() : "-"));
                if (st == InstanceStatus.Running) sb.AppendLine("  Uptime: " + manager.UptimeSeconds(id) + " s   HWND: " + manager.WindowOf(id));
                if (st == InstanceStatus.Crashed) sb.AppendLine("  Last run: " + manager.LastRunSeconds(id) + " s   Exit code: " + (manager.LastExitCodeOf(id).HasValue ? manager.LastExitCodeOf(id).Value.ToString() : "unknown") + "\r\n  Error: " + (manager.ErrorOf(id) ?? "unknown"));
                sb.AppendLine("  Tag: " + (string.IsNullOrEmpty(v.Account.Tag) ? "none" : v.Account.Tag) + "   Backups: " + Maintenance.ListBackups(id).Count);
                if (v.Account.Window != null) sb.AppendLine("  Remembered official window: " + v.Account.Window.Left + "," + v.Account.Window.Top + "  " + v.Account.Window.Width + "x" + v.Account.Window.Height + (v.Account.Window.Maximized ? "  maximized" : ""));
                sb.AppendLine("  Profile: " + AppPaths.ProfileDir(id));
            }
            sb.AppendLine();
            sb.AppendLine("Log: " + AppPaths.LogFile);
            return sb.ToString();
        }
        string StatusTextPlain(InstanceStatus st) { return st == InstanceStatus.Running ? "官方窗口已打开" : st == InstanceStatus.Starting ? "正在冷启动" : st == InstanceStatus.Crashed ? "启动异常" : "已保存未启动"; }

        async Task BackupAccountAsync(AccountView v)
        {
            string id = v.Account.Id;
            if (StatusOf(id) == InstanceStatus.Running || StatusOf(id) == InstanceStatus.Starting)
            {
                if (MessageBox.Show(this, Loc.Auto("为了一致性，备份前需要先停止「" + v.Account.DisplayName + "」的官方实例。\n\n继续会停止该账号，备份完成后保持停止，点击卡片可重新启动。"), Loc.T("备份账号配置", "Back up account profile"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                pendingBring.Remove(id); manager.Stop(id);
            }
            ShowNotice("正在后台备份 " + v.Account.DisplayName + " 的独立配置…");
            try { string zip = await Task.Run(delegate { return Maintenance.CreateBackup(id); }); var backups = Maintenance.ListBackups(id); ShowNotice("备份完成：" + v.Account.DisplayName + " · 已保留 " + backups.Count + " 份（最新 " + Path.GetFileName(zip) + "）"); }
            catch (Exception ex) { AppPaths.Log("ERROR", "备份失败 " + id + ": " + ex.Message); ShowNotice("备份失败：" + ex.Message); }
        }

        async Task RestoreAccountAsync(AccountView v)
        {
            string id = v.Account.Id; var list = Maintenance.ListBackups(id);
            if (list.Count == 0) { ShowNotice(v.Account.DisplayName + " 还没有可恢复的备份，请先右键备份"); return; }
            if (MessageBox.Show(this, Loc.Auto("恢复「" + v.Account.DisplayName + "」最近的备份？\n\n备份时间：" + Path.GetFileName(list[0]) + "\n恢复会先停止该账号，并用备份替换它的独立配置副本。不会影响原切换器快照或官方安装。"), Loc.T("恢复账号配置", "Restore account profile"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            pendingBring.Remove(id); manager.Stop(id);
            ShowNotice("正在恢复 " + v.Account.DisplayName + " 的配置…");
            try { string name = await Task.Run(delegate { return Maintenance.RestoreLatest(id); }); autoRetried.Remove(id); ShowNotice("已恢复 " + v.Account.DisplayName + "：" + name + "，点击卡片启动验证"); }
            catch (Exception ex) { AppPaths.Log("ERROR", "恢复失败 " + id + ": " + ex.Message); ShowNotice("恢复失败：" + ex.Message); }
        }

        void ShowAddGuide()
        {
            if (!File.Exists(AppPaths.OldExe)) { ShowNotice("找不到原 Muse 账号切换器，请确认它仍安装在原位置"); return; }
            using (var d = new AddGuideDialog())
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Process.Start(new ProcessStartInfo(AppPaths.OldExe) { WorkingDirectory = Path.GetDirectoryName(AppPaths.OldExe) });
                    ShowNotice("已打开原切换器。在那里登录并保存新账号后，回到这里会自动导入");
                    AppPaths.Log("INFO", "用户从多开框打开原切换器添加账号");
                }
                catch (Exception ex) { ShowNotice("无法打开原切换器：" + ex.Message); AppPaths.Log("ERROR", "打开原切换器失败: " + ex.Message); }
            }
        }

        void TogglePin(string id)
        {
            var v = ViewOf(id); if (v == null) return;
            v.Account.Pinned = !v.Account.Pinned;
            v.PinScale.Snap(v.Account.Pinned ? 1.58 : 0.72); v.PinScale.Target = 1;
            SaveState();
            ShowNotice(v.Account.Pinned ? "已固定 " + v.Account.DisplayName + " · 不会被自动回收" : "已取消固定 " + v.Account.DisplayName);
        }

        void CycleMode()
        {
            state.MaxWarm = state.MaxWarm >= 3 ? 1 : state.MaxWarm + 1;
            modePulse.Snap(1); modePulse.Target = 0;
            SaveState(); EnforceLimit();
            ShowNotice(state.MaxWarm == 1 ? "已切换：单开省资源，最多 1 个官方账号在线" : "已切换：最多 " + state.MaxWarm + " 个官方账号同时在线");
        }

        ContextMenuStrip DarkMenu()
        {
            return new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new DarkColors()), BackColor = Color.FromArgb(24, 31, 45), ForeColor = TextMain, ShowImageMargin = false, Font = fStatus };
        }

        void ShowModeMenu()
        {
            var m = DarkMenu();
            string[] names = { "单开省资源 · 最多 1 个", "多开常驻 · 最多 2 个（推荐）", "多开常驻 · 最多 3 个" };
            for (int i = 0; i < 3; i++)
            {
                int val = i + 1;
                var item = new ToolStripMenuItem((state.MaxWarm == val ? "✓  " : "     ") + names[i]);
                item.Click += delegate
                {
                    state.MaxWarm = val; modePulse.Snap(1); modePulse.Target = 0; SaveState(); EnforceLimit();
                    ShowNotice(state.MaxWarm == 1 ? "已切换：单开省资源，最多 1 个官方账号在线" : "已切换：最多 " + state.MaxWarm + " 个官方账号同时在线");
                };
                m.Items.Add(item);
            }
            Loc.Menu(m);
            m.Show(Cursor.Position);
        }

        void ShowAccountMenu(string id)
        {
            var v = ViewOf(id); if (v == null) return;
            var m = DarkMenu();
            var pin = new ToolStripMenuItem(v.Account.Pinned ? "取消固定在线" : "固定在线（不被自动回收）");
            pin.Click += delegate { TogglePin(id); }; m.Items.Add(pin);
            var ren = new ToolStripMenuItem("编辑名称与标签…");
            ren.Click += delegate
            {
                using (var d = new RenameDialog(v.Account.DisplayName, v.Account.Tag))
                    if (d.ShowDialog(this) == DialogResult.OK && d.Value.Trim().Length > 0) { v.Account.DisplayName = d.Value.Trim(); v.Account.Tag = d.TagValue.Trim(); SaveState(); selectionBarInit = false; Invalidate(); }
            };
            m.Items.Add(ren);
            m.Items.Add(new ToolStripSeparator());
            var restart = new ToolStripMenuItem("重新启动此账号");
            restart.Click += delegate { var ign = RestartAsync(v); }; m.Items.Add(restart);
            var st = StatusOf(id);
            var stop = new ToolStripMenuItem("停止并释放内存");
            stop.Enabled = st == InstanceStatus.Running || st == InstanceStatus.Starting;
            stop.Click += delegate
            {
                pendingBring.Remove(id); manager.Stop(id);
                ShowNotice(v.Account.DisplayName + " 已停止，官方登录状态与数据仍保留");
            };
            m.Items.Add(stop);
            m.Items.Add(new ToolStripSeparator());
            var backup = new ToolStripMenuItem("备份此账号的独立配置"); backup.Click += delegate { var ign = BackupAccountAsync(v); }; m.Items.Add(backup);
            var restore = new ToolStripMenuItem("恢复最近一次备份…"); restore.Enabled = Maintenance.ListBackups(id).Count > 0; restore.Click += delegate { var ign = RestoreAccountAsync(v); }; m.Items.Add(restore);
            m.Items.Add(new ToolStripSeparator());
            var rm = new ToolStripMenuItem("从多开框移除…");
            rm.Click += delegate { var ign = RemoveAccountAsync(v); }; m.Items.Add(rm);
            Loc.Menu(m);
            m.Show(Cursor.Position);
        }

        async Task RestartAsync(AccountView v)
        {
            string id = v.Account.Id;
            pendingBring.Remove(id);
            SelectOnly(id); Touch(v); SaveState();
            manager.Stop(id);
            if (!EnsureCapacity(id)) { ShowNotice("在线名额已满且其他在线账号都已固定，无法重启"); return; }
            if (manager.Start(v.Account)) { pendingBring.Add(id); spinner = 0; ShowNotice("正在重新启动 " + v.Account.DisplayName + "…"); }
            else ShowNotice(manager.ErrorOf(id) ?? "重启失败");
            await Task.FromResult(0);
        }

        async Task RemoveAccountAsync(AccountView v)
        {
            string id = v.Account.Id;
            if (MessageBox.Show(this, Loc.Auto("从多开框移除「" + v.Account.DisplayName + "」？\n\n只移除多开框里的账号卡片；官方登录配置副本仍保留在本机，不影响原切换器快照和官方 Muse。"), Loc.T("移除账号", "Remove account"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            bool wasSelected = id == selectedId;
            pendingBring.Remove(id);
            manager.Stop(id);
            state.Accounts.Remove(v.Account); views.Remove(v);
            cardRects.Remove(id);
            scroll.Target = Fx.Clamp(scroll.Target, 0, MaxScroll);
            if (wasSelected)
            {
                selectedId = views.Count > 0 ? views[0].Account.Id : null;
                state.LastActiveId = selectedId;
                foreach (var other in views) other.Selected.Target = other.Account.Id == selectedId ? 1 : 0;
            }
            SaveState(); Invalidate();
            if (wasSelected && selectedId != null) await ActivateAsync(selectedId);
        }

    }
}
