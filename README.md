# MuseDeck · Muse 多开框

> **MuseDeck** is the English name of **Muse 多开框** — a native Windows multi-account launcher for Muse. 不是内嵌，不是截图，也不是网页版。每个账号都是自己的、真正的官方 Windows 版 Muse 独立窗口。

[![GitHub stars](https://img.shields.io/github/stars/yeye051125/musedeck?style=social)](https://github.com/yeye051125/musedeck/stargazers)
[![Release](https://img.shields.io/github/v/release/yeye051125/musedeck?color=5B9AFF&label=release)](https://github.com/yeye051125/musedeck/releases/latest)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-2563EB)
![Built with](https://img.shields.io/badge/built%20with-C%23%20WinForms-512BD4)

**如果它让你少点几次切换、少等几秒启动，欢迎点一下右上角的 ⭐ [Star](https://github.com/yeye051125/musedeck/stargazers)。** 不用注册额外服务，一个 Star 就能让更多正在用 Muse 桌面版的人看到它。

![Muse 多开框主界面](docs/launcher-preview.png)

## 中英双语界面 · English & 中文

应用内置 **中文／English** 两套完整界面，不只是把 README 翻译成英文。点标题栏的地球图标，或在「更多工具 → Language / 语言」里选择，界面立即切换并记住选择；新电脑首次运行会跟随 Windows 显示语言，中文系统默认中文，其他系统默认 English。

English UI includes card states, action buttons, footer, close confirmation sheet, tray menu, right-click menus, tooltips, notices, backup/restore prompts, diagnostics report and dialogs. Account names and tags are your own data and are never translated.

![MuseDeck English interface](docs/english-preview.png)

![English close sheet](docs/close-sheet-en.png)

## 这是什么

**MuseDeck（中文名：Muse 多开框）**是一个本地 Windows 桌面工具，用来同时管理多个官方 Muse 账号，并且让它们**同时在线、各自拥有独立的原生官方窗口**。

点一个还没启动的账号，它用这个账号自己的独立数据目录冷启动官方 Muse；点一个已经在线的账号，它把那个账号原有的官方窗口唤到前台，不重启、不重复开。多开框自己不承载聊天、不截图、不录制，也不读取官方窗口里的内容。

它还保留了「Muse 账号切换器」作为添加新账号的登录入口，并把它打包在仓库的 `switcher/` 里。安装一次，两个组件都会准备好。

## 让 AI 帮你安装

不想自己敲命令？把下面这段直接复制给能操作你电脑的 AI（Codex、Claude Code、DeepSeek Harness、ChatGPT 桌面代理等），它会读仓库、检查环境、构建、安装并验证。

```text
请帮我在这台 Windows 电脑上安装 GitHub 仓库 yeye051125/musedeck 的 MuseDeck（Muse 多开框），并按照仓库 README 验证。

我的环境：Windows 10/11 x64，已经从 Microsoft Store 安装并至少登录过一次官方 Meta Muse 6.36.100.0。

请这样做：
1. 先读取仓库 README，核对系统、官方 Muse 版本和前置条件。不要假装成功；遇到版本不匹配就停下并告诉我具体错误。
2. 选择用户可写的非系统专用目录。源码和下载工具不要直接混进最终安装目录；例如有 D 盘可用 D:\AI\musedeck-source，没有 D 盘则用 %LOCALAPPDATA%\MuseDeck-source。
3. 在源码目录用 PowerShell 运行 build.ps1；编译成功后运行：
   install.ps1
   默认装到 %LOCALAPPDATA%\Programs\MuseDeck；若我明确指定其他目录，只能是该用户目录下的 Programs 子目录或非系统盘上的专用目录，不能是根目录、Windows、Program Files、用户目录本身或非空未归属目录。
4. 程序和账号数据都留在所选安装目录。不要添加开机自启动，不要修改或卸载官方 Muse，不要上传或读取我的聊天内容、登录令牌和账号数据目录。
5. 验证安装目录有 MuseDeck.exe、runtime\Muse.Root.exe、.portable-data 和 data 数据目录规划；验证桌面和开始菜单出现「MuseDeck」「Muse 账号切换」快捷方式；启动后确认 MuseDeck 进程响应、能看到主界面。
6. 最后告诉我：怎么添加第二个账号、为什么登录必须由我本人在官方页面完成、以及关闭多开框时三个选项分别会发生什么。不要替我输入密码或完成验证码。
```

AI 负责的是**下载、构建、安装、排错和解释**。Muse 账号登录、Meta 要求的验证码或双重验证始终由你本人在官方窗口完成，这个项目不会向你索要密码。

不想让 AI 动手，也可以看下面的手动安装。

## 让 AI 帮你更新

已经装过旧版？不需要重新配置账号。把下面这段交给能操作电脑的 AI，它会先读最新 Release 和更新说明，再只替换程序文件，保留你的账号数据、备份和登录状态。

```text
请帮我更新这台 Windows 电脑上的 MuseDeck（Muse 多开框），目标是 GitHub 仓库 yeye051125/musedeck 的最新正式版（不要预览版）。

请按这个流程做：
1. 先读取 https://github.com/yeye051125/musedeck/releases/latest 和仓库 README，告诉我当前版本、最新版本和这次更新了什么；不要凭印象猜版本。
2. 找到本机现有安装。新版默认在 %LOCALAPPDATA%\Programs\MuseDeck，旧版可能装在 D:\AI\MuseDeck 或其他专用目录；可通过正在运行的 MuseDeck 进程路径或快捷方式目标确认。安装目录里有 .portable-data 时，账号数据在该目录的 data 子目录。不要删除或移动我的账号数据。
3. 把最新 Release 的 MuseDeck zip 和 SHA256SUMS.txt 下载到用户可写的临时更新目录。用 PowerShell Get-FileHash -Algorithm SHA256 计算 zip 哈希，与 SHA256SUMS.txt 中对应文件名的小写十六进制值逐字符比较；不一致、文件缺失或只有 zip 没有官方校验文件时立即停止，不运行任何下载文件。不要从第三方网盘或未知镜像下载。
4. 更新前备份现有程序文件。让我先从 MuseDeck 托盘菜单选择「退出全部」，确认 MuseWorkbench 已退出；不要强杀官方 Muse，不要覆盖 data、profiles、backups、workbench.json 或登录令牌。
5. 只更新程序本体、runtime-payload、文档和必要组件；不要删除或覆盖 data、profiles、backups、workbench.json、.portable-data。若发布说明要求运行时随官方 Muse 更新，先核对我的官方 Muse 版本与兼容要求，不确定就停下来告诉我。
6. 启动新版并验证：MuseDeck 进程响应、主界面版本正确、账号数量不变、原有官方实例可唤回、日志没有 ERROR。最后汇报更新前后的版本，以及是否需要我重新登录。

不要替我登录账号、输入密码或完成验证码，也不要把我的聊天内容、令牌或 data 目录上传到任何地方。
```

应用本身也会自动检查 GitHub Releases：发现新版本时可以直接点「前往 GitHub 更新」，或者把上面的提示词交给 AI 代劳。

## 手动安装

### 前置条件

- Windows 10／11 **x64**，建议使用 Windows 11（原生圆角效果在 Windows 11 最完整）。
- 已从 Microsoft Store 安装官方 **Meta Muse `6.36.100.0`**，并且至少成功登录过一次。当前运行补丁只针对这个版本；官方升级后需要重新验证兼容性。
- 系统自带的 Windows PowerShell 5.1 和 .NET Framework 4.8 即可构建，无需 Visual Studio 或额外 SDK。
- 不需要管理员权限。安装过程不会改写官方商店应用；它会把已安装的官方运行时复制到独立目录，再应用多开兼容补丁。

### 从源码安装（推荐给 AI 或开发者）

```powershell
git clone https://github.com/yeye051125/musedeck.git "$env:LOCALAPPDATA\MuseDeck-source"
cd "$env:LOCALAPPDATA\MuseDeck-source"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

默认安装位置：

| 内容 | 默认位置 |
| --- | --- |
| 多开框程序和独立运行时 | `%LOCALAPPDATA%\Programs\MuseDeck` |
| 多开框账号数据、日志、备份 | `%LOCALAPPDATA%\Programs\MuseDeck\data` |
| 内置的原 Muse 账号切换器 | `%LOCALAPPDATA%\Programs\MuseDeck\switcher` |

公开版默认装到当前用户自己的 Programs 子目录，不要求 D 盘或管理员权限。想装到非系统盘的专用目录可以显式传参（例如 D 盘）：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\install.ps1 `
  -InstallDir "D:\Apps\MuseDeck" -SwitcherDir "D:\Apps\MuseDeck\switcher"
```

也可以从 [Releases](https://github.com/yeye051125/musedeck/releases/latest) 下载完整压缩包。**运行前先按下面步骤核对 SHA-256**，解压到用户可写目录后运行里面的 `install.ps1`。仓库里的 `dist\MuseDeck.exe` 是可直接运行的预构建程序；程序文件名为 `MuseDeck.exe`（v2.4.2 起由旧名 `MuseWorkbench.exe` 改名，安装器会自动清理旧文件并迁移快捷方式，账号数据不动）。

### 下载校验（建议所有陌生人先做）

每个正式 Release 同时上传 `SHA256SUMS.txt`。在 PowerShell 中核对下载的 zip：

```powershell
$zip = ".\MuseDeck-v2.4.3.zip"                 # 改成实际下载路径
$sums = ".\SHA256SUMS.txt"                    # 与 zip 放在一起
$actual = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$expected = ((Get-Content -LiteralPath $sums | Where-Object { $_ -match [regex]::Escape([IO.Path]::GetFileName($zip)) }) -split '\s+')[0].ToLowerInvariant()
if (-not $expected -or $actual -ne $expected) { throw "SHA-256 mismatch - do not run this download" }
"SHA-256 verified: $actual"
```

目前发布包没有 Authenticode 商业签名，Windows SmartScreen 可能提示未知发布者。哈希校验能确认文件与 GitHub Release 公布内容一致、没有下载损坏或被替换，但不能代替代码签名身份审计。安全披露方式见 [SECURITY.md](SECURITY.md)。

安装完成后，桌面和开始菜单会出现：

- **MuseDeck**：日常使用的多开管理器（中文名仍叫「Muse 多开框」）；
- **Muse 账号切换**／桌面 **Muse**：添加账号、保存登录快照时使用的原切换器。


> **关闭多开框不会杀账号（v2.4.2）**：点 X 时默认只是最小化到托盘，官方 Muse 实例继续在线；「退出全部账号」需要二次确认（默认按钮是取消），确认后才会停止它管理的实例。只退出多开框本身也不会停止任何实例，下次启动会自动接管。正在工作的实例请不要用「退出全部」强行结束，未保存输入或正在执行的任务可能中断。
>
> **测试隔离模式（默认关闭）**：`MUSEDECK_TEST_INSTANCE=<id>` 分离单实例标识，`MUSEDECK_DATA_ROOT` / `MUSEDECK_HOME` 隔离数据目录，`MUSEDECK_DRY_RUN_TERMINATION=1` 让终止只记日志不执行。假进程隔离测试见 `tests/run-fake-process-test.ps1`，全程不碰真实 Muse 进程。
>
> **CI 实况**：`.github/workflows/` 里的构建/测试/打包定义推送到 GitHub 默认分支后才会在 Actions 里运行；`ci-templates/` 是同内容镜像，供没有 workflow 权限时手动启用。发布包仍未做 Authenticode 签名，请先核对 `SHA256SUMS.txt`；运行时补丁仍只锁定官方 Muse `6.36.100.0`，官方升级后不要直接刷新运行时，等兼容验证。
## 第一次使用

1. **打开「MuseDeck」**。如果这台电脑的原切换器里已经有账号，多开框会自动读取并导入，只复制新增账号的独立副本，不改原切换器。
2. **还没有账号时点左下角「添加账号」**。它会打开内置的「Muse 账号切换器」；按提示把当前登录保存为第一个账号，或点「添加新账号」，在弹出的官方 Muse 登录页由你本人完成登录。保存后回到多开框，新账号会自动出现。
3. **点账号卡片**。离线账号会显示琥珀色转圈并冷启动真正的官方 Muse，通常 1 秒左右出现独立窗口；在线账号点一下就把它的官方窗口带到前台。
4. **再点其他冷账号就会多开**。默认最多同时在线 2 个账号，达到上限时会自动休眠最久没用的未固定账号，再启动新账号。它的登录数据不会丢，下次点开继续用。

> 第一次使用原切换器时，它可能需要初始化并备份你当前的官方 Muse 数据。请阅读它的界面提示，登录、验证码和双重验证都在 Meta 官方窗口内完成。

## 日常怎么用

### 账号卡片状态

| 卡片状态 | 含义 | 点一下会发生什么 |
| --- | --- | --- |
| 已保存 · 未启动 | 冷账号，不在内存里 | 用它自己的数据目录冷启动官方 Muse |
| 正在冷启动… | 官方进程正在初始化 | 不重复开，等窗口就绪后自动唤到前台 |
| 当前账号 · 官方独立窗口已打开 | 最近打开或唤回的账号 | 把它已有的官方窗口调到前台 |
| 后台在线 · 点击唤回 | 官方进程还在独立运行 | 唤回原来的窗口，PID 不变、不重启 |
| 启动异常 · 点击重试 | 启动失败或官方实例退出 | 重新启动；短时间内的首次异常还会自动重试一次 |

### 冷热池、固定和自动休眠

- 底部模式按钮在 **最多 1／2／3 个热账号**之间循环，默认 2；右键可以直接选。
- 热账号到上限时，按「最久未使用」回收**未固定**的后台账号，保留固定账号。回收只是停止进程释放内存，账号数据仍在磁盘。
- 卡片最右侧的星标是**固定在线**，右键也能切换。固定账号不会被自动回收；如果名额全被固定，会提示你先取消固定或提高上限。
- 点击官方窗口时，多开框会跟随把对应卡片标成当前账号。

### 右键账号

| 菜单 | 作用 |
| --- | --- |
| 固定／取消固定 | 保护账号不被 LRU 自动回收 |
| 编辑名称与标签 | 自定义显示名和最多 12 字标签，不修改 Muse 账号本身 |
| 重新启动此账号 | 只重启该账号的官方实例 |
| 停止并释放内存 | 只停这一个账号，保留登录数据 |
| 备份此账号的独立配置 | 后台压缩到本机 `data\backups`，保留最近 5 份；运行中会先停止该账号 |
| 恢复最近一次备份 | 停止该账号后替换独立配置副本，失败自动回滚 |
| 从多开框移除 | 只移除卡片，不删除它的数据副本、不碰原切换器 |

### 拖动、标签和搜索

- 按住卡片上下拖动可排序，顺序会保存。
- 右键给账号加「主力」「工作」「测试」等标签，卡片上会显示彩色标签。
- 点标题栏放大镜或按 `Ctrl+F` 弹簧展开搜索框，按名称／标签即时过滤；`Esc` 收起并清空。

### 标题栏工具

从左到右：**搜索、窗口置顶、迷你悬浮条、平铺在线官方窗口、语言切换（地球图标）、检查更新（向下箭头）、更多工具**。鼠标悬停会显示说明；地球图标在中文／English 之间即时切换。发现新版本时更新图标会高亮并带小圆点，点击即可查看更新内容。

![关闭时的内嵌选择面板](docs/close-sheet.png)

### 关闭、托盘和迷你模式

点右上角 X（或 Alt+F4）不会突然消失：

- **有账号在线**：内容轻微后退并压暗，圆角选择面板上浮。选「最小化到托盘」，账号继续在线，多开框朝托盘方向收缩并渐暗收起；选「退出全部账号」，多开框缩小渐暗，动画结束后才停止官方进程并退出；选「取消」或按 `Esc` 回到多开框。
- **没有账号在线**：直接播放缩小渐暗的退场动画后退出。
- 托盘图标**双击**恢复多开框，恢复时从右下角托盘方向展开并淡入内容；**右键**动态列出每个账号、固定标记和在线状态，可以直接点某个账号打开或唤回，也有「平铺在线窗口」「最小化全部官方窗口」「诊断与状态」「退出全部账号」。
- 点标题栏的小窗图标切到**迷你悬浮条**：窗口连续收缩成一排带在线状态点的圆形头像，再点同一位置连续展开回原尺寸；中途反悔再点会从当前尺寸直接反向。
- 置顶只影响多开框自己，不会挡住官方窗口内部操作；默认不开启。

### 全局快捷键

即使官方窗口或其他程序在前台：

- `Ctrl+Alt+1…9`：打开或唤回对应序号的账号；
- `Ctrl+Alt+M`：收起／恢复多开框。如果这个组合被其他程序占用，多开框仍可用，其他数字键会继续注册，日志会记录冲突项。

也可以在「更多工具」里关闭全局快捷键。

### 窗口位置和布局

- 自动记住每个账号官方窗口的位置、大小、是否最大化和所在显示器；下次冷启动回到原位，显示器拔掉后不会丢到屏幕外。
- 「更多工具 → 官方窗口布局」或标题栏平铺按钮：**平铺、层叠、当前账号居中、最小化全部官方窗口**。调整的是官方原生窗口的外层位置，不改窗口内部。
- 可选「切换账号时最小化其他官方窗口」，默认关闭；可选「后台闲置 15／30／60 分钟自动休眠」，默认关闭，固定账号和当前账号不休眠。

### 备份、诊断与兼容检查

- **备份**保存在本机 `data\backups\<账号ID>\backup-时间.zip`，只保留最近 5 份。备份只适合当前 Windows 用户本机恢复：Muse 的登录令牌由 Windows DPAPI 绑定当前用户，不能把备份当跨电脑通用登录。恢复前会把原数据移到 `data.before-restore-时间` 安全副本；恢复成功不再立即删除它，而是等该账号恢复后的官方窗口真正启动就绪才清理。若启动失败，安全副本会保留供排查或回滚。
- **诊断与状态**显示每个账号的状态、PID、运行秒数、上次退出码、错误、窗口记忆、备份数量和运行时版本；可复制报告或打开日志目录。
- **官方更新兼容检查**比较独立运行副本与本机 `WindowsApps` 中官方 MSIX 的版本。不一致只提醒，不会偷偷覆盖正在运行的副本。
- 启动早期异常会记录退出阶段、运行秒数、退出码；启动阶段或运行 12 秒内异常退出会**自动重试一次**，不会无限重启。
- 升级多开框程序时可以接管上一版仍存活的官方实例，不打断在线窗口；只清理本程序记录且已失效的自有实例。

### 自检更新与手动检查

- 应用启动约 3 秒后在后台查询本仓库 GitHub Releases 的**最新正式版**，不阻塞多开框启动；自动检查最多 12 小时一次，手动检查不受限制。网络失败静默跳过，不影响使用。
- 标题栏向下箭头或「更多工具 → 检查更新…」可随时手动检查。已是最新版或无法连接 GitHub 时会明确告诉你，不会假装更新成功。
- 发现新版本时弹出更新说明，提供三个选择：
  - **前往 GitHub 更新**：在默认浏览器打开对应 Release 页面，由你下载最新安装包；程序不会偷偷覆盖自己。
  - **稍后提醒**：24 小时内不再自动提示这个版本，之后仍会提醒；手动检查仍可查看。
  - **跳过此版本**：这个版本以后不再自动提示；只有发布了更新的版本才会再次提示，手动检查仍可打开更新说明。
- 更新只引导到 GitHub，不修改账号数据、备份、官方 Muse 或当前运行的官方实例。想让 AI 代劳时直接复制上面的「让 AI 帮你更新」提示词。

![发现新版本时的更新弹窗](docs/update-dialog-preview.png)

### 安装、卸载与进程安全（v2.4.2）

- **安装目录护栏**：公开默认改为 `%LOCALAPPDATA%\Programs\MuseDeck`。`install.ps1` 只接受当前用户 `LocalAppData\Programs` 下的专用子目录，或非系统盘上的专用目录；拒绝盘符根目录、Windows、Program Files、ProgramData、用户目录本身、网络路径、符号链接／联接点，以及非空但无 MuseDeck 归属标记的目录。
- **路径绑定标记**：`.portable-data` 现在记录产品标记和规范化的安装路径。旧版内容为 `portable` 的安装仍可升级，安装时会重写为新标记。
- **非破坏性复制**：复制官方运行时不使用会删除目标多余文件的 `/MIR`，改为 `/E` 写入已经验证过的私有 `runtime` 子目录。
- **卸载确认**：默认卸载仍只移除程序本体、保留账号数据。只有显式 `-RemoveWorkbenchData` 才递归删除；执行前验证归属标记、拒绝联接点、列出完整路径、文件数与大小，并要求手动输入大写 `REMOVE`。自动化场景必须额外显式传 `-Yes`。
- **进程身份校验**：运行记录新增进程启动时间。接管、清理遗留实例或终止之前，同时核对进程名、可执行文件必须位于 MuseDeck 私有 `runtime` 目录、以及启动时间与记录一致，避免 PID 复用误杀。
- **先礼后兵**：停止账号先发送正常关闭请求并等待最多 1.5 秒。官方 Muse 常把关闭转为隐藏到托盘而不会退出；日志会如实记录，然后才对本程序验证过的自有进程执行有界强制回收。强杀仍可能丢失官方尚未落盘的状态，所以重要操作前请先备份并尽量手动正常退出。
- **第二实例**：再次双击 MuseDeck 不再静默退出，而是通过本机命名事件唤回已有窗口（包括最小化的窗口）。
- **自动化与披露**：CI 工作流定义随源码包提供，并镜像在 `ci-templates/`；推送到 `.github/workflows/` 后，GitHub Actions 会在 Windows 上构建并运行测试。安全问题和破坏性数据问题请走私密披露，见 [SECURITY.md](SECURITY.md)，版本变化见 [CHANGELOG.md](CHANGELOG.md)。

## 动效

这一版把「关掉就消失」改成了完整过渡，而且全部只作用于多开框自己的界面：

- 关闭面板上浮弹性入场、压暗背景、选项悬停点亮、按压回缩、取消回落；
- 托盘收起是朝托盘方向的真实窗口收缩与渐暗，恢复是从托盘位置展开并渐亮；
- 迷你模式是真实窗口形变，过渡期间保持不透明，不透出背后其他软件的内容；
- 点击账号有按压缩放、涟漪、图标回弹、选中光带滑动、在线状态胶囊从冷蓝过渡到账号主题色；
- 搜索、列表入场、固定星标、模式切换、提示消息、标题栏图标、弹窗都有对应的阻尼或淡入淡出。
- 标题栏地球图标一键切换中文／English，切换只重绘文案并保留当前账号、窗口和在线状态。

动效细节和实测尺寸序列记录在 [docs/MOTION.md](docs/MOTION.md)。

## 隐私与边界

- **不内嵌、不截图、不合成官方窗口**：每个在线账号都是独立 `Muse.Root.exe` 和原生顶层窗口。多开框只管理进程、窗口外层位置／前台状态和自己的卡片界面。
- **不读取聊天内容**：多开框日志只有账号显示名、PID、窗口句柄、启动耗时、退出码和操作结果，不含聊天或密码。
- **数据留在本机**：每个账号的数据在独立目录 `data\profiles\<账号ID>\data`，由官方 Muse 自己写入。请勿把 `data`、账号目录或备份上传给他人。
- **不代替官方登录**：添加账号和验证都在官方页面完成；原切换器只是整目录备份／恢复官方自己的数据，不读取或解密令牌。
- **没有开机自启动**：安装器不写启动项、启动文件夹或计划任务，也不提供自启动开关。
- **同一账号不要同时在多开框和原切换器里重复登录**，避免同一登录态被两边同时刷新。
- **版本敏感**：多开依赖对官方 `6.36.100.0` 的独立运行补丁。官方更新后请先备份并等兼容验证，不要直接 `-RefreshRuntime` 覆盖；`-RefreshRuntime` 只会在版本严格匹配时执行。

## 常见问题

<details>
<summary><b>官方 Muse 被它自己的 X 隐藏到托盘后，点「唤回」为什么以前会空白？现在修好了吗？</b></summary>

已修复（v2.3.2）。官方 Muse 的 X 会把内容窗口隐藏到它自己的托盘图标，但进程和原窗口句柄仍在。直接对这个隐藏句柄调用 `ShowWindow` 只会露出一个带系统浅色标题栏、内部未绘制的空壳窗口，所以以前必须再点一次系统托盘里的 Muse 才正常。

现在 MuseDeck 检测到「进程已隐藏到托盘」时，不再展开系统隐藏图标面板，也不猜测多个同名 Muse 图标，而是找到该进程由 `H.NotifyIcon` 创建的隐藏消息窗口，向它发送标准 `WM_USER (0x0400)` + 鼠标左键抬起回调。这等价于点击该实例自己的托盘图标，官方应用会走真正的恢复流程并重绘 WebView，PID、登录态和草稿保持不变；实测从唤回到恢复真实内容约 0.1–0.2 秒。若目标进程不响应或没有托盘回调窗口，才回退为彻底结束旧进程后冷重启该账号，并等待旧进程完全退出，避免残留空壳或浅色系统边框。日志会记录「官方托盘回调成功」和「已通过官方托盘恢复并唤回独立官方窗口」。
</details>

<details>
<summary><b>为什么添加账号要打开原切换器？不能直接在卡片里输密码吗？</b></summary>

登录必须走 Meta 官方流程，包括可能出现的验证码和双重验证。原切换器负责把官方登录页引导到干净的未登录状态，并在登录成功后保存独立快照。多开框检测到新账号 ID 后自动导入；之后每个账号都能独立冷启动，不再需要来回切换同一份数据。
</details>

<details>
<summary><b>关闭官方窗口的 X 后，卡片为什么还在线？</b></summary>

官方 Muse 可能把自己隐藏到托盘而不是退出进程。多开框区分「进程还活着但窗口暂不可见」和「真正退出」；点击卡片会尝试恢复或重新定位它的窗口。要彻底释放内存请右键多开框卡片选「停止并释放内存」。
</details>

<details>
<summary><b>官方 Muse 自动更新了还能用吗？</b></summary>

当前补丁锁定 `6.36.100.0`。安装器发现版本不一致会拒绝覆盖，这是保护。先保留现有可用运行时，不要手动删；关注仓库更新或等兼容验证后再刷新。
</details>

<details>
<summary><b>为什么不把账号数据或登录令牌放到仓库／云端？</b></summary>

它们是私人的本机登录态，且受 Windows 用户加密绑定。仓库只包含程序源码、界面截图、原切换器源码和版本锁定的运行补丁，不包含任何人的账号数据、聊天、密码、令牌或日志。
</details>

<details>
<summary><b>项目是 Meta／Muse 官方的吗？</b></summary>

不是。这是社区个人制作的本地效率工具，与 Meta 没有关联，也没有得到官方背书。它不会修改商店应用安装目录，但使用了本机已安装的官方运行时副本和版本锁定补丁。请自行评估并在符合当地法律与服务条款的前提下使用。
</details>

## 目录结构

```text
musedeck/
├─ src/                     # 多开框 C# WinForms 源码
│  ├─ Core.cs               # 状态模型、安装路径、旧切换器自动导入
│  ├─ InstanceManager.cs    # 官方实例冷启动、唤回、退出诊断、窗口外层控制
│  ├─ LauncherForm*.cs       # partial files by responsibility (Accounts/Animation/Drawing/Input/Menus/Tray...)
│  ├─ Dialogs.cs            # 圆角编辑／说明／诊断弹窗与过渡
│  ├─ Maintenance.cs        # 配置备份恢复、版本检查
│  ├─ UpdateService.cs      # GitHub Releases 自检更新、版本比较
│  ├─ ProcessPolicy.cs      # 进程启动时间与私有运行时路径策略
│  ├─ AssemblyInfo.cs       # 测试程序集友元声明
│  ├─ Motion.cs             # 阻尼弹簧与缓动函数
│  └─ Program.cs            # 单实例入口、第二实例唤回信号
├─ scripts/InstallSafety.ps1# 安装/卸载路径护栏与归属标记
├─ tests/                   # C# 策略测试与 PowerShell 路径安全测试
├─ .github/workflows/       # Windows CI 构建测试、标签发布流程
├─ ci-templates/            # 同内容的 CI 定义镜像，供无 workflow scope 时启用
├─ SECURITY.md              # 私密漏洞披露、信任边界与已知限制
├─ CHANGELOG.md             # 版本变更记录
├─ build.ps1                # 用系统自带 csc 构建
├─ install.ps1              # 默认装到用户 Programs，带路径护栏，保留现有运行时
├─ uninstall.ps1            # 默认只移除程序；递归删除需归属校验和确认
├─ dist/MuseDeck.exe   # 预构建程序（v2.4.2 起改名，旧名 MuseWorkbench.exe）
├─ runtime-payload/         # 版本锁定的运行兼容补丁（见第三方说明）
├─ assets/                  # 图标、Logo、Windows App Runtime 安装包
├─ docs/                    # 实际界面预览与动效说明
└─ switcher/                # 内置的原「Muse 账号切换器」源码、预构建程序和说明
```

### 从源码构建与更新

```powershell
git pull
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
# 先从托盘退出多开框，再更新；已有账号数据会保留
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```

`install.ps1` 的可选参数：`-InstallDir`、`-SwitcherDir`、`-SkipSwitcher`、`-RefreshRuntime`。默认安装到 `%LOCALAPPDATA%\Programs\MuseDeck`，使用路径绑定的 `.portable-data` 标记把账号状态、配置、日志、备份放到 `<InstallDir>\data`。源码构建与测试可运行：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
```

测试覆盖版本解析与比较、跳过／稍后提醒规则、进程启动时间匹配、私有运行时路径防穿越，以及安装路径拒绝规则、归属标记和未归属目录保护。

### 卸载

```powershell
# 默认只移除多开框程序，保留账号数据、运行时和切换器
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1

# 连同独立运行时、所有账号副本和备份一起移除；会打印路径和大小并要求输入 REMOVE
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1 -RemoveWorkbenchData

# 自动化明确确认，跳过交互输入（仍会执行路径和归属校验）
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\uninstall.ps1 -RemoveWorkbenchData -Yes
```

卸载只处理带有效 MuseDeck 归属标记的目录，不会卸载官方 Muse，也不会修改原切换器保存的快照。内置切换器默认在 `<InstallDir>\switcher`，可单独保留或移除。

## 已实测

- 三个真实官方账号分别冷启动，各自得到可见、响应的独立 `Muse.Root.exe` 顶层窗口；同时两个在线约 1.5 GB，具体随媒体使用变化。
- 点在线账号只切换前台窗口，PID 不变；固定账号不会被 LRU 回收；热账号上限 1／2／3 切换和持久化正常。
- 关闭面板入场、取消、托盘收起、托盘恢复、退出全部、迷你折叠／展开逐帧核对；关闭与迷你形变期间没有瞬间消失或透明透底。
- 升级程序时接管仍存活的官方实例，不重启它们；模拟异常退出只清理本程序记录的自有实例。
- 早期异常记录退出阶段、运行秒数和退出码，并限制每个手动启动周期只自动重试一次。
- 官方 Muse 隐藏到托盘后的唤回：修复直接 `ShowWindow` 导致带浅色系统标题栏的空白壳问题；改为向该实例自己的 `H.NotifyIcon` 回调窗口发送标准托盘左键事件，实测约 30ms 触发恢复、窗口顶部保持正常深色界面，PID 不变且日志无错误。
- 自检更新：实测启动后台检查成功写入检查时间；旧版本自动发现 GitHub 最新正式版并弹出三选项弹窗；「稍后提醒」保存 24 小时暂缓，「跳过此版本」保存后自动检查不再弹窗；手动检查不受跳过影响；已是最新版提示正常，日志无错误。
- 工程加固：32 项 C# 策略断言与 19 项 PowerShell 路径安全断言全部通过；安装/卸载脚本对未归属仓库目录和 Windows 目录的破坏性调用均被拒绝且文件保持不变；第二实例启动后新进程退出、已有最小化窗口恢复前台；运行记录已包含实际进程启动时间。
- 最终运行日志 `[ERROR]` 为 0。

## 给项目点个 Star ⭐

如果这个工具帮到了你：

1. 点页面右上角的 **Star**，或者打开 [Stargazers](https://github.com/yeye051125/musedeck/stargazers)；
2. 遇到问题时到 [Issues](https://github.com/yeye051125/musedeck/issues) 描述 Windows 版本、官方 Muse 版本和复现步骤，**不要贴账号令牌、聊天截图或完整数据目录**；
3. 分享给其他在用 Muse 桌面版的人。

## 许可与第三方说明

本项目原创代码以 [MIT License](LICENSE) 开源。Meta、Muse 及相关图标、官方应用二进制归其各自权利人所有；`runtime-payload/` 中的版本锁定补丁、`assets/` 中的官方图标／微软运行时安装包以及 `switcher/` 的历史产物不因本项目 MIT 许可而改变归属。完整说明见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
