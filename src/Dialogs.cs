using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MuseLaunchpad
{
    internal enum CloseChoice { Tray, ExitAll, Cancel }
    internal enum UpdateChoice { None, OpenGitHub, Later, Skip }

    internal sealed class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Color.FromArgb(38, 54, 80); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(38, 54, 80); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(38, 54, 80); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(59, 130, 246); } }
        public override Color MenuBorder { get { return Color.FromArgb(51, 65, 85); } }
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(24, 31, 45); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(24, 31, 45); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(24, 31, 45); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(24, 31, 45); } }
        public override Color SeparatorDark { get { return Color.FromArgb(45, 58, 78); } }
        public override Color SeparatorLight { get { return Color.FromArgb(24, 31, 45); } }
    }

    internal abstract class DarkDialog : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        readonly Timer reveal = new Timer { Interval = 15 };
        readonly Stopwatch revealClock = new Stopwatch();
        Point revealTarget;
        bool revealClosing, allowNativeClose;
        DialogResult pendingResult;
        protected readonly int ChromeHeight = 40;

        protected DarkDialog(string caption, int width, int height)
        {
            Text = caption;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(width, height);
            BackColor = Color.FromArgb(19, 25, 37);
            ForeColor = Color.FromArgb(237, 242, 250);
            Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Regular, GraphicsUnit.Point);
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left && e.Y <= ChromeHeight) { ReleaseCapture(); SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero); } };
            KeyPreview = true;
            reveal.Tick += delegate
            {
                if (!revealClosing)
                {
                    double t = Math.Min(1, revealClock.Elapsed.TotalSeconds / 0.24);
                    double eased = Fx.EaseOutCubic(t);
                    Opacity = eased;
                    Location = new Point(revealTarget.X, revealTarget.Y + (int)Math.Round((1 - eased) * 14));
                    if (t >= 1) { reveal.Stop(); Opacity = 1; Location = revealTarget; }
                }
                else
                {
                    double t = Math.Min(1, revealClock.Elapsed.TotalSeconds / 0.16);
                    double eased = Fx.EaseInCubic(t);
                    Opacity = Math.Max(0.01, 1 - eased);
                    Location = new Point(revealTarget.X, revealTarget.Y + (int)Math.Round(eased * 9));
                    if (t >= 1)
                    {
                        reveal.Stop(); allowNativeClose = true;
                        DialogResult = pendingResult;
                        Close();
                    }
                }
            };
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, sizeof(int)); int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)); } catch { }
        }
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!Loc.English) return;
            Text = Loc.Auto(Text);
            LocalizeControls(Controls);
        }
        static void LocalizeControls(Control.ControlCollection controls)
        {
            foreach (Control c in controls)
            {
                if (c is Label || c is Button) c.Text = Loc.Auto(c.Text);
                if (c.HasChildren) LocalizeControls(c.Controls);
            }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            revealClosing = false; allowNativeClose = false;
            revealTarget = Location; Opacity = 0.01; Location = new Point(revealTarget.X, revealTarget.Y + 14);
            revealClock.Restart(); reveal.Start();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!allowNativeClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (!revealClosing)
                {
                    pendingResult = DialogResult; revealClosing = true; revealTarget = Location;
                    revealClock.Restart(); reveal.Start();
                }
                return;
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) { if (disposing) reveal.Dispose(); base.Dispose(disposing); }

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Color.FromArgb(44, 58, 82))) e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            using (var p = new Pen(Color.FromArgb(34, 46, 66))) e.Graphics.DrawLine(p, 1, ChromeHeight, ClientSize.Width - 2, ChromeHeight);
            using (var f = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point))
            using (var b = new SolidBrush(Color.FromArgb(220, 229, 243))) e.Graphics.DrawString(Loc.Auto(Text), f, b, 20, 11);
            DrawClose(e.Graphics);
        }

        protected virtual void DrawClose(Graphics g)
        {
            var r = new Rectangle(ClientSize.Width - 42, 5, 32, 30);
            using (var b = new SolidBrush(Color.FromArgb(30, 39, 56))) g.FillRectangle(b, r);
            using (var p = new Pen(Color.FromArgb(148, 163, 184), 1.5f))
            {
                g.DrawLine(p, r.X + 11, r.Y + 10, r.X + 21, r.Y + 20);
                g.DrawLine(p, r.X + 21, r.Y + 10, r.X + 11, r.Y + 20);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && e.Y < ChromeHeight && e.X >= ClientSize.Width - 48 && e.X <= ClientSize.Width - 2)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            }
        }

        protected static Button MakeButton(string text, int x, int y, int width, int height, bool primary)
        {
            var b = new Button
            {
                Text = text,
                Bounds = new Rectangle(x, y, width, height),
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Color.FromArgb(59, 130, 246) : Color.FromArgb(32, 43, 62),
                ForeColor = primary ? Color.White : Color.FromArgb(203, 213, 225),
                TabStop = true,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(84, 148, 255) : Color.FromArgb(42, 56, 80);
            return b;
        }
    }

    internal sealed class RenameDialog : DarkDialog
    {
        readonly TextBox box, tagBox;
        public string Value { get { return box.Text; } }
        public string TagValue { get { return tagBox.Text; } }
        public RenameDialog(string current, string tag) : base("编辑账号名称与标签", 390, 252)
        {
            var label = new Label { Text = "多开框里的显示名称（不会修改 Muse 账号本身）", AutoSize = false, Bounds = new Rectangle(22, 56, 346, 24), ForeColor = Color.FromArgb(160, 174, 194) };
            box = new TextBox { Text = current, Bounds = new Rectangle(22, 84, 346, 30), BackColor = Color.FromArgb(11, 17, 28), ForeColor = Color.FromArgb(237, 242, 250), BorderStyle = BorderStyle.FixedSingle, MaxLength = 28 };
            var label2 = new Label { Text = "标签（可选，如 主力／工作／测试，用于搜索筛选）", AutoSize = false, Bounds = new Rectangle(22, 124, 346, 24), ForeColor = Color.FromArgb(160, 174, 194) };
            tagBox = new TextBox { Text = tag ?? "", Bounds = new Rectangle(22, 152, 346, 30), BackColor = Color.FromArgb(11, 17, 28), ForeColor = Color.FromArgb(237, 242, 250), BorderStyle = BorderStyle.FixedSingle, MaxLength = 12 };
            var ok = MakeButton("保存", 190, 204, 82, 32, true); ok.DialogResult = DialogResult.OK;
            var cancel = MakeButton("取消", 280, 204, 88, 32, false); cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(label); Controls.Add(box); Controls.Add(label2); Controls.Add(tagBox); Controls.Add(ok); Controls.Add(cancel);
            AcceptButton = ok; CancelButton = cancel;
            Shown += delegate { box.Focus(); box.SelectAll(); };
        }
    }

    internal sealed class InfoDialog : DarkDialog
    {
        public InfoDialog(string caption, string text, int width, int height) : base(caption, width, height)
        {
            var body = new Label { Text = text, AutoSize = false, Bounds = new Rectangle(24, 58, width - 48, height - 120), ForeColor = Color.FromArgb(190, 204, 224), Font = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Regular, GraphicsUnit.Point) };
            var ok = MakeButton("知道了", width - 120, height - 48, 94, 32, true); ok.DialogResult = DialogResult.OK;
            Controls.Add(body); Controls.Add(ok); AcceptButton = ok; CancelButton = ok;
        }
    }

    internal sealed class DiagnosticsDialog : DarkDialog
    {
        public DiagnosticsDialog(string report) : base("诊断与状态", 760, 610)
        {
            var box = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = report, Bounds = new Rectangle(22, 54, 716, 482), BackColor = Color.FromArgb(11, 17, 28), ForeColor = Color.FromArgb(203, 216, 235), BorderStyle = BorderStyle.FixedSingle, Font = new Font("Microsoft YaHei UI", 9.1f, FontStyle.Regular, GraphicsUnit.Point), WordWrap = true };
            var copy = MakeButton("复制报告", 540, 552, 110, 34, true); copy.Click += delegate { try { Clipboard.SetText(report); copy.Text = "已复制"; } catch { } };
            var close = MakeButton("关闭", 660, 552, 82, 34, false); close.DialogResult = DialogResult.OK;
            var openLog = MakeButton("打开日志目录", 22, 552, 126, 34, false); openLog.Click += delegate { try { System.Diagnostics.Process.Start("explorer.exe", "\"" + AppPaths.LogDir + "\""); } catch { } };
            Controls.Add(box); Controls.Add(copy); Controls.Add(close); Controls.Add(openLog); AcceptButton = close; CancelButton = close;
        }
    }

    internal sealed class UpdateDialog : DarkDialog
    {
        public UpdateChoice Choice = UpdateChoice.None;
        static string CleanNotes(string markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown)) return "";
            string s = markdown.Replace("\r\n", "\n").Replace("\r", "\n");
            s = Regex.Replace(s, @"(?m)^\s{0,3}#{1,6}\s*", "");
            s = Regex.Replace(s, @"(?m)^\s{0,3}[-*]\s+", "• ");
            s = s.Replace("**", "").Replace("__", "").Replace("`", "");
            s = Regex.Replace(s, @"\n{3,}", "\n\n");
            return s.Trim().Replace("\n", "\r\n");
        }
        public UpdateDialog(UpdateRelease release) : base(Loc.T("发现新版本 " + release.Tag, "Update available " + release.Tag), 660, 520)
        {
            string heading = Loc.T("MuseDeck " + release.Tag + " 已发布", "MuseDeck " + release.Tag + " is available");
            string sub = Loc.T("当前版本 v" + AppInfo.Version + "  ·  更新会打开 GitHub Release 页面，不会自动覆盖账号数据。",
                               "Installed v" + AppInfo.Version + "  ·  Updating opens the GitHub release page; account data is never overwritten automatically.");
            var title = new Label { Text = heading, AutoSize = false, Bounds = new Rectangle(24, 56, 612, 34), Font = new Font("Microsoft YaHei UI", 15f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Color.FromArgb(240, 245, 252) };
            var subtitle = new Label { Text = sub, AutoSize = false, Bounds = new Rectangle(25, 94, 610, 34), ForeColor = Color.FromArgb(160, 176, 200) };
            var notes = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
                Text = string.IsNullOrWhiteSpace(release.Notes) ? Loc.T("作者没有填写本次更新说明。", "The author did not include release notes.") : CleanNotes(release.Notes),
                Bounds = new Rectangle(24, 140, 612, 296), BackColor = Color.FromArgb(11, 17, 28), ForeColor = Color.FromArgb(207, 220, 238),
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Regular, GraphicsUnit.Point)
            };
            var go = MakeButton(Loc.T("前往 GitHub 更新", "Open GitHub release"), 24, 460, 200, 38, true);
            var later = MakeButton(Loc.T("稍后提醒", "Remind me later"), 236, 460, 160, 38, false);
            var skip = MakeButton(Loc.T("跳过此版本", "Skip this version"), 408, 460, 180, 38, false);
            skip.ForeColor = Color.FromArgb(190, 202, 220);
            go.Click += delegate { Choice = UpdateChoice.OpenGitHub; DialogResult = DialogResult.OK; Close(); };
            later.Click += delegate { Choice = UpdateChoice.Later; DialogResult = DialogResult.OK; Close(); };
            skip.Click += delegate { Choice = UpdateChoice.Skip; DialogResult = DialogResult.OK; Close(); };
            Controls.Add(title); Controls.Add(subtitle); Controls.Add(notes); Controls.Add(go); Controls.Add(later); Controls.Add(skip);
            AcceptButton = go; CancelButton = later;
            notes.TabStop = false;
            Shown += delegate { notes.Select(0, 0); later.Focus(); };
        }
    }

    internal sealed class CloseChoiceDialog : DarkDialog
    {
        public CloseChoice Choice = CloseChoice.Cancel;
        public CloseChoiceDialog(int warmCount) : base("还有账号在线", 500, 265)
        {
            var heading = new Label { Text = "还有 " + warmCount + " 个官方账号在线", AutoSize = false, Bounds = new Rectangle(24, 56, 450, 32), Font = new Font("Microsoft YaHei UI", 13.5f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Color.FromArgb(237, 242, 250) };
            var body = new Label
            {
                Text = "关闭多开框时，可以选择让官方账号继续运行。\n\n· 最小化到托盘：多开框隐藏，官方窗口和账号继续在线\n· 退出全部：结束由多开框启动的所有官方账号并退出\n· 取消：返回多开框",
                AutoSize = false, Bounds = new Rectangle(24, 96, 452, 96), ForeColor = Color.FromArgb(160, 174, 194)
            };
            var tray = MakeButton("最小化到托盘", 116, 208, 136, 36, true);
            var exit = MakeButton("退出全部账号", 260, 208, 132, 36, false); exit.ForeColor = Color.FromArgb(252, 165, 165);
            var cancel = MakeButton("取消", 400, 208, 76, 36, false);
            tray.Click += delegate { Choice = CloseChoice.Tray; DialogResult = DialogResult.OK; Close(); };
            exit.Click += delegate { Choice = CloseChoice.ExitAll; DialogResult = DialogResult.OK; Close(); };
            cancel.Click += delegate { Choice = CloseChoice.Cancel; DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(heading); Controls.Add(body); Controls.Add(tray); Controls.Add(exit); Controls.Add(cancel);
            CancelButton = cancel;
        }
    }

    internal sealed class AddGuideDialog : DarkDialog
    {
        public AddGuideDialog() : base("添加新账号", 520, 285)
        {
            var heading = new Label { Text = "用原「Muse 账号切换器」登录新账号", AutoSize = false, Bounds = new Rectangle(24, 56, 468, 32), Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Point), ForeColor = Color.FromArgb(237, 242, 250) };
            var body = new Label
            {
                Text = "1. 在原切换器里添加并登录新账号，保存好快照\n2. 回到多开框，新账号会自动出现\n3. 点新账号即可用独立官方副本冷启动\n\n原切换器仍由你手动操作；多开框只读取并复制它的新快照，不会修改它。正在多开框里使用的账号不要在原切换器再次登录。",
                AutoSize = false, Bounds = new Rectangle(24, 96, 468, 112), ForeColor = Color.FromArgb(160, 174, 194)
            };
            var open = MakeButton("打开原切换器", 220, 232, 150, 36, true); open.DialogResult = DialogResult.OK;
            var cancel = MakeButton("取消", 382, 232, 110, 36, false); cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(heading); Controls.Add(body); Controls.Add(open); Controls.Add(cancel);
            AcceptButton = open; CancelButton = cancel;
        }
    }
}
