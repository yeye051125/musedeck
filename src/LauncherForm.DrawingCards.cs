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

    }
}
