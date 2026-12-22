using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace MuseAccountSwitcher
{
    /// <summary>
    /// Owns the on-disk account snapshots and the official Muse process.
    /// Muse keeps one encrypted login per Windows package profile. A profile is
    /// copied out only while Muse is stopped, then restored before the next launch.
    /// </summary>
    public sealed class MuseController
    {
        private readonly object stateGate = new object();

        public MuseController()
        {
            Directory.CreateDirectory(AppPaths.StateRoot);
            Directory.CreateDirectory(AppPaths.ProfilesRoot);
            Directory.CreateDirectory(AppPaths.StagingRoot);
            Directory.CreateDirectory(AppPaths.LogsRoot);
        }

        private static string UtcNow()
        {
            return DateTime.UtcNow.ToString("o");
        }

        public SwitcherState LoadState()
        {
            lock (stateGate)
            {
                SwitcherState state = TryReadState(AppPaths.StateFile);
                if (state == null)
                {
                    state = TryReadState(AppPaths.StateBackupFile);
                }
                if (state == null)
                {
                    state = new SwitcherState();
                }
                NormalizeState(state);
                return state;
            }
        }

        private static SwitcherState TryReadState(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }
                SwitcherState state = Json.Deserialize<SwitcherState>(File.ReadAllText(path));
                if (state == null)
                {
                    return null;
                }
                return state;
            }
            catch (Exception ex)
            {
                Log.Warn("读取状态文件失败，将尝试备份：" + ex.GetType().Name);
                return null;
            }
        }

        private static void NormalizeState(SwitcherState state)
        {
            if (state.Accounts == null)
            {
                state.Accounts = new List<AccountRecord>();
            }
            state.Accounts.RemoveAll(delegate(AccountRecord a)
            {
                return a == null || string.IsNullOrEmpty(a.Id) || string.IsNullOrEmpty(a.UserId);
            });
            foreach (AccountRecord account in state.Accounts)
            {
                if (string.IsNullOrEmpty(account.DisplayName))
                {
                    account.DisplayName = "Muse 账号";
                }
                if (string.IsNullOrEmpty(account.CreatedUtc))
                {
                    account.CreatedUtc = UtcNow();
                }
                if (string.IsNullOrEmpty(account.LastUsedUtc))
                {
                    account.LastUsedUtc = account.CreatedUtc;
                }
            }
            if (state.Version <= 0)
            {
                state.Version = 1;
            }
        }

        public void SaveState(SwitcherState state)
        {
            lock (stateGate)
            {
                Directory.CreateDirectory(AppPaths.StateRoot);
                string json = Json.Serialize(state);
                if (File.Exists(AppPaths.StateFile))
                {
                    try
                    {
                        File.Copy(AppPaths.StateFile, AppPaths.StateBackupFile, true);
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("更新状态备份失败：" + ex.GetType().Name);
                    }
                }
                FileOps.AtomicWriteText(AppPaths.StateFile, json);
            }
        }

        public static LiveInfo ReadLiveInfo()
        {
            return ReadLiveInfoAt(AppPaths.PackageRoot);
        }

        private static LiveInfo ReadLiveInfoAt(string packageRoot)
        {
            LiveInfo info = new LiveInfo();
            try
            {
                string tokenPath = AppPaths.NativeTokenFile(packageRoot);
                info.HasNativeToken = File.Exists(tokenPath) && new FileInfo(tokenPath).Length > 128;
                string runPath = Path.Combine(packageRoot, "LocalState", "run.json");
                string runText = ReadSharedText(runPath);
                if (!string.IsNullOrEmpty(runText))
                {
                    Match runMatch = Regex.Match(runText, "\"user_id\"\\s*:\\s*\"([0-9]+)\"");
                    if (runMatch.Success)
                    {
                        info.UserId = runMatch.Groups[1].Value;
                    }
                }
                string defaultsPath = Path.Combine(packageRoot, "LocalState", "auth", "defaults.json");
                string defaultsText = ReadSharedText(defaultsPath);
                if (!string.IsNullOrEmpty(defaultsText))
                {
                    info.HasAuthenticatedFlag = Regex.IsMatch(defaultsText, "\"muse_has_authenticated\"\\s*:\\s*true");
                    if (string.IsNullOrEmpty(info.UserId))
                    {
                        Match userMatch = Regex.Match(defaultsText, "\"muse_sign_in_user\"\\s*:\\s*\"([0-9]+)\"");
                        if (userMatch.Success)
                        {
                            info.UserId = userMatch.Groups[1].Value;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("读取 Muse 登录标记失败：" + ex.GetType().Name);
            }
            return info;
        }

        private static string ReadSharedText(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (StreamReader reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        public static bool IsMuseRunning()
        {
            Process[] processes = Process.GetProcessesByName("Muse.Root");
            try
            {
                return processes.Length > 0;
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }

        private static List<int> MuseWebViewProcessIds()
        {
            List<int> ids = new List<int>();
            try
            {
                string query = "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'msedgewebview2.exe'";
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(query))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject item in results)
                    {
                        object cmd = item["CommandLine"];
                        if (cmd != null && cmd.ToString().IndexOf(AppConstants.PackageFamilyName, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            object pid = item["ProcessId"];
                            if (pid != null)
                            {
                                ids.Add(Convert.ToInt32(pid));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("枚举 Muse WebView 进程失败：" + ex.GetType().Name);
            }
            return ids;
        }

        private static void RunTaskKill(int pid)
        {
            try
            {
                ProcessStartInfo start = new ProcessStartInfo();
                start.FileName = Path.Combine(Environment.SystemDirectory, "taskkill.exe");
                start.Arguments = "/PID " + pid + " /T /F";
                start.UseShellExecute = false;
                start.CreateNoWindow = true;
                start.RedirectStandardOutput = true;
                start.RedirectStandardError = true;
                start.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process process = Process.Start(start))
                {
                    process.WaitForExit(10000);
                }
            }
            catch (Exception ex)
            {
                Log.Warn("结束进程 " + pid + " 时出现问题：" + ex.GetType().Name);
            }
        }

        /// <summary>
        /// Stops Muse and waits for its WebView2 children to release the profile files.
        /// The official app has no "quit for profile switch" API, so this is a forceful close.
        /// </summary>
        public static void StopMuse()
        {
            Process[] roots = Process.GetProcessesByName("Muse.Root");
            if (roots.Length > 0)
            {
                foreach (Process root in roots)
                {
                    int pid = root.Id;
                    root.Dispose();
                    RunTaskKill(pid);
                }
            }
            DateTime deadline = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < deadline)
            {
                if (!IsMuseRunning() && MuseWebViewProcessIds().Count == 0)
                {
                    break;
                }
                Thread.Sleep(180);
            }
            List<int> remaining = MuseWebViewProcessIds();
            foreach (int pid in remaining)
            {
                RunTaskKill(pid);
            }
            if (remaining.Count > 0)
            {
                DateTime second = DateTime.UtcNow.AddSeconds(4);
                while (DateTime.UtcNow < second && MuseWebViewProcessIds().Count > 0)
                {
                    Thread.Sleep(150);
                }
            }
            Thread.Sleep(650);
        }

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        public static bool FocusMuse()
        {
            Process[] roots = Process.GetProcessesByName("Muse.Root");
            try
            {
                foreach (Process root in roots)
                {
                    root.Refresh();
                    IntPtr handle = root.MainWindowHandle;
                    if (handle != IntPtr.Zero)
                    {
                        ShowWindow(handle, 9);
                        BringWindowToTop(handle);
                        SetForegroundWindow(handle);
                        return true;
                    }
                }
            }
            finally
            {
                foreach (Process root in roots)
                {
                    root.Dispose();
                }
            }
            return false;
        }

        public static void LaunchMuseAndWait()
        {
            Log.Info("正在打开官方 Muse。");
            ProcessStartInfo start = new ProcessStartInfo();
            start.FileName = "explorer.exe";
            start.Arguments = "shell:AppsFolder\\" + AppConstants.AppUserModelId;
            start.UseShellExecute = true;
            Process.Start(start);
            DateTime deadline = DateTime.UtcNow.AddSeconds(18);
            while (DateTime.UtcNow < deadline)
            {
                if (IsMuseRunning())
                {
                    Log.Info("官方 Muse 已启动。");
                    return;
                }
                Thread.Sleep(180);
            }
            throw new InvalidOperationException("没有等到 Muse 启动。请确认 Meta Muse 仍已安装，然后重试。");
        }

        private static void ResetStaging()
        {
            try
            {
                Directory.CreateDirectory(AppPaths.StagingRoot);
                foreach (string entry in Directory.GetFileSystemEntries(AppPaths.StagingRoot))
                {
                    try
                    {
                        if (Directory.Exists(entry))
                        {
                            FileOps.DeleteDirectory(entry);
                        }
                        else
                        {
                            File.SetAttributes(entry, FileAttributes.Normal);
                            File.Delete(entry);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("清理临时目录失败：" + ex.GetType().Name);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("清理暂存区失败：" + ex.GetType().Name);
            }
        }

        public SwitcherState Initialize()
        {
            Log.Info("开始初始化账号切换器。");
            ResetStaging();
            RecoverInterruptedAdd();
            SwitcherState state = LoadState();
            LiveInfo live = ReadLiveInfo();
            bool running = IsMuseRunning();
            if (state.Accounts.Count == 0 && live.IsSignedIn)
            {
                if (running)
                {
                    Log.Info("首次运行：正在暂停官方 Muse 以保存初始账号。");
                    StopMuse();
                }
                live = ReadLiveInfo();
                if (live.IsSignedIn)
                {
                    AccountRecord account = CreateAccount(state, live.UserId);
                    SnapshotLive(account);
                    account.LastUsedUtc = UtcNow();
                    state.Accounts.Add(account);
                    state.ActiveAccountId = account.Id;
                    SaveState(state);
                    Log.Info("已保存初始账号：" + account.DisplayName);
                }
            }
            state = ReconcileWithLive(state);
            return state;
        }

        private void RecoverInterruptedAdd()
        {
            try
            {
                if (!Directory.Exists(AppPaths.PendingAddRoot) || Directory.GetFileSystemEntries(AppPaths.PendingAddRoot).Length == 0)
                {
                    if (Directory.Exists(AppPaths.PendingAddRoot))
                    {
                        Directory.Delete(AppPaths.PendingAddRoot, true);
                    }
                    return;
                }
                Log.Warn("发现上次未完成的添加账号操作，正在恢复。");
                if (IsMuseRunning())
                {
                    StopMuse();
                }
                SwitcherState state = LoadState();
                LiveInfo live = ReadLiveInfo();
                if (live.IsSignedIn)
                {
                    try
                    {
                        AccountRecord account = FindOrCreate(state, live.UserId);
                        SnapshotLive(account);
                        account.LastUsedUtc = UtcNow();
                        state.ActiveAccountId = account.Id;
                        SaveState(state);
                        FileOps.DeleteDirectory(AppPaths.PendingAddRoot);
                        Log.Info("已把中断前登录成功的账号保存下来。");
                        return;
                    }
                    catch (Exception ex)
                    {
                        Log.Error("恢复新登录账号失败，将保留待恢复数据。", ex);
                        return;
                    }
                }
                string discard = Path.Combine(AppPaths.StagingRoot, "interrupted-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(discard);
                MoveChildren(AppPaths.PackageRoot, discard);
                try
                {
                    MoveChildren(AppPaths.PendingAddRoot, AppPaths.PackageRoot);
                }
                catch
                {
                    try { MoveChildren(discard, AppPaths.PackageRoot); } catch { }
                    throw;
                }
                FileOps.DeleteDirectory(discard);
                FileOps.DeleteDirectory(AppPaths.PendingAddRoot);
                Log.Info("已还原添加账号前的 Muse 数据。");
            }
            catch (Exception ex)
            {
                Log.Error("恢复未完成的添加操作失败", ex);
            }
        }

        private static AccountRecord FindAccount(SwitcherState state, string accountId)
        {
            return state.Accounts.FirstOrDefault(delegate(AccountRecord a) { return a.Id == accountId; });
        }

        private static AccountRecord FindByUserId(SwitcherState state, string userId)
        {
            return state.Accounts.FirstOrDefault(delegate(AccountRecord a) { return a.UserId == userId; });
        }

        private static AccountRecord CreateAccount(SwitcherState state, string userId)
        {
            int ordinal = state.Accounts.Count + 1;
            while (state.Accounts.Any(delegate(AccountRecord a) { return a.DisplayName == "账号 " + ordinal; }))
            {
                ordinal++;
            }
            AccountRecord account = new AccountRecord();
            account.Id = Guid.NewGuid().ToString("N");
            account.DisplayName = "账号 " + ordinal;
            account.UserId = userId;
            account.CreatedUtc = UtcNow();
            account.LastUsedUtc = account.CreatedUtc;
            account.ColorIndex = state.Accounts.Count % 6;
            return account;
        }

        private static AccountRecord FindOrCreate(SwitcherState state, string userId)
        {
            AccountRecord account = FindByUserId(state, userId);
            if (account == null)
            {
                account = CreateAccount(state, userId);
                state.Accounts.Add(account);
            }
            return account;
        }

        public SwitcherState ReconcileWithLive(SwitcherState state)
        {
            LiveInfo live = ReadLiveInfo();
            bool changed = false;
            if (live.IsSignedIn)
            {
                AccountRecord account = FindByUserId(state, live.UserId);
                if (account == null)
                {
                    account = CreateAccount(state, live.UserId);
                    state.Accounts.Add(account);
                    changed = true;
                    Log.Info("发现官方 Muse 中已登录的账号：" + account.DisplayName);
                }
                if (state.ActiveAccountId != account.Id)
                {
                    state.ActiveAccountId = account.Id;
                    changed = true;
                }
            }
            if (string.IsNullOrEmpty(state.ActiveAccountId) || FindAccount(state, state.ActiveAccountId) == null)
            {
                if (state.Accounts.Count > 0)
                {
                    AccountRecord latest = state.Accounts.OrderByDescending(delegate(AccountRecord a) { return a.LastUsedUtc ?? string.Empty; }).First();
                    state.ActiveAccountId = latest.Id;
                    changed = true;
                }
                else if (state.ActiveAccountId != null)
                {
                    state.ActiveAccountId = null;
                    changed = true;
                }
            }
            if (changed)
            {
                SaveState(state);
            }
            return state;
        }

        private static void SnapshotLive(AccountRecord account)
        {
            LiveInfo live = ReadLiveInfo();
            if (!live.IsSignedIn)
            {
                throw new InvalidOperationException("Muse 当前没有已登录的账号可以保存。");
            }
            if (string.Equals(live.UserId, account.UserId, StringComparison.Ordinal) == false)
            {
                account.UserId = live.UserId;
            }
            if (!Directory.Exists(AppPaths.PackageRoot))
            {
                throw new DirectoryNotFoundException("找不到 Muse 的本地数据目录。");
            }
            string tokenSource = AppPaths.NativeTokenFile(AppPaths.PackageRoot);
            if (!File.Exists(tokenSource) || new FileInfo(tokenSource).Length <= 128)
            {
                throw new InvalidOperationException("Muse 的登录凭据尚未就绪，请稍后重试。");
            }
            string stage = Path.Combine(AppPaths.StagingRoot, "capture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(AppPaths.StagingRoot);
            try
            {
                FileOps.CopyTree(AppPaths.PackageRoot, stage);
                LiveInfo staged = ReadLiveInfoAt(stage);
                if (!staged.HasNativeToken || !string.Equals(staged.UserId, live.UserId, StringComparison.Ordinal))
                {
                    throw new IOException("保存后的账号数据校验失败，已保留原快照。");
                }
                string final = AppPaths.ProfileDataDir(account.Id);
                Directory.CreateDirectory(Path.GetDirectoryName(final));
                string old = null;
                if (Directory.Exists(final))
                {
                    old = final + ".old-" + Guid.NewGuid().ToString("N");
                    FileOps.MoveDirectory(final, old);
                }
                try
                {
                    FileOps.MoveDirectory(stage, final);
                }
                catch
                {
                    if (old != null && Directory.Exists(old) && !Directory.Exists(final))
                    {
                        try { FileOps.MoveDirectory(old, final); } catch { }
                    }
                    throw;
                }
                if (old != null)
                {
                    FileOps.DeleteDirectory(old);
                }
                account.LastSnapshotUtc = UtcNow();
                Log.Info("账号快照已更新：" + account.DisplayName);
            }
            finally
            {
                if (Directory.Exists(stage))
                {
                    try { FileOps.DeleteDirectory(stage); } catch { }
                }
            }
        }

        private static void MoveChildren(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string entry in Directory.GetFileSystemEntries(source))
            {
                string name = Path.GetFileName(entry);
                string target = Path.Combine(destination, name);
                if (Directory.Exists(entry))
                {
                    FileOps.MoveDirectory(entry, target);
                }
                else
                {
                    FileOps.MoveFile(entry, target);
                }
            }
        }

        private static void RestoreProfile(AccountRecord account)
        {
            string snapshot = AppPaths.ProfileDataDir(account.Id);
            if (!Directory.Exists(snapshot))
            {
                throw new InvalidOperationException("这个账号的本地快照不存在，请通过“添加新账号”重新登录保存。");
            }
            string snapshotToken = AppPaths.NativeTokenFile(snapshot);
            if (!File.Exists(snapshotToken) || new FileInfo(snapshotToken).Length <= 128)
            {
                throw new InvalidOperationException("这个账号的快照中缺少登录凭据，请重新添加该账号。");
            }
            Directory.CreateDirectory(AppPaths.PackageRoot);
            string rollback = Path.Combine(AppPaths.StagingRoot, "rollback-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(rollback);
            string failed = null;
            bool originalMoved = false;
            try
            {
                try
                {
                    MoveChildren(AppPaths.PackageRoot, rollback);
                    originalMoved = true;
                    FileOps.CopyTree(snapshot, AppPaths.PackageRoot);
                }
                catch
                {
                    try
                    {
                        if (originalMoved)
                        {
                            failed = Path.Combine(AppPaths.StagingRoot, "failed-" + Guid.NewGuid().ToString("N"));
                            Directory.CreateDirectory(failed);
                            if (Directory.Exists(AppPaths.PackageRoot) && Directory.GetFileSystemEntries(AppPaths.PackageRoot).Length > 0)
                            {
                                MoveChildren(AppPaths.PackageRoot, failed);
                            }
                        }
                        MoveChildren(rollback, AppPaths.PackageRoot);
                    }
                    catch (Exception rollbackError)
                    {
                        Log.Error("回滚 Muse 数据时出错", rollbackError);
                    }
                    throw;
                }
                FileOps.DeleteDirectory(rollback);
                Log.Info("已载入账号：" + account.DisplayName);
            }
            finally
            {
                if (failed != null && Directory.Exists(failed))
                {
                    try { FileOps.DeleteDirectory(failed); } catch { }
                }
            }
        }

        public SwitchOutcome SwitchTo(string accountId, Action<string> progress)
        {
            SwitcherState state = LoadState();
            AccountRecord target = FindAccount(state, accountId);
            if (target == null)
            {
                throw new InvalidOperationException("找不到所选账号。");
            }
            if (progress == null)
            {
                progress = delegate { };
            }
            bool running = IsMuseRunning();
            LiveInfo live = ReadLiveInfo();
            bool liveSignedIn = live.IsSignedIn;
            if (running && liveSignedIn && string.Equals(live.UserId, target.UserId, StringComparison.Ordinal))
            {
                target.LastUsedUtc = UtcNow();
                state.ActiveAccountId = target.Id;
                SaveState(state);
                FocusMuse();
                Log.Info("Muse 已在运行，直接切回：" + target.DisplayName);
                return new SwitchOutcome { Success = true, AlreadyRunning = true, Message = "已切换到正在运行的 " + target.DisplayName };
            }
            if (!running && liveSignedIn && string.Equals(live.UserId, target.UserId, StringComparison.Ordinal))
            {
                progress("正在保存登录状态…");
                SnapshotLive(target);
                target.LastUsedUtc = UtcNow();
                state.ActiveAccountId = target.Id;
                SaveState(state);
                progress("正在打开 Muse…");
                LaunchMuseAndWait();
                return new SwitchOutcome { Success = true, AlreadyRunning = false, SwitchedProfile = false, Message = "已打开 " + target.DisplayName };
            }
            if (running)
            {
                progress("正在关闭 Muse…");
                StopMuse();
                live = ReadLiveInfo();
                liveSignedIn = live.IsSignedIn;
            }
            if (liveSignedIn)
            {
                AccountRecord liveAccount = FindByUserId(state, live.UserId);
                if (liveAccount == null)
                {
                    liveAccount = CreateAccount(state, live.UserId);
                    state.Accounts.Add(liveAccount);
                }
                progress("正在保存账号进度…");
                SnapshotLive(liveAccount);
                liveAccount.LastUsedUtc = UtcNow();
                state.ActiveAccountId = liveAccount.Id;
                SaveState(state);
                if (liveAccount.Id == target.Id)
                {
                    progress("正在打开 Muse…");
                    LaunchMuseAndWait();
                    return new SwitchOutcome { Success = true, AlreadyRunning = false, SwitchedProfile = false, Message = "已打开 " + target.DisplayName };
                }
            }
            target = FindAccount(state, accountId);
            progress("正在切换到" + target.DisplayName + "…");
            RestoreProfile(target);
            target.LastUsedUtc = UtcNow();
            state.ActiveAccountId = target.Id;
            SaveState(state);
            progress("正在打开 Muse…");
            LaunchMuseAndWait();
            return new SwitchOutcome { Success = true, SwitchedProfile = true, Message = "已切换到 " + target.DisplayName };
        }

        /// <summary>
        /// Moves the current signed-in profile aside and opens official Muse with a
        /// clean package profile so the user can sign in to another account directly
        /// on Meta's own sign-in page.
        /// </summary>
        public string BeginAdd(Action<string> progress)
        {
            if (progress == null)
            {
                progress = delegate { };
            }
            SwitcherState state = LoadState();
            bool running = IsMuseRunning();
            if (running)
            {
                progress("正在保存当前账号…");
                StopMuse();
            }
            LiveInfo live = ReadLiveInfo();
            if (live.IsSignedIn)
            {
                AccountRecord current = FindOrCreate(state, live.UserId);
                progress("正在保存当前账号…");
                SnapshotLive(current);
                current.LastUsedUtc = UtcNow();
                state.ActiveAccountId = current.Id;
                SaveState(state);
            }
            if (Directory.Exists(AppPaths.PendingAddRoot))
            {
                FileOps.DeleteDirectory(AppPaths.PendingAddRoot);
            }
            Directory.CreateDirectory(AppPaths.PendingAddRoot);
            if (Directory.Exists(AppPaths.PackageRoot))
            {
                try
                {
                    MoveChildren(AppPaths.PackageRoot, AppPaths.PendingAddRoot);
                }
                catch
                {
                    try { MoveChildren(AppPaths.PendingAddRoot, AppPaths.PackageRoot); } catch { }
                    throw;
                }
            }
            try
            {
                progress("正在打开官方登录页…");
                LaunchMuseAndWait();
            }
            catch
            {
                try
                {
                    StopMuse();
                    string discard = Path.Combine(AppPaths.StagingRoot, "failed-add-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(discard);
                    MoveChildren(AppPaths.PackageRoot, discard);
                    MoveChildren(AppPaths.PendingAddRoot, AppPaths.PackageRoot);
                    FileOps.DeleteDirectory(discard);
                    FileOps.DeleteDirectory(AppPaths.PendingAddRoot);
                }
                catch (Exception ex)
                {
                    Log.Error("打开登录页失败后的还原也失败", ex);
                }
                throw;
            }
            return state.ActiveAccountId;
        }

        public AddOutcome CompleteAdd(Action<string> progress)
        {
            if (progress == null)
            {
                progress = delegate { };
            }
            LiveInfo live = ReadLiveInfo();
            if (!live.IsSignedIn)
            {
                throw new InvalidOperationException("还没有检测到新的登录，请先在 Muse 官方窗口中完成登录。");
            }
            progress("正在保存新账号…");
            if (IsMuseRunning())
            {
                StopMuse();
            }
            live = ReadLiveInfo();
            if (!live.IsSignedIn)
            {
                throw new InvalidOperationException("Muse 已退出，未能读取新账号的登录状态，请重试。");
            }
            SwitcherState state = LoadState();
            AccountRecord account = FindByUserId(state, live.UserId);
            bool existed = account != null;
            if (!existed)
            {
                account = CreateAccount(state, live.UserId);
            }
            SnapshotLive(account);
            if (!existed)
            {
                state.Accounts.Add(account);
            }
            account.LastUsedUtc = UtcNow();
            state.ActiveAccountId = account.Id;
            SaveState(state);
            FileOps.DeleteDirectory(AppPaths.PendingAddRoot);
            AddOutcome outcome = new AddOutcome();
            outcome.Success = true;
            outcome.AlreadyExisted = existed;
            outcome.Account = account;
            outcome.Message = existed ? "这个账号已经添加过了，已更新它的登录状态。" : "已添加 " + account.DisplayName;
            Log.Info(outcome.Message);
            return outcome;
        }

        public void CancelAdd(Action<string> progress)
        {
            if (progress == null)
            {
                progress = delegate { };
            }
            progress("正在恢复原账号…");
            if (IsMuseRunning())
            {
                StopMuse();
            }
            bool hasPending = Directory.Exists(AppPaths.PendingAddRoot) && Directory.GetFileSystemEntries(AppPaths.PendingAddRoot).Length > 0;
            if (!hasPending)
            {
                if (Directory.Exists(AppPaths.PendingAddRoot))
                {
                    try { Directory.Delete(AppPaths.PendingAddRoot, true); } catch { }
                }
                return;
            }
            string discard = Path.Combine(AppPaths.StagingRoot, "cancel-add-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(discard);
            bool movedCurrent = false;
            try
            {
                if (Directory.Exists(AppPaths.PackageRoot) && Directory.GetFileSystemEntries(AppPaths.PackageRoot).Length > 0)
                {
                    MoveChildren(AppPaths.PackageRoot, discard);
                    movedCurrent = true;
                }
                MoveChildren(AppPaths.PendingAddRoot, AppPaths.PackageRoot);
            }
            catch
            {
                try
                {
                    if (Directory.Exists(AppPaths.PackageRoot) && Directory.GetFileSystemEntries(AppPaths.PackageRoot).Length > 0)
                    {
                        MoveChildren(AppPaths.PackageRoot, AppPaths.PendingAddRoot);
                    }
                    if (movedCurrent)
                    {
                        MoveChildren(discard, AppPaths.PackageRoot);
                    }
                }
                catch (Exception rollbackError)
                {
                    Log.Error("取消添加失败后的回滚出错", rollbackError);
                }
                throw;
            }
            FileOps.DeleteDirectory(discard);
            FileOps.DeleteDirectory(AppPaths.PendingAddRoot);
            Log.Info("已取消添加账号并恢复原数据。");
        }

        public void RenameAccount(string accountId, string newName)
        {
            if (string.IsNullOrEmpty(newName))
            {
                throw new InvalidOperationException("账号名称不能为空。");
            }
            newName = newName.Trim();
            if (newName.Length == 0 || newName.Length > 24)
            {
                throw new InvalidOperationException("账号名称需要是 1 到 24 个字符。");
            }
            for (int i = 0; i < newName.Length; i++)
            {
                if (char.IsControl(newName[i]))
                {
                    throw new InvalidOperationException("账号名称中不能包含控制字符。");
                }
            }
            SwitcherState state = LoadState();
            AccountRecord account = FindAccount(state, accountId);
            if (account == null)
            {
                throw new InvalidOperationException("找不到要重命名的账号。");
            }
            account.DisplayName = newName;
            SaveState(state);
        }

        public void DeleteAccount(string accountId)
        {
            SwitcherState state = LoadState();
            AccountRecord account = FindAccount(state, accountId);
            if (account == null)
            {
                return;
            }
            LiveInfo live = ReadLiveInfo();
            bool isLive = live.IsSignedIn && string.Equals(live.UserId, account.UserId, StringComparison.Ordinal);
            if (account.Id == state.ActiveAccountId || isLive)
            {
                throw new InvalidOperationException("正在使用或上次使用的账号不能删除，请先切换到其他账号。");
            }
            state.Accounts.Remove(account);
            SaveState(state);
            string directory = Path.Combine(AppPaths.ProfilesRoot, account.Id);
            if (Directory.Exists(directory))
            {
                FileOps.DeleteDirectory(directory);
            }
            Log.Info("已移除账号：" + account.DisplayName);
        }
    }
}
