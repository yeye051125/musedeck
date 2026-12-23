using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace MuseLaunchpad
{
    /// <summary>Runtime Chinese/English UI localization. Account names and chat data are never translated.</summary>
    internal static class Loc
    {
        public static bool English;
        static readonly ConcurrentDictionary<string, string> cache = new ConcurrentDictionary<string, string>();
        static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Header, tooltips and close sheet
            { "搜索名称或标签…", "Search name or tag…" },
            { "搜索账号  Ctrl+F", "Search accounts  Ctrl+F" },
            { "取消窗口置顶", "Stop keeping MuseDeck on top" },
            { "多开框置顶", "Keep MuseDeck on top" },
            { "展开完整多开框", "Expand full MuseDeck" },
            { "切换迷你悬浮条", "Switch to mini floating bar" },
            { "平铺当前在线的官方窗口", "Tile running official windows" },
            { "更多工具", "More tools" },
            { "切换到中文界面", "切换到中文界面" },
            { "Switch to English interface", "Switch to English interface" },
            { "Muse 多开框  ·  官方 Windows 独立窗口  ·  点击账号打开或唤回", "MuseDeck  ·  Native Windows Muse windows  ·  Click an account to open or recall" },
            { "全部休眠", "All asleep" },
            { "还没有账号", "No accounts yet" },
            { "点击下方「添加账号」，用原切换器登录后会出现在这里", "Choose Add account below, then sign in with the original switcher" },
            { "没有找到匹配的账号", "No matching accounts" },
            { "换一个名称或标签关键词，或按 Esc 关闭搜索", "Try another name or tag, or press Esc to close search" },
            { "关闭多开框前，选择如何处理它们", "Choose what happens to them before closing MuseDeck" },
            { "最小化到托盘", "Minimize to tray" },
            { "账号保持在线，随时从托盘唤回", "Keep accounts online and recall them from the tray" },
            { "退出全部账号", "Exit all accounts" },
            { "结束后台官方实例并关闭多开框", "Stop managed official instances and close MuseDeck" },
            { "取消，返回多开框", "Cancel and return to MuseDeck" },
            // Card states
            { "唤 回", "RECALL" }, { "启动中", "STARTING" }, { "重 试", "RETRY" }, { "启 动", "LAUNCH" },
            { "当前账号 · 官方独立窗口已打开", "Current account · native official window is open" },
            { "后台在线 · 点击唤回它的独立窗口", "Online in background · click to recall its window" },
            { "正在冷启动官方副本…", "Starting its official instance…" },
            { "启动异常 · 点击重试", "Launch issue · click to retry" },
            { "已保存 · 未启动", "Saved · not running" },
            { "独立账号数据，可直接在官方窗口里聊天和读写本地文件", "Separate account data. Use the official window normally." },
            { "仍在后台在线；其他账号的窗口互不影响", "Still online in background; other accounts are independent" },
            { "正在加载该账号自己的官方配置与登录状态", "Loading this account's official profile and session" },
            { "仅此账号受影响，点击重新冷启动", "Only this account is affected. Click to launch again" },
            { "点击启动；不占用运行内存，登录状态仍保存在本机", "Click to launch. No process memory when asleep; session stays local" },
            // Footer
            { "添加账号", "Add account" },
            { "通过原切换器登录", "via original switcher" },
            { "单开省资源 · 最多 1 个", "Single · max 1 online" },
            { "多开常驻 · 最多 2 个（推荐）", "Multi · max 2 online (recommended)" },
            { "多开常驻 · 最多 3 个", "Multi · max 3 online" },
            { "全部休眠 · 不占用官方进程内存", "All asleep · no official process memory in use" },
            { "正在统计官方进程内存…", "Measuring official process memory…" },
            { "每个账号使用独立官方副本与数据目录  ·  关闭多开框时可选择最小化到托盘继续在线", "Each account has its own official runtime and data directory  ·  Close to tray to keep them online" },
            // Notices
            { "官方窗口暂未就绪，请稍后重试", "The official window is not ready yet. Try again in a moment." },
            { "在线名额已满且后台账号都已固定，请先取消固定或提高多开上限", "All online slots are pinned. Unpin an account or raise the limit." },
            { "启动失败，请重试", "Launch failed. Please retry." },
            { "多开框已收起，官方账号和窗口继续在线。双击托盘图标即可恢复。", "MuseDeck is tucked away. Accounts and official windows stay online; double-click the tray icon to restore." },
            { "已收起为迷你悬浮条 · 点右上角展开", "Collapsed to the mini bar · use the top-right mini button to expand" },
            { "已展开完整多开框", "Full MuseDeck restored" },
            { "已调整账号顺序", "Account order saved" },
            { "多开框已置顶，不会挡住官方窗口内部操作", "MuseDeck stays on top; official windows remain fully usable" },
            { "已取消多开框置顶", "MuseDeck is no longer always on top" },
            { "当前没有可整理的在线官方窗口", "No running official windows to arrange" },
            { "当前没有可最小化的官方窗口", "No official windows to minimize" },
            { "先打开一个在线账号再居中它", "Open an online account before centering its window" },
            { "找不到原 Muse 账号切换器，请确认它仍安装在原位置", "The original Muse account switcher was not found. Check its install location." },
            { "已打开原切换器。在那里登录并保存新账号后，回到这里会自动导入", "Original switcher opened. Sign in and save a new account there; it will be imported when you return." },
            { "已开启启动早期异常自动重试一次", "Automatic one-time retry for early launch failures enabled" },
            { "已关闭自动重试", "Automatic retry disabled" },
            { "已关闭后台闲置自动休眠", "Background idle sleep disabled" },
            { "已开启全局快捷键", "Global hotkeys enabled" },
            { "已关闭全局快捷键", "Global hotkeys disabled" },
            { "重启失败", "Restart failed" },
            { "官方更新兼容检查", "Official update compatibility check" },
            // Menus
            { "诊断与状态…", "Diagnostics & status…" },
            { "检查官方版本兼容性", "Check official version compatibility" },
            { "官方窗口布局", "Official window layout" },
            { "平铺在线的官方窗口", "Tile running official windows" },
            { "层叠排列", "Cascade windows" },
            { "居中当前账号窗口", "Center current account window" },
            { "最小化全部官方窗口", "Minimize all official windows" },
            { "后台闲置自动休眠", "Background idle sleep" },
            { "关闭（默认）", "Off (default)" }, { "15 分钟", "15 minutes" }, { "30 分钟", "30 minutes" }, { "60 分钟", "60 minutes" },
            { "启动早期异常自动重试一次", "Retry early launch failures once automatically" },
            { "切换账号时最小化其他官方窗口", "Minimize other official windows when switching" },
            { "全局快捷键 Ctrl+Alt+1…9 / M", "Global hotkeys Ctrl+Alt+1…9 / M" },
            { "Language / 语言", "Language / 语言" },
            { "打开多开框日志目录", "Open MuseDeck log folder" },
            { "打开工作台数据目录", "Open workbench data folder" },
            { "取消固定在线", "Unpin account" },
            { "固定在线（不被自动回收）", "Pin online (never auto-evicted)" },
            { "编辑名称与标签…", "Edit name & tag…" },
            { "重新启动此账号", "Restart this account" },
            { "停止并释放内存", "Stop and free memory" },
            { "备份此账号的独立配置", "Back up this account's profile" },
            { "恢复最近一次备份…", "Restore latest backup…" },
            { "从多开框移除…", "Remove from MuseDeck…" },
            { "显示多开框", "Show MuseDeck" },
            { "（还没有账号）", "(No accounts yet)" },
            // Dialogs
            { "编辑账号名称与标签", "Edit account name & tag" },
            { "多开框里的显示名称（不会修改 Muse 账号本身）", "Display name inside MuseDeck (does not change the Muse account)" },
            { "标签（可选，如 主力／工作／测试，用于搜索筛选）", "Optional tag, e.g. Main / Work / Test, used for search" },
            { "保存", "Save" }, { "取消", "Cancel" }, { "知道了", "Got it" },
            { "诊断与状态", "Diagnostics & status" },
            { "复制报告", "Copy report" }, { "已复制", "Copied" }, { "关闭", "Close" },
            { "添加新账号", "Add a new account" },
            { "用原「Muse 账号切换器」登录新账号", "Sign in with the original Muse account switcher" },
            { "打开原切换器", "Open original switcher" },
            { "还有账号在线", "Accounts are still online" },
            { "用原切换器添加并登录新账号，保存好快照", "1. Add and sign in to the new account in the original switcher, then save its snapshot" },
            { "原切换器仍由你手动操作；多开框只读取并复制它的新快照，不会修改它。正在多开框里使用的账号不要在原切换器再次登录。", "You operate the original switcher manually. MuseDeck only reads and copies new snapshots; never sign in to the same account in both places at once." },
            { "1. 在原切换器里添加并登录新账号，保存好快照\n2. 回到多开框，新账号会自动出现\n3. 点新账号即可用独立官方副本冷启动\n\n原切换器仍由你手动操作；多开框只读取并复制它的新快照，不会修改它。正在多开框里使用的账号不要在原切换器再次登录。",
                "1. Add and sign in to the new account in the original switcher, then save its snapshot\n2. Return to MuseDeck and the new account appears automatically\n3. Click it to cold-start its own independent official runtime\n\nYou operate the original switcher manually. MuseDeck only reads and copies new snapshots. Do not sign in to the same account in both places at once." },
            // Compatibility / errors
            { "未知", "Unknown" },
            { "该账号还没有可备份的数据目录。", "This account has no data directory to back up yet." },
            { "这个账号还没有备份。", "This account has no backups yet." },
        };

        static readonly KeyValuePair<string, string>[] Patterns =
        {
            P(@"^(\d+) 个账号在线$", "$1 account(s) online"),
            P(@"^还有 (\d+) 个官方账号在线$", "$1 official account(s) still online"),
            P(@"^已接管 (\d+) 个仍在运行的官方账号，没有打断它们$", "Adopted $1 running official account(s) without interruption"),
            P(@"^已从原切换器导入 (\d+) 个新账号，点击即可冷启动$", "Imported $1 new account(s) from the original switcher. Click to launch."),
            P(@"^(.+) 正在冷启动，窗口就绪后会自动打开$", "$1 is starting. Its window will open automatically."),
            P(@"^已打开 (.+) 的独立官方窗口$", "Opened the separate official window for $1"),
            P(@"^正在冷启动 (.+)，请稍候…$", "Starting $1, please wait…"),
            P(@"^(.+) 已打开，之后点击卡片可随时唤回$", "$1 is open. Click its card anytime to recall it."),
            P(@"^(.+) 启动异常，正在自动重试一次…$", "$1 had a launch issue. Retrying once automatically…"),
            P(@"^(.+) 后台闲置 (\d+) 分钟，已自动休眠释放内存$", "$1 was idle in the background for $2 minutes and went to sleep to free memory"),
            P(@"^多开常驻 · 最多 (\d+) 个$", "Multi-session · up to $1 online"),
            P(@"^在线 (\d+) / (\d+)$", "Online $1 / $2"),
            P(@"^官方进程树约 (.+)$", "Official process tree ≈ $1"),
            P(@"^已平铺 (\d+) 个独立官方窗口，位置会分别记住$", "Tiled $1 independent official windows; each position is remembered"),
            P(@"^已层叠 (\d+) 个官方窗口$", "Cascaded $1 official windows"),
            P(@"^已最小化 (\d+) 个官方窗口，点账号即可逐个唤回$", "Minimized $1 official windows. Click an account to recall each one."),
            P(@"^已将 (.+) 的官方窗口居中$", "Centered the official window for $1"),
            P(@"^已固定 (.+) · 不会被自动回收$", "Pinned $1 · protected from automatic eviction"),
            P(@"^已取消固定 (.+)$", "Unpinned $1"),
            P(@"^已切换：单开省资源，最多 1 个官方账号在线$", "Mode changed: single account, up to 1 official account online"),
            P(@"^已切换：最多 (\d+) 个官方账号同时在线$", "Mode changed: up to $1 official accounts online at once"),
            P(@"^已开启后台账号闲置 (\d+) 分钟自动休眠$", "Background accounts will sleep after $1 idle minutes"),
            P(@"^(.+) 已停止，官方登录状态与数据仍保留$", "$1 stopped. Its official session and data are preserved."),
            P(@"^在线名额已满且其他在线账号都已固定，无法重启$", "All slots are pinned; cannot restart this account until one is unpinned."),
            P(@"^正在重新启动 (.+)…$", "Restarting $1…"),
            P(@"^正在后台备份 (.+) 的独立配置…$", "Backing up $1's independent profile in the background…"),
            P(@"^备份完成：(.+) · 已保留 (\d+) 份（最新 (.+)）$", "Backup complete: $1 · keeping $2 copies (latest: $3)"),
            P(@"^备份失败：(.+)$", "Backup failed: $1"),
            P(@"^(.+) 还没有可恢复的备份，请先右键备份$", "$1 has no backup to restore yet. Right-click it to create one."),
            P(@"^正在恢复 (.+) 的配置…$", "Restoring $1's profile…"),
            P(@"^已恢复 (.+)：(.+)，点击卡片启动验证$", "Restored $1 from $2. Click its card to launch and verify."),
            P(@"^恢复失败：(.+)$", "Restore failed: $1"),
            P(@"^为了一致性，备份前需要先停止「(.+)」的官方实例。\n\n继续会停止该账号，备份完成后保持停止，点击卡片可重新启动。$", "To keep the backup consistent, the official instance for \"$1\" must stop first.\n\nIt will remain stopped after the backup; click its card to start it again."),
            P(@"^恢复「(.+)」最近的备份？\n\n备份时间：(.+)\n恢复会先停止该账号，并用备份替换它的独立配置副本。不会影响原切换器快照或官方安装。$", "Restore the latest backup for \"$1\"?\n\nBackup: $2\nIts official instance will stop and its independent profile will be replaced by the backup. The original switcher snapshots and official installation are untouched."),
            P(@"^从多开框移除「(.+)」？\n\n只移除多开框里的账号卡片；官方登录配置副本仍保留在本机，不影响原切换器快照和官方 Muse。$", "Remove \"$1\" from MuseDeck?\n\nOnly the card is removed. Its local official profile copy stays on this computer; original switcher snapshots and official Muse are untouched."),
            P(@"^切换账号时会最小化其他在线官方窗口$", "Other online official windows will be minimized when switching accounts"),
            P(@"^切换账号时保留其他官方窗口原状$", "Other official windows keep their current state when switching accounts"),
            P(@"^(.+) 的窗口无法从托盘恢复，正在重新冷启动…$", "$1 could not be restored from the tray. Cold-restarting…"),
            P(@"^已接管 (\d+) 个仍在运行的官方账号，没有打断它们$", "Adopted $1 running official accounts without interruption"),
        };
        static KeyValuePair<string, string> P(string pattern, string replacement) { return new KeyValuePair<string, string>(pattern, replacement); }

        public static void SetLanguage(string language)
        {
            English = string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
            cache.Clear();
        }
        public static string T(string zh, string en) { return English ? en : zh; }
        public static string Auto(string text)
        {
            if (!English || string.IsNullOrEmpty(text)) return text;
            string result;
            if (cache.TryGetValue(text, out result)) return result;
            int i = 0; while (i < text.Length && (char.IsWhiteSpace(text[i]) || text[i] == '✓')) i++;
            string prefix = text.Substring(0, i), core = text.Substring(i);
            if (Exact.TryGetValue(core, out result)) { result = prefix + result; cache[text] = result; return result; }
            foreach (var p in Patterns)
            {
                if (Regex.IsMatch(core, p.Key))
                {
                    result = prefix + Regex.Replace(core, p.Key, p.Value);
                    cache[text] = result; return result;
                }
            }
            cache[text] = text; return text;
        }
        public static void Menu(ContextMenuStrip menu)
        {
            if (!English) return;
            foreach (ToolStripItem item in menu.Items) LocalizeItem(item);
        }
        static void LocalizeItem(ToolStripItem item)
        {
            item.Text = Auto(item.Text);
            var drop = item as ToolStripDropDownItem;
            if (drop != null) foreach (ToolStripItem child in drop.DropDownItems) LocalizeItem(child);
        }
    }
}
