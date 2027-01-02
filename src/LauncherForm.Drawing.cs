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

    }
}
