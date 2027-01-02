using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace MuseLaunchpad
{
    public sealed class WindowPlacement
    {
        public int Left { get; set; }
        public int Top { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Maximized { get; set; }
    }

    public sealed class WorkbenchAccount
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string UserId { get; set; }
        public int ColorIndex { get; set; }
        public bool Pinned { get; set; }
        public DateTime CreatedUtc { get; set; }
        public DateTime LastUsedUtc { get; set; }
        public DateTime? ImportedUtc { get; set; }
        public string ImportSource { get; set; }
        public string Tag { get; set; }
        public WindowPlacement Window { get; set; }
    }

    public sealed class WorkbenchState
    {
        public int Version { get; set; }
        public int MaxWarm { get; set; }
        public string LastActiveId { get; set; }
        public bool SidebarCollapsed { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool MiniMode { get; set; }
        public bool HotkeysEnabled { get; set; }
        public bool AutoRetry { get; set; }
        public bool AutoMinimizeOthers { get; set; }
        public int IdleMinutes { get; set; }
        public int LauncherLeft { get; set; }
        public int LauncherTop { get; set; }
        public int LauncherWidth { get; set; }
        public int LauncherHeight { get; set; }
        public string Language { get; set; }
        public string SkippedUpdateVersion { get; set; }
        public string SnoozeUpdateVersion { get; set; }
        public DateTime? UpdateSnoozeUntilUtc { get; set; }
        public DateTime? LastUpdateCheckUtc { get; set; }
        public List<WorkbenchAccount> Accounts { get; set; }
        public WorkbenchState()
        {
            Version = 2;
            MaxWarm = 2;
            HotkeysEnabled = true;
            AutoRetry = true;
            Language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "zh" : "en";
            Accounts = new List<WorkbenchAccount>();
        }
    }

    internal sealed class SwitcherState
    {
        public string ActiveAccountId { get; set; }
        public List<WorkbenchAccount> Accounts { get; set; }
    }

    internal static class AppPaths
    {
        static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        static readonly string InstallRootValue = ResolveInstallRoot();
        static readonly string LocalRootValue = ResolveLocalRoot();

        static string ResolveInstallRoot()
        {
            string env = Environment.GetEnvironmentVariable("MUSEDECK_HOME");
            if (string.IsNullOrWhiteSpace(env)) env = Environment.GetEnvironmentVariable("MUSE_WORKBENCH_HOME");
            if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
            string exeDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            // Installed portable layout: the runtime sits beside the launcher.
            if (File.Exists(Path.Combine(exeDir, "runtime", "Muse.Root.exe"))) return exeDir;
            return Path.Combine(LocalData, @"Programs\MuseDeck");
        }

        static string ResolveLocalRoot()
        {
            string env = Environment.GetEnvironmentVariable("MUSEDECK_DATA_ROOT");
            if (string.IsNullOrWhiteSpace(env)) env = Environment.GetEnvironmentVariable("MUSE_WORKBENCH_DATA_ROOT");
            if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);
            // Public installs keep account data on the chosen install drive.
            // Existing LocalAppData installs have no marker and keep their original data root.
            if (File.Exists(Path.Combine(InstallRootValue, ".portable-data"))) return Path.Combine(InstallRootValue, "data");
            string current = Path.Combine(LocalData, "MuseDeck");
            // Pre-2.4.2 installs kept state under LocalAppData\MuseWorkbench.
            // If the renamed root has no state yet but the legacy root does,
            // keep using the legacy root instead of starting empty.
            string legacy = Path.Combine(LocalData, "MuseWorkbench");
            if (!File.Exists(Path.Combine(current, "workbench.json")) &&
                File.Exists(Path.Combine(legacy, "workbench.json"))) return legacy;
            return current;
        }

        static string ResolveOldExe()
        {
            string env = Environment.GetEnvironmentVariable("MUSE_SWITCHER_HOME");
            if (!string.IsNullOrWhiteSpace(env)) return Path.Combine(env, "MuseAccountSwitcher.exe");
            string[] candidates =
            {
                Path.Combine(InstallRootValue, "switcher", "MuseAccountSwitcher.exe"),
                @"D:\AI\MuseAccountSwitcher\MuseAccountSwitcher.exe",
                Path.Combine(LocalData, @"Programs\MuseAccountSwitcher\MuseAccountSwitcher.exe")
            };
            foreach (var p in candidates) if (File.Exists(p)) return p;
            return candidates[candidates.Length - 1];
        }

        public static readonly string LocalRoot = LocalRootValue;
        public static readonly string StateFile = Path.Combine(LocalRoot, "workbench.json");
        public static readonly string BackupFile = Path.Combine(LocalRoot, "workbench.backup.json");
        public static readonly string ProfilesRoot = Path.Combine(LocalRoot, "profiles");
        public static readonly string LogDir = Path.Combine(LocalRoot, "logs");
        public static readonly string LogFile = Path.Combine(LogDir, "launcher.log");
        public static readonly string RunRecord = Path.Combine(LocalRoot, "launcher-running.json");
        public static readonly string InstallRoot = InstallRootValue;
        public static readonly string RuntimeDir = Path.Combine(InstallRoot, "runtime");
        public static readonly string RuntimeExe = Path.Combine(RuntimeDir, "Muse.Root.exe");
        public static readonly string OldRoot = Path.Combine(LocalData, "MuseAccountSwitcher");
        public static readonly string OldState = Path.Combine(OldRoot, "accounts.json");
        public static readonly string OldExe = ResolveOldExe();
        public static readonly Color[] Palette = { Color.FromArgb(79, 140, 255), Color.FromArgb(139, 108, 246), Color.FromArgb(32, 191, 169), Color.FromArgb(245, 158, 11), Color.FromArgb(236, 72, 153), Color.FromArgb(56, 189, 248) };

        public static string ProfileDir(string id) { return Path.Combine(ProfilesRoot, id, "data"); }

        public static void Log(string level, string message)
        {
            try
            {
                Directory.CreateDirectory(LogDir);
                File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + message + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    internal static class StateStore
    {
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };

        public static WorkbenchState Load()
        {
            Directory.CreateDirectory(AppPaths.LocalRoot);
            Directory.CreateDirectory(AppPaths.ProfilesRoot);
            if (File.Exists(AppPaths.StateFile))
            {
                try
                {
                    var s = Json.Deserialize<WorkbenchState>(File.ReadAllText(AppPaths.StateFile, Encoding.UTF8));
                    if (s != null)
                    {
                        if (s.Accounts == null) s.Accounts = new List<WorkbenchAccount>();
                        if (s.MaxWarm < 1 || s.MaxWarm > 3) s.MaxWarm = 2;
                        Normalize(s);
                        return s;
                    }
                }
                catch (Exception ex) { AppPaths.Log("WARN", "读取配置失败，将尝试备份: " + ex.Message); }
                try
                {
                    if (File.Exists(AppPaths.BackupFile))
                    {
                        var b = Json.Deserialize<WorkbenchState>(File.ReadAllText(AppPaths.BackupFile, Encoding.UTF8));
                        if (b != null) { if (b.Accounts == null) b.Accounts = new List<WorkbenchAccount>(); if (b.MaxWarm < 1 || b.MaxWarm > 3) b.MaxWarm = 2; Normalize(b); return b; }
                    }
                }
                catch (Exception ex) { AppPaths.Log("ERROR", "读取备份失败: " + ex.Message); }
            }
            var fresh = new WorkbenchState();
            Save(fresh);
            return fresh;
        }

        static void Normalize(WorkbenchState s)
        {
            // Older state files predate these toggles. Preserve their sensible defaults.
            if (s.Version < 2) { s.HotkeysEnabled = true; s.AutoRetry = true; s.Version = 2; }
            if (string.IsNullOrEmpty(s.Language)) s.Language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? "zh" : "en";
            if (s.Language != "en") s.Language = "zh";
            if (s.IdleMinutes < 0) s.IdleMinutes = 0;
            if (s.LauncherWidth < 720) s.LauncherWidth = 860;
            if (s.LauncherHeight < 620) s.LauncherHeight = 764;
            foreach (var a in s.Accounts) if (a.Tag == null) a.Tag = "";
            if (s.SkippedUpdateVersion == null) s.SkippedUpdateVersion = "";
            if (s.SnoozeUpdateVersion == null) s.SnoozeUpdateVersion = "";
        }

        public static void Save(WorkbenchState state)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LocalRoot);
                string tmp = AppPaths.StateFile + ".tmp";
                File.WriteAllText(tmp, Json.Serialize(state), new UTF8Encoding(false));
                if (File.Exists(AppPaths.StateFile))
                {
                    try { File.Replace(tmp, AppPaths.StateFile, AppPaths.BackupFile, true); }
                    catch { File.Copy(AppPaths.StateFile, AppPaths.BackupFile, true); File.Copy(tmp, AppPaths.StateFile, true); File.Delete(tmp); }
                }
                else File.Move(tmp, AppPaths.StateFile);
            }
            catch (Exception ex) { AppPaths.Log("ERROR", "保存配置失败: " + ex.Message); }
        }

        // Only new IDs are imported. Existing workbench profiles are never overwritten
        // by later changes to the original switcher's snapshots.
        public static int ImportNewAccounts(WorkbenchState state)
        {
            if (!File.Exists(AppPaths.OldState)) return 0;
            SwitcherState old;
            try { old = Json.Deserialize<SwitcherState>(File.ReadAllText(AppPaths.OldState, Encoding.UTF8)); }
            catch (Exception ex) { AppPaths.Log("WARN", "原切换器配置读取失败: " + ex.Message); return 0; }
            if (old == null || old.Accounts == null) return 0;
            int added = 0;
            foreach (var a in old.Accounts)
            {
                if (a == null || string.IsNullOrEmpty(a.Id) || state.Accounts.Any(x => x.Id == a.Id)) continue;
                string src = Path.Combine(AppPaths.OldRoot, "profiles", a.Id, "data", "LocalState");
                string dst = AppPaths.ProfileDir(a.Id);
                bool hasSnapshot = Directory.Exists(src);
                try { Directory.CreateDirectory(dst); } catch { }
                if (hasSnapshot)
                {
                    var psi = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "robocopy.exe"), "\"" + src + "\" \"" + dst + "\" /MIR /COPY:DAT /DCOPY:DAT /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP") { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                    try { using (var p = Process.Start(psi)) { p.WaitForExit(25000); } } catch (Exception ex) { AppPaths.Log("WARN", "复制新账号快照失败 " + a.Id + ": " + ex.Message); }
                }
                state.Accounts.Add(new WorkbenchAccount { Id = a.Id, DisplayName = a.DisplayName, UserId = a.UserId, ColorIndex = a.ColorIndex, CreatedUtc = a.CreatedUtc, LastUsedUtc = a.LastUsedUtc, ImportedUtc = DateTime.UtcNow, ImportSource = "MuseAccountSwitcher" });
                added++;
                AppPaths.Log("INFO", "导入新账号 " + a.DisplayName + " snapshot=" + hasSnapshot);
            }
            if (added > 0) Save(state);
            return added;
        }
    }
}
