using System;
using System.Drawing;
using System.Windows.Forms;

namespace MuseAccountSwitcher
{
    internal sealed class PickerForm : Form
    {
        private const int FormWidth = 584;

        private readonly MuseController engine;
        private readonly PickerCanvas canvas;
        private readonly Timer animationTimer;
        private readonly Timer pollTimer;
        private readonly Timer dismissToMuseTimer;
        private bool operationInProgress;
        private bool allowClose;
        private bool completingAdd;
        private string lastErrorContext = "generic";
        private string pendingOriginalAccountId;
        private string observedLoginUserId;
        private int stableLoginPolls;

        public PickerForm()
        {
            engine = new MuseController();
            canvas = new PickerCanvas();
            canvas.Dock = DockStyle.Fill;
            canvas.AccountChosen += OnAccountChosen;
            canvas.AddRequested += OnAddRequested;
            canvas.AccountMenuRequested += OnAccountMenuRequested;
            canvas.CloseRequested += OnCloseRequested;
            canvas.CancelAddRequested += OnCancelAddRequested;
            canvas.BackRequested += OnBackRequested;
            Controls.Add(canvas);
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            MaximizeBox = false;
            MinimizeBox = false;
            Text = "Muse 账号选择";
            BackColor = Color.FromArgb(18, 19, 23);
            ClientSize = new Size(FormWidth, 420);
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }
            animationTimer = new Timer();
            animationTimer.Interval = 70;
            animationTimer.Tick += delegate { canvas.AdvanceAnimation(); };
            pollTimer = new Timer();
            pollTimer.Interval = 1000;
            pollTimer.Tick += OnLoginPollTick;
            dismissToMuseTimer = new Timer();
            dismissToMuseTimer.Interval = 1700;
            dismissToMuseTimer.Tick += delegate
            {
                dismissToMuseTimer.Stop();
                if (canvas.Mode == PickerMode.AddWaiting && WindowState != FormWindowState.Minimized)
                {
                    WindowState = FormWindowState.Minimized;
                }
            };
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

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            animationTimer.Start();
            canvas.ShowBusy("正在准备账号…", "正在读取这台电脑上的 Muse 登录状态");
            canvas.Focus();
            RunBackground<SwitcherState>(
                delegate { return engine.Initialize(); },
                delegate(SwitcherState state)
                {
                    ReturnToAccounts(null, null);
                },
                delegate(Exception error)
                {
                    lastErrorContext = "generic";
                    ShowFailure("无法准备账号列表", error);
                });
        }

        private static Exception Unwrap(Exception error)
        {
            AggregateException aggregate = error as AggregateException;
            if (aggregate != null)
            {
                AggregateException flattened = aggregate.Flatten();
                if (flattened.InnerExceptions.Count > 0)
                {
                    return flattened.InnerExceptions[0];
                }
            }
            return error ?? new Exception("未知错误");
        }

        private void PostUi(Action action)
        {
            try
            {
                if (IsDisposed || !IsHandleCreated)
                {
                    return;
                }
                BeginInvoke((Action)delegate
                {
                    if (!IsDisposed)
                    {
                        action();
                    }
                });
            }
            catch
            {
            }
        }

        private void RunBackground<T>(Func<T> work, Action<T> success, Action<Exception> failure)
        {
            System.Threading.Tasks.Task.Run(work).ContinueWith(delegate(System.Threading.Tasks.Task<T> task)
            {
                PostUi(delegate
                {
                    if (task.IsFaulted || task.IsCanceled)
                    {
                        Exception error = task.IsFaulted ? Unwrap(task.Exception) : new OperationCanceledException();
                        Log.Error("后台操作失败", error);
                        failure(error);
                    }
                    else
                    {
                        success(task.Result);
                    }
                });
            });
        }

        private void ResizeSmoothly(int desiredHeight)
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int newHeight = Math.Max(360, Math.Min(desiredHeight, area.Height - 16));
            if (ClientSize.Width == FormWidth && ClientSize.Height == newHeight)
            {
                return;
            }
            int oldCenterY = Top + Height / 2;
            ClientSize = new Size(FormWidth, newHeight);
            int newTop = oldCenterY - newHeight / 2;
            if (newTop < area.Top + 8)
            {
                newTop = area.Top + 8;
            }
            if (newTop + newHeight > area.Bottom - 8)
            {
                newTop = area.Bottom - 8 - newHeight;
            }
            Top = newTop;
        }

        private void ReturnToAccounts(string highlightId, string toast)
        {
            try
            {
                SwitcherState state = engine.LoadState();
                state = engine.ReconcileWithLive(state);
                LiveInfo live = MuseController.ReadLiveInfo();
                bool running = MuseController.IsMuseRunning();
                canvas.ShowAccounts(state, running, live.IsSignedIn ? live.UserId : null, highlightId, toast);
                ResizeSmoothly(PickerCanvas.DesiredHeightFor(state.Accounts.Count));
                canvas.Focus();
            }
            catch (Exception ex)
            {
                ShowFailure("无法读取账号列表", ex);
            }
        }

        private static string Friendly(Exception error)
        {
            Exception actual = Unwrap(error);
            string message = actual.Message;
            if (string.IsNullOrEmpty(message))
            {
                message = "发生了未知错误，请重试。";
            }
            return message;
        }

        private void ShowFailure(string title, Exception error)
        {
            operationInProgress = false;
            canvas.ShowError(title, Friendly(error) + "\n\n你的账号快照仍然保留，可以返回账号列表或重新打开切换器。");
            ResizeSmoothly(Math.Max(PickerCanvas.DesiredHeightFor(canvas.AccountCount), 430));
        }

        private void OnAccountChosen(string accountId)
        {
            if (operationInProgress || canvas.Mode != PickerMode.Accounts)
            {
                return;
            }
            operationInProgress = true;
            lastErrorContext = "generic";
            string name = accountId;
            try
            {
                SwitcherState state = engine.LoadState();
                foreach (AccountRecord account in state.Accounts)
                {
                    if (account.Id == accountId)
                    {
                        name = account.DisplayName;
                        break;
                    }
                }
            }
            catch
            {
            }
            string headline = "正在切换到 " + name + "…";
            canvas.ShowBusy(headline, "正在准备 Muse…");
            RunBackground<SwitchOutcome>(
                delegate
                {
                    return engine.SwitchTo(accountId, delegate(string message)
                    {
                        PostUi(delegate
                        {
                            if (canvas.Mode == PickerMode.Busy)
                            {
                                canvas.ShowBusy(headline, message);
                            }
                        });
                    });
                },
                delegate(SwitchOutcome outcome)
                {
                    operationInProgress = false;
                    allowClose = true;
                    Close();
                },
                delegate(Exception error)
                {
                    lastErrorContext = "generic";
                    ShowFailure("切换账号失败", error);
                });
        }

        private void OnAddRequested()
        {
            if (operationInProgress || canvas.Mode != PickerMode.Accounts)
            {
                return;
            }
            operationInProgress = true;
            lastErrorContext = "generic";
            canvas.ShowBusy("正在打开官方登录页…", "正在保存当前账号，请稍候");
            RunBackground<string>(
                delegate
                {
                    return engine.BeginAdd(delegate(string message)
                    {
                        PostUi(delegate
                        {
                            if (canvas.Mode == PickerMode.Busy)
                            {
                                canvas.ShowBusy("正在打开官方登录页…", message);
                            }
                        });
                    });
                },
                delegate(string originalActiveId)
                {
                    operationInProgress = false;
                    pendingOriginalAccountId = originalActiveId;
                    observedLoginUserId = null;
                    stableLoginPolls = 0;
                    completingAdd = false;
                    canvas.ShowAddWaiting();
                    ResizeSmoothly(PickerCanvas.AddWaitingHeight);
                    pollTimer.Start();
                    dismissToMuseTimer.Start();
                },
                delegate(Exception error)
                {
                    lastErrorContext = "generic";
                    ShowFailure("无法打开官方登录页", error);
                });
        }

        private void OnLoginPollTick(object sender, EventArgs e)
        {
            if (canvas.Mode != PickerMode.AddWaiting || operationInProgress || completingAdd)
            {
                pollTimer.Stop();
                return;
            }
            LiveInfo live = MuseController.ReadLiveInfo();
            if (!live.IsSignedIn)
            {
                observedLoginUserId = null;
                stableLoginPolls = 0;
                return;
            }
            if (observedLoginUserId == live.UserId)
            {
                stableLoginPolls++;
            }
            else
            {
                observedLoginUserId = live.UserId;
                stableLoginPolls = 1;
            }
            if (stableLoginPolls < 3)
            {
                return;
            }
            pollTimer.Stop();
            dismissToMuseTimer.Stop();
            completingAdd = true;
            operationInProgress = true;
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Show();
            Activate();
            canvas.ShowBusy("正在保存新账号…", "登录成功，正在关闭登录窗口并保存登录状态");
            RunBackground<AddOutcome>(
                delegate
                {
                    return engine.CompleteAdd(delegate(string message)
                    {
                        PostUi(delegate
                        {
                            if (canvas.Mode == PickerMode.Busy)
                            {
                                canvas.ShowBusy("正在保存新账号…", message);
                            }
                        });
                    });
                },
                delegate(AddOutcome outcome)
                {
                    completingAdd = false;
                    operationInProgress = false;
                    pendingOriginalAccountId = null;
                    observedLoginUserId = null;
                    stableLoginPolls = 0;
                    string highlight = outcome.Account != null ? outcome.Account.Id : null;
                    ReturnToAccounts(highlight, outcome.Message);
                },
                delegate(Exception error)
                {
                    completingAdd = false;
                    operationInProgress = false;
                    lastErrorContext = "add-save";
                    canvas.ShowError("新账号暂未保存", Friendly(error) + "\n\n请点击“返回账号列表”，切换器会恢复到添加前的状态。");
                    ResizeSmoothly(460);
                });
        }

        private void OnCancelAddRequested()
        {
            BeginCancelAdd();
        }

        private void BeginCancelAdd()
        {
            if (operationInProgress)
            {
                return;
            }
            operationInProgress = true;
            pollTimer.Stop();
            dismissToMuseTimer.Stop();
            completingAdd = false;
            string headline = "正在取消添加…";
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Show();
            Activate();
            canvas.ShowBusy(headline, "正在恢复原来的账号数据");
            string restoredHighlight = pendingOriginalAccountId;
            RunBackground<bool>(
                delegate
                {
                    engine.CancelAdd(delegate(string message)
                    {
                        PostUi(delegate
                        {
                            if (canvas.Mode == PickerMode.Busy)
                            {
                                canvas.ShowBusy(headline, message);
                            }
                        });
                    });
                    return true;
                },
                delegate(bool unused)
                {
                    operationInProgress = false;
                    pendingOriginalAccountId = null;
                    observedLoginUserId = null;
                    stableLoginPolls = 0;
                    lastErrorContext = "generic";
                    ReturnToAccounts(restoredHighlight, "已取消添加，恢复原来的账号");
                },
                delegate(Exception error)
                {
                    lastErrorContext = "generic";
                    ShowFailure("取消添加时出错", error);
                });
        }

        private void OnBackRequested()
        {
            if (operationInProgress)
            {
                return;
            }
            if (lastErrorContext == "add-save")
            {
                BeginCancelAdd();
                return;
            }
            lastErrorContext = "generic";
            ReturnToAccounts(null, null);
        }

        private void OnCloseRequested()
        {
            if (operationInProgress)
            {
                return;
            }
            if (canvas.Mode == PickerMode.AddWaiting || lastErrorContext == "add-save")
            {
                BeginCancelAdd();
                return;
            }
            allowClose = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!allowClose)
            {
                if (operationInProgress)
                {
                    e.Cancel = true;
                    return;
                }
                if (canvas.Mode == PickerMode.AddWaiting || lastErrorContext == "add-save")
                {
                    e.Cancel = true;
                    BeginCancelAdd();
                    return;
                }
                allowClose = true;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            animationTimer.Stop();
            pollTimer.Stop();
            dismissToMuseTimer.Stop();
            animationTimer.Dispose();
            pollTimer.Dispose();
            dismissToMuseTimer.Dispose();
            base.OnFormClosed(e);
        }

        private void OnAccountMenuRequested(AccountRecord account, Point screenPoint)
        {
            if (operationInProgress || canvas.Mode != PickerMode.Accounts)
            {
                return;
            }
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.Font = new Font("Microsoft YaHei UI", 10f, FontStyle.Regular);
            menu.BackColor = Color.FromArgb(35, 39, 48);
            menu.ForeColor = Color.FromArgb(235, 239, 246);
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());
            menu.Padding = new Padding(4, 5, 4, 5);
            ToolStripMenuItem rename = new ToolStripMenuItem("重命名账号");
            rename.ForeColor = Color.FromArgb(235, 239, 246);
            rename.Padding = new Padding(6, 3, 12, 3);
            ToolStripMenuItem remove = new ToolStripMenuItem("移除账号");
            remove.ForeColor = Color.FromArgb(255, 139, 139);
            remove.Padding = new Padding(6, 3, 12, 3);
            menu.Items.Add(rename);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(remove);
            rename.Click += delegate
            {
                BeginInvoke((Action)delegate { ShowRenameDialog(account); });
            };
            remove.Click += delegate
            {
                BeginInvoke((Action)delegate { ShowRemoveDialog(account); });
            };
            menu.Closed += delegate
            {
                try { menu.Dispose(); } catch { }
            };
            menu.Show(screenPoint);
        }

        private void ShowRenameDialog(AccountRecord account)
        {
            if (operationInProgress)
            {
                return;
            }
            string newName = null;
            using (PromptDialog dialog = new PromptDialog(
                "重命名账号",
                "设置一个容易辨认的名称，仅保存在这台电脑上。",
                account.DisplayName,
                "保存",
                delegate(string value)
                {
                    if (string.IsNullOrEmpty(value))
                    {
                        return "账号名称不能为空。";
                    }
                    if (value.Length > 24)
                    {
                        return "账号名称最多 24 个字符。";
                    }
                    try
                    {
                        engine.RenameAccount(account.Id, value);
                        return null;
                    }
                    catch (Exception ex)
                    {
                        return ex.Message;
                    }
                }))
            {
                dialog.Owner = this;
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    newName = dialog.Value;
                }
            }
            if (newName != null)
            {
                ReturnToAccounts(account.Id, "已重命名为「" + newName + "」");
            }
        }

        private void ShowRemoveDialog(AccountRecord account)
        {
            if (operationInProgress)
            {
                return;
            }
            SwitcherState state = engine.LoadState();
            LiveInfo live = MuseController.ReadLiveInfo();
            bool isLive = live.IsSignedIn && string.Equals(live.UserId, account.UserId, StringComparison.Ordinal);
            bool isActive = account.Id == state.ActiveAccountId || isLive;
            if (isActive)
            {
                using (ConfirmDialog dialog = new ConfirmDialog(
                    "不能移除这个账号",
                    "「" + account.DisplayName + "」正在使用或上次使用。请先切换到另一个账号，再回来移除它。",
                    "知道了",
                    false,
                    false))
                {
                    dialog.Owner = this;
                    dialog.ShowDialog();
                }
                return;
            }
            bool confirmed = false;
            using (ConfirmDialog dialog = new ConfirmDialog(
                "移除已保存的账号？",
                "将从切换器移除「" + account.DisplayName + "」在这台电脑上保存的登录数据。Muse 服务器上的账号和聊天不会被删除。",
                "移除账号",
                true,
                true))
            {
                dialog.Owner = this;
                confirmed = dialog.ShowDialog() == DialogResult.OK;
            }
            if (!confirmed)
            {
                return;
            }
            operationInProgress = true;
            lastErrorContext = "generic";
            string headline = "正在移除 " + account.DisplayName + "…";
            canvas.ShowBusy(headline, "正在删除本机保存的登录快照");
            RunBackground<bool>(
                delegate
                {
                    engine.DeleteAccount(account.Id);
                    return true;
                },
                delegate(bool unused)
                {
                    operationInProgress = false;
                    ReturnToAccounts(null, "已移除 " + account.DisplayName);
                },
                delegate(Exception error)
                {
                    lastErrorContext = "generic";
                    ShowFailure("移除账号失败", error);
                });
        }
    }
}
