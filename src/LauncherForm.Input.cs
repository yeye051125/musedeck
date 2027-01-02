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
        // Input, context menus and account commands
        // ------------------------------------------------------------------
        void ShowNotice(string text)
        {
            notice = Loc.Auto(text ?? "");
            noticeUntil = DateTime.UtcNow.AddSeconds(3.4);
            noticeAlpha.Snap(0); noticeAlpha.Target = 1;
            Invalidate();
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

    }
}
