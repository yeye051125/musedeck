using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace MuseAccountSwitcher
{
    internal enum PickerMode
    {
        Accounts,
        Busy,
        AddWaiting,
        Error
    }

    internal sealed class PickerCanvas : Control
    {
        private const int MarginX = 30;
        private const int CardsTop = 140;
        private const int CardHeight = 88;
        private const int CardGap = 12;
        private const int AddHeight = 62;
        private const int MaxVisibleRows = 4;

        private static readonly Color BgTop = Color.FromArgb(23, 25, 30);
        private static readonly Color BgBottom = Color.FromArgb(17, 18, 22);
        private static readonly Color Surface = Color.FromArgb(30, 32, 38);
        private static readonly Color Card = Color.FromArgb(32, 34, 41);
        private static readonly Color CardHover = Color.FromArgb(41, 45, 54);
        private static readonly Color CardBorder = Color.FromArgb(51, 55, 66);
        private static readonly Color TextPrimary = Color.FromArgb(245, 247, 250);
        private static readonly Color TextSecondary = Color.FromArgb(162, 170, 184);
        private static readonly Color TextMuted = Color.FromArgb(124, 133, 148);
        private static readonly Color Accent = Color.FromArgb(49, 130, 246);
        private static readonly Color AccentHover = Color.FromArgb(82, 151, 255);
        private static readonly Color AccentLight = Color.FromArgb(126, 180, 255);
        private static readonly Color Green = Color.FromArgb(68, 211, 152);
        private static readonly Color Danger = Color.FromArgb(255, 122, 122);

        private static readonly Color[][] AvatarPalettes = new Color[][]
        {
            new Color[] { Color.FromArgb(84, 163, 255), Color.FromArgb(29, 100, 233) },
            new Color[] { Color.FromArgb(166, 131, 255), Color.FromArgb(103, 75, 226) },
            new Color[] { Color.FromArgb(70, 218, 198), Color.FromArgb(11, 147, 150) },
            new Color[] { Color.FromArgb(255, 180, 100), Color.FromArgb(233, 119, 38) },
            new Color[] { Color.FromArgb(255, 132, 170), Color.FromArgb(211, 63, 117) },
            new Color[] { Color.FromArgb(123, 219, 134), Color.FromArgb(38, 158, 100) }
        };

        private readonly Font titleFont = new Font("Microsoft YaHei UI", 20.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font subtitleFont = new Font("Microsoft YaHei UI", 10.2f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font sectionFont = new Font("Microsoft YaHei UI", 9.4f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font countFont = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font nameFont = new Font("Microsoft YaHei UI", 12.4f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font secondaryFont = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font badgeFont = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font avatarFont = new Font("Segoe UI", 15.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font addTitleFont = new Font("Microsoft YaHei UI", 10.8f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font addSubFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font footerFont = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font busyTitleFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font busyDetailFont = new Font("Microsoft YaHei UI", 9.7f, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Font buttonFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font stepNumberFont = new Font("Segoe UI", 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Font errorTitleFont = new Font("Microsoft YaHei UI", 12f, FontStyle.Bold, GraphicsUnit.Point);
        private readonly Bitmap logo;

        private SwitcherState state = new SwitcherState();
        private bool museRunning;
        private string liveUserId;
        private PickerMode mode = PickerMode.Accounts;
        private string busyTitle = "请稍候…";
        private string busyDetail = "正在准备 Muse。";
        private string errorTitle = "操作没有完成";
        private string errorDetail = "请稍后重试。";
        private int hoverAccount = -1;
        private bool hoverEllipsis;
        private bool hoverAdd;
        private bool hoverClose;
        private string hoverAction = string.Empty;
        private int keyboardIndex;
        private bool keyboardActive;
        private int scrollOffset;
        private string toastText;
        private DateTime toastUntil;
        private float spinnerAngle;

        public event Action<string> AccountChosen;
        public event Action AddRequested;
        public event Action<AccountRecord, Point> AccountMenuRequested;
        public event Action CloseRequested;
        public event Action CancelAddRequested;
        public event Action BackRequested;

        public PickerCanvas()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            BackColor = BgBottom;
            logo = LoadLogo();
        }

        public PickerMode Mode { get { return mode; } }
        public int AccountCount { get { return state.Accounts == null ? 0 : state.Accounts.Count; } }

        private static Bitmap LoadLogo()
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MuseLogo.png"))
                {
                    if (stream != null)
                    {
                        using (Image image = Image.FromStream(stream))
                        {
                            return new Bitmap(image);
                        }
                    }
                }
            }
            catch
            {
            }
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    using (icon)
                    {
                        return icon.ToBitmap();
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        public static int DesiredHeightFor(int accountCount)
        {
            int rows = accountCount <= 0 ? 0 : Math.Min(accountCount, MaxVisibleRows);
            int listHeight;
            if (accountCount <= 0)
            {
                listHeight = 156;
            }
            else
            {
                listHeight = rows * CardHeight + (rows - 1) * CardGap;
            }
            int addTop = CardsTop + listHeight + 16;
            int addBottom = addTop + AddHeight;
            return addBottom + 76;
        }

        public static int AddWaitingHeight
        {
            get { return 530; }
        }

        public void ShowAccounts(SwitcherState newState, bool running, string currentLiveUserId, string highlightId, string toast)
        {
            state = newState ?? new SwitcherState();
            museRunning = running;
            liveUserId = currentLiveUserId ?? string.Empty;
            mode = PickerMode.Accounts;
            hoverAccount = -1;
            hoverEllipsis = false;
            hoverAdd = false;
            hoverClose = false;
            hoverAction = string.Empty;
            keyboardActive = false;
            int maxScroll = MaxScroll();
            if (scrollOffset > maxScroll)
            {
                scrollOffset = maxScroll;
            }
            if (!string.IsNullOrEmpty(highlightId))
            {
                int index = state.Accounts.FindIndex(delegate(AccountRecord a) { return a.Id == highlightId; });
                if (index >= 0)
                {
                    keyboardIndex = index;
                    EnsureIndexVisible(index);
                }
            }
            if (!string.IsNullOrEmpty(toast))
            {
                toastText = toast;
                toastUntil = DateTime.UtcNow.AddSeconds(4.2);
            }
            else
            {
                toastText = null;
            }
            Cursor = Cursors.Default;
            Invalidate();
        }

        public void ShowBusy(string title, string detail)
        {
            mode = PickerMode.Busy;
            busyTitle = title ?? "请稍候…";
            busyDetail = detail ?? string.Empty;
            hoverAction = string.Empty;
            Cursor = Cursors.Default;
            Invalidate();
        }

        public void ShowAddWaiting()
        {
            mode = PickerMode.AddWaiting;
            hoverAction = string.Empty;
            Cursor = Cursors.Default;
            Invalidate();
        }

        public void ShowError(string title, string detail)
        {
            mode = PickerMode.Error;
            errorTitle = title ?? "操作没有完成";
            errorDetail = detail ?? "请稍后重试。";
            hoverAction = string.Empty;
            hoverClose = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        public void AdvanceAnimation()
        {
            spinnerAngle = (spinnerAngle + 11f) % 360f;
            if (mode != PickerMode.Accounts)
            {
                Invalidate();
            }
            else if (!string.IsNullOrEmpty(toastText) && DateTime.UtcNow >= toastUntil)
            {
                toastText = null;
                Invalidate();
            }
        }

        private int VisibleRows
        {
            get { return Math.Min(Math.Max(AccountCount, 0), MaxVisibleRows); }
        }

        private int MaxScroll()
        {
            int extra = Math.Max(0, AccountCount - VisibleRows);
            return extra * (CardHeight + CardGap);
        }

        private void EnsureIndexVisible(int index)
        {
            if (index < 0 || index >= AccountCount)
            {
                return;
            }
            int rowTop = index * (CardHeight + CardGap);
            int rowBottom = rowTop + CardHeight;
            if (rowTop < scrollOffset)
            {
                scrollOffset = (index - Math.Max(0, index - MaxVisibleRows + 1)) * (CardHeight + CardGap);
                scrollOffset = Math.Max(0, index * (CardHeight + CardGap) - (MaxVisibleRows - 1) * (CardHeight + CardGap));
            }
            if (rowBottom > scrollOffset + VisibleRows * CardHeight + Math.Max(0, VisibleRows - 1) * CardGap)
            {
                scrollOffset = index * (CardHeight + CardGap) - (MaxVisibleRows - 1) * (CardHeight + CardGap);
            }
            scrollOffset = Math.Max(0, Math.Min(MaxScroll(), scrollOffset));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                titleFont.Dispose();
                subtitleFont.Dispose();
                sectionFont.Dispose();
                countFont.Dispose();
                nameFont.Dispose();
                secondaryFont.Dispose();
                badgeFont.Dispose();
                avatarFont.Dispose();
                addTitleFont.Dispose();
                addSubFont.Dispose();
                footerFont.Dispose();
                busyTitleFont.Dispose();
                busyDetailFont.Dispose();
                buttonFont.Dispose();
                stepNumberFont.Dispose();
                errorTitleFont.Dispose();
                if (logo != null)
                {
                    logo.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = radius * 2f;
            if (diameter > rect.Width) diameter = rect.Width;
            if (diameter > rect.Height) diameter = rect.Height;
            if (diameter <= 0.1f)
            {
                path.AddRectangle(rect);
                return path;
            }
            RectangleF arc = new RectangleF(rect.X, rect.Y, diameter, diameter);
            path.AddArc(arc, 180f, 90f);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270f, 90f);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0f, 90f);
            arc.X = rect.X;
            path.AddArc(arc, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private static SizeF Measure(Graphics g, string text, Font font)
        {
            if (string.IsNullOrEmpty(text))
            {
                return SizeF.Empty;
            }
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                return g.MeasureString(text, font, new SizeF(4000f, 1000f), format);
            }
        }

        private static string TrimToWidth(Graphics g, string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            if (Measure(g, text, font).Width <= maxWidth)
            {
                return text;
            }
            string suffix = "…";
            for (int length = text.Length - 1; length > 0; length--)
            {
                string candidate = text.Substring(0, length).TrimEnd() + suffix;
                if (Measure(g, candidate, font).Width <= maxWidth)
                {
                    return candidate;
                }
            }
            return suffix;
        }

        private static void DrawText(Graphics g, string text, Font font, Brush brush, float x, float y)
        {
            using (StringFormat format = (StringFormat)StringFormat.GenericTypographic.Clone())
            {
                format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                g.DrawString(text, font, brush, new PointF(x, y), format);
            }
        }

        private static string AvatarText(AccountRecord account)
        {
            string name = (account.DisplayName ?? string.Empty).Trim();
            if (name.StartsWith("账号", StringComparison.Ordinal))
            {
                string rest = name.Substring(2).Trim();
                if (rest.Length > 0 && rest.All(char.IsDigit))
                {
                    return rest;
                }
            }
            if (name.Length == 0)
            {
                return "M";
            }
            if (char.IsHighSurrogate(name[0]) && name.Length > 1 && char.IsLowSurrogate(name[1]))
            {
                return name.Substring(0, 2);
            }
            return char.ToUpperInvariant(name[0]).ToString();
        }

        private static string FormatLastUsed(string isoTimestamp)
        {
            DateTimeOffset parsed;
            if (string.IsNullOrEmpty(isoTimestamp) || !DateTimeOffset.TryParse(isoTimestamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out parsed))
            {
                return "尚未使用";
            }
            DateTime local = parsed.ToLocalTime().DateTime;
            DateTime today = DateTime.Today;
            if (local.Date == today)
            {
                return "今天 " + local.ToString("HH:mm");
            }
            if (local.Date == today.AddDays(-1))
            {
                return "昨天 " + local.ToString("HH:mm");
            }
            if (local.Year == today.Year)
            {
                return local.ToString("M月d日 HH:mm");
            }
            return local.ToString("yyyy年M月d日");
        }

        private static string TailOf(string userId)
        {
            if (string.IsNullOrEmpty(userId))
            {
                return "----";
            }
            if (userId.Length <= 4)
            {
                return userId;
            }
            return userId.Substring(userId.Length - 4);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            using (LinearGradientBrush background = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), BgTop, BgBottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(background, ClientRectangle);
            }
            DrawHeader(g);
            if (mode == PickerMode.Accounts)
            {
                DrawAccountsView(g);
            }
            else if (mode == PickerMode.AddWaiting)
            {
                DrawAddWaiting(g);
            }
            else if (mode == PickerMode.Busy)
            {
                DrawBusy(g);
            }
            else
            {
                DrawError(g);
            }
        }

        private string HeaderTitle
        {
            get
            {
                if (mode == PickerMode.Accounts) return "选择账号";
                if (mode == PickerMode.AddWaiting) return "添加新账号";
                if (mode == PickerMode.Busy) return "请稍候";
                return "遇到问题";
            }
        }

        private string HeaderSubtitle
        {
            get
            {
                if (mode == PickerMode.Accounts) return "选择要进入的 Muse 账号";
                if (mode == PickerMode.AddWaiting) return "在官方 Muse 窗口中登录另一个账号";
                if (mode == PickerMode.Busy) return "Muse 账号切换器";
                return "没有完成这次操作";
            }
        }

        private void DrawHeader(Graphics g)
        {
            RectangleF logoBox = new RectangleF(MarginX, 29f, 48f, 48f);
            using (GraphicsPath path = RoundRect(logoBox, 13f))
            using (SolidBrush white = new SolidBrush(Color.FromArgb(250, 251, 253)))
            {
                g.FillPath(white, path);
                g.SetClip(path);
                if (logo != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(logo, new RectangleF(logoBox.X + 3f, logoBox.Y + 3f, logoBox.Width - 6f, logoBox.Height - 6f));
                }
                g.ResetClip();
            }
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            {
                DrawText(g, HeaderTitle, titleFont, primary, 94f, 27f);
            }
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            {
                DrawText(g, HeaderSubtitle, subtitleFont, secondary, 95f, 65f);
            }
            if (mode == PickerMode.Accounts || mode == PickerMode.AddWaiting || mode == PickerMode.Error)
            {
                RectangleF closeRect = new RectangleF(Width - 62f, 32f, 34f, 34f);
                if (hoverClose)
                {
                    using (GraphicsPath path = RoundRect(closeRect, 10f))
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(43, 47, 57)))
                    {
                        g.FillPath(fill, path);
                    }
                }
                using (Pen pen = new Pen(hoverClose ? Color.FromArgb(238, 242, 248) : Color.FromArgb(153, 162, 177), 1.7f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    float cx = closeRect.X + closeRect.Width / 2f;
                    float cy = closeRect.Y + closeRect.Height / 2f;
                    g.DrawLine(pen, cx - 5.5f, cy - 5.5f, cx + 5.5f, cy + 5.5f);
                    g.DrawLine(pen, cx + 5.5f, cy - 5.5f, cx - 5.5f, cy + 5.5f);
                }
            }
        }

        private int AddTop
        {
            get
            {
                if (AccountCount <= 0)
                {
                    return CardsTop + 172;
                }
                int rows = VisibleRows;
                return CardsTop + rows * CardHeight + (rows - 1) * CardGap + 16;
            }
        }

        private RectangleF AccountRect(int index)
        {
            return new RectangleF(MarginX, CardsTop + index * (CardHeight + CardGap) - scrollOffset, Width - MarginX * 2, CardHeight);
        }

        private RectangleF EllipsisRect(RectangleF card)
        {
            return new RectangleF(card.Right - 52f, card.Y + (CardHeight - 36f) / 2f, 36f, 36f);
        }

        private RectangleF AddRect
        {
            get { return new RectangleF(MarginX, AddTop, Width - MarginX * 2, AddHeight); }
        }

        private void DrawAccountsView(Graphics g)
        {
            using (SolidBrush sectionBrush = new SolidBrush(Color.FromArgb(183, 191, 205)))
            {
                DrawText(g, "已保存的账号", sectionFont, sectionBrush, MarginX + 2f, 112f);
            }
            string countText = AccountCount + " 个账号";
            using (SolidBrush countBrush = new SolidBrush(TextMuted))
            {
                SizeF measured = Measure(g, countText, countFont);
                DrawText(g, countText, countFont, countBrush, Width - MarginX - measured.Width - 2f, 112f);
            }
            if (AccountCount == 0)
            {
                DrawEmptyState(g);
            }
            else
            {
                int totalViewport = VisibleRows * CardHeight + Math.Max(0, VisibleRows - 1) * CardGap;
                GraphicsState saved = g.Save();
                g.SetClip(new RectangleF(0, CardsTop - 2, Width, totalViewport + 4));
                for (int i = 0; i < AccountCount; i++)
                {
                    RectangleF card = AccountRect(i);
                    if (card.Bottom < CardsTop - 2 || card.Y > CardsTop + totalViewport + 2)
                    {
                        continue;
                    }
                    DrawAccountCard(g, state.Accounts[i], card, i);
                }
                g.Restore(saved);
                if (MaxScroll() > 0)
                {
                    DrawScrollHint(g, totalViewport);
                }
            }
            DrawAddButton(g);
            DrawFooter(g);
            if (!string.IsNullOrEmpty(toastText) && DateTime.UtcNow < toastUntil)
            {
                DrawToast(g, toastText);
            }
        }

        private void DrawEmptyState(Graphics g)
        {
            RectangleF panel = new RectangleF(MarginX, CardsTop, Width - MarginX * 2, 156);
            using (GraphicsPath path = RoundRect(panel, 16f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(25, 28, 34)))
            using (Pen border = new Pen(Color.FromArgb(49, 56, 68), 1.2f))
            {
                border.DashStyle = DashStyle.Custom;
                border.DashPattern = new float[] { 4f, 3f };
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            float cx = Width / 2f;
            using (SolidBrush circle = new SolidBrush(Color.FromArgb(36, 59, 93)))
            {
                g.FillEllipse(circle, cx - 25f, CardsTop + 24f, 50f, 50f);
            }
            using (Pen glyph = new Pen(AccentLight, 1.8f))
            {
                glyph.StartCap = LineCap.Round;
                glyph.EndCap = LineCap.Round;
                g.DrawEllipse(glyph, cx - 8f, CardsTop + 37f, 12f, 12f);
                g.DrawArc(glyph, cx - 2f, CardsTop + 55f, 22f, 18f, 190f, 160f);
            }
            using (StringFormat center = new StringFormat())
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            {
                center.Alignment = StringAlignment.Center;
                g.DrawString("还没有保存的账号", addTitleFont, primary, new PointF(cx, CardsTop + 82f), center);
                g.DrawString("点击下方按钮，在官方 Muse 中登录第一个账号", addSubFont, secondary, new PointF(cx, CardsTop + 110f), center);
            }
        }

        private void DrawScrollHint(Graphics g, int viewportHeight)
        {
            float trackX = Width - 12f;
            float trackTop = CardsTop + 8f;
            float trackHeight = viewportHeight - 16f;
            using (SolidBrush track = new SolidBrush(Color.FromArgb(35, 38, 46)))
            {
                g.FillRoundedRectFallback(track, trackX, trackTop, 4f, trackHeight, 2f);
            }
            int maxScroll = MaxScroll();
            float ratio = (float)viewportHeight / (viewportHeight + maxScroll);
            float thumbHeight = Math.Max(28f, trackHeight * ratio);
            float progress = maxScroll <= 0 ? 0f : (float)scrollOffset / maxScroll;
            float thumbTop = trackTop + (trackHeight - thumbHeight) * progress;
            using (SolidBrush thumb = new SolidBrush(Color.FromArgb(88, 96, 112)))
            {
                g.FillRoundedRectFallback(thumb, trackX, thumbTop, 4f, thumbHeight, 2f);
            }
        }

        private void DrawAccountCard(Graphics g, AccountRecord account, RectangleF card, int index)
        {
            bool hovered = hoverAccount == index && mode == PickerMode.Accounts;
            bool keyboardFocus = keyboardActive && keyboardIndex == index && mode == PickerMode.Accounts;
            Color fillColor = hovered || keyboardFocus ? CardHover : Card;
            Color borderColor = hovered || keyboardFocus ? Color.FromArgb(74, 124, 219) : CardBorder;
            RectangleF rect = new RectangleF((float)Math.Round(card.X), (float)Math.Round(card.Y), (float)Math.Round(card.Width), (float)Math.Round(card.Height));
            using (GraphicsPath path = RoundRect(rect, 16f))
            using (SolidBrush fill = new SolidBrush(fillColor))
            using (Pen border = new Pen(borderColor, hovered || keyboardFocus ? 1.5f : 1.15f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            int colorIndex = Math.Abs(account.ColorIndex) % AvatarPalettes.Length;
            Color[] palette = AvatarPalettes[colorIndex];
            RectangleF avatarRect = new RectangleF(rect.X + 21f, rect.Y + 21f, 46f, 46f);
            using (LinearGradientBrush gradient = new LinearGradientBrush(new PointF(avatarRect.X, avatarRect.Y), new PointF(avatarRect.Right, avatarRect.Bottom), palette[0], palette[1]))
            {
                g.FillEllipse(gradient, avatarRect);
            }
            using (Pen ring = new Pen(Color.FromArgb(46, 255, 255, 255), 1f))
            {
                g.DrawEllipse(ring, avatarRect.X + 0.5f, avatarRect.Y + 0.5f, avatarRect.Width - 1f, avatarRect.Height - 1f);
            }
            using (StringFormat center = new StringFormat())
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                center.FormatFlags = StringFormatFlags.NoWrap;
                string initials = AvatarText(account);
                Font initialsFont = initials.Length > 2 ? new Font("Microsoft YaHei UI", 12f, FontStyle.Bold) : avatarFont;
                try
                {
                    g.DrawString(initials, initialsFont, white, new RectangleF(avatarRect.X, avatarRect.Y - 0.5f, avatarRect.Width, avatarRect.Height), center);
                }
                finally
                {
                    if (!object.ReferenceEquals(initialsFont, avatarFont))
                    {
                        initialsFont.Dispose();
                    }
                }
            }

            float nameX = rect.X + 82f;
            float rightLimit = rect.Right - 64f;
            bool isCurrent = museRunning && !string.IsNullOrEmpty(liveUserId) && string.Equals(account.UserId, liveUserId, StringComparison.Ordinal);
            bool isLast = account.Id == state.ActiveAccountId;
            string badge = isCurrent ? "正在使用" : (isLast ? "上次使用" : null);
            float badgeReserve = 0f;
            if (badge != null)
            {
                SizeF badgeSize = Measure(g, badge, badgeFont);
                float badgeWidth = badgeSize.Width + 29f;
                float badgeX = rightLimit - badgeWidth;
                RectangleF badgeRect = new RectangleF(badgeX, rect.Y + 16.5f, badgeWidth, 21f);
                Color badgeColor = isCurrent ? Green : AccentLight;
                using (GraphicsPath badgePath = RoundRect(badgeRect, 10.5f))
                using (SolidBrush badgeFill = new SolidBrush(isCurrent ? Color.FromArgb(29, 57, 49) : Color.FromArgb(30, 49, 78)))
                using (SolidBrush dotBrush = new SolidBrush(badgeColor))
                using (SolidBrush textBrush = new SolidBrush(isCurrent ? Color.FromArgb(141, 239, 194) : Color.FromArgb(164, 207, 255)))
                {
                    g.FillPath(badgeFill, badgePath);
                    g.FillEllipse(dotBrush, badgeX + 9f, badgeRect.Y + 8f, 5f, 5f);
                    DrawText(g, badge, badgeFont, textBrush, badgeX + 19f, badgeRect.Y + 3.0f);
                }
                badgeReserve = badgeWidth + 9f;
            }
            float nameMax = Math.Max(40f, rightLimit - nameX - badgeReserve);
            string name = TrimToWidth(g, account.DisplayName, nameFont, nameMax);
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            {
                DrawText(g, name, nameFont, primary, nameX, rect.Y + 15f);
            }
            string lastUsed = FormatLastUsed(account.LastUsedUtc);
            string subtitle = "Muse ID 尾号 " + TailOf(account.UserId) + "  ·  上次使用 " + lastUsed;
            subtitle = TrimToWidth(g, subtitle, secondaryFont, rightLimit - nameX);
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            {
                DrawText(g, subtitle, secondaryFont, secondary, nameX, rect.Y + 46.5f);
            }
            RectangleF dots = EllipsisRect(rect);
            bool dotsHover = hovered && hoverEllipsis;
            if (dotsHover)
            {
                using (GraphicsPath dotPath = RoundRect(dots, 10f))
                using (SolidBrush dotFill = new SolidBrush(Color.FromArgb(55, 61, 74)))
                {
                    g.FillPath(dotFill, dotPath);
                }
            }
            using (SolidBrush dotsBrush = new SolidBrush(dotsHover ? Color.FromArgb(243, 246, 251) : Color.FromArgb(144, 155, 172)))
            {
                float cx = dots.X + dots.Width / 2f;
                float cy = dots.Y + dots.Height / 2f;
                for (int k = -1; k <= 1; k++)
                {
                    g.FillEllipse(dotsBrush, cx + k * 6.5f - 1.8f, cy - 1.8f, 3.6f, 3.6f);
                }
            }
        }

        private void DrawAddButton(Graphics g)
        {
            RectangleF rect = AddRect;
            rect = new RectangleF((float)Math.Round(rect.X), (float)Math.Round(rect.Y), (float)Math.Round(rect.Width), (float)Math.Round(rect.Height));
            using (GraphicsPath path = RoundRect(rect, 16f))
            using (SolidBrush fill = new SolidBrush(hoverAdd ? Color.FromArgb(26, 45, 72) : Color.FromArgb(26, 29, 36)))
            using (Pen border = new Pen(hoverAdd ? Color.FromArgb(81, 141, 236) : Color.FromArgb(55, 70, 95), 1.15f))
            {
                border.DashStyle = DashStyle.Custom;
                border.DashPattern = new float[] { 4f, 3f };
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            float iconCx = rect.X + 31f;
            float iconCy = rect.Y + rect.Height / 2f;
            using (SolidBrush iconBg = new SolidBrush(hoverAdd ? Color.FromArgb(41, 91, 171) : Color.FromArgb(32, 61, 105)))
            {
                g.FillEllipse(iconBg, iconCx - 15f, iconCy - 15f, 30f, 30f);
            }
            using (Pen plus = new Pen(hoverAdd ? Color.FromArgb(224, 239, 255) : AccentLight, 1.9f))
            {
                plus.StartCap = LineCap.Round;
                plus.EndCap = LineCap.Round;
                g.DrawLine(plus, iconCx - 6f, iconCy, iconCx + 6f, iconCy);
                g.DrawLine(plus, iconCx, iconCy - 6f, iconCx, iconCy + 6f);
            }
            using (SolidBrush titleBrush = new SolidBrush(hoverAdd ? Color.FromArgb(224, 239, 255) : Color.FromArgb(238, 244, 255)))
            using (SolidBrush subBrush = new SolidBrush(TextSecondary))
            {
                DrawText(g, "添加新账号", addTitleFont, titleBrush, rect.X + 58f, rect.Y + 9.5f);
                DrawText(g, "登录另一个 Muse 账号，登录状态会单独保存", addSubFont, subBrush, rect.X + 58f, rect.Y + 33f);
            }
        }

        private void DrawFooter(Graphics g)
        {
            string hint = "切换时会重新打开 Muse  ·  点击卡片上的 ⋯ 可重命名或移除账号";
            using (SolidBrush brush = new SolidBrush(Color.FromArgb(118, 128, 145)))
            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                g.DrawString(hint, footerFont, brush, new PointF(Width / 2f, Height - 38f), center);
            }
        }

        private void DrawToast(Graphics g, string text)
        {
            SizeF size = Measure(g, text, buttonFont);
            float width = Math.Max(190f, size.Width + 58f);
            RectangleF rect = new RectangleF((Width - width) / 2f, Height - 76f, width, 40f);
            using (GraphicsPath path = RoundRect(rect, 20f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(24, 51, 45)))
            using (Pen border = new Pen(Color.FromArgb(42, 134, 105), 1f))
            using (SolidBrush checkBrush = new SolidBrush(Green))
            using (Pen checkPen = new Pen(Color.FromArgb(9, 43, 33), 1.6f))
            using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(213, 247, 232)))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
                float cx = rect.X + 24f;
                float cy = rect.Y + rect.Height / 2f;
                g.FillEllipse(checkBrush, cx - 8f, cy - 8f, 16f, 16f);
                checkPen.StartCap = LineCap.Round;
                checkPen.EndCap = LineCap.Round;
                g.DrawLines(checkPen, new PointF[] { new PointF(cx - 3.8f, cy + 0.2f), new PointF(cx - 1f, cy + 3f), new PointF(cx + 4f, cy - 2.8f) });
                DrawText(g, text, buttonFont, textBrush, rect.X + 40f, rect.Y + (rect.Height - size.Height) / 2f - 0.5f);
            }
        }

        private void DrawSpinner(Graphics g, float cx, float cy, float radius)
        {
            using (Pen track = new Pen(Color.FromArgb(45, 55, 75), 3f))
            {
                track.StartCap = LineCap.Round;
                track.EndCap = LineCap.Round;
                g.DrawEllipse(track, cx - radius, cy - radius, radius * 2f, radius * 2f);
            }
            using (Pen arc = new Pen(Accent, 3.2f))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                g.DrawArc(arc, cx - radius, cy - radius, radius * 2f, radius * 2f, spinnerAngle, 105f);
            }
        }

        private void DrawBusy(Graphics g)
        {
            RectangleF panel = new RectangleF(38f, 132f, Width - 76f, Math.Max(170, Height - 176));
            using (GraphicsPath path = RoundRect(panel, 18f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(25, 28, 35)))
            using (Pen border = new Pen(Color.FromArgb(43, 49, 62), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            float cx = Width / 2f;
            float cy = panel.Y + panel.Height / 2f - 26f;
            DrawSpinner(g, cx, cy, 19f);
            using (StringFormat center = new StringFormat())
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            {
                center.Alignment = StringAlignment.Center;
                center.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(busyTitle, busyTitleFont, primary, new PointF(cx, cy + 42f), center);
                g.DrawString(busyDetail, busyDetailFont, secondary, new PointF(cx, cy + 75f), center);
            }
        }

        private void DrawAddWaiting(Graphics g)
        {
            float x = 38f;
            float w = Width - 76f;
            RectangleF panel = new RectangleF(x, 130f, w, Height - 154f);
            using (GraphicsPath path = RoundRect(panel, 18f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(25, 28, 35)))
            using (Pen border = new Pen(Color.FromArgb(43, 49, 62), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            float left = x + 28f;
            float y = panel.Y + 25f;
            using (SolidBrush greenBg = new SolidBrush(Color.FromArgb(27, 57, 47)))
            using (SolidBrush greenFg = new SolidBrush(Green))
            using (Pen check = new Pen(Green, 1.7f))
            {
                g.FillEllipse(greenBg, left, y, 28f, 28f);
                check.StartCap = LineCap.Round;
                check.EndCap = LineCap.Round;
                g.DrawLines(check, new PointF[] { new PointF(left + 8f, y + 14.5f), new PointF(left + 12.3f, y + 18.5f), new PointF(left + 20f, y + 10f) });
            }
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            using (SolidBrush accent = new SolidBrush(AccentLight))
            {
                DrawText(g, "当前账号已保存", nameFont, primary, left + 40f, y + 1f);
                DrawText(g, "之后可以随时回来选择它，无需再次输入密码。", secondaryFont, secondary, left + 40f, y + 31f);
            }
            using (Pen divider = new Pen(Color.FromArgb(43, 48, 60), 1f))
            {
                g.DrawLine(divider, left, y + 77f, x + w - 28f, y + 77f);
            }
            float flowY = y + 100f;
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            using (SolidBrush accent = new SolidBrush(AccentLight))
            {
                DrawText(g, "请在弹出的 Muse 窗口登录另一个账号", busyTitleFont, primary, left, flowY);
                using (StringFormat wrap = new StringFormat())
                {
                    wrap.Trimming = StringTrimming.None;
                    using (SolidBrush step = new SolidBrush(Color.FromArgb(196, 204, 216)))
                    {
                        g.DrawString("登录完成后会自动保存这个账号，并回到账号选择界面。", secondaryFont, step, new RectangleF(left, flowY + 40f, w - 56f, 28f));
                        g.DrawString("密码只在 Muse 官方页面输入，本工具不会读取或记录。\r\n登录状态仅保存在这台电脑上，不会上传到其他位置。", addSubFont, secondary, new RectangleF(left, flowY + 72f, w - 56f, 58f));
                    }
                }
            }
            float statusY = panel.Bottom - 118f;
            DrawSpinner(g, left + 10f, statusY + 9f, 8.5f);
            using (SolidBrush accent = new SolidBrush(AccentLight))
            {
                DrawText(g, "正在等待 Muse 登录完成…", busyDetailFont, accent, left + 28f, statusY - 1f);
            }
            RectangleF cancelRect = GetActionRect(240f, 44f, 23f);
            DrawSecondaryButton(g, cancelRect, "取消添加并返回", hoverAction == "cancel");
        }

        private RectangleF GetActionRect(float width, float height, float bottom)
        {
            return new RectangleF((Width - width) / 2f, Height - bottom - height, width, height);
        }

        private void DrawPrimaryButton(Graphics g, RectangleF rect, string label, bool hovered)
        {
            using (GraphicsPath path = RoundRect(rect, 12f))
            using (SolidBrush fill = new SolidBrush(hovered ? AccentHover : Accent))
            using (StringFormat center = new StringFormat())
            using (SolidBrush text = new SolidBrush(Color.White))
            {
                g.FillPath(fill, path);
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                g.DrawString(label, buttonFont, text, rect, center);
            }
        }

        private void DrawSecondaryButton(Graphics g, RectangleF rect, string label, bool hovered)
        {
            using (GraphicsPath path = RoundRect(rect, 12f))
            using (SolidBrush fill = new SolidBrush(hovered ? Color.FromArgb(53, 59, 73) : Color.FromArgb(40, 44, 54)))
            using (Pen border = new Pen(hovered ? Color.FromArgb(84, 94, 115) : Color.FromArgb(62, 70, 85), 1f))
            using (StringFormat center = new StringFormat())
            using (SolidBrush text = new SolidBrush(Color.FromArgb(231, 236, 244)))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                g.DrawString(label, buttonFont, text, rect, center);
            }
        }

        private void DrawError(Graphics g)
        {
            float x = 38f;
            float w = Width - 76f;
            RectangleF panel = new RectangleF(x, 130f, w, Math.Max(190f, Height - 174f));
            using (GraphicsPath path = RoundRect(panel, 18f))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(25, 28, 35)))
            using (Pen border = new Pen(Color.FromArgb(58, 48, 54), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
            float cx = Width / 2f;
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(67, 38, 43)))
            using (Pen icon = new Pen(Color.FromArgb(255, 137, 137), 2f))
            {
                g.FillEllipse(bg, cx - 25f, panel.Y + 25f, 50f, 50f);
                icon.StartCap = LineCap.Round;
                icon.EndCap = LineCap.Round;
                g.DrawLine(icon, cx, panel.Y + 39f, cx, panel.Y + 53f);
                using (SolidBrush exclamation = new SolidBrush(Color.FromArgb(255, 137, 137)))
                {
                    g.FillEllipse(exclamation, cx - 1.8f, panel.Y + 60f, 3.6f, 3.6f);
                }
            }
            using (StringFormat center = new StringFormat())
            using (SolidBrush primary = new SolidBrush(TextPrimary))
            using (SolidBrush secondary = new SolidBrush(TextSecondary))
            {
                center.Alignment = StringAlignment.Center;
                g.DrawString(errorTitle, errorTitleFont, primary, new PointF(cx, panel.Y + 90f), center);
                using (StringFormat wrap = new StringFormat())
                {
                    wrap.Alignment = StringAlignment.Center;
                    g.DrawString(errorDetail, secondaryFont, secondary, new RectangleF(panel.X + 28f, panel.Y + 122f, panel.Width - 56f, 92f), wrap);
                }
            }
            RectangleF backRect = GetActionRect(210f, 44f, 24f);
            DrawPrimaryButton(g, backRect, "返回账号列表", hoverAction == "back");
        }

        private string HitTest(Point point)
        {
            if (mode == PickerMode.Busy)
            {
                return string.Empty;
            }
            if (new RectangleF(Width - 64f, 30f, 38f, 38f).Contains(point))
            {
                return "close";
            }
            if (mode == PickerMode.Accounts)
            {
                if (AccountCount > 0)
                {
                    int viewportHeight = VisibleRows * CardHeight + Math.Max(0, VisibleRows - 1) * CardGap;
                    RectangleF viewport = new RectangleF(0, CardsTop, Width, viewportHeight + CardGap / 2f);
                    if (viewport.Contains(point))
                    {
                        for (int i = 0; i < AccountCount; i++)
                        {
                            RectangleF card = AccountRect(i);
                            if (card.Contains(point))
                            {
                                if (EllipsisRect(card).Contains(point))
                                {
                                    return "ellipsis:" + i;
                                }
                                return "account:" + i;
                            }
                        }
                    }
                }
                if (AddRect.Contains(point))
                {
                    return "add";
                }
            }
            else if (mode == PickerMode.AddWaiting)
            {
                RectangleF cancelRect = GetActionRect(240f, 44f, 23f);
                if (cancelRect.Contains(point))
                {
                    return "cancel";
                }
            }
            else if (mode == PickerMode.Error)
            {
                RectangleF backRect = GetActionRect(210f, 44f, 24f);
                if (backRect.Contains(point))
                {
                    return "back";
                }
            }
            return string.Empty;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button != MouseButtons.None)
            {
                return;
            }
            string hit = HitTest(e.Location);
            int newHover = -1;
            bool newEllipsis = false;
            bool newAdd = false;
            bool newClose = hit == "close";
            string newAction = string.Empty;
            if (hit.StartsWith("account:", StringComparison.Ordinal) || hit.StartsWith("ellipsis:", StringComparison.Ordinal))
            {
                newHover = int.Parse(hit.Substring(hit.IndexOf(':') + 1), CultureInfo.InvariantCulture);
                newEllipsis = hit.StartsWith("ellipsis:", StringComparison.Ordinal);
            }
            else if (hit == "add" || hit == "cancel" || hit == "back")
            {
                newAdd = hit == "add";
                newAction = hit;
            }
            bool changed = newHover != hoverAccount || newEllipsis != hoverEllipsis || newAdd != hoverAdd || newClose != hoverClose || newAction != hoverAction;
            hoverAccount = newHover;
            hoverEllipsis = newEllipsis;
            hoverAdd = newAdd;
            hoverClose = newClose;
            hoverAction = newAction;
            Cursor = hit.Length > 0 ? Cursors.Hand : Cursors.Default;
            if (newHover >= 0)
            {
                keyboardActive = false;
            }
            if (changed)
            {
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverAccount = -1;
            hoverEllipsis = false;
            hoverAdd = false;
            hoverClose = false;
            hoverAction = string.Empty;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            keyboardActive = false;
            string hit = HitTest(e.Location);
            if (hit == "close")
            {
                Raise(CloseRequested);
            }
            else if (hit == "add")
            {
                Raise(AddRequested);
            }
            else if (hit == "cancel")
            {
                Raise(CancelAddRequested);
            }
            else if (hit == "back")
            {
                Raise(BackRequested);
            }
            else if (hit.StartsWith("account:", StringComparison.Ordinal))
            {
                int index = int.Parse(hit.Substring(hit.IndexOf(':') + 1), CultureInfo.InvariantCulture);
                if (index >= 0 && index < state.Accounts.Count && AccountChosen != null)
                {
                    keyboardIndex = index;
                    AccountChosen(state.Accounts[index].Id);
                }
            }
            else if (hit.StartsWith("ellipsis:", StringComparison.Ordinal))
            {
                int index = int.Parse(hit.Substring(hit.IndexOf(':') + 1), CultureInfo.InvariantCulture);
                if (index >= 0 && index < state.Accounts.Count && AccountMenuRequested != null)
                {
                    keyboardIndex = index;
                    RectangleF card = AccountRect(index);
                    Point screen = PointToScreen(new Point((int)(card.Right - 34f), (int)(card.Y + CardHeight / 2f + 4f)));
                    AccountMenuRequested(state.Accounts[index], screen);
                }
            }
        }

        private static void Raise(Action handler)
        {
            if (handler != null)
            {
                handler();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (mode != PickerMode.Accounts || MaxScroll() <= 0)
            {
                return;
            }
            int direction = e.Delta > 0 ? -1 : 1;
            scrollOffset = Math.Max(0, Math.Min(MaxScroll(), scrollOffset + direction * (CardHeight + CardGap)));
            hoverAccount = -1;
            hoverEllipsis = false;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.Up || code == Keys.Down || code == Keys.Enter || code == Keys.Escape)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (mode == PickerMode.AddWaiting)
                {
                    Raise(CancelAddRequested);
                }
                else if (mode == PickerMode.Accounts || mode == PickerMode.Error)
                {
                    Raise(CloseRequested);
                }
                e.Handled = true;
                return;
            }
            if (mode == PickerMode.Accounts)
            {
                if (e.Control && e.KeyCode == Keys.N)
                {
                    Raise(AddRequested);
                    e.Handled = true;
                    return;
                }
                if (AccountCount > 0 && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up))
                {
                    if (!keyboardActive)
                    {
                        keyboardActive = true;
                        keyboardIndex = Math.Max(0, Math.Min(keyboardIndex, AccountCount - 1));
                    }
                    else
                    {
                        keyboardIndex += e.KeyCode == Keys.Down ? 1 : -1;
                        if (keyboardIndex < 0) keyboardIndex = AccountCount - 1;
                        if (keyboardIndex >= AccountCount) keyboardIndex = 0;
                    }
                    EnsureIndexVisible(keyboardIndex);
                    hoverAccount = -1;
                    hoverEllipsis = false;
                    Invalidate();
                    e.Handled = true;
                    return;
                }
                if (e.KeyCode == Keys.Enter && AccountCount > 0 && AccountChosen != null)
                {
                    int index = keyboardActive ? keyboardIndex : Math.Max(0, Math.Min(keyboardIndex, AccountCount - 1));
                    if (state.Accounts.Count > 0)
                    {
                        AccountChosen(state.Accounts[index].Id);
                    }
                    e.Handled = true;
                }
            }
            else if (mode == PickerMode.Error && e.KeyCode == Keys.Enter)
            {
                Raise(BackRequested);
                e.Handled = true;
            }
        }
    }

    internal static class GraphicsExtensions
    {
        public static void FillRoundedRectFallback(this Graphics g, Brush brush, float x, float y, float width, float height, float radius)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                float d = radius * 2f;
                path.AddArc(x, y, d, d, 180f, 90f);
                path.AddArc(x + width - d, y, d, d, 270f, 90f);
                path.AddArc(x + width - d, y + height - d, d, d, 0f, 90f);
                path.AddArc(x, y + height - d, d, d, 90f, 90f);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }
    }
}
