using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace MuseLaunchpad
{
    internal enum InstanceStatus { Stopped, Starting, Running, Crashed }

    internal sealed class InstanceEntry
    {
        public string AccountId;
        public Process Process;
        public IntPtr WindowHandle;
        public InstanceStatus Status;
        public DateTime StartedUtc;
        public string LastError;
        public string DisplayName;
        public WindowPlacement DesiredPlacement;
        public DateTime? ExitedUtc;
        public int? LastExitCode;
        public bool PlacementApplied;
        public bool HiddenNoticeLogged;
    }

    internal sealed class TrackedProcess
    {
        public int Pid { get; set; }
        public string AccountId { get; set; }
        public long StartTimeUtcTicks { get; set; }
    }

    internal sealed class RunRecordState
    {
        public List<TrackedProcess> Processes { get; set; }
        public RunRecordState() { Processes = new List<TrackedProcess>(); }
    }

    internal sealed class InstanceManager : IDisposable
    {
        readonly Dictionary<string, InstanceEntry> entries = new Dictionary<string, InstanceEntry>(StringComparer.OrdinalIgnoreCase);
        readonly object gate = new object();
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        bool disposed;

        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool altTab);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT rect);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        public InstanceManager()
        {
            Directory.CreateDirectory(AppPaths.ProfilesRoot);
        }

        // Hot-upgrade friendly: live official instances recorded by the previous
        // launcher process are adopted instead of killed. Dead/invalid records are ignored.
        public int AdoptRecorded()
        {
            lock (gate)
            {
                int adopted = 0;
                if (!File.Exists(AppPaths.RunRecord)) return 0;
                try
                {
                    var rec = json.Deserialize<RunRecordState>(File.ReadAllText(AppPaths.RunRecord, Encoding.UTF8));
                    if (rec != null && rec.Processes != null)
                        foreach (var t in rec.Processes)
                        {
                            try
                            {
                                var p = Process.GetProcessById(t.Pid);
                                if (p.HasExited) continue;
                                long actualStart;
                                if (!IsOwnedRootProcess(p, out actualStart)) continue;
                                if (!ProcessPolicy.StartTimeMatches(t.StartTimeUtcTicks, actualStart))
                                {
                                    AppPaths.Log("WARN", "跳过启动时间不匹配的旧记录，PID 可能已被复用 PID=" + t.Pid);
                                    continue;
                                }
                                IntPtr h = FindWindowForPid(t.Pid);
                                DateTime started; try { started = p.StartTime.ToUniversalTime(); } catch { started = DateTime.UtcNow; }
                                entries[t.AccountId] = new InstanceEntry { AccountId = t.AccountId, Process = p, WindowHandle = h, Status = InstanceStatus.Running, StartedUtc = started };
                                adopted++;
                                AppPaths.Log("INFO", "接管仍在运行的官方实例 " + t.AccountId + " PID=" + t.Pid + " HWND=" + h);
                            }
                            catch { }
                        }
                }
                catch (Exception ex) { AppPaths.Log("WARN", "接管记录读取失败: " + ex.Message); }
                SaveRecordLocked();
                return adopted;
            }
        }

        public InstanceStatus StatusOf(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                return entries.TryGetValue(id, out e) ? e.Status : InstanceStatus.Stopped;
            }
        }

        public string ErrorOf(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                return entries.TryGetValue(id, out e) ? e.LastError : null;
            }
        }

        public IntPtr WindowOf(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                return entries.TryGetValue(id, out e) ? e.WindowHandle : IntPtr.Zero;
            }
        }

        public int LastRunSeconds(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                if (!entries.TryGetValue(id, out e)) return int.MaxValue;
                DateTime end = e.ExitedUtc ?? DateTime.UtcNow;
                return (int)Math.Max(0, (end - e.StartedUtc).TotalSeconds);
            }
        }

        public int? LastExitCodeOf(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                return entries.TryGetValue(id, out e) ? e.LastExitCode : null;
            }
        }
        public int PidOf(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                if (!entries.TryGetValue(id, out e) || e.Process == null) return 0;
                try { return e.Process.HasExited ? 0 : e.Process.Id; } catch { return 0; }
            }
        }
        public int UptimeSeconds(string id)
        {
            lock (gate)
            {
                InstanceEntry e;
                if (!entries.TryGetValue(id, out e)) return 0;
                return (int)Math.Max(0, (DateTime.UtcNow - e.StartedUtc).TotalSeconds);
            }
        }

        public int WarmCount
        {
            get { lock (gate) return entries.Values.Count(e => e.Status == InstanceStatus.Starting || e.Status == InstanceStatus.Running); }
        }

        public List<string> ActiveIds()
        {
            lock (gate) return entries.Values.Where(e => e.Status == InstanceStatus.Starting || e.Status == InstanceStatus.Running).Select(e => e.AccountId).ToList();
        }

        public int[] ActiveRootPids()
        {
            lock (gate)
            {
                var list = new List<int>();
                foreach (var e in entries.Values)
                {
                    if (e.Status != InstanceStatus.Starting && e.Status != InstanceStatus.Running) continue;
                    try { if (e.Process != null && !e.Process.HasExited) list.Add(e.Process.Id); } catch { }
                }
                return list.ToArray();
            }
        }

        public bool Start(WorkbenchAccount account)
        {
            lock (gate)
            {
                if (disposed) return false;
                InstanceEntry existing;
                if (entries.TryGetValue(account.Id, out existing) && (existing.Status == InstanceStatus.Starting || existing.Status == InstanceStatus.Running)) return true;
                if (existing != null)
                {
                    // A crashed entry may still own a process; clean it before a fresh cold start.
                    try { if (existing.Process != null && !existing.Process.HasExited) StopOwnedEntry(existing, 1500); } catch { }
                    entries.Remove(account.Id);
                }
                if (!File.Exists(AppPaths.RuntimeExe))
                {
                    entries[account.Id] = new InstanceEntry { AccountId = account.Id, Status = InstanceStatus.Crashed, StartedUtc = DateTime.UtcNow, LastError = "找不到官方多开运行组件，请重新安装多开框。" };
                    AppPaths.Log("ERROR", "runtime missing: " + AppPaths.RuntimeExe);
                    return false;
                }
                string profile = AppPaths.ProfileDir(account.Id);
                try { Directory.CreateDirectory(profile); }
                catch (Exception ex)
                {
                    entries[account.Id] = new InstanceEntry { AccountId = account.Id, Status = InstanceStatus.Crashed, StartedUtc = DateTime.UtcNow, LastError = "账号数据目录不可用：" + ex.Message };
                    return false;
                }
                try
                {
                    var psi = new ProcessStartInfo(AppPaths.RuntimeExe)
                    {
                        WorkingDirectory = AppPaths.RuntimeDir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Normal
                    };
                    psi.EnvironmentVariables["MUSE_WORKBENCH_DATA"] = profile;
                    Process p = Process.Start(psi);
                    var entry = new InstanceEntry { AccountId = account.Id, Process = p, Status = InstanceStatus.Starting, StartedUtc = DateTime.UtcNow, DisplayName = account.DisplayName, DesiredPlacement = account.Window };
                    entries[account.Id] = entry;
                    SaveRecordLocked();
                    AppPaths.Log("INFO", "冷启动 " + account.DisplayName + " PID=" + p.Id + " profile=" + profile);
                    return true;
                }
                catch (Exception ex)
                {
                    entries[account.Id] = new InstanceEntry { AccountId = account.Id, Status = InstanceStatus.Crashed, StartedUtc = DateTime.UtcNow, LastError = "启动失败：" + ex.Message };
                    AppPaths.Log("ERROR", "冷启动失败 " + account.DisplayName + ": " + ex.Message);
                    return false;
                }
            }
        }

        public bool Poll()
        {
            lock (gate)
            {
                bool changed = false;
                foreach (var entry in entries.Values.ToList())
                {
                    if (entry.Status == InstanceStatus.Starting)
                    {
                        bool exited = false;
                        try { entry.Process.Refresh(); exited = entry.Process.HasExited; } catch { exited = true; }
                        if (exited)
                        {
                            entry.ExitedUtc = DateTime.UtcNow;
                            try { entry.LastExitCode = entry.Process.ExitCode; } catch { }
                            entry.Status = InstanceStatus.Crashed;
                            entry.LastError = "官方 Muse 在启动时退出" + (entry.LastExitCode.HasValue ? "（退出码 " + entry.LastExitCode.Value + "）" : "") + "，点击重试。";
                            entry.Process = null;
                            AppPaths.Log("WARN", "启动阶段退出 " + entry.AccountId + " elapsed=" + LastRunSecondsLocked(entry) + "s exitCode=" + entry.LastExitCode);
                            changed = true;
                            continue;
                        }
                        IntPtr hwnd = IntPtr.Zero;
                        try { hwnd = FindWindowForPid(entry.Process.Id); } catch { }
                        if (hwnd == IntPtr.Zero)
                        {
                            try
                            {
                                entry.Process.Refresh();
                                IntPtr candidate = entry.Process.MainWindowHandle;
                                if (IsPlausibleMain(candidate) && IsWindowVisible(candidate)) hwnd = candidate;
                            }
                            catch { }
                        }
                        if (hwnd != IntPtr.Zero)
                        {
                            entry.WindowHandle = hwnd;
                            entry.Status = InstanceStatus.Running;
                            if (entry.DesiredPlacement != null) ApplyPlacementLocked(entry, entry.DesiredPlacement);
                            Maintenance.DiscardRestoreSafetyCopies(entry.AccountId);
                            AppPaths.Log("INFO", "独立官方窗口就绪 " + entry.AccountId + " HWND=" + hwnd + " PID=" + entry.Process.Id + " elapsed=" + LastRunSecondsLocked(entry) + "s");
                            changed = true;
                        }
                        else if ((DateTime.UtcNow - entry.StartedUtc).TotalSeconds > 35)
                        {
                            int pid = 0; try { pid = entry.Process.Id; } catch { }
                            if (pid != 0) StopOwnedEntry(entry, 1500);
                            entry.ExitedUtc = DateTime.UtcNow;
                            entry.Status = InstanceStatus.Crashed;
                            entry.LastError = "等待官方窗口超时（35 秒），点击重试。";
                            entry.Process = null;
                            AppPaths.Log("WARN", "启动超时 " + entry.AccountId);
                            changed = true;
                        }
                    }
                    else if (entry.Status == InstanceStatus.Running)
                    {
                        bool exited = false;
                        try { entry.Process.Refresh(); exited = entry.Process.HasExited; } catch { exited = true; }
                        if (exited)
                        {
                            entry.ExitedUtc = DateTime.UtcNow;
                            try { entry.LastExitCode = entry.Process.ExitCode; } catch { }
                            entry.Status = InstanceStatus.Crashed;
                            entry.LastError = "官方 Muse 已退出" + (entry.LastExitCode.HasValue ? "（退出码 " + entry.LastExitCode.Value + "）" : "") + "，点击重新启动。";
                            entry.WindowHandle = IntPtr.Zero;
                            entry.Process = null;
                            AppPaths.Log("WARN", "官方实例已退出 " + entry.AccountId + " uptime=" + LastRunSecondsLocked(entry) + "s exitCode=" + entry.LastExitCode);
                            changed = true;
                        }
                        else if (entry.WindowHandle == IntPtr.Zero || !IsWindow(entry.WindowHandle) || !IsPlausibleMain(entry.WindowHandle))
                        {
                            // Alive process with a hidden/recreated top-level window is NOT a crash.
                            IntPtr h = FindWindowForPid(entry.Process.Id);
                            if (h != IntPtr.Zero && h != entry.WindowHandle) { entry.WindowHandle = h; entry.HiddenNoticeLogged = false; changed = true; }
                            else if (h == IntPtr.Zero)
                            {
                                if (entry.WindowHandle != IntPtr.Zero && !IsPlausibleMain(entry.WindowHandle)) { entry.WindowHandle = IntPtr.Zero; changed = true; }
                                if (!entry.HiddenNoticeLogged)
                                {
                                    entry.HiddenNoticeLogged = true;
                                    AppPaths.Log("INFO", "进程仍在线但官方窗口暂不可见 " + entry.AccountId + " PID=" + entry.Process.Id);
                                }
                            }
                        }
                    }
                }
                if (changed) SaveRecordLocked();
                return changed;
            }
        }

        public void Stop(string id)
        {
            InstanceEntry entry = null;
            lock (gate)
            {
                if (!entries.TryGetValue(id, out entry)) return;
                entries.Remove(id);
                if (entry.Process != null)
                {
                    int pid = 0;
                    try { pid = entry.Process.Id; } catch { }
                    if (pid != 0)
                    {
                        try
                        {
                            entry.Process.Refresh();
                            if (!entry.Process.HasExited)
                            {
                                StopOwnedEntry(entry, 1500);
                                Thread.Sleep(260);
                            }
                        }
                        catch { }
                        AppPaths.Log("INFO", "停止 " + id + " PID=" + pid);
                    }
                }
                SaveRecordLocked();
            }
        }

        public void StopAll()
        {
            List<string> ids;
            lock (gate) ids = entries.Keys.ToList();
            foreach (string id in ids) Stop(id);
            lock (gate)
            {
                foreach (var e in entries.Values)
                {
                    if (e.Process != null) { try { if (!e.Process.HasExited) StopOwnedEntry(e, 1500); } catch { } }
                }
                entries.Clear();
                SaveRecordLocked();
            }
        }

        public bool BringToFront(string id)
        {
            InstanceEntry e;
            lock (gate)
            {
                if (!entries.TryGetValue(id, out e) || e.Status != InstanceStatus.Running || e.Process == null) return false;
                IntPtr h = e.WindowHandle;
                if (h == IntPtr.Zero || !IsWindow(h) || !IsPlausibleMain(h))
                {
                    h = FindWindowForPid(e.Process.Id);
                    if (h == IntPtr.Zero)
                    {
                        try
                        {
                            e.Process.Refresh();
                            IntPtr candidate = e.Process.MainWindowHandle;
                            if (IsPlausibleMain(candidate) && IsWindowVisible(candidate)) h = candidate;
                        }
                        catch { h = IntPtr.Zero; }
                    }
                    e.WindowHandle = h;
                }
                // Hidden-to-tray is NOT the same as minimized. Showing its raw HWND
                // produces a visible but unpainted shell. Use the official tray action.
                bool hiddenToTray = h == IntPtr.Zero || !IsWindow(h) || (!IsWindowVisible(h) && !IsIconic(h));
                if (hiddenToTray)
                {
                    AppPaths.Log("INFO", "检测到官方实例隐藏到托盘，调用其自身托盘恢复 " + id + " PID=" + e.Process.Id);
                    bool restoredByTray = MuseTrayActivator.Restore(e.Process);
                    if (!restoredByTray)
                    {
                        AppPaths.Log("WARN", "官方托盘恢复不可用，交由上层冷重启 " + id + " PID=" + e.Process.Id);
                        return false;
                    }
                    IntPtr restored = FindWindowForPid(e.Process.Id);
                    if (restored == IntPtr.Zero) return false;
                    e.WindowHandle = restored; e.HiddenNoticeLogged = false; h = restored;
                    if (!IsPlausibleMain(h) || !IsWindowVisible(h)) return false;
                    BringWindowToTop(h);
                    SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
                    SwitchToThisWindow(h, true);
                    SetForegroundWindow(h);
                    AppPaths.Log("INFO", "已通过官方托盘恢复并唤回独立官方窗口 " + id + " HWND=" + h);
                    return true;
                }
                try
                {
                    if (IsIconic(h)) ShowWindowAsync(h, 9);
                    else if (!IsWindowVisible(h)) ShowWindowAsync(h, 5);
                    ShowWindow(h, 5);
                    BringWindowToTop(h);
                    SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0040);
                    SwitchToThisWindow(h, true);
                    SetForegroundWindow(h);
                    AppPaths.Log("INFO", "唤回独立官方窗口 " + id + " HWND=" + h);
                    return true;
                }
                catch (Exception ex) { AppPaths.Log("WARN", "唤回窗口失败: " + ex.Message); return false; }
            }
        }

        int LastRunSecondsLocked(InstanceEntry e)
        {
            DateTime end = e.ExitedUtc ?? DateTime.UtcNow;
            return (int)Math.Max(0, (end - e.StartedUtc).TotalSeconds);
        }

        static IntPtr FindWindowForPid(int pid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint p; GetWindowThreadProcessId(h, out p);
                if ((int)p == pid && IsWindowVisible(h))
                {
                    RECT r; GetWindowRect(h, out r);
                    if (r.Right - r.Left > 300 && r.Bottom - r.Top > 200) { found = h; return false; }
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        static bool IsPlausibleMain(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindow(h)) return false;
            RECT r;
            if (!GetWindowRect(h, out r)) return false;
            return r.Right - r.Left > 500 && r.Bottom - r.Top > 400;
        }

        void ApplyPlacementLocked(InstanceEntry e, WindowPlacement p)
        {
            IntPtr h = e.WindowHandle;
            if (h == IntPtr.Zero || !IsWindow(h) || p == null || p.Width < 400 || p.Height < 300) return;
            try
            {
                if (!IsIconic(h)) ShowWindowAsync(h, 9);
                SetWindowPos(h, IntPtr.Zero, p.Left, p.Top, p.Width, p.Height, 0x0004 | 0x0010 | 0x0020 | 0x0040);
                if (p.Maximized) ShowWindowAsync(h, 3);
                e.PlacementApplied = true;
            }
            catch { }
        }

        public bool CapturePlacement(string id, out WindowPlacement placement)
        {
            placement = null;
            InstanceEntry e;
            lock (gate)
            {
                if (!entries.TryGetValue(id, out e) || e.Status != InstanceStatus.Running || e.WindowHandle == IntPtr.Zero || !IsWindow(e.WindowHandle)) return false;
                try
                {
                    if (IsIconic(e.WindowHandle)) return false;
                    RECT r; if (!GetWindowRect(e.WindowHandle, out r)) return false;
                    bool zoom = IsZoomed(e.WindowHandle);
                    WindowPlacement p = null;
                    if (e.DesiredPlacement != null) p = new WindowPlacement { Left = e.DesiredPlacement.Left, Top = e.DesiredPlacement.Top, Width = e.DesiredPlacement.Width, Height = e.DesiredPlacement.Height };
                    if (zoom)
                    {
                        if (p == null) return false;
                        p.Maximized = true;
                    }
                    else
                    {
                        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
                        if (w < 400 || ht < 300) return false;
                        if (p == null) p = new WindowPlacement();
                        p.Left = r.Left; p.Top = r.Top; p.Width = w; p.Height = ht; p.Maximized = false;
                    }
                    e.DesiredPlacement = p; placement = p; return true;
                }
                catch { return false; }
            }
        }

        public bool MoveWindowTo(string id, int x, int y, int width, int height, bool maximized)
        {
            InstanceEntry e;
            lock (gate)
            {
                if (!entries.TryGetValue(id, out e) || e.Status != InstanceStatus.Running) return false;
                IntPtr h = e.WindowHandle;
                if (h != IntPtr.Zero && IsWindow(h))
                {
                    try
                    {
                        if (IsIconic(h)) ShowWindowAsync(h, 9);
                        if (!maximized) ShowWindowAsync(h, 9);
                        SetWindowPos(h, IntPtr.Zero, x, y, width, height, 0x0004 | 0x0010 | 0x0020 | 0x0040);
                        if (maximized) ShowWindowAsync(h, 3);
                    }
                    catch { }
                }
                e.DesiredPlacement = new WindowPlacement { Left = x, Top = y, Width = width, Height = height, Maximized = maximized };
                return true;
            }
        }

        public bool MinimizeWindow(string id)
        {
            IntPtr h = WindowOf(id);
            if (h != IntPtr.Zero && IsWindow(h)) { try { ShowWindowAsync(h, 6); return true; } catch { } }
            return false;
        }

        void SaveRecordLocked()
        {
            try
            {
                var rec = new RunRecordState();
                foreach (var e in entries.Values)
                {
                    if (e.Status != InstanceStatus.Starting && e.Status != InstanceStatus.Running) continue;
                    try { if (e.Process != null && !e.Process.HasExited) rec.Processes.Add(new TrackedProcess { Pid = e.Process.Id, AccountId = e.AccountId, StartTimeUtcTicks = ReadStartTicks(e.Process) }); } catch { }
                }
                string tmp = AppPaths.RunRecord + ".tmp";
                File.WriteAllText(tmp, json.Serialize(rec), new UTF8Encoding(false));
                if (File.Exists(AppPaths.RunRecord)) File.Copy(tmp, AppPaths.RunRecord, true); else File.Move(tmp, AppPaths.RunRecord);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            catch (Exception ex) { AppPaths.Log("WARN", "记录运行实例失败: " + ex.Message); }
        }

        static long ReadStartTicks(Process p)
        {
            try { return p == null || p.HasExited ? 0 : p.StartTime.ToUniversalTime().Ticks; }
            catch { return 0; }
        }

        // Verify BOTH the executable inside our private runtime directory and the
        // process creation time before sending any termination request.
        static bool IsOwnedRootProcess(Process p, out long actualStartTicks)
        {
            actualStartTicks = 0;
            try
            {
                if (p == null || p.HasExited) return false;
                if (!string.Equals(p.ProcessName, "Muse.Root", StringComparison.OrdinalIgnoreCase)) return false;
                actualStartTicks = ReadStartTicks(p);
                if (actualStartTicks <= 0) return false;
                return ProcessPolicy.IsOwnedRuntimeImage(p.MainModule.FileName, AppPaths.RuntimeDir);
            }
            catch { return false; }
        }

        static bool ForceStopOwned(Process p, long expectedStartTicks)
        {
            long actualStart;
            if (!IsOwnedRootProcess(p, out actualStart))
            {
                AppPaths.Log("WARN", "拒绝终止：进程已退出或不属于 MuseDeck 自有运行时");
                return false;
            }
            if (!ProcessPolicy.StartTimeMatches(expectedStartTicks, actualStart))
            {
                AppPaths.Log("WARN", "拒绝终止：进程启动时间与记录不符，可能发生了 PID 复用 PID=" + p.Id);
                return false;
            }
            int pid = p.Id;
            if (Environment.GetEnvironmentVariable("MUSEDECK_DRY_RUN_TERMINATION") == "1")
            {
                AppPaths.Log("INFO", "[dry-run] 已通过身份校验但不执行终止 PID=" + pid);
                return true;
            }
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/PID " + pid + " /T /F")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            try
            {
                using (var killer = Process.Start(psi)) { if (killer != null) killer.WaitForExit(6000); }
                try { p.WaitForExit(2500); } catch { }
                return p.HasExited;
            }
            catch { return false; }
        }

        static bool TryGracefulExit(Process p, IntPtr recordedWindow, int graceMs)
        {
            IntPtr h = recordedWindow;
            if (h == IntPtr.Zero || !IsWindow(h)) h = FindWindowForPid(p.Id);
            try
            {
                if (h != IntPtr.Zero) PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero); // WM_CLOSE
                else p.CloseMainWindow();
            }
            catch { }
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < graceMs)
            {
                try { if (p.HasExited) return true; } catch { return true; }
                Thread.Sleep(60);
            }
            try { return p.HasExited; } catch { return true; }
        }

        static bool StopOwnedEntry(InstanceEntry entry, int graceMs)
        {
            Process p = entry == null ? null : entry.Process;
            long expected = ReadStartTicks(p);
            long actual;
            if (!IsOwnedRootProcess(p, out actual)) return false;
            if (!ProcessPolicy.StartTimeMatches(expected, actual)) return false;
            try
            {
                if (TryGracefulExit(p, entry.WindowHandle, graceMs))
                {
                    AppPaths.Log("INFO", "已通过正常关闭请求退出官方实例 PID=" + p.Id);
                    return true;
                }
            }
            catch { }
            AppPaths.Log("INFO", "官方程序未在宽限期退出（可能把关闭转为托盘隐藏），执行受控强制回收 PID=" + p.Id);
            return ForceStopOwned(p, expected);
        }

        // Only kills roots recorded by a previous run of this launcher. Other copies
        // launched by the user or another tool are deliberately left alone.
        public static void CleanupRecordedOrphans()
        {
            if (!File.Exists(AppPaths.RunRecord)) return;
            try
            {
                var json = new JavaScriptSerializer();
                var rec = json.Deserialize<RunRecordState>(File.ReadAllText(AppPaths.RunRecord, Encoding.UTF8));
                if (rec != null && rec.Processes != null)
                {
                    foreach (var t in rec.Processes)
                    {
                        try
                        {
                            var p = Process.GetProcessById(t.Pid);
                            if (p.HasExited) continue;
                            long actual;
                            if (!IsOwnedRootProcess(p, out actual)) continue;
                            if (!ProcessPolicy.StartTimeMatches(t.StartTimeUtcTicks, actual))
                            {
                                AppPaths.Log("WARN", "清理遗留实例时跳过启动时间不匹配的记录 PID=" + t.Pid);
                                continue;
                            }
                            AppPaths.Log("INFO", "清理上次遗留的多开实例 PID=" + t.Pid);
                            if (!TryGracefulExit(p, FindWindowForPid(p.Id), 1500))
                                ForceStopOwned(p, t.StartTimeUtcTicks);
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex) { AppPaths.Log("WARN", "清理遗留实例失败: " + ex.Message); }
            try { File.Delete(AppPaths.RunRecord); } catch { }
        }

        public static int GetTreeMemoryMb(int[] roots)
        {
            if (roots == null || roots.Length == 0) return 0;
            try
            {
                var rows = new List<Tuple<int, int, long>>();
                using (var searcher = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, WorkingSetSize FROM Win32_Process"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject mo in results)
                    {
                        try
                        {
                            int pid = Convert.ToInt32(mo["ProcessId"]);
                            int ppid = Convert.ToInt32(mo["ParentProcessId"]);
                            long ws = Convert.ToInt64(mo["WorkingSetSize"]);
                            rows.Add(Tuple.Create(pid, ppid, ws));
                        }
                        catch { }
                    }
                }
                var children = new Dictionary<int, List<Tuple<int, long>>>();
                var self = new Dictionary<int, long>();
                foreach (var r in rows)
                {
                    self[r.Item1] = r.Item3;
                    List<Tuple<int, long>> list;
                    if (!children.TryGetValue(r.Item2, out list)) { list = new List<Tuple<int, long>>(); children[r.Item2] = list; }
                    list.Add(Tuple.Create(r.Item1, r.Item3));
                }
                var seen = new HashSet<int>();
                var queue = new Queue<int>(roots);
                long total = 0;
                while (queue.Count > 0)
                {
                    int pid = queue.Dequeue();
                    if (!seen.Add(pid)) continue;
                    long ws;
                    if (self.TryGetValue(pid, out ws)) total += ws;
                    List<Tuple<int, long>> kids;
                    if (children.TryGetValue(pid, out kids)) foreach (var k in kids) queue.Enqueue(k.Item1);
                }
                return (int)(total / 1048576L);
            }
            catch { return 0; }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            // Instances deliberately remain alive if the host process exits normally
            // after choosing tray minimization. StopAll is called for a real exit.
        }
    }
}
