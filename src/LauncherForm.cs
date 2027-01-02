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

    internal sealed partial class LauncherForm : Form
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

    }
}
