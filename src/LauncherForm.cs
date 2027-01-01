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
    internal sealed class AccountView
    {
        public WorkbenchAccount Account;
        public Spring Hover = new Spring(0, 360, 34);
        public Spring Selected = new Spring(0, 320, 31);
        public Spring Press = new Spring(1, 520, 36);
        public Spring PinScale = new Spring(1, 430, 14);
        public Spring IconScale = new Spring(1, 430, 24);
        public Spring Pulse = new Spring(1, 150, 22);
        public Spring RunMix = new Spring(0, 300, 30);
        public InstanceStatus LastStatus;
        public PointF RippleAt;
        public AccountView(WorkbenchAccount a) { Account = a; }
    }

    internal sealed class LauncherForm : Form
    {
        static readonly Color BgTop = Color.FromArgb(15, 22, 35), BgBottom = Color.FromArgb(9, 13, 22);
        static readonly Color Card = Color.FromArgb(20, 29, 44), TextMain = Color.FromArgb(238, 243, 251), TextDim = Color.FromArgb(153, 168, 190), TextMute = Color.FromArgb(101, 117, 143);
        static readonly Color Accent = Color.FromArgb(90, 154, 255), Good = Color.FromArgb(52, 211, 153), Warn = Color.FromArgb(251, 191, 36), Bad = Color.FromArgb(248, 113, 113);
        readonly WorkbenchState state;
        readonly InstanceManager manager;
        readonly List<AccountView> views = new List<AccountView>();
        readonly Dictionary<string, RectangleF> cardRects = new Dictionary<string, RectangleF>();
        readonly HashSet<string> pendingBring = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Spring hoverAdd = new Spring(0, 380, 34), hoverMode = new Spring(0, 380, 34), scroll = new Spring(0, 360, 38), addPress = new Spring(1, 520, 36), modePress = new Spring(1, 520, 36);
        readonly Spring searchAnim = new Spring(0, 330, 34), noticeAlpha = new Spring(1, 320, 30), selectionBar = new Spring(0, 360, 34);
        readonly Spring listReveal = new Spring(0, 300, 30), onlineMix = new Spring(0, 300, 30), onlinePulse = new Spring(0, 260, 20), titleGlow = new Spring(0, 420, 36), modePulse = new Spring(0, 260, 20);
        readonly Spring overlayAnim = new Spring(0, 340, 33), sheetTrayHover = new Spring(0, 420, 34), sheetExitHover = new Spring(0, 420, 34), sheetCancelHover = new Spring(0, 420, 34);
        readonly Spring sheetTrayPress = new Spring(1, 520, 36), sheetExitPress = new Spring(1, 520, 36), sheetCancelPress = new Spring(1, 520, 36);
        readonly System.Windows.Forms.Timer frame = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Image logo;
        readonly Font fTitle, fSubtitle, fName, fStatus, fSmall, fTiny, fNum, fButton, fPill, fEmptyTitle, fEmptySub, fSheetTitle, fSheetSub;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        readonly TextBox searchBox = new TextBox();
        string selectedId, hoverTarget, pressedTarget, notice;
        double lastFrame, spinner, memoryMb = -1;
        DateTime noticeUntil;
        int frameNo, memoryBusy;
        bool exiting, trayHintShown;
        bool searchPlaceholder, dragging, hotkeysRegistered;
        string searchQuery = "", titleHover, titlePressed, draggingId;
        Point dragStart, dragPoint;
        Rectangle normalBounds;
        bool placementDirty, selectionBarInit;
        bool closeSheetOpen, allowNativeClose, finalCleanupDone, openSheetAfterExpand;
        bool exitStopsInstances;
        bool updateChecking, autoUpdatePrompted;
        double updateSpinner;
        string availableUpdateVersion;
        UpdateRelease availableRelease;
        string overlayHover, overlayPressed, pendingCloseAction;
        int lastWarmCount = -1;
        enum WindowFx { None, Startup, HideToTray, RestoreTray, Exit, MiniCollapse, MiniExpand }
        WindowFx windowFx = WindowFx.None;
        double windowFxTime;
        Rectangle fxFrom, fxTo, hiddenBounds;
        Point fxStartLocation;
        Size minimumBeforeHide;
        double morphVeil;
        DateTime lastPlacementSave = DateTime.MinValue;
        readonly HashSet<string> autoRetried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> hibernateLogged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const int TitleHeight = 44;
        const int ListTop = TitleHeight + 108, CardHeight = 96, CardGap = 12, FooterReserved = 156;
        int EffectiveListTop { get { return ListTop + (int)Math.Round(searchAnim.Value * 52); } }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public LauncherForm()
        {
            Text = "MuseDeck";
            BackColor = BgBottom;
            ForeColor = TextMain;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(860, 764);
            MinimumSize = new Size(720, 620);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("MuseLogo.png")) if (s != null) logo = Image.FromStream(s); } catch { }
            fTitle = new Font("Microsoft YaHei UI", 19f, FontStyle.Bold, GraphicsUnit.Point);
            fSubtitle = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular, GraphicsUnit.Point);
            fName = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Point);
            fStatus = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            fSmall = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Regular, GraphicsUnit.Point);
            fTiny = new Font("Microsoft YaHei UI", 7.8f, FontStyle.Regular, GraphicsUnit.Point);
            fNum = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Point);
            fButton = new Font("Microsoft YaHei UI", 9.8f, FontStyle.Bold, GraphicsUnit.Point);
            fPill = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold, GraphicsUnit.Point);
            fEmptyTitle = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold, GraphicsUnit.Point);
            fEmptySub = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Regular, GraphicsUnit.Point);
            fSheetTitle = new Font("Microsoft YaHei UI", 15.5f, FontStyle.Bold, GraphicsUnit.Point);
            fSheetSub = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular, GraphicsUnit.Point);

            manager = new InstanceManager();
            int adopted = manager.AdoptRecorded();
            state = StateStore.Load();
            Loc.SetLanguage(state.Language);
            Text = Loc.T("MuseDeck · Muse 多开框", "MuseDeck");
            int imported = StateStore.ImportNewAccounts(state);
            if (imported > 0) AppPaths.Log("INFO", "启动时导入新账号 " + imported);
            foreach (var a in state.Accounts) views.Add(new AccountView(a));
            selectedId = state.LastActiveId;
            if (!views.Any(v => v.Account.Id == selectedId)) selectedId = views.Count > 0 ? views[0].Account.Id : null;
            foreach (var v in views)
            {
                v.Selected.Snap(v.Account.Id == selectedId ? 1 : 0);
                v.LastStatus = manager.StatusOf(v.Account.Id);
                v.RunMix.Snap(v.LastStatus == InstanceStatus.Running ? 1 : 0);
                v.Pulse.Snap(1);
            }
            onlineMix.Snap(WarmCount > 0 ? 1 : 0);
            ClientSize = new Size(Math.Max(720, state.LauncherWidth), Math.Max(620, state.LauncherHeight));
            if (state.LauncherLeft != 0 || state.LauncherTop != 0)
            {
                var test = new Rectangle(state.LauncherLeft, state.LauncherTop, Width, Height);
                if (Screen.AllScreens.Any(sc => Rectangle.Intersect(sc.WorkingArea, test).Width > 120 && Rectangle.Intersect(sc.WorkingArea, test).Height > 80)) Location = new Point(state.LauncherLeft, state.LauncherTop);
            }
            TopMost = state.AlwaysOnTop;
            if (state.MiniMode)
            {
                normalBounds = Bounds; var mini = MiniBoundsFrom(Bounds); MinimumSize = Size.Empty; Bounds = mini;
            }
            searchBox.BorderStyle = BorderStyle.None;
            searchBox.BackColor = Color.FromArgb(15, 24, 39);
            searchBox.ForeColor = Color.FromArgb(153, 168, 190);
            searchBox.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            searchBox.TabStop = false;
            searchBox.Visible = false;
            searchBox.Text = Loc.T("搜索名称或标签…", "Search name or tag…");
            searchPlaceholder = true;
            searchBox.Enter += delegate { if (searchPlaceholder) { searchPlaceholder = false; searchBox.Text = ""; searchBox.ForeColor = TextMain; } };
            searchBox.Leave += delegate { if (!searchPlaceholder && searchBox.TextLength == 0) RestoreSearchPlaceholder(); };
            searchBox.TextChanged += delegate
            {
                if (searchPlaceholder) return;
                string oldQuery = searchQuery; searchQuery = searchBox.Text.Trim();
                if (string.IsNullOrEmpty(oldQuery) != string.IsNullOrEmpty(searchQuery)) { listReveal.Snap(.15); listReveal.Target = 1; }
                scroll.Target = 0; scroll.Snap(0); ResetSelectionBar(); Invalidate();
            };
            Controls.Add(searchBox);

            tray = new NotifyIcon();
            try { tray.Icon = Icon; } catch { }
            tray.Text = "MuseDeck";
            trayMenu.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            trayMenu.BackColor = Color.FromArgb(24, 31, 45);
            trayMenu.ForeColor = TextMain;
            trayMenu.ShowImageMargin = false;
            trayMenu.Font = fStatus;
            trayMenu.Opening += delegate { BuildTrayMenu(); };
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { RestoreFromTray(); };
            tray.Visible = true;

            frame.Interval = 15;
            frame.Tick += OnFrame;
            Shown += OnShown;
            Activated += OnActivatedHandler;
            frame.Start();
            AppPaths.Log("INFO", "多开框已启动，账号=" + views.Count + "，热账号上限=" + state.MaxWarm);
            if (adopted > 0) ShowNotice("已接管 " + adopted + " 个仍在运行的官方账号，没有打断它们");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int)); } catch { }
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch { }
            RegisterHotkeys();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.Style = (cp.Style & ~0x00C00000) | 0x00040000 | 0x00020000 | 0x00010000 | 0x00080000;
                return cp;
            }
        }

        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        const int WM_NCCALCSIZE = 0x0083, WM_NCHITTEST = 0x0084, WM_HOTKEY = 0x0312;

        void RegisterHotkeys()
        {
            if (!state.HotkeysEnabled || hotkeysRegistered) return;
            int okCount = 0;
            for (int i = 0; i < 9; i++)
            {
                if (RegisterHotKey(Handle, 100 + i, 0x0002 | 0x0001 | 0x4000, (uint)(0x31 + i))) okCount++;
                else AppPaths.Log("WARN", "全局快捷键 Ctrl+Alt+" + (i + 1) + " 已被其他程序占用");
            }
            if (RegisterHotKey(Handle, 120, 0x0002 | 0x0001 | 0x4000, 0x4D)) okCount++;
            else AppPaths.Log("WARN", "全局快捷键 Ctrl+Alt+M 已被其他程序占用");
            hotkeysRegistered = okCount > 0;
        }

        void UnregisterHotkeys()
        {
            if (!hotkeysRegistered && !state.HotkeysEnabled) return;
            for (int i = 0; i < 9; i++) UnregisterHotKey(Handle, 100 + i);
            UnregisterHotKey(Handle, 120);
            hotkeysRegistered = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0010 && !exiting && !allowNativeClose && !finalCleanupDone)
            {
                // All close routes (custom caption button, Alt+F4, taskbar/close messages) share one transition.
                if (windowFx != WindowFx.Exit && windowFx != WindowFx.HideToTray && !closeSheetOpen)
                {
                    if (WarmCount > 0) OpenCloseSheet(); else BeginExitAnimation(false);
                }
                return;
            }
            if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero)
            {
                m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == WM_NCHITTEST)
            {
                long lp = m.LParam.ToInt64();
                int sx = unchecked((short)(lp & 0xffff)), sy = unchecked((short)((lp >> 16) & 0xffff));
                Point p = PointToClient(new Point(sx, sy));
                if (WindowState != FormWindowState.Maximized)
                {
                    int g = 6;
                    bool left = p.X >= 0 && p.X <= g, right = p.X < ClientSize.Width && p.X >= ClientSize.Width - g;
                    bool top = p.Y >= 0 && p.Y <= g, bottom = p.Y < ClientSize.Height && p.Y >= ClientSize.Height - g;
                    if (top && left) { m.Result = new IntPtr(13); return; }
                    if (top && right) { m.Result = new IntPtr(14); return; }
                    if (bottom && left) { m.Result = new IntPtr(16); return; }
                    if (bottom && right) { m.Result = new IntPtr(17); return; }
                    if (left) { m.Result = new IntPtr(10); return; }
                    if (right) { m.Result = new IntPtr(11); return; }
                    if (top) { m.Result = new IntPtr(12); return; }
                    if (bottom) { m.Result = new IntPtr(15); return; }
                }
                if (p.Y >= 0 && p.Y < TitleHeight)
                {
                    if (TitleButtonAt(p) != null) { m.Result = new IntPtr(1); return; }
                    m.Result = new IntPtr(2);
                    return;
                }
            }
            if (m.Msg == WM_HOTKEY)
            {
                if (closeSheetOpen) return;
                int id = m.WParam.ToInt32();
                if (id >= 100 && id <= 108) { int i = id - 100; if (i < views.Count) { var ign = ActivateAsync(views[i].Account.Id); return; } }
                if (id == 120) { if (Visible && WindowState != FormWindowState.Minimized && ContainsFocus) HideAnimated(); else RestoreFromTray(); return; }
            }
            base.WndProc(ref m);
        }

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

        // ------------------------------------------------------------------
        // Custom painted dark launcher. No embedded or captured windows.
        // ------------------------------------------------------------------
        int FooterTop { get { return ClientSize.Height - FooterReserved; } }
        int CardStride { get { return CardHeight + CardGap; } }
        List<AccountView> FilteredViews()
        {
            if (string.IsNullOrEmpty(searchQuery)) return views.ToList();
            string q = searchQuery.ToLowerInvariant();
            return views.Where(v => (v.Account.DisplayName ?? "").ToLowerInvariant().Contains(q) || (v.Account.Tag ?? "").ToLowerInvariant().Contains(q)).ToList();
        }
        double MaxScroll { get { int count = FilteredViews().Count; return Math.Max(0, count * CardStride - CardGap - (FooterTop - EffectiveListTop - 4)); } }
        void ResetSelectionBar()
        {
            var shown = FilteredViews(); var v = ViewOf(selectedId);
            int idx = v == null ? -1 : shown.IndexOf(v);
            selectionBar.Snap(idx >= 0 ? EffectiveListTop + idx * CardStride + CardHeight / 2f : -200);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            var full = new RectangleF(0, 0, ClientSize.Width, ClientSize.Height);
            using (var bg = new LinearGradientBrush(full, BgTop, BgBottom, 90f)) g.FillRectangle(bg, full);
            double ov = Fx.Clamp01(overlayAnim.Value);
            var contentState = g.Save();
            if (ov > .001)
            {
                float s = (float)(1 - .018 * Fx.Smooth(ov)), cx = ClientSize.Width / 2f, cy = ClientSize.Height / 2f;
                g.TranslateTransform(cx, cy); g.ScaleTransform(s, s); g.TranslateTransform(-cx, -cy);
            }
            DrawAmbient(g);
            if (state.MiniMode) DrawMini(g);
            else
            {
                DrawHeader(g);
                DrawList(g);
                DrawFooter(g);
            }
            DrawTitleBar(g);
            g.Restore(contentState);
            if (morphVeil > .001)
            {
                using (var veil = new SolidBrush(Color.FromArgb((int)Math.Round(255 * Fx.Clamp01(morphVeil)), BgBottom.R, BgBottom.G, BgBottom.B))) g.FillRectangle(veil, full);
            }
            if (ov > .001 || closeSheetOpen) DrawCloseSheet(g, ov);
        }

        void DrawAmbient(Graphics g)
        {
            float w = ClientSize.Width;
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(w - 205, -150, 380, 300);
                using (var pgb = new PathGradientBrush(path))
                {
                    pgb.CenterColor = Color.FromArgb(23, 64, 127, 235);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, 64, 127, 235) };
                    g.FillEllipse(pgb, w - 205, -150, 380, 300);
                }
            }
        }

        static readonly string[] ToolIds = { "search", "topmost", "mini", "layout", "lang", "update", "more" };
        RectangleF TitleToolRect(string id, int index)
        {
            float w = ClientSize.Width;
            if (state.MiniMode) return new RectangleF(w - 180, 4, 34, 36);
            return new RectangleF(w - 138 - 40 * (ToolIds.Length - index), 4, 34, 36);
        }
        string TitleButtonAt(Point p)
        {
            float w = ClientSize.Width;
            if (new RectangleF(w - 46, 0, 46, TitleHeight).Contains(p)) return "close";
            if (new RectangleF(w - 92, 0, 46, TitleHeight).Contains(p)) return state.MiniMode ? null : "max";
            if (new RectangleF(w - 138, 0, 46, TitleHeight).Contains(p)) return "min";
            if (state.MiniMode) return TitleToolRect("mini", 0).Contains(p) ? "mini" : null;
            for (int i = 0; i < ToolIds.Length; i++) if (TitleToolRect(ToolIds[i], i).Contains(p)) return ToolIds[i];
            return null;
        }
        string TitleTooltip(string id)
        {
            if (id == "search") return Loc.T("搜索账号  Ctrl+F", "Search accounts  Ctrl+F");
            if (id == "topmost") return state.AlwaysOnTop ? Loc.T("取消窗口置顶", "Stop keeping MuseDeck on top") : Loc.T("多开框置顶", "Keep MuseDeck on top");
            if (id == "mini") return state.MiniMode ? Loc.T("展开完整多开框", "Expand full MuseDeck") : Loc.T("切换迷你悬浮条", "Switch to mini floating bar");
            if (id == "layout") return Loc.T("平铺当前在线的官方窗口", "Tile running official windows");
            if (id == "lang") return Loc.T("Switch to English interface", "切换到中文界面");
            if (id == "update")
            {
                if (updateChecking) return Loc.T("正在检查更新…", "Checking for updates…");
                if (!string.IsNullOrEmpty(availableUpdateVersion) && !IsUpdateSuppressed(availableUpdateVersion))
                    return Loc.T("发现新版本 v" + availableUpdateVersion + " · 点击查看", "Update v" + availableUpdateVersion + " available · click to view");
                return Loc.T("检查更新", "Check for updates");
            }
            if (id == "more") return Loc.T("更多工具", "More tools");
            return null;
        }
        void DrawTitleBar(Graphics g)
        {
            float w = ClientSize.Width;
            if (logo != null)
            {
                var r = new RectangleF(22, 9, 26, 26); var st = g.Save();
                using (var clip = Round(r, 7f)) { g.SetClip(clip); g.DrawImage(logo, r); }
                g.Restore(st);
            }
            using (var b = new SolidBrush(Color.FromArgb(214, 224, 239))) Txt(g, "MuseDeck", fButton, b, 57, 12);
            // Tool buttons
            if (!state.MiniMode)
            {
                for (int i = 0; i < ToolIds.Length; i++)
                {
                    string id = ToolIds[i]; var r = TitleToolRect(id, i); float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
                    bool hov = titleHover == id || titlePressed == id;
                    bool updateHot = !string.IsNullOrEmpty(availableUpdateVersion) && !IsUpdateSuppressed(availableUpdateVersion);
                    bool active = (id == "topmost" && state.AlwaysOnTop) || (id == "search" && searchAnim.Target > 0.5) || (id == "update" && (updateChecking || updateHot));
                    double glow = Fx.Clamp01(titleGlow.Value);
                    if (hov && glow > .01) using (var b = new SolidBrush(Color.FromArgb((int)((titlePressed == id ? 52 : 30) * glow), 148, 163, 184))) Fill(g, b, r, 10f);
                    Color ic = active ? Accent : Fx.Mix(Color.FromArgb(148, 163, 184), Color.FromArgb(232, 238, 247), glow);
                    using (var p = new Pen(ic, 1.55f))
                    using (var b = new SolidBrush(ic))
                    {
                        p.StartCap = p.EndCap = LineCap.Round;
                        if (id == "search") { g.DrawEllipse(p, cx - 6.5f, cy - 6.5f, 9, 9); g.DrawLine(p, cx + 1.8f, cy + 1.8f, cx + 6.5f, cy + 6.5f); }
                        else if (id == "topmost")
                        {
                            // Push-pin icon, no text glyph dependency.
                            g.FillPolygon(b, new[] { new PointF(cx - 5, cy - 5), new PointF(cx + 5, cy - 5), new PointF(cx + 3, cy + 1), new PointF(cx + 1.5f, cy + 3), new PointF(cx - 1.5f, cy + 3), new PointF(cx - 3, cy + 1) });
                            g.DrawLine(p, cx, cy + 2, cx, cy + 7);
                        }
                        else if (id == "mini") { DrawRound(g, p, new RectangleF(cx - 7, cy - 5, 14, 10), 2.5f); g.DrawLine(p, cx + 2, cy, cx + 5, cy); }
                        else if (id == "layout") { DrawRound(g, p, new RectangleF(cx - 7, cy - 6, 6, 12), 1.5f); DrawRound(g, p, new RectangleF(cx + 1, cy - 6, 6, 12), 1.5f); }
                        else if (id == "lang") { g.DrawEllipse(p, cx - 7, cy - 7, 14, 14); g.DrawLine(p, cx - 7, cy, cx + 7, cy); g.DrawEllipse(p, cx - 3.2f, cy - 7, 6.4f, 14); }
                        else if (id == "update")
                        {
                            if (updateChecking) g.DrawArc(p, cx - 7, cy - 7, 14, 14, (float)(updateSpinner * 180 / Math.PI), 250);
                            else { g.DrawLine(p, cx, cy - 7, cx, cy + 3); g.DrawLines(p, new[] { new PointF(cx - 4, cy - 1), new PointF(cx, cy + 3), new PointF(cx + 4, cy - 1) }); g.DrawLine(p, cx - 7, cy + 7, cx + 7, cy + 7); }
                        }
                        else { g.FillEllipse(b, cx - 6.5f, cy - 1.5f, 3, 3); g.FillEllipse(b, cx - 1.5f, cy - 1.5f, 3, 3); g.FillEllipse(b, cx + 3.5f, cy - 1.5f, 3, 3); }
                    }
                    if (id == "update" && updateHot) using (var dot = new SolidBrush(Good)) g.FillEllipse(dot, r.Right - 9, r.Y + 4, 5, 5);
                }
            }
            else
            {
                var r = TitleToolRect("mini", 0); float cx = r.X + 17, cy = r.Y + 18; bool hov = titleHover == "mini";
                if (hov) using (var b = new SolidBrush(Color.FromArgb(30, 148, 163, 184))) Fill(g, b, r, 10f);
                using (var p = new Pen(Accent, 1.55f)) { DrawRound(g, p, new RectangleF(cx - 7, cy - 6, 14, 12), 2.5f); g.DrawLine(p, cx - 2, cy, cx + 4, cy); g.DrawLine(p, cx + 2, cy + 2, cx + 4, cy); }
            }
            // Window controls
            DrawCaptionButton(g, "min", new RectangleF(w - 138, 0, 46, TitleHeight));
            if (!state.MiniMode) DrawCaptionButton(g, "max", new RectangleF(w - 92, 0, 46, TitleHeight));
            DrawCaptionButton(g, "close", new RectangleF(w - 46, 0, 46, TitleHeight));
            if (!string.IsNullOrEmpty(titleHover) && TitleTooltip(titleHover) != null && Visible)
            {
                string tip = TitleTooltip(titleHover); var sz = Msr(g, tip, fTiny);
                float tw = sz.Width + 20; float tx = (float)Fx.Clamp(PointToClient(Cursor.Position).X - tw / 2, 8, w - tw - 8); float ty = TitleHeight + 5;
                using (var b = new SolidBrush(Color.FromArgb(246, 24, 33, 49))) Fill(g, b, new RectangleF(tx, ty, tw, 28), 8f);
                using (var p = new Pen(Color.FromArgb(56, 75, 104))) DrawRound(g, p, new RectangleF(tx, ty, tw, 28), 8f);
                using (var b = new SolidBrush(Color.FromArgb(220, 230, 243))) Txt(g, tip, fTiny, b, tx + 10, ty + 6);
            }
        }
        void DrawCaptionButton(Graphics g, string id, RectangleF r)
        {
            bool hov = titleHover == id; bool pressed = titlePressed == id; double glow = Fx.Clamp01(titleGlow.Value);
            Color back = Color.Transparent;
            if (id == "close") { if (pressed) back = Color.FromArgb(200, 225, 29, 72); else if (hov) back = Color.FromArgb((int)(232 * glow), 29, 44, 72); }
            else if (pressed) back = Color.FromArgb(46, 71, 98); else if (hov) back = Color.FromArgb((int)(30 * glow), 75, 99, 135);
            if (back != Color.Transparent) using (var b = new SolidBrush(back)) g.FillRectangle(b, r);
            Color ic = (id == "close" && hov) ? Fx.Mix(Color.FromArgb(205, 216, 233), Color.White, pressed ? 1 : glow) : Color.FromArgb(205, 216, 233);
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            using (var p = new Pen(ic, 1.35f))
            {
                if (id == "min") g.DrawLine(p, cx - 6, cy + 0.5f, cx + 6, cy + 0.5f);
                else if (id == "max")
                {
                    if (WindowState == FormWindowState.Maximized) { g.DrawRectangle(p, cx - 6, cy - 4.5f, 9, 8); g.DrawLines(p, new[] { new PointF(cx - 4, cy - 6.5f), new PointF(cx + 5.5f, cy - 6.5f), new PointF(cx + 5.5f, cy + 2) }); }
                    else g.DrawRectangle(p, cx - 6, cy - 6, 12, 12);
                }
                else { g.DrawLine(p, cx - 6, cy - 6, cx + 6, cy + 6); g.DrawLine(p, cx + 6, cy - 6, cx - 6, cy + 6); }
            }
        }

        void CloseSheetLayout(out RectangleF sheet, out RectangleF tray, out RectangleF exit, out RectangleF cancel)
        {
            float w = ClientSize.Width, h = ClientSize.Height;
            sheet = new RectangleF((w - 460f) / 2f, (h - 332f) / 2f, 460f, 332f);
            tray = new RectangleF(sheet.X + 24, sheet.Y + 112, sheet.Width - 48, 62);
            exit = new RectangleF(sheet.X + 24, sheet.Y + 184, sheet.Width - 48, 62);
            cancel = new RectangleF(sheet.X + (sheet.Width - 168) / 2f, sheet.Y + 264, 168, 38);
        }

        string SheetHit(Point p)
        {
            if (!closeSheetOpen || pendingCloseAction != null || overlayAnim.Value < .65) return null;
            RectangleF sheet, tray, exit, cancel; CloseSheetLayout(out sheet, out tray, out exit, out cancel);
            if (tray.Contains(p)) return "tray";
            if (exit.Contains(p)) return "exit";
            if (cancel.Contains(p)) return "cancel";
            return "none";
        }

        void DrawCloseSheet(Graphics g, double ov)
        {
            float w = ClientSize.Width, h = ClientSize.Height;
            double veil = Fx.Smooth(Fx.Clamp01(ov));
            using (var scrim = new SolidBrush(Color.FromArgb((int)(158 * veil), 3, 7, 15))) g.FillRectangle(scrim, 0, 0, w, h);
            if (ov < .004) return;
            RectangleF sheet, tray, exit, cancel; CloseSheetLayout(out sheet, out tray, out exit, out cancel);
            double raw = Fx.Clamp(overlayAnim.Value, 0, 1.03), enter = Fx.Clamp01(raw);
            float alpha = (float)Fx.Clamp01(raw * 1.45);
            float scale = (float)(.915 + .085 * raw);
            var saved = g.Save();
            float cx = sheet.X + sheet.Width / 2f, cy = sheet.Y + sheet.Height / 2f;
            g.TranslateTransform(cx, cy + (float)((1 - enter) * 22)); g.ScaleTransform(scale, scale); g.TranslateTransform(-cx, -cy);
            // Layered soft shadow follows the sheet as it rises.
            for (int i = 5; i >= 1; i--)
            {
                float grow = i * 3.2f;
                using (var sb = new SolidBrush(Color.FromArgb((int)(12 * alpha), 0, 3, 10))) Fill(g, sb, new RectangleF(sheet.X - grow, sheet.Y - grow + 10, sheet.Width + grow * 2, sheet.Height + grow * 2), 26f + grow);
            }
            using (var fill = new LinearGradientBrush(new RectangleF(sheet.X - 1, sheet.Y - 1, sheet.Width + 2, sheet.Height + 2), Color.FromArgb((int)(255 * alpha), 30, 40, 59), Color.FromArgb((int)(255 * alpha), 17, 24, 38), 90f)) Fill(g, fill, sheet, 24f);
            using (var border = new Pen(Color.FromArgb((int)(118 * alpha), 104, 125, 159), 1.1f)) DrawRound(g, border, sheet, 24f);
            using (var sheen = new Pen(Color.FromArgb((int)(48 * alpha), 255, 255, 255), 1f)) g.DrawLine(sheen, sheet.X + 28, sheet.Y + 1.2f, sheet.Right - 28, sheet.Y + 1.2f);

            // Header: pause/online emblem and copy.
            var emblem = new RectangleF(sheet.X + 28, sheet.Y + 26, 40, 40);
            using (var eb = new SolidBrush(Color.FromArgb((int)(32 * alpha), 251, 191, 36))) g.FillEllipse(eb, emblem);
            using (var ep = new Pen(Color.FromArgb((int)(116 * alpha), 251, 191, 36), 1.1f)) g.DrawEllipse(ep, emblem);
            using (var ib = new SolidBrush(Color.FromArgb((int)(255 * alpha), 252, 211, 77)))
            {
                Fill(g, ib, new RectangleF(emblem.X + 14, emblem.Y + 11, 4.2f, 18), 2.1f);
                Fill(g, ib, new RectangleF(emblem.X + 22, emblem.Y + 11, 4.2f, 18), 2.1f);
            }
            using (var b = new SolidBrush(Color.FromArgb((int)(250 * alpha), 240, 245, 252))) Txt(g, "还有 " + WarmCount + " 个官方账号在线", fSheetTitle, b, sheet.X + 82, sheet.Y + 24);
            using (var b = new SolidBrush(Color.FromArgb((int)(208 * alpha), 154, 170, 194))) Txt(g, "关闭多开框前，选择如何处理它们", fSheetSub, b, sheet.X + 83, sheet.Y + 56);

            DrawSheetOption(g, tray, "tray", "最小化到托盘", "账号保持在线，随时从托盘唤回", true, alpha, sheetTrayHover.Value, sheetTrayPress.Value);
            DrawSheetOption(g, exit, "exit", "退出全部账号", "结束后台官方实例并关闭多开框", false, alpha, sheetExitHover.Value, sheetExitPress.Value);
            float cp = (float)sheetCancelPress.Value, ch = (float)sheetCancelHover.Value;
            var cr = new RectangleF(cancel.X + cancel.Width * (1 - cp) / 2, cancel.Y + cancel.Height * (1 - cp) / 2, cancel.Width * cp, cancel.Height * cp);
            using (var cb = new SolidBrush(Color.FromArgb((int)((24 + 24 * ch) * alpha), 148, 163, 184))) Fill(g, cb, cr, 11f);
            using (var p = new Pen(Color.FromArgb((int)((46 + 38 * ch) * alpha), 148, 163, 184), 1f)) DrawRound(g, p, cr, 11f);
            string ct = "取消，返回多开框"; var csz = Msr(g, ct, fStatus);
            using (var b = new SolidBrush(Fx.Fade(Fx.Mix(TextDim, TextMain, ch), alpha))) Txt(g, ct, fStatus, b, cr.X + (cr.Width - csz.Width) / 2, cr.Y + 9);
            g.Restore(saved);
        }

        void DrawSheetOption(Graphics g, RectangleF rect, string id, string title, string desc, bool primary, float alpha, double hover, double press)
        {
            float p = (float)press;
            var r = new RectangleF(rect.X + rect.Width * (1 - p) / 2f, rect.Y + rect.Height * (1 - p) / 2f, rect.Width * p, rect.Height * p);
            Color accent = primary ? Color.FromArgb(67, 185, 158) : Color.FromArgb(235, 107, 112);
            Color top = primary ? Fx.Mix(Color.FromArgb(25, 40, 54), Color.FromArgb(30, 58, 62), hover) : Fx.Mix(Color.FromArgb(31, 35, 49), Color.FromArgb(55, 39, 51), hover);
            Color bottom = primary ? Fx.Mix(Color.FromArgb(20, 32, 46), Color.FromArgb(23, 46, 53), hover) : Fx.Mix(Color.FromArgb(25, 29, 43), Color.FromArgb(43, 32, 45), hover);
            using (var bg = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Fx.Fade(top, alpha), Fx.Fade(bottom, alpha), 90f)) Fill(g, bg, r, 16f);
            using (var pn = new Pen(Fx.Fade(Fx.Mix(Color.FromArgb(58, 77, 105), accent, hover * .82), alpha), (float)(1 + hover * .35))) DrawRound(g, pn, r, 16f);
            if (hover > .01) using (var halo = new Pen(Fx.Fade(accent, alpha * hover * .13), 5f)) DrawRound(g, halo, r, 16f);
            // Leading icon disc.
            var ic = new RectangleF(r.X + 18, r.Y + (r.Height - 36) / 2, 36, 36);
            using (var ib = new SolidBrush(Fx.Fade(accent, alpha * (.15 + hover * .12)))) g.FillEllipse(ib, ic);
            using (var ip = new Pen(Fx.Fade(Fx.Mix(accent, Color.White, .22), alpha), 1.65f))
            {
                ip.StartCap = ip.EndCap = LineCap.Round;
                float ix = ic.X + ic.Width / 2f, iy = ic.Y + ic.Height / 2f;
                if (primary)
                {
                    g.DrawLine(ip, ix - 8, iy - 6, ix + 8, iy - 6); g.DrawLines(ip, new[] { new PointF(ix - 4, iy - 6), new PointF(ix, iy - 2), new PointF(ix + 4, iy - 6) });
                    g.DrawLine(ip, ix - 8, iy - 1, ix - 8, iy + 6); g.DrawLine(ip, ix + 8, iy - 1, ix + 8, iy + 6); g.DrawLine(ip, ix - 8, iy + 6, ix + 8, iy + 6);
                }
                else
                {
                    g.DrawArc(ip, ix - 8, iy - 8, 16, 16, -55, 250);
                    g.DrawLine(ip, ix - 6, iy - 9, ix + 1, iy - 8); g.DrawLine(ip, ix + 1, iy - 8, ix + 1, iy - 2);
                    g.DrawLine(ip, ix, iy - 4, ix, iy + 1); g.DrawLine(ip, ix, iy + 1, ix + 4, iy + 3);
                }
            }
            using (var b = new SolidBrush(Color.FromArgb((int)(244 * alpha), primary ? 232 : 253, primary ? 242 : 223, primary ? 250 : 226))) Txt(g, title, fButton, b, r.X + 68, r.Y + 10);
            using (var b = new SolidBrush(Fx.Fade(primary ? Color.FromArgb(148, 173, 192) : Color.FromArgb(183, 153, 165), alpha))) Txt(g, desc, fTiny, b, r.X + 68, r.Y + 34);
            // Chevron glides on hover.
            using (var pn = new Pen(Fx.Fade(Fx.Mix(Color.FromArgb(113, 135, 160), accent, hover), alpha), 1.65f))
            {
                pn.StartCap = pn.EndCap = LineCap.Round;
                float ax = r.Right - 26 + (float)hover * 3, ay = r.Y + r.Height / 2f;
                g.DrawLines(pn, new[] { new PointF(ax - 3, ay - 5), new PointF(ax + 2, ay), new PointF(ax - 3, ay + 5) });
            }
        }

        void DrawMini(Graphics g)
        {
            cardRects.Clear();
            float w = ClientSize.Width; int count = Math.Min(views.Count, 5);
            if (count == 0) { using (var b = new SolidBrush(TextMute)) { string t = "还没有账号"; Txt(g, t, fEmptySub, b, w / 2 - Msr(g, t, fEmptySub).Width / 2, TitleHeight + 34); } return; }
            float slot = w / (float)count;
            for (int i = 0; i < count; i++)
            {
                var v = views[i]; var st = StatusOf(v.Account.Id); Color accent = AppPaths.Palette[((v.Account.ColorIndex % AppPaths.Palette.Length) + AppPaths.Palette.Length) % AppPaths.Palette.Length];
                float cx = slot * (i + .5f), cy = TitleHeight + 38f; float rad = 22f * (float)v.Press.Value * (float)(.96 + .04 * v.Selected.Value);
                cardRects[v.Account.Id] = new RectangleF(cx - slot / 2 + 4, TitleHeight + 6, slot - 8, ClientSize.Height - TitleHeight - 8);
                using (var grad = new LinearGradientBrush(new RectangleF(cx - rad - 1, cy - rad - 1, rad * 2 + 2, rad * 2 + 2), Fx.Mix(accent, Color.White, .17), Fx.Mix(accent, Color.Black, .15), 55f)) g.FillEllipse(grad, cx - rad, cy - rad, rad * 2, rad * 2);
                if (v.Selected.Value > .03) using (var p = new Pen(Fx.Alpha(accent, v.Selected.Value), 2.2f)) g.DrawEllipse(p, cx - rad - 3, cy - rad - 3, rad * 2 + 6, rad * 2 + 6);
                string num = (i + 1).ToString(); var ns = Msr(g, num, fNum);
                using (var b = new SolidBrush(Color.White)) Txt(g, num, fNum, b, cx - ns.Width / 2, cy - ns.Height / 2 - 1);
                Color dc = StatusColor(st, v.Account.Id == selectedId);
                using (var b = new SolidBrush(Color.FromArgb(18, 26, 40))) g.FillEllipse(b, cx + rad * .68f - 3.5f, cy + rad * .68f + 3.5f, 13.5f, 13.5f);
                using (var b = new SolidBrush(dc)) g.FillEllipse(b, cx + rad * .68f, cy + rad * .68f, 7, 7);
                string name = v.Account.DisplayName; if (name.Length > 7) name = name.Substring(0, 7) + "…";
                var sz = Msr(g, name, fTiny);
                using (var b = new SolidBrush(v.Selected.Value > .5 ? TextMain : TextDim)) Txt(g, name, fTiny, b, cx - sz.Width / 2, TitleHeight + 66);
            }
        }

        void DrawHeader(Graphics g)
        {
            var saved = g.Save();
            g.TranslateTransform(0, TitleHeight);
            float w = ClientSize.Width;
            if (logo != null)
            {
                var r = new RectangleF(28, 27, 52, 52);
                var st = g.Save();
                using (var clip = Round(r, 14f)) g.SetClip(clip);
                g.DrawImage(logo, r);
                g.Restore(st);
            }
            using (var b = new SolidBrush(TextMain)) Txt(g, "MuseDeck", fTitle, b, 96, 24);
            using (var b = new SolidBrush(TextDim)) Txt(g, "Muse 多开框  ·  官方 Windows 独立窗口  ·  点击账号打开或唤回", fSubtitle, b, 98, 59);

            int warm = WarmCount;
            string pillText = warm > 0 ? warm + " 个账号在线" : "全部休眠";
            var sz = Msr(g, pillText, fSmall);
            float pw = sz.Width + 42f, ph = 32f, px = w - 28 - pw, py = 37f;
            double om = Fx.Clamp01(onlineMix.Value), op = onlinePulse.Value;
            float ps = (float)(1 + .085 * op); float pcx = px + pw / 2f, pcy = py + ph / 2f;
            var pillRect = new RectangleF(pcx - pw * ps / 2f, pcy - ph * ps / 2f, pw * ps, ph * ps);
            using (var b = new SolidBrush(Fx.Mix(Color.FromArgb(20, 148, 163, 184), Color.FromArgb(22, 52, 211, 153), om))) Fill(g, b, pillRect, 16f);
            using (var p = new Pen(Fx.Mix(Color.FromArgb(42, 60, 82), Color.FromArgb(68, 52, 211, 153), om), 1f)) DrawRound(g, p, pillRect, 16f);
            if (op > .02) using (var halo = new Pen(Fx.Alpha(Good, op * .28), 2.2f)) DrawRound(g, halo, pillRect, 16f);
            using (var b = new SolidBrush(Fx.Mix(TextMute, Good, om))) g.FillEllipse(b, px + 13, py + 12, 8, 8);
            using (var b = new SolidBrush(Fx.Mix(TextDim, Color.FromArgb(167, 243, 208), om))) Txt(g, pillText, fSmall, b, px + 27, py + 7);
            using (var p = new Pen(Color.FromArgb(31, 44, 64), 1f)) g.DrawLine(p, 28, 96, w - 28, 96);
            if (searchAnim.Value > 0.02)
            {
                float a = (float)Fx.Smooth(searchAnim.Value);
                var sr = new RectangleF(44, 105, w - 88, 38);
                using (var b = new SolidBrush(Color.FromArgb((int)(235 * a), 15, 24, 39))) Fill(g, b, sr, 12f);
                using (var p = new Pen(Color.FromArgb((int)((searchBox.Focused ? 170 : 65) * a), 90, 154, 255), 1.1f)) DrawRound(g, p, sr, 12f);
                using (var p = new Pen(Fx.Alpha(TextDim, a), 1.5f))
                {
                    g.DrawEllipse(p, 60, 117, 9, 9); g.DrawLine(p, 67.2f, 124.2f, 72, 129);
                }
            }
            g.Restore(saved);
        }

        void DrawList(Graphics g)
        {
            cardRects.Clear();
            float w = ClientSize.Width;
            int bottom = FooterTop;
            var shown = FilteredViews();
            if (views.Count == 0)
            {
                float cy = (ListTop + bottom) / 2f - 24;
                string a = "还没有账号";
                string s = "点击下方「添加账号」，用原切换器登录后会出现在这里";
                using (var b = new SolidBrush(TextMain)) Txt(g, a, fEmptyTitle, b, w / 2f - Msr(g, a, fEmptyTitle).Width / 2f, cy);
                using (var b = new SolidBrush(TextMute)) Txt(g, s, fEmptySub, b, w / 2f - Msr(g, s, fEmptySub).Width / 2f, cy + 38);
                return;
            }
            if (shown.Count == 0)
            {
                string a = "没有找到匹配的账号";
                string s = "换一个名称或标签关键词，或按 Esc 关闭搜索";
                using (var b = new SolidBrush(TextDim)) Txt(g, a, fEmptyTitle, b, w / 2f - Msr(g, a, fEmptyTitle).Width / 2f, (EffectiveListTop + bottom) / 2f - 24);
                using (var b = new SolidBrush(TextMute)) Txt(g, s, fEmptySub, b, w / 2f - Msr(g, s, fEmptySub).Width / 2f, (EffectiveListTop + bottom) / 2f + 14);
                return;
            }
            int top = EffectiveListTop;
            float maxScroll = (float)MaxScroll;
            if (scroll.Target > maxScroll) scroll.Target = maxScroll;
            if (scroll.Value > maxScroll + 1) scroll.Snap(Math.Min(scroll.Value, maxScroll));
            double off = Fx.Clamp(scroll.Value, 0, maxScroll);
            var stateSave = g.Save();
            g.SetClip(new RectangleF(0, top - 2, w, bottom - top + 2));
            double reveal = Fx.Clamp01(listReveal.Value);
            if (reveal < .999) g.TranslateTransform(0, (float)((1 - Fx.EaseOutCubic(reveal)) * 20));
            float x = 24f, cw = w - 48f;
            // A single accent light-band follows the selected account between cards.
            var selectedView = ViewOf(selectedId);
            int selIndex = selectedView == null ? -1 : shown.IndexOf(selectedView);
            if (selIndex >= 0 && !state.MiniMode)
            {
                float target = top + selIndex * CardStride + CardHeight / 2f - (float)off;
                if (!selectionBarInit || Math.Abs(selectionBar.Target - target) > 200) { selectionBar.Target = target; selectionBar.Snap(target); selectionBarInit = true; }
                else selectionBar.Target = target;
                float sy = (float)selectionBar.Value;
                Color sa = AppPaths.Palette[((selectedView.Account.ColorIndex % AppPaths.Palette.Length) + AppPaths.Palette.Length) % AppPaths.Palette.Length];
                using (var b = new SolidBrush(sa)) Fill(g, b, new RectangleF(14f, sy - 22f, 4f, 44f), 2f);
                using (var b = new SolidBrush(Fx.Alpha(sa, .18))) Fill(g, b, new RectangleF(12.5f, sy - 25f, 7f, 50f), 3.5f);
            }
            for (int i = 0; i < shown.Count; i++)
            {
                var v = shown[i];
                float y = top + i * CardStride - (float)off;
                var r = new RectangleF(x, y, cw, CardHeight);
                cardRects[v.Account.Id] = r;
                if (r.Bottom < top - 4 || r.Top > bottom + 4) continue;
                DrawCard(g, v, r, views.IndexOf(v));
            }
            g.Restore(stateSave);
            if (maxScroll > 1)
            {
                float trackX = w - 13f, trackY = top + 8, trackH = bottom - top - 16;
                using (var b = new SolidBrush(Color.FromArgb(28, 42, 62))) Fill(g, b, new RectangleF(trackX, trackY, 3f, trackH), 1.5f);
                float contentH = shown.Count * CardStride - CardGap;
                float thumbH = Math.Max(36f, trackH * (bottom - top) / contentH);
                float thumbY = trackY + (trackH - thumbH) * ((float)off / maxScroll);
                using (var b = new SolidBrush(Color.FromArgb(109, 136, 178))) Fill(g, b, new RectangleF(trackX, thumbY, 3f, thumbH), 1.5f);
            }
        }

        void DrawCard(Graphics g, AccountView v, RectangleF r, int index)
        {
            var st = StatusOf(v.Account.Id);
            Color accent = AppPaths.Palette[((v.Account.ColorIndex % AppPaths.Palette.Length) + AppPaths.Palette.Length) % AppPaths.Palette.Length];
            float press = (float)v.Press.Value;
            double hover = v.Hover.Value, sel = v.Selected.Value;
            float lift = (float)hover * 2.2f;
            var rr = new RectangleF(r.X + r.Width * (1f - press) / 2f, r.Y - lift + r.Height * (1f - press) / 2f, r.Width * press, r.Height * press);
            if (dragging && draggingId == v.Account.Id) { rr.Inflate(3, 3); sel = 1; }
            if (sel > .02) using (var glow = new SolidBrush(Fx.Alpha(accent, sel * .075))) Fill(g, glow, new RectangleF(rr.X - 2, rr.Y - 1, rr.Width + 4, rr.Height + 4), 20f);
            Color fill = Fx.Mix(Card, Color.FromArgb(28, 41, 62), hover * 0.9);
            fill = Fx.Mix(fill, Fx.Mix(Card, accent, 0.11), sel);
            using (var b = new SolidBrush(fill)) Fill(g, b, rr, 18f);
            if (sel > 0.005)
            {
                using (var p = new Pen(Fx.Mix(Color.FromArgb(31, 45, 65), accent, sel), 1.35f)) DrawRound(g, p, rr, 18f);
            }
            else if (hover > 0.02)
                using (var p = new Pen(Fx.Alpha(Color.FromArgb(76, 97, 128), hover * 0.85), 1f)) DrawRound(g, p, rr, 18f);
            else
                using (var p = new Pen(Color.FromArgb(29, 42, 61), 1f)) DrawRound(g, p, rr, 18f);

            // Click acknowledgement: a soft accent ripple radiates from the pointer and fades inside the card.
            double rv = Fx.Clamp01(v.Pulse.Value);
            if (rv > .001 && rv < .995 && v.RippleAt.X > 0)
            {
                var savedClip = g.Save();
                using (var cp = Round(rr, 18f)) g.SetClip(cp, CombineMode.Intersect);
                float radius = 16f + (float)Fx.EaseOutCubic(rv) * 148f;
                float ra = (float)((1 - rv) * (1 - rv) * .46);
                using (var rb = new SolidBrush(Fx.Alpha(accent, ra * .22))) g.FillEllipse(rb, v.RippleAt.X - radius, v.RippleAt.Y - radius, radius * 2, radius * 2);
                using (var rp = new Pen(Fx.Alpha(Fx.Mix(accent, Color.White, .25), ra), 1.6f)) g.DrawEllipse(rp, v.RippleAt.X - radius, v.RippleAt.Y - radius, radius * 2, radius * 2);
                g.Restore(savedClip);
            }

            float cy = rr.Y + rr.Height / 2f;
            float ir = 24f * (float)v.IconScale.Value + (float)sel * 1.5f;
            var icon = new RectangleF(rr.X + 42 - ir, cy - ir, ir * 2, ir * 2);
            using (var grad = new LinearGradientBrush(new RectangleF(icon.X - 1, icon.Y - 1, icon.Width + 2, icon.Height + 2), Fx.Mix(accent, Color.White, .17), Fx.Mix(accent, Color.Black, .15), 55f)) g.FillEllipse(grad, icon);
            if (sel > .05) using (var glow = new Pen(Fx.Alpha(accent, sel * .30), 2.4f)) g.DrawEllipse(glow, icon.X - 3f, icon.Y - 3f, icon.Width + 6f, icon.Height + 6f);
            string num = (index + 1).ToString();
            var ns = Msr(g, num, fNum);
            using (var b = new SolidBrush(Color.White)) Txt(g, num, fNum, b, icon.X + icon.Width / 2f - ns.Width / 2f, cy - ns.Height / 2f - 1f);

            Color dotColor = StatusColor(st, v.Account.Id == selectedId);
            float pulse = st == InstanceStatus.Starting ? .68f + .32f * (float)Math.Sin(spinner * 2.1) : 1f;
            float dx = icon.X + icon.Width * .84f - 5.2f, dy = icon.Y + icon.Height * .84f - 5.2f;
            using (var b = new SolidBrush(Color.FromArgb(18, 26, 40))) g.FillEllipse(b, dx - 2.2f, dy - 2.2f, 14.8f, 14.8f);
            using (var b = new SolidBrush(Fx.Alpha(dotColor, pulse))) g.FillEllipse(b, dx, dy, 10.4f, 10.4f);

            float tx = rr.X + 80f;
            using (var b = new SolidBrush(TextMain)) Txt(g, v.Account.DisplayName, fName, b, tx, cy - 29f);
            if (!string.IsNullOrEmpty(v.Account.Tag))
            {
                var nsz = Msr(g, v.Account.DisplayName, fName);
                float tagX = tx + nsz.Width + 5, tagW = Msr(g, v.Account.Tag, fTiny).Width + 15;
                if (tagX + tagW < rr.Right - 140)
                {
                    using (var b = new SolidBrush(Fx.Alpha(accent, .16))) Fill(g, b, new RectangleF(tagX, cy - 26f, tagW, 21f), 8f);
                    using (var p = new Pen(Fx.Alpha(accent, .42), 1f)) DrawRound(g, p, new RectangleF(tagX, cy - 26f, tagW, 21f), 8f);
                    using (var b = new SolidBrush(Fx.Mix(accent, Color.White, .35))) Txt(g, v.Account.Tag, fTiny, b, tagX + 7.5f, cy - 24.5f);
                }
            }
            using (var b = new SolidBrush(st == InstanceStatus.Running ? Fx.Mix(dotColor, Color.FromArgb(226, 232, 240), .34) : StatusColor(st, false))) Txt(g, StatusLine(v, st), fStatus, b, tx + 1f, cy + 3f);
            string detail = DetailLine(v, st);
            using (var b = new SolidBrush(TextMute)) Txt(g, detail, fTiny, b, tx + 1f, cy + 23f);

            // Action pill on the right.
            float pillW = 78f, pillH = 34f, pillX = rr.Right - 124f, pillY = cy - pillH / 2f;
            var pill = new RectangleF(pillX, pillY, pillW, pillH);
            string action = st == InstanceStatus.Running ? "唤 回" : st == InstanceStatus.Starting ? "启动中" : st == InstanceStatus.Crashed ? "重 试" : "启 动";
            if (st == InstanceStatus.Running)
            {
                double rm = Fx.Clamp01(v.RunMix.Value);
                Color hot = Fx.Mix(accent, Color.White, .06);
                using (var b = new SolidBrush(Fx.Mix(Color.FromArgb(24, 90, 154, 255), hot, rm))) Fill(g, b, pill, pillH / 2f);
                if (hover > .02) using (var ov = new SolidBrush(Color.FromArgb((int)(34 * hover), 255, 255, 255))) Fill(g, ov, pill, pillH / 2f);
                using (var b = new SolidBrush(Fx.Mix(Color.FromArgb(155, 190, 245), Color.White, rm))) Txt(g, action, fPill, b, pillX + (pillW - Msr(g, action, fPill).Width) / 2f, pillY + 9f);
            }
            else if (st == InstanceStatus.Starting)
            {
                using (var b = new SolidBrush(Color.FromArgb(51, 40, 31, 9))) Fill(g, b, pill, pillH / 2f);
                using (var p = new Pen(Color.FromArgb(87, 251, 191, 36), 1f)) DrawRound(g, p, pill, pillH / 2f);
                using (var p = new Pen(Warn, 1.7f)) { p.StartCap = LineCap.Round; g.DrawArc(p, pillX + 11, pillY + 11, 12, 12, (float)(spinner * 180 / Math.PI), 220); }
                using (var b = new SolidBrush(Color.FromArgb(253, 230, 138))) Txt(g, action, fPill, b, pillX + 28, pillY + 9f);
            }
            else
            {
                Color pc = st == InstanceStatus.Crashed ? Bad : Color.FromArgb(133, 168, 232);
                using (var b = new SolidBrush(st == InstanceStatus.Crashed ? Color.FromArgb(36, 248, 113, 113) : Color.FromArgb(24, 90, 154, 255))) Fill(g, b, pill, pillH / 2f);
                if (hover > .02) using (var ov = new SolidBrush(Color.FromArgb((int)(24 * hover), 255, 255, 255))) Fill(g, ov, pill, pillH / 2f);
                using (var p = new Pen(st == InstanceStatus.Crashed ? Color.FromArgb(94, 248, 113, 113) : Color.FromArgb(70, 133, 168, 232), 1f)) DrawRound(g, p, pill, pillH / 2f);
                using (var b = new SolidBrush(pc)) Txt(g, action, fPill, b, pillX + (pillW - Msr(g, action, fPill).Width) / 2f, pillY + 9f);
            }
            // Pin star: clickable at the far right of the card.
            if (v.Account.Pinned) Star(g, new PointF(rr.Right - 24f, cy), 7.4f * (float)v.PinScale.Value, Color.FromArgb(251, 191, 36));
            else if (hover > .08) Star(g, new PointF(rr.Right - 24f, cy), 7.0f, Fx.Alpha(Color.FromArgb(148, 163, 184), hover * .55));
        }

        string StatusLine(AccountView v, InstanceStatus st)
        {
            if (st == InstanceStatus.Running) return v.Account.Id == selectedId ? "当前账号 · 官方独立窗口已打开" : "后台在线 · 点击唤回它的独立窗口";
            if (st == InstanceStatus.Starting) return "正在冷启动官方副本…";
            if (st == InstanceStatus.Crashed) return "启动异常 · 点击重试";
            return "已保存 · 未启动";
        }

        string DetailLine(AccountView v, InstanceStatus st)
        {
            if (st == InstanceStatus.Running) return v.Account.Id == selectedId ? "独立账号数据，可直接在官方窗口里聊天和读写本地文件" : "仍在后台在线；其他账号的窗口互不影响";
            if (st == InstanceStatus.Starting) return "正在加载该账号自己的官方配置与登录状态";
            if (st == InstanceStatus.Crashed) { string e = manager.ErrorOf(v.Account.Id); return string.IsNullOrEmpty(e) ? "仅此账号受影响，点击重新冷启动" : e; }
            return "点击启动；不占用运行内存，登录状态仍保存在本机";
        }

        Color StatusColor(InstanceStatus st, bool selected)
        {
            if (st == InstanceStatus.Running) return selected ? Good : Accent;
            if (st == InstanceStatus.Starting) return Warn;
            if (st == InstanceStatus.Crashed) return Bad;
            return Color.FromArgb(100, 116, 139);
        }

        void DrawFooter(Graphics g)
        {
            float w = ClientSize.Width, h = ClientSize.Height;
            using (var p = new Pen(Color.FromArgb(28, 41, 60), 1f)) g.DrawLine(p, 28, FooterTop + 2, w - 28, FooterTop + 2);
            float y = h - 132f, gap = 12f, margin = 24f;
            float bw = (w - margin * 2 - gap) / 2f, bh = 46f;
            var add = new RectangleF(margin, y, bw, bh);
            float ah = (float)hoverAdd.Value; float asc = (float)addPress.Value;
            var ar = new RectangleF(add.X + add.Width * (1 - asc) / 2, add.Y + add.Height * (1 - asc) / 2, add.Width * asc, add.Height * asc);
            using (var b = new SolidBrush(Fx.Mix(Color.FromArgb(22, 34, 53), Color.FromArgb(30, 49, 77), ah))) Fill(g, b, ar, 15f);
            using (var p = new Pen(Fx.Mix(Color.FromArgb(63, 88, 124), Accent, ah), 1f)) DrawRound(g, p, ar, 15f);
            using (var p = new Pen(Accent, 1.9f))
            {
                float px = ar.X + 26f, py = ar.Y + ar.Height / 2f; p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, px - 6, py, px + 6, py); g.DrawLine(p, px, py - 6, px, py + 6);
            }
            using (var b = new SolidBrush(Color.FromArgb(221, 232, 247))) Txt(g, "添加账号", fButton, b, ar.X + 45, ar.Y + 11);
            using (var b = new SolidBrush(TextMute)) Txt(g, "通过原切换器登录", fTiny, b, ar.Right - Msr(g, "通过原切换器登录", fTiny).Width - 16, ar.Y + 17);

            var mode = new RectangleF(margin + bw + gap, y, bw, bh);
            float mh = (float)hoverMode.Value; float msc = (float)modePress.Value * (float)(1 + .045 * Math.Max(0, modePulse.Value));
            var mr = new RectangleF(mode.X + mode.Width * (1 - msc) / 2, mode.Y + mode.Height * (1 - msc) / 2, mode.Width * msc, mode.Height * msc);
            using (var b = new SolidBrush(Fx.Mix(Color.FromArgb(22, 34, 53), Color.FromArgb(30, 46, 73), mh))) Fill(g, b, mr, 15f);
            using (var p = new Pen(Fx.Mix(Color.FromArgb(47, 66, 95), Color.FromArgb(86, 119, 163), mh), 1f)) DrawRound(g, p, mr, 15f);
            float ix = mr.X + 25f, iy = mr.Y + mr.Height / 2f;
            using (var p = new Pen(Fx.Mix(Accent, Color.White, mh), 1.9f))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                g.DrawLine(p, ix - 7, iy - 5, ix + 4, iy - 5); g.DrawLine(p, ix - 4, iy, ix + 7, iy); g.DrawLine(p, ix - 7, iy + 5, ix + 4, iy + 5);
                using (var b = new SolidBrush(Color.FromArgb(23, 35, 54))) { g.FillEllipse(b, ix - 1, iy - 8, 5, 5); g.FillEllipse(b, ix - 6, iy - 3, 5, 5); g.FillEllipse(b, ix - 1, iy + 2, 5, 5); }
            }
            string modeLabel = state.MaxWarm == 1 ? "单开省资源 · 最多 1 个" : "多开常驻 · 最多 " + state.MaxWarm + " 个";
            using (var b = new SolidBrush(Color.FromArgb(213, 223, 238))) Txt(g, modeLabel, fButton, b, mr.X + 45, mr.Y + 12);
            using (var p = new Pen(TextDim, 1.6f)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLines(p, new[] { new PointF(mr.Right - 31, iy - 4), new PointF(mr.Right - 26, iy), new PointF(mr.Right - 31, iy + 4) }); }

            // Resource / notice line.
            float ry = h - 69f;
            float na = (float)Fx.Clamp01(noticeAlpha.Value);
            if (!string.IsNullOrEmpty(notice) && na > .01)
            {
                float nrise = (float)((1 - Fx.EaseOutCubic(na)) * 5);
                using (var dot = new SolidBrush(Fx.Alpha(Accent, na))) g.FillEllipse(dot, 31, ry + 5 + nrise, 6, 6);
                using (var b = new SolidBrush(Color.FromArgb((int)(218 * na), 178, 203, 240))) Txt(g, notice, fSmall, b, 45, ry + nrise);
            }
            else
            {
                using (var b = new SolidBrush(WarmCount > 0 ? Good : Color.FromArgb(100, 116, 139))) g.FillEllipse(b, 31, ry + 4, 7, 7);
                string online = "在线 " + WarmCount + " / " + state.MaxWarm;
                using (var b = new SolidBrush(TextDim)) Txt(g, online, fSmall, b, 46, ry);
                string mem;
                if (WarmCount == 0) mem = "全部休眠 · 不占用官方进程内存";
                else if (memoryMb < 0) mem = "正在统计官方进程内存…";
                else mem = "官方进程树约 " + (memoryMb >= 1024 ? (memoryMb / 1024.0).ToString("0.0") + " GB" : ((int)memoryMb) + " MB");
                using (var b = new SolidBrush(TextMute)) Txt(g, mem, fSmall, b, w - 30 - Msr(g, mem, fSmall).Width, ry);
            }
            string hint = "每个账号使用独立官方副本与数据目录  ·  关闭多开框时可选择最小化到托盘继续在线";
            using (var b = new SolidBrush(Color.FromArgb(78, 94, 119))) Txt(g, hint, fTiny, b, w / 2f - Msr(g, hint, fTiny).Width / 2f, h - 43);
        }

        // ------------------------------------------------------------------
        // Input, context menus and account commands
        // ------------------------------------------------------------------
        void ShowNotice(string text)
        {
            notice = Loc.Auto(text ?? "");
            noticeUntil = DateTime.UtcNow.AddSeconds(3.4);
            noticeAlpha.Snap(0); noticeAlpha.Target = 1;
            Invalidate();
        }

        void OpenCloseSheet()
        {
            if (closeSheetOpen || finalCleanupDone) return;
            if (state.MiniMode || windowFx == WindowFx.MiniCollapse)
            {
                openSheetAfterExpand = true;
                if (windowFx != WindowFx.MiniCollapse) ToggleMini();
                return;
            }
            closeSheetOpen = true; pendingCloseAction = null; overlayHover = null; overlayPressed = null;
            overlayAnim.Target = 1;
            hoverTarget = null; pressedTarget = null; titleHover = null; titlePressed = null; dragging = false; draggingId = null;
            titleGlow.Target = 0;
            foreach (var v in views) { v.Hover.Target = 0; v.Press.Target = 1; }
            hoverAdd.Target = hoverMode.Target = 0; searchBox.Visible = false; Focus();
            Invalidate();
        }

        void ChooseCloseAction(string id)
        {
            if (!closeSheetOpen || pendingCloseAction != null) return;
            // Stopping every managed instance is destructive and never the
            // default: it needs a second, explicit confirmation (Cancel is
            // the default button) before anything is terminated.
            if (id == "exit" && ClosePolicy.RequiresStopAllConfirmation(WarmCount, true) && !ConfirmStopAll()) return;
            pendingCloseAction = id; overlayAnim.Target = 0;
        }

        bool ConfirmStopAll()
        {
            string msg = Loc.T(
                "确定要退出全部 " + WarmCount + " 个官方 Muse 账号吗？\n\n正在工作的实例会被停止，未保存的输入或正在执行的任务可能中断。只想关掉多开框的话，请选「最小化到托盘」，账号会继续在线。",
                "Exit all " + WarmCount + " official Muse account(s)?\n\nWorking instances will be stopped; unsaved input or running tasks may be interrupted. To only close MuseDeck, choose Minimize to tray instead and accounts stay online.");
            return MessageBox.Show(this, msg, Loc.T("退出全部账号？", "Exit all accounts?"),
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.OK;
        }

        string HitTest(Point p)
        {
            string tb = TitleButtonAt(p);
            if (tb != null) return "title:" + tb;
            if (state.MiniMode)
            {
                foreach (var kv in cardRects) if (kv.Value.Contains(p)) return "acct:" + kv.Key;
                return null;
            }
            int bottom = FooterTop;
            if (p.Y >= EffectiveListTop && p.Y <= bottom)
                foreach (var kv in cardRects)
                    if (kv.Value.Contains(p))
                    {
                        if (p.X >= kv.Value.Right - 42) return "pin:" + kv.Key;
                        return "acct:" + kv.Key;
                    }
            float w = ClientSize.Width, h = ClientSize.Height, y = h - 132f, gap = 12f, margin = 24f, bw = (w - margin * 2 - gap) / 2f;
            if (new RectangleF(margin, y, bw, 46).Contains(p)) return "add";
            if (new RectangleF(margin + bw + gap, y, bw, 46).Contains(p)) return "mode";
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (closeSheetOpen)
            {
                string sh = SheetHit(e.Location); if (sh == "none") sh = null;
                if (sh != overlayHover)
                {
                    overlayHover = sh;
                    sheetTrayHover.Target = sh == "tray" ? 1 : 0; sheetExitHover.Target = sh == "exit" ? 1 : 0; sheetCancelHover.Target = sh == "cancel" ? 1 : 0;
                    Invalidate();
                }
                Cursor = sh != null ? Cursors.Hand : Cursors.Default;
                return;
            }
            if (dragging && pressedTarget != null && pressedTarget.StartsWith("acct:"))
            {
                dragPoint = e.Location;
                var v = ViewOf(draggingId);
                if (v != null && string.IsNullOrEmpty(searchQuery))
                {
                    int old = views.IndexOf(v);
                    double off = Fx.Clamp(scroll.Value, 0, MaxScroll);
                    int target = (int)Math.Floor((e.Y - EffectiveListTop + off + CardGap / 2.0) / CardStride);
                    target = Math.Max(0, Math.Min(views.Count - 1, target));
                    if (target != old)
                    {
                        views.RemoveAt(old); views.Insert(target, v);
                        state.Accounts.Remove(v.Account); state.Accounts.Insert(target, v.Account);
                        selectionBarInit = false; ScrollToReveal(v);
                    }
                }
                Cursor = Cursors.SizeAll;
                Invalidate();
                return;
            }
            if (pressedTarget != null && pressedTarget.StartsWith("acct:") && e.Button == MouseButtons.Left && string.IsNullOrEmpty(searchQuery))
            {
                if (Math.Abs(e.X - dragStart.X) + Math.Abs(e.Y - dragStart.Y) > 7)
                {
                    dragging = true; draggingId = pressedTarget.Substring(5); dragPoint = e.Location;
                    Cursor = Cursors.SizeAll; Invalidate(); return;
                }
            }
            string hit = HitTest(e.Location);
            string th = hit != null && hit.StartsWith("title:") ? hit.Substring(6) : null;
            titleGlow.Target = th != null ? 1 : 0;
            if (th != titleHover) { titleHover = th; Invalidate(); }
            if (hit == hoverTarget) return;
            hoverTarget = hit;
            foreach (var v in views) v.Hover.Target = (hit == "acct:" + v.Account.Id || hit == "pin:" + v.Account.Id) ? 1 : 0;
            hoverAdd.Target = hit == "add" ? 1 : 0;
            hoverMode.Target = hit == "mode" ? 1 : 0;
            Cursor = hit != null ? (th == null ? Cursors.Hand : Cursors.Default) : Cursors.Default;
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (closeSheetOpen)
            {
                overlayHover = null; overlayPressed = null;
                sheetTrayHover.Target = sheetExitHover.Target = sheetCancelHover.Target = 0;
                sheetTrayPress.Target = sheetExitPress.Target = sheetCancelPress.Target = 1; Cursor = Cursors.Default; return;
            }
            hoverTarget = null; pressedTarget = null; titleHover = null; titlePressed = null;
            titleGlow.Target = 0;
            foreach (var v in views) { v.Hover.Target = 0; v.Press.Target = 1; }
            hoverAdd.Target = hoverMode.Target = 0; addPress.Target = modePress.Target = 1;
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (closeSheetOpen)
            {
                if (e.Button == MouseButtons.Left)
                {
                    string sh = SheetHit(e.Location);
                    if (sh != null && sh != "none")
                    {
                        overlayPressed = sh; overlayHover = sh;
                        if (sh == "tray") sheetTrayPress.Target = .965; else if (sh == "exit") sheetExitPress.Target = .965; else sheetCancelPress.Target = .965;
                        Invalidate();
                    }
                }
                return;
            }
            string hit = HitTest(e.Location);
            if (e.Button == MouseButtons.Left && hit != null && hit.StartsWith("title:")) { titlePressed = hit.Substring(6); titleGlow.Target = 1; Invalidate(); return; }
            if (e.Button == MouseButtons.Right)
            {
                if (hit != null && hit.StartsWith("acct:")) ShowAccountMenu(hit.Substring(5));
                else if (hit != null && hit.StartsWith("pin:")) ShowAccountMenu(hit.Substring(4));
                else if (hit == "mode") ShowModeMenu();
                return;
            }
            if (e.Button != MouseButtons.Left || hit == null) return;
            pressedTarget = hit;
            if (hit.StartsWith("acct:"))
            {
                var v = ViewOf(hit.Substring(5)); if (v != null) { v.Press.Target = .972; v.RippleAt = e.Location; }
                dragStart = e.Location; dragPoint = e.Location; draggingId = hit.Substring(5);
            }
            else if (hit.StartsWith("pin:")) { var v = ViewOf(hit.Substring(4)); if (v != null) v.Press.Target = .972; }
            else if (hit == "add") addPress.Target = .965;
            else if (hit == "mode") modePress.Target = .965;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (closeSheetOpen)
            {
                if (e.Button != MouseButtons.Left) return;
                string overWas = overlayPressed; overlayPressed = null;
                sheetTrayPress.Target = sheetExitPress.Target = sheetCancelPress.Target = 1;
                string shNow = SheetHit(e.Location);
                if (overWas != null && shNow == overWas) ChooseCloseAction(overWas);
                Invalidate(); return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (dragging)
            {
                dragging = false; draggingId = null; pressedTarget = null; Cursor = Cursors.Default;
                foreach (var v in views) v.Press.Target = 1;
                SaveState(); ShowNotice("已调整账号顺序"); Invalidate(); return;
            }
            string was = pressedTarget; pressedTarget = null; draggingId = null;
            if (titlePressed != null)
            {
                string tp = titlePressed; titlePressed = null;
                string hitTitle = HitTest(e.Location);
                if (hitTitle == "title:" + tp) HandleTitleAction(tp);
                Invalidate(); return;
            }
            addPress.Target = modePress.Target = 1;
            foreach (var v in views) v.Press.Target = 1;
            string hit = HitTest(e.Location);
            if (was == null || was != hit) { Invalidate(); return; }
            if (hit == "add") ShowAddGuide();
            else if (hit == "mode") CycleMode();
            else if (hit.StartsWith("pin:")) TogglePin(hit.Substring(4));
            else if (hit.StartsWith("acct:")) { var ign = ActivateAsync(hit.Substring(5)); }
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (closeSheetOpen) return;
            double max = MaxScroll;
            if (max <= 0) return;
            scroll.Target = Fx.Clamp(scroll.Target - e.Delta * 0.55, 0, max);
        }

        void ScrollToReveal(AccountView v)
        {
            int idx = FilteredViews().IndexOf(v); if (idx < 0) return;
            double top = EffectiveListTop + idx * CardStride - scroll.Target;
            if (top < EffectiveListTop) scroll.Target = idx * CardStride;
            else if (top + CardHeight > FooterTop) scroll.Target = idx * CardStride - (FooterTop - EffectiveListTop - CardHeight);
            scroll.Target = Fx.Clamp(scroll.Target, 0, MaxScroll);
        }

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

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (closeSheetOpen)
            {
                if (e.KeyCode == Keys.Escape) ChooseCloseAction("cancel");
                else if (e.KeyCode == Keys.Enter) ChooseCloseAction("tray"); // safe default: keep instances running
                e.Handled = true; e.SuppressKeyPress = true; return;
            }
            if (e.Control && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9)
            {
                int idx = e.KeyCode - Keys.D1;
                if (idx < views.Count) { var ign = ActivateAsync(views[idx].Account.Id); e.Handled = true; }
            }
            else if (e.KeyCode == Keys.Escape)
            {
                if (searchAnim.Target > .5 || searchBox.Focused)
                {
                    searchAnim.Target = 0; Focus(); searchBox.Visible = false; RestoreSearchPlaceholder(); selectionBarInit = false; Invalidate(); e.Handled = true; return;
                }
                hoverTarget = null; pressedTarget = null;
                foreach (var v in views) { v.Hover.Target = 0; v.Press.Target = 1; }
                hoverAdd.Target = hoverMode.Target = 0; Invalidate();
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                searchAnim.Target = 1; searchAnim.Snap(1); selectionBarInit = false;
                BeginInvoke((Action)delegate { searchPlaceholder = false; searchBox.Text = ""; searchBox.ForeColor = TextMain; searchBox.Visible = true; searchBox.Focus(); });
                e.Handled = true; Invalidate();
            }
        }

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

        static void Txt(Graphics g, string text, Font font, Brush brush, float x, float y)
        {
            g.DrawString(Loc.Auto(text), font, brush, x, y);
        }
        static SizeF Msr(Graphics g, string text, Font font) { return g.MeasureString(Loc.Auto(text), font); }
        static GraphicsPath Round(RectangleF r, float radius)
        {
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            var p = new GraphicsPath();
            if (d <= .1f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        static void Fill(Graphics g, Brush b, RectangleF r, float rad) { using (var p = Round(r, rad)) g.FillPath(b, p); }
        static void DrawRound(Graphics g, Pen pen, RectangleF r, float rad) { using (var p = Round(r, rad)) g.DrawPath(pen, p); }
        static void Star(Graphics g, PointF c, float outer, Color color)
        {
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5;
                float rad = i % 2 == 0 ? outer : outer * .45f;
                pts[i] = new PointF(c.X + (float)Math.Cos(a) * rad, c.Y + (float)Math.Sin(a) * rad);
            }
            using (var b = new SolidBrush(color)) g.FillPolygon(b, pts);
        }
    }
}
