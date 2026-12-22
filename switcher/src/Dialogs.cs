using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MuseAccountSwitcher
{
    internal static class DialogChrome
    {
        public const int CS_DROPSHADOW = 0x00020000;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void ApplyRounded(Form form)
        {
            try
            {
                int preference = 2;
                DwmSetWindowAttribute(form.Handle, 33, ref preference, sizeof(int));
            }
            catch
            {
            }
        }

        public static Label MakeLabel(string text, float size, FontStyle style, Color color, int x, int y, int width, int height)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = new Font("Microsoft YaHei UI", size, style);
            label.ForeColor = color;
            label.BackColor = Color.Transparent;
            label.AutoSize = false;
            label.Bounds = new Rectangle(x, y, width, height);
            label.UseMnemonic = false;
            return label;
        }

        public static Button MakeButton(string text, Color back, Color hover, int x, int y, int width, int height)
        {
            Button button = new Button();
            button.Text = text;
            button.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold);
            button.ForeColor = Color.White;
            button.BackColor = back;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = hover;
            button.Bounds = new Rectangle(x, y, width, height);
            button.UseVisualStyleBackColor = false;
            button.Cursor = Cursors.Hand;
            return button;
        }
    }

    internal class DarkDialogBase : Form
    {
        protected readonly Color PanelColor = Color.FromArgb(28, 31, 38);
        protected readonly Color TextPrimary = Color.FromArgb(244, 247, 251);
        protected readonly Color TextSecondary = Color.FromArgb(158, 168, 183);
        protected readonly Color Accent = Color.FromArgb(49, 130, 246);

        private bool dragging;
        private Point dragStart;

        public DarkDialogBase(int width, int height)
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            BackColor = PanelColor;
            ClientSize = new Size(width, height);
            DoubleBuffered = true;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= DialogChrome.CS_DROPSHADOW;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DialogChrome.ApplyRounded(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen border = new Pen(Color.FromArgb(56, 62, 76), 1f))
            {
                e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < 58)
            {
                dragging = true;
                dragStart = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                Left += e.X - dragStart.X;
                Top += e.Y - dragStart.Y;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    internal sealed class PromptDialog : DarkDialogBase
    {
        private readonly TextBox input;
        private readonly Label error;
        private readonly Func<string, string> commit;

        public string Value { get { return input.Text.Trim(); } }

        public PromptDialog(string title, string description, string initial, string okText, Func<string, string> onCommit)
            : base(452, 265)
        {
            commit = onCommit;
            Label heading = DialogChrome.MakeLabel(title, 14f, FontStyle.Bold, TextPrimary, 27, 22, 398, 32);
            Label desc = DialogChrome.MakeLabel(description, 9.5f, FontStyle.Regular, TextSecondary, 27, 57, 398, 26);
            input = new TextBox();
            input.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Regular);
            input.ForeColor = TextPrimary;
            input.BackColor = Color.FromArgb(39, 43, 53);
            input.BorderStyle = BorderStyle.FixedSingle;
            input.Bounds = new Rectangle(27, 92, 398, 34);
            input.MaxLength = 48;
            input.Text = initial ?? string.Empty;
            error = DialogChrome.MakeLabel(string.Empty, 8.8f, FontStyle.Regular, Color.FromArgb(255, 132, 132), 27, 132, 398, 24);
            Button cancel = DialogChrome.MakeButton("取消", Color.FromArgb(43, 48, 59), Color.FromArgb(57, 64, 79), 229, 197, 92, 40);
            Button ok = DialogChrome.MakeButton(okText, Accent, Color.FromArgb(82, 151, 255), 333, 197, 104, 40);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += OnCommit;
            input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    OnCommit(ok, EventArgs.Empty);
                }
            };
            Controls.AddRange(new Control[] { heading, desc, input, error, cancel, ok });
            CancelButton = cancel;
            Shown += delegate
            {
                input.Focus();
                input.SelectAll();
            };
        }

        private void OnCommit(object sender, EventArgs e)
        {
            string value = input.Text.Trim();
            string problem = null;
            try
            {
                problem = commit(value);
            }
            catch (Exception ex)
            {
                problem = ex.Message;
            }
            if (!string.IsNullOrEmpty(problem))
            {
                error.Text = problem;
                input.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    internal sealed class ConfirmDialog : DarkDialogBase
    {
        public ConfirmDialog(string title, string message, string okText, bool destructive, bool showCancel)
            : base(444, showCancel ? 254 : 226)
        {
            Label heading = DialogChrome.MakeLabel(title, 13.5f, FontStyle.Bold, TextPrimary, 27, 23, 390, 31);
            Label body = DialogChrome.MakeLabel(message, 9.6f, FontStyle.Regular, TextSecondary, 27, 61, 390, showCancel ? 102 : 72);
            heading.MouseDown += DragForward;
            body.MouseDown += DragForward;
            Controls.Add(heading);
            Controls.Add(body);
            if (destructive)
            {
                Color red = Color.FromArgb(218, 66, 76);
                Color hover = Color.FromArgb(235, 83, 93);
                Button ok = DialogChrome.MakeButton(okText, red, hover, 326, showCancel ? 188 : 160, 92, 40);
                ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(ok);
                AcceptButton = ok;
            }
            else
            {
                Button ok = DialogChrome.MakeButton(okText, Accent, Color.FromArgb(82, 151, 255), 314, showCancel ? 188 : 160, 104, 40);
                ok.Click += delegate { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(ok);
                AcceptButton = ok;
            }
            if (showCancel)
            {
                Button cancel = DialogChrome.MakeButton("取消", Color.FromArgb(43, 48, 59), Color.FromArgb(57, 64, 79), 208, 188, 92, 40);
                cancel.DialogResult = DialogResult.Cancel;
                Controls.Add(cancel);
                CancelButton = cancel;
            }
        }

        private void DragForward(object sender, MouseEventArgs e)
        {
            // Labels do not forward mouse events; dragging is optional for short dialogs.
        }
    }

    internal sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(35, 39, 48); } }
        public override Color MenuBorder { get { return Color.FromArgb(65, 73, 90); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(58, 86, 138); } }
        public override Color MenuItemSelected { get { return Color.FromArgb(49, 62, 86); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(35, 39, 48); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(35, 39, 48); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(35, 39, 48); } }
        public override Color SeparatorDark { get { return Color.FromArgb(57, 63, 77); } }
        public override Color SeparatorLight { get { return Color.FromArgb(57, 63, 77); } }
    }
}
