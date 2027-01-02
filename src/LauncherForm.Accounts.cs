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
        int WarmCount { get { return manager.WarmCount; } }
        AccountView ViewOf(string id) { return views.FirstOrDefault(v => v.Account.Id == id); }
        InstanceStatus StatusOf(string id) { return manager.StatusOf(id); }

        async void OnShown(object sender, EventArgs e)
        {
            lastFrame = clock.Elapsed.TotalSeconds;
            fxStartLocation = Location; fxFrom = Bounds; fxTo = Bounds; windowFxTime = 0; windowFx = WindowFx.Startup; Opacity = 0;
            listReveal.Snap(0); listReveal.Target = 1;
            if (selectedId != null) await ActivateAsync(selectedId);
            var autoUpdate = AutoCheckUpdatesAsync();
        }

        void OnActivatedHandler(object sender, EventArgs e)
        {
            int added = StateStore.ImportNewAccounts(state);
            if (added > 0)
            {
                foreach (var a in state.Accounts)
                    if (ViewOf(a.Id) == null) views.Add(new AccountView(a));
                ShowNotice("已从原切换器导入 " + added + " 个新账号，点击即可冷启动");
                Invalidate();
            }
        }

        // ------------------------------------------------------------------
        // Warm pool: cold start, foreground recall, LRU eviction and pinning
        // ------------------------------------------------------------------
        async Task ActivateAsync(string id, bool automaticRetry = false)
        {
            var v = ViewOf(id);
            if (v == null) return;
            if (v.RippleAt.IsEmpty && cardRects.ContainsKey(id)) v.RippleAt = new PointF(cardRects[id].X + 42f, cardRects[id].Y + cardRects[id].Height / 2f);
            v.Pulse.Snap(0); v.Pulse.Target = 1; v.IconScale.Snap(1.15); v.IconScale.Target = 1;
            if (!automaticRetry) autoRetried.Remove(id);
            var st = StatusOf(id);
            if (st == InstanceStatus.Starting)
            {
                SelectOnly(id); Touch(v); SaveState(); ShowNotice(v.Account.DisplayName + " 正在冷启动，窗口就绪后会自动打开"); return;
            }
            if (st == InstanceStatus.Running)
            {
                SelectOnly(id); Touch(v); SaveState();
                if (state.AutoMinimizeOthers) foreach (var o in views) if (o.Account.Id != id && StatusOf(o.Account.Id) == InstanceStatus.Running) manager.MinimizeWindow(o.Account.Id);
                bool brought = manager.BringToFront(id);
                if (!brought && StatusOf(id) == InstanceStatus.Running)
                {
                    // Never leave an unpainted shell in front. If the official tray restore
                    // is unavailable, cold-restart this account on its own saved profile.
                    AppPaths.Log("WARN", "托盘恢复不可用，自动冷重启 " + v.Account.DisplayName);
                    ShowNotice(v.Account.DisplayName + " 的窗口无法从托盘恢复，正在重新冷启动…");
                    pendingBring.Remove(id); manager.Stop(id);
                    if (manager.Start(v.Account))
                    {
                        pendingBring.Add(id); spinner = 0; hibernateLogged.Remove(id);
                    }
                    else ShowNotice(manager.ErrorOf(id) ?? Loc.T("重启失败", "Restart failed"));
                    Invalidate(); return;
                }
                ShowNotice(brought ? "已打开 " + v.Account.DisplayName + " 的独立官方窗口" : "官方窗口暂未就绪，请稍后重试");
                Invalidate(); return;
            }
            if (!EnsureCapacity(id)) { ShowNotice("在线名额已满且后台账号都已固定，请先取消固定或提高多开上限"); return; }
            SelectOnly(id); Touch(v); SaveState();
            bool started = manager.Start(v.Account);
            if (started)
            {
                pendingBring.Add(id);
                hibernateLogged.Remove(id);
                spinner = 0;
                ShowNotice("正在冷启动 " + v.Account.DisplayName + "，请稍候…");
            }
            else
            {
                string err = manager.ErrorOf(id);
                ShowNotice(string.IsNullOrEmpty(err) ? "启动失败，请重试" : err);
            }
            await Task.FromResult(0);
        }

        void SelectOnly(string id)
        {
            selectedId = id;
            foreach (var v in views) v.Selected.Target = v.Account.Id == id ? 1 : 0;
        }

        void Touch(AccountView v)
        {
            v.Account.LastUsedUtc = DateTime.UtcNow;
            state.LastActiveId = v.Account.Id;
        }

        void SaveState() { StateStore.Save(state); }

        bool EnsureCapacity(string forId)
        {
            while (manager.WarmCount >= state.MaxWarm)
            {
                var victim = views.Where(v => v.Account.Id != forId && !v.Account.Pinned && (StatusOf(v.Account.Id) == InstanceStatus.Running || StatusOf(v.Account.Id) == InstanceStatus.Starting))
                    .OrderBy(v => v.Account.LastUsedUtc).FirstOrDefault();
                if (victim == null) return false;
                AppPaths.Log("INFO", "热账号达到上限，回收最久未用且未固定的 " + victim.Account.DisplayName);
                pendingBring.Remove(victim.Account.Id);
                manager.Stop(victim.Account.Id);
            }
            return true;
        }

        void EnforceLimit()
        {
            while (manager.WarmCount > state.MaxWarm)
            {
                var victim = views.Where(v => v.Account.Id != selectedId && !v.Account.Pinned && (StatusOf(v.Account.Id) == InstanceStatus.Running || StatusOf(v.Account.Id) == InstanceStatus.Starting))
                    .OrderBy(v => v.Account.LastUsedUtc).FirstOrDefault();
                if (victim == null) break;
                pendingBring.Remove(victim.Account.Id);
                manager.Stop(victim.Account.Id);
                AppPaths.Log("INFO", "降低多开上限，回收 " + victim.Account.DisplayName);
            }
        }

    }
}
