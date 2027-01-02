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

    }
}
