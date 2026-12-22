using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace MuseAccountSwitcher
{
    internal static class AppPaths
    {
        public static string StateRoot
        {
            get
            {
                string overridden = Environment.GetEnvironmentVariable("MUSE_SWITCHER_STATE");
                if (!string.IsNullOrEmpty(overridden))
                {
                    return overridden;
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MuseAccountSwitcher");
            }
        }

        public static string PackageRoot
        {
            get
            {
                string overridden = Environment.GetEnvironmentVariable("MUSE_SWITCHER_PACKAGE_ROOT");
                if (!string.IsNullOrEmpty(overridden))
                {
                    return overridden;
                }
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", AppConstants.PackageFamilyName);
            }
        }

        public static string ProfilesRoot { get { return Path.Combine(StateRoot, "profiles"); } }
        public static string StagingRoot { get { return Path.Combine(StateRoot, "staging"); } }
        public static string LogsRoot { get { return Path.Combine(StateRoot, "logs"); } }
        public static string PendingAddRoot { get { return Path.Combine(StateRoot, "pending-add"); } }
        public static string StateFile { get { return Path.Combine(StateRoot, "accounts.json"); } }
        public static string StateBackupFile { get { return Path.Combine(StateRoot, "accounts.backup.json"); } }

        public static string ProfileDataDir(string accountId)
        {
            return Path.Combine(ProfilesRoot, accountId, "data");
        }

        public static string NativeTokenFile(string packageDataRoot)
        {
            string accountHex = BitConverter.ToString(Encoding.UTF8.GetBytes(AppConstants.NativeCredentialAccount)).Replace("-", string.Empty);
            return Path.Combine(packageDataRoot, "LocalState", "auth", "muse.auth.tokens", accountHex + ".bin");
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Warn(string message)
        {
            Write("WARN", message);
        }

        public static void Error(string message, Exception exception)
        {
            string text = message;
            if (exception != null)
            {
                text += " | " + exception.GetType().Name + ": " + exception.Message;
            }
            Write("ERROR", text);
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppPaths.LogsRoot);
                    string path = Path.Combine(AppPaths.LogsRoot, "switcher.log");
                    if (File.Exists(path) && new FileInfo(path).Length > 1024 * 1024)
                    {
                        string old = Path.Combine(AppPaths.LogsRoot, "switcher.old.log");
                        if (File.Exists(old))
                        {
                            File.Delete(old);
                        }
                        File.Move(path, old);
                    }
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + message + Environment.NewLine;
                    File.AppendAllText(path, line, new UTF8Encoding(false));
                }
            }
            catch
            {
            }
        }
    }

    internal static class Json
    {
        public static T Deserialize<T>(string text)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer.Deserialize<T>(text);
        }

        public static string Serialize(object value)
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer.Serialize(value);
        }
    }

    internal static class FileOps
    {
        public static string Quote(string value)
        {
            if (value.EndsWith("\\", StringComparison.Ordinal))
            {
                value += "\\";
            }
            return "\"" + value + "\"";
        }

        public static void Retry(Action action, int attempts, int delayMs)
        {
            Exception last = null;
            for (int i = 0; i < attempts; i++)
            {
                try
                {
                    action();
                    return;
                }
                catch (Exception ex)
                {
                    IOException io = ex as IOException;
                    UnauthorizedAccessException denied = ex as UnauthorizedAccessException;
                    if (io == null && denied == null)
                    {
                        throw;
                    }
                    last = ex;
                    if (i + 1 < attempts)
                    {
                        Thread.Sleep(delayMs);
                    }
                }
            }
            if (last != null)
            {
                throw last;
            }
        }

        private static int RunRobocopy(string arguments)
        {
            ProcessStartInfo start = new ProcessStartInfo();
            start.FileName = Path.Combine(Environment.SystemDirectory, "robocopy.exe");
            start.Arguments = arguments;
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardOutput = true;
            start.RedirectStandardError = true;
            start.WindowStyle = ProcessWindowStyle.Hidden;
            using (Process process = Process.Start(start))
            {
                string stdout = process.StandardOutput.ReadToEnd();
                string stderr = process.StandardError.ReadToEnd();
                if (!process.WaitForExit(180000))
                {
                    try { process.Kill(); } catch { }
                    throw new IOException("文件复制超时。");
                }
                int code = process.ExitCode;
                if (code >= 8)
                {
                    string detail = (stderr + " " + stdout).Trim();
                    if (detail.Length > 240)
                    {
                        detail = detail.Substring(0, 240);
                    }
                    throw new IOException("文件复制失败（Robocopy " + code + "）。" + detail);
                }
                return code;
            }
        }

        public static void CopyTree(string source, string destination)
        {
            if (!Directory.Exists(source))
            {
                throw new DirectoryNotFoundException("找不到源目录：" + source);
            }
            Directory.CreateDirectory(destination);
            string args = Quote(source) + " " + Quote(destination) + " /E /COPY:DAT /DCOPY:DAT /XJ /R:3 /W:1 /NFL /NDL /NJH /NJS /NP";
            RunRobocopy(args);
        }

        public static void MirrorTree(string source, string destination)
        {
            if (!Directory.Exists(source))
            {
                throw new DirectoryNotFoundException("找不到源目录：" + source);
            }
            Directory.CreateDirectory(destination);
            string args = Quote(source) + " " + Quote(destination) + " /MIR /COPY:DAT /DCOPY:DAT /XJ /R:3 /W:1 /NFL /NDL /NJH /NJS /NP";
            RunRobocopy(args);
        }

        public static void DeleteDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                return;
            }
            string staging = Path.Combine(AppPaths.StagingRoot, "delete-source-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                string args = Quote(staging) + " " + Quote(path) + " /MIR /XJ /R:3 /W:1 /NFL /NDL /NJH /NJS /NP";
                RunRobocopy(args);
                if (Directory.Exists(path))
                {
                    FileOps.Retry(delegate { Directory.Delete(path, true); }, 3, 200);
                }
            }
            finally
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
            }
        }

        public static void MoveDirectory(string source, string destination)
        {
            Retry(delegate { Directory.Move(source, destination); }, 8, 250);
        }

        public static void MoveFile(string source, string destination)
        {
            Retry(delegate { File.Move(source, destination); }, 8, 250);
        }

        public static void AtomicWriteText(string path, string content)
        {
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            byte[] bytes = new UTF8Encoding(false).GetBytes(content);
            using (FileStream stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            try
            {
                if (File.Exists(path))
                {
                    File.Replace(temp, path, null, true);
                }
                else
                {
                    File.Move(temp, path);
                }
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { }
            }
        }

        public static string Sha256File(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                return BitConverter.ToString(hash).Replace("-", string.Empty);
            }
        }
    }
}
