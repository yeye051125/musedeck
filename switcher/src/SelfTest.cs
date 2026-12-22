using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MuseAccountSwitcher
{
    internal static class SelfTest
    {
        private static int failures;

        private static void Check(bool condition, string name)
        {
            if (condition)
            {
                Console.WriteLine("  PASS  " + name);
            }
            else
            {
                failures++;
                Console.WriteLine("  FAIL  " + name);
            }
        }

        private static void WriteFixtureProfile(string packageRoot, string userId, string marker)
        {
            Directory.CreateDirectory(Path.Combine(packageRoot, "LocalState", "auth", "muse.auth.tokens"));
            Directory.CreateDirectory(Path.Combine(packageRoot, "LocalState", "WebView2", "EBWebView", "Default"));
            Directory.CreateDirectory(Path.Combine(packageRoot, "LocalCache"));
            File.WriteAllText(Path.Combine(packageRoot, "LocalState", "run.json"), "{\"phase\":\"running\",\"user_id\":\"" + userId + "\"}");
            File.WriteAllText(Path.Combine(packageRoot, "LocalState", "auth", "defaults.json"), "{\"muse_sign_in_user\":\"" + userId + "\",\"muse_has_authenticated\":true}");
            File.WriteAllText(AppPaths.NativeTokenFile(packageRoot), new string((char)('a' + marker[0] % 20), 512));
            File.WriteAllText(Path.Combine(packageRoot, "LocalState", "WebView2", "EBWebView", "Default", "Cookies"), "fixture-cookie-" + marker);
            File.WriteAllText(Path.Combine(packageRoot, "LocalCache", "marker.txt"), marker);
        }

        public static int Run()
        {
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
            string root = Path.Combine(Path.GetTempPath(), "MuseAccountSwitcherSelfTest-" + Guid.NewGuid().ToString("N"));
            string stateRoot = Path.Combine(root, "state");
            string packageRoot = Path.Combine(root, "package");
            Environment.SetEnvironmentVariable("MUSE_SWITCHER_STATE", stateRoot);
            Environment.SetEnvironmentVariable("MUSE_SWITCHER_PACKAGE_ROOT", packageRoot);
            try
            {
                Console.WriteLine("Muse 账号切换器自检（仅使用临时测试数据）");
                Console.WriteLine("1. 登录标记识别");
                WriteFixtureProfile(packageRoot, "1000000000000001", "A");
                LiveInfo live = MuseController.ReadLiveInfo();
                Check(live.IsSignedIn, "签名完整时识别为已登录");
                Check(live.UserId == "1000000000000001", "读取正确的账号 ID");
                File.Delete(AppPaths.NativeTokenFile(packageRoot));
                Check(!MuseController.ReadLiveInfo().IsSignedIn, "缺少本机凭据时不误判为已登录");
                WriteFixtureProfile(packageRoot, "1000000000000001", "A");

                Console.WriteLine("2. 状态读写与备份");
                MuseController controller = new MuseController();
                SwitcherState state = new SwitcherState();
                AccountRecord a = new AccountRecord { Id = "acct-a", DisplayName = "账号 1", UserId = "1000000000000001", CreatedUtc = DateTime.UtcNow.ToString("o"), LastUsedUtc = DateTime.UtcNow.ToString("o"), ColorIndex = 0 };
                AccountRecord b = new AccountRecord { Id = "acct-b", DisplayName = "账号 2", UserId = "2000000000000002", CreatedUtc = DateTime.UtcNow.AddMinutes(-2).ToString("o"), LastUsedUtc = DateTime.UtcNow.AddMinutes(-2).ToString("o"), ColorIndex = 1 };
                state.Accounts.Add(a);
                state.Accounts.Add(b);
                state.ActiveAccountId = a.Id;
                Directory.CreateDirectory(AppPaths.ProfileDataDir(a.Id));
                Directory.CreateDirectory(AppPaths.ProfileDataDir(b.Id));
                controller.SaveState(state);
                SwitcherState loaded = controller.LoadState();
                Check(loaded.Accounts.Count == 2 && loaded.ActiveAccountId == "acct-a", "保存并重新读取两个账号");
                Check(loaded.Accounts[1].DisplayName == "账号 2", "中文名称保持完整");

                Console.WriteLine("3. 重命名校验");
                controller.RenameAccount("acct-b", "  工作账号  ");
                Check(controller.LoadState().Accounts[1].DisplayName == "工作账号", "去除首尾空格并保存新名称");
                bool emptyRejected = false;
                try { controller.RenameAccount("acct-b", "   "); } catch (InvalidOperationException) { emptyRejected = true; }
                Check(emptyRejected, "拒绝空名称");
                bool longRejected = false;
                try { controller.RenameAccount("acct-b", new string('长', 25)); } catch (InvalidOperationException) { longRejected = true; }
                Check(longRejected, "拒绝超过 24 个字符的名称");

                Console.WriteLine("4. 账号保护");
                bool activeProtected = false;
                try { controller.DeleteAccount("acct-a"); } catch (InvalidOperationException) { activeProtected = true; }
                Check(activeProtected, "拒绝删除当前账号");
                File.WriteAllText(Path.Combine(AppPaths.ProfileDataDir(b.Id), "marker.txt"), "remove-me");
                controller.DeleteAccount("acct-b");
                Check(controller.LoadState().Accounts.Count == 1, "可移除其他已保存账号");
                Check(!Directory.Exists(AppPaths.ProfileDataDir(b.Id)), "移除账号时同时清理其快照");

                Console.WriteLine("5. 文件快照复制");
                string copy = Path.Combine(root, "copy");
                FileOps.CopyTree(packageRoot, copy);
                Check(File.Exists(Path.Combine(copy, "LocalState", "WebView2", "EBWebView", "Default", "Cookies")), "深层目录和文件完整复制");
                Check(File.ReadAllText(Path.Combine(copy, "LocalCache", "marker.txt")) == "A", "文件内容一致");
                File.WriteAllText(Path.Combine(copy, "extra.tmp"), "x");
                FileOps.DeleteDirectory(copy);
                Check(!Directory.Exists(copy), "临时目录可完整清理");

                Console.WriteLine("6. 损坏状态回退");
                File.WriteAllText(AppPaths.StateFile, "{not-json");
                controller.SaveState(controller.LoadState());
                controller.SaveState(loaded);
                File.WriteAllText(AppPaths.StateFile, "{broken");
                SwitcherState recovered = controller.LoadState();
                Check(recovered.Accounts.Count >= 1, "主状态损坏时仍可读取备份");

                Console.WriteLine(failures == 0 ? "自检通过。" : "自检失败：" + failures + " 项");
                return failures == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Console.WriteLine("自检异常：" + ex);
                return 1;
            }
            finally
            {
                Environment.SetEnvironmentVariable("MUSE_SWITCHER_STATE", null);
                Environment.SetEnvironmentVariable("MUSE_SWITCHER_PACKAGE_ROOT", null);
                try
                {
                    if (Directory.Exists(root))
                    {
                        Directory.Delete(root, true);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
