using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace MuseLaunchpad
{
    internal static class Maintenance
    {
        public static string BackupRoot { get { return Path.Combine(AppPaths.LocalRoot, "backups"); } }
        public static string DirFor(string id) { return Path.Combine(BackupRoot, id); }

        public static List<string> ListBackups(string id)
        {
            try
            {
                string dir = DirFor(id);
                if (!Directory.Exists(dir)) return new List<string>();
                return Directory.GetFiles(dir, "backup-*.zip").OrderByDescending(x => x).ToList();
            }
            catch { return new List<string>(); }
        }

        public static string CreateBackup(string id)
        {
            string data = AppPaths.ProfileDir(id);
            if (!Directory.Exists(data)) throw new DirectoryNotFoundException(Loc.T("该账号还没有可备份的数据目录。", "This account has no data directory to back up yet."));
            string dir = DirFor(id);
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string zip = Path.Combine(dir, "backup-" + stamp + ".zip");
            if (File.Exists(zip)) zip = Path.Combine(dir, "backup-" + stamp + "-" + Environment.TickCount + ".zip");
            ZipFile.CreateFromDirectory(data, zip, CompressionLevel.Optimal, false);
            var old = Directory.GetFiles(dir, "backup-*.zip").OrderByDescending(x => x).Skip(5).ToList();
            foreach (var f in old) { try { File.Delete(f); } catch { } }
            AppPaths.Log("INFO", "账号备份完成 " + id + " bytes=" + new FileInfo(zip).Length);
            return zip;
        }

        public static string RestoreLatest(string id)
        {
            var backups = ListBackups(id);
            if (backups.Count == 0) throw new FileNotFoundException(Loc.T("这个账号还没有备份。", "This account has no backups yet."));
            string zip = backups[0];
            string data = AppPaths.ProfileDir(id);
            string temp = data + ".restore-" + Guid.NewGuid().ToString("N");
            string safety = data + ".before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            Directory.CreateDirectory(temp);
            try
            {
                ZipFile.ExtractToDirectory(zip, temp);
                if (Directory.Exists(data)) Directory.Move(data, safety);
                Directory.Move(temp, data);
                // Keep the pre-restore safety copy until this account's official
                // window has actually started successfully on the restored data.
                AppPaths.Log("INFO", "账号恢复完成 " + id + " from=" + Path.GetFileName(zip) + " safety=" + Path.GetFileName(safety));
                return Path.GetFileName(zip);
            }
            catch
            {
                try { if (!Directory.Exists(data) && Directory.Exists(safety)) Directory.Move(safety, data); } catch { }
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
                throw;
            }
        }

        public static void DiscardRestoreSafetyCopies(string id)
        {
            try
            {
                string data = AppPaths.ProfileDir(id);
                string parent = Path.GetDirectoryName(data);
                if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent)) return;
                foreach (string dir in Directory.GetDirectories(parent, Path.GetFileName(data) + ".before-restore-*"))
                {
                    try
                    {
                        Directory.Delete(dir, true);
                        AppPaths.Log("INFO", "恢复后的账号已成功启动，清理旧数据安全副本 " + id + " dir=" + Path.GetFileName(dir));
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static string RuntimeVersion()
        {
            try { return FileVersionInfo.GetVersionInfo(AppPaths.RuntimeExe).FileVersion; } catch { return Loc.T("未知", "Unknown"); }
        }

        public static string OfficialVersionCheck(out bool compatible)
        {
            compatible = false;
            string runtime = RuntimeVersion();
            string found = "";
            try
            {
                string root = @"C:\Program Files\WindowsApps";
                foreach (var d in Directory.GetDirectories(root, "Facebook.Muse_*"))
                {
                    string name = Path.GetFileName(d);
                    string ver = name.StartsWith("Facebook.Muse_") ? name.Substring("Facebook.Muse_".Length).Split('_')[0] : "";
                    if (ver.Length > 0 && string.CompareOrdinal(ver, found) > 0) found = ver;
                }
            }
            catch (Exception ex) { return Loc.T("多开运行副本：Muse ", "Multi-instance runtime: Muse ") + runtime + Loc.T("\r\n无法枚举官方安装目录：", "\r\nCould not enumerate the official install directory: ") + ex.Message; }
            compatible = found.Length > 0 && found.StartsWith(runtime.Trim());
            if (found.Length == 0) return Loc.T("多开运行副本：Muse ", "Multi-instance runtime: Muse ") + runtime + Loc.T("\r\n没有找到官方 MSIX 安装目录。", "\r\nThe official MSIX installation was not found.");
            return Loc.T("多开运行副本：Muse ", "Multi-instance runtime: Muse ") + runtime + Loc.T("\r\n本机官方 MSIX：Muse ", "\r\nInstalled official MSIX: Muse ") + found + "\r\n" + (compatible ? Loc.T("✓ 版本匹配，可继续使用当前多开副本。", "✓ Versions match. The current multi-instance runtime is compatible.") : Loc.T("⚠ 官方版本与多开副本不一致，建议先备份并验证兼容性，不要直接覆盖正在运行的副本。", "⚠ The official and runtime versions differ. Back up first and verify compatibility; do not overwrite a running runtime."));
        }
    }
}
