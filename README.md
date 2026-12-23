# ArrowDeck

**ArrowDeck** 是一款基于开源项目 [Glyph](https://github.com/HasNate618/Glyph) 改造的 Windows 桌面常驻启动器，参考《HELLDIVERS 2》战备指令（Stratagem）列表的视觉与交互方式：屏幕右侧显示一张纵向军事终端风格的指令面板（HUD），按一下入口键（默认 `F12`）后输入 **W / A / S / D** 四方向序列，匹配成功即启动对应应用。

> **非官方声明**：ArrowDeck 是非官方个人效率工具，与 Arrowhead Game Studios、Sony Interactive Entertainment 无任何隶属、授权或背书关系。未使用游戏官方 Logo、游戏纹理或商标图标。

---

## 截图（真实运行截图，Windows 11 150% DPI）

### 常驻模式：READY 就绪（右侧纵向应用清单）

![ArrowDeck HUD - READY](docs/screenshots/hud-ready.png)

### 正在输入：LISTENING 与部分输入高亮

![ArrowDeck HUD - LISTENING](docs/screenshots/hud-listening.png)

![ArrowDeck HUD - 部分输入高亮](docs/screenshots/hud-partial-input.png)

### 中文设置界面（应用管理）与编辑应用对话框

![ArrowDeck 设置 - 应用管理](docs/screenshots/settings-app-manager.png)

![ArrowDeck 编辑应用对话框](docs/screenshots/edit-application.png)

> 截图由真实运行中的 `ArrowDeck.exe` 窗口直接渲染导出（进程内 `RenderTargetBitmap` 捕获窗口视觉树，叠加实色深底展示半透明效果；示例条目指向 Windows 系统自带的记事本、计算器等程序，不含个人应用路径）。

---

## 1. ArrowDeck 是什么

- 用 **4 个方向**（上、左、下、右）组成的短序列（**3–6 位**，自动分配默认 4 位）快速启动你配置的桌面应用。
- **无需背快捷键**：所有启用中的应用、图标和对应的箭头序列始终能直接显示在屏幕右侧 HUD 中。
- **纯 WASD 字母表**：序列只接受 `W / A / S / D`，绝不把数字、其他字母、方向键、Ctrl/Alt 组合纳入指令。
- 不使用 Glyph 原版的通用 Keymap 编辑器、YAML 键位映射或面包屑导航作为主交互。

## 2. 安装与运行（self-contained 发布包）

1. 从 Release 下载 `ArrowDeck-win-x64-v0.1.0-alpha.1.zip`（本地打包见下文构建说明）。
2. 解压到任意位置（例如 `D:\Tools\ArrowDeck\`）。zip 内顶层目录为 `ArrowDeck/`，主程序为 `ArrowDeck/ArrowDeck.exe`。
3. 解压出的 `ArrowDeck.exe` 为**自包含单文件**（已内嵌 .NET 运行时与依赖程序集），双击即可直接运行；建议保留同目录的 `LICENSE`、`THIRD-PARTY-NOTICES.md` 和 `README.txt` 以便随时查阅许可与使用说明。
4. 包内为 **self-contained（自包含）** 构建，目标机器**无需单独安装 .NET Runtime**。同时附带 `LICENSE`、`THIRD-PARTY-NOTICES.md`、`README.txt`。
5. 程序支持**单实例运行**；重复双击图标只会唤出已有实例的设置窗口，不会重复注册键盘 Hook。

## 3. 基本使用：如何进入输入、WASD 映射与控制键

默认入口键为 **`F12`**（可在设置“指令面板”页录制更改为其他单一按键，但不能设为 `W/A/S/D`、`Esc`、`Backspace`、空格或 Ctrl/Alt/Shift/Win 修饰键）。

### 方向映射（固定、唯一映射位置在 `DirectionKeyMap`）

| 物理按键 | 内部方向 | HUD 图标 | 说明 |
|---|---|---|---|
| `W` | `Up` | 上箭头图标 | 序列中只显示矢量箭头，不显示字母 |
| `A` | `Left` | 左箭头图标 | 同上 |
| `S` | `Down` | 下箭头图标 | 同上 |
| `D` | `Right` | 右箭头图标 | 同上 |

### 交互规则

1. 按一下 `F12`：进入输入模式（`Listening`），HUD 边框和状态变为琥珀色 `LISTENING · 正在输入`。
2. 再按一下 `F12`：退出输入模式回到 `Idle`（`READY`）。
3. 输入序列匹配成功：立即启动对应应用、显示绿色 `CONFIRMED · 指令确认` 短暂反馈，然后自动退出输入模式（可在“行为”页关闭“成功后自动退出”）。
4. 按 `Esc`：取消本次输入并退出输入模式（清空当前序列）。
5. 按 `Backspace`：撤销最后一个方向并重新计算候选行（在空序列上按 Backspace 不会退出输入模式）。
6. 输入超时（默认 `1200ms` 未追加方向）：清空当前序列、短暂显示 `TIMEOUT · 已超时清空`，**仍保持在输入模式**等待重新输入。
7. 输入无效方向组合：短暂显示红色 `INVALID · 指令无效`（已输入方向短暂以红键帽显示），清空当前序列，**保持输入模式**可立即重新输入。
8. 其他按键（数字、其他字母、方向键、`Ctrl+W` 等）在输入模式下**不会被吞掉**，也不会进入序列（仅拦截 W/A/S/D 与 Esc、Backspace、入口键这几个控制键）。

### 安全边界（保护日常键盘输入）

- **非输入模式（`Idle`）**：全局键盘 Hook 对所有按键放行（仅拦截一次入口键 `F12`），`W/A/S/D` 在记事本、浏览器、游戏中行为完全不变。
- **长按去重**：按住 `W` 触发系统自动重复（Key Repeat）只计一次 `Up`。
- **按键配对防卡键**：只拦截我们已吞掉 `keydown` 对应的 `keyup`，避免因中途进入/退出输入模式导致前台应用“按键卡住”或收到孤儿按键事件。
- **忽略注入事件**：带 `LLKHF_INJECTED` 标记的软件模拟输入（如宏工具、`SendInput`）被完全忽略（既不触发启动也不被拦截）。
- **不抢焦点**：HUD 窗口设置 `WS_EX_NOACTIVATE`、`ShowActivated=False`、`Focusable=False` 并在窗口过程中拦截 `WM_MOUSEACTIVATE`，点击或呼出 HUD 不会把焦点从当前应用带走。
- **生命周期释放**：退出程序（托盘“退出”或关机注销）时显式 `UnhookWindowsHookEx`；进程被任务管理器结束时，Windows 内核也会自动回收该线程的低级 Hook。程序崩溃兜底回调也会先停止 Hook。
- **单实例 + 单显示器/DPI 适配**：默认主屏右侧居中，支持缩放、DPI 变化（含 150%/125% 等）和超界自动回退到可见工作区。

## 4. 如何添加 EXE / 快捷方式 / 开始菜单应用

打开“ArrowDeck 设置”（首次运行自动打开；或双击托盘图标、右键托盘 -> “打开设置”），进入 **“应用管理”** 标签页：

- **添加 EXE**：选择任意 `.exe` 文件。程序自动读取显示名称（优先取文件版本信息中的 `FileDescription`，否则用文件名）、目标路径和工作目录，自动提取图标并**自动分配一个不冲突的 4 位方向指令**，随后弹出编辑对话框供你确认或调整，点击“确定”保存。
- **添加快捷方式 (.lnk)**：选择任意 `.lnk`。程序解析快捷方式的真实目标路径、启动参数、工作目录和自定义图标位置（`IconLocation`），并预提取快捷方式图标到用户缓存目录。
- **从开始菜单添加**：打开开始菜单应用选择器，搜索已安装应用（支持 Ctrl 多选或双击单个添加）。数据来自当前用户与所有用户的开始菜单 `Programs` 目录快捷方式扫描。
- 添加成功后，**右侧 HUD 立即刷新**，无需重启 ArrowDeck；新应用只分配新指令，**绝不更改任何已有应用的指令**。

## 5. 如何修改指令、名称、参数、图标与排序

在“应用管理”列表中**双击一行**（或选中后点“编辑”），打开“编辑应用”对话框：

- 可修改：应用名称、目标路径、启动参数、工作目录、自定义图标（支持 PNG/ICO，选定后复制到 ArrowDeck 用户目录保存，不引用易被删的临时路径）、启用状态。
- **方向指令编辑**（界面只显示箭头图标）：
  - 点击序列预览框并聚焦后，直接按键盘 `W / A / S / D` 输入方向，按 `Backspace` 或“撤销一位”删除最后一位；
  - 或点击下方的 4 个箭头按钮添加对应方向；
  - 点击“自动分配”为当前应用生成一个不冲突的新序列（只改当前这一条）；点击“清空”清空后手动重设。
- **长度与冲突规则（实时检查）**：
  - 长度必须为 **3–6 位**（空序列、小于 3 位或大于 6 位时，“确定”按钮禁用）；
  - **启用中的应用**之间禁止完全相同或互为前缀（例如 `↑ ↓ ←` 与 `↑ ↓ ← →` 冲突；`↑ ↓ ← →` 与 `↑ ↓ → ←` 不冲突），有冲突时实时显示冲突应用的名称并**禁止保存**；
  - 保存为“禁用”状态时允许暂时与其他指令重叠但给出警告（禁用项不显示在运行 HUD 也不参与匹配）；之后勾选“启用”保存时仍会强制检查冲突。
  - 目标路径不存在时保存会被阻止并提示具体路径；若保存后目标文件被移动或删除，触发该指令时不会崩溃，HUD 会短暂显示红色“启动失败”提示并写入日志。

列表管理还支持：

- **启用 / 禁用**：禁用后从 HUD 隐藏且不响应匹配；启用有冲突应用时会被拒绝并提示冲突对象。
- **删除**：删除前弹出确认框（只删配置记录，**绝不删除你的程序文件**）。
- **排序**：点击“上移 / 下移”或**直接拖拽列表行**调整顺序，保存到 `sortOrder`，重启后保留。
- **自动分配指令**：为选中应用重新分配一个确定性的无冲突序列，不影响其他应用。
- **稳定性保证**：应用主键是稳定 `Guid Id`，重命名应用不会导致指令丢失。

## 6. 如何切换常驻 / 呼出 HUD、位置与外观

### 切换常驻 / 呼出

有两种方式：

1. 托盘图标右键菜单点击“显示指令面板”或进入设置 **“指令面板”** 标签页：
   - 勾选/取消“显示指令面板”直接开关 HUD；
   - **显示模式** 选择“常驻显示”（`AlwaysVisible`：始终显示应用清单，空闲时底部显示 `READY`）或“呼出时显示”（`OnInvoke`：平时隐藏，按入口键进入输入或出现反馈时才短暂显示，退出输入后自动隐藏）。
2. 直接编辑 `config.json` 中 `settings.hudMode`（`"AlwaysVisible"` 或 `"OnInvoke"`）和 `settings.hudVisible`。

### HUD 外观与位置自定义（“指令面板”与“外观”标签页）

- 目标显示器（按索引选择；找不到该显示器时自动回退主屏，适合显示器拔插场景）；
- 水平侧（左/右）、垂直位置（靠上/居中/靠下，默认 `RightCenter` 右侧居中）；
- 水平边距（距屏幕侧边距离，默认 `24` DIP）、垂直偏移；
- 缩放比例（0.6–2.0，默认 1.0）、面板透明度（0.2–1.0，只作用于底板，文字与箭头保持清晰）；
- 箭头键帽大小、应用图标大小、名称字号、行高、行间距；
- 是否显示标题栏、是否显示底部 `READY / LISTENING` 状态栏、是否置顶（默认置顶但可关闭；无论置顶与否都不会抢焦点）；
- 配色主题：深灰战术（默认琥珀色点缀）、暗夜蓝、高对比；面板大小预设（紧凑/标准/放大）；
- 界面语言：简体中文（`zh-CN`，默认）/ English（`en-US`）实时切换。

## 7. 配置文件与数据位置

默认全部位于当前用户目录（**不读写 `%APPDATA%\Glyph`**，不影响同机已安装的 Glyph）：

| 内容 | 默认路径 |
|---|---|
| 主配置（含 `schemaVersion`、设置与应用列表） | `%APPDATA%\ArrowDeck\config.json` |
| 上一次成功配置备份 | `%APPDATA%\ArrowDeck\config.json.bak` |
| 损坏/高版本配置自动备份 | `%APPDATA%\ArrowDeck\config.corrupt-*.json` / `config.unsupported-*.json` |
| 日志目录（滚动与 14 天清理） | `%APPDATA%\ArrowDeck\logs\arrowdeck_YYYY-MM-DD.log` |
| 图标 PNG 磁盘缓存与用户自定义图标 | `%APPDATA%\ArrowDeck\icons\` |
| 用户本地自定义方向 SVG（可选） | `%APPDATA%\ArrowDeck\arrows\` |

配置示例（`schemaVersion` 当前为 `1`）：

```json
{
  "schemaVersion": 1,
  "settings": {
    "activationKey": "F12",
    "startWithWindows": false,
    "hudVisible": true,
    "hudMode": "AlwaysVisible",
    "hudScreen": 0,
    "hudAnchor": "RightCenter",
    "hudOffsetX": 24,
    "hudOffsetY": 0,
    "hudOpacity": 0.92,
    "inputTimeoutMs": 1200,
    "showInputFeedback": true,
    "language": "zh-CN"
  },
  "applications": [
    {
      "id": "7f7d5e3a-3d8c-4ad2-8e6d-ff74f3b48001",
      "name": "记事本",
      "targetPath": "C:\\Windows\\notepad.exe",
      "arguments": "",
      "workingDirectory": "C:\\Windows\\System32",
      "iconPath": null,
      "sequence": ["Up", "Down", "Left", "Right"],
      "enabled": true,
      "sortOrder": 0
    }
  ]
}
```

- 配置文件采用**原子写入**（先写 `.tmp` 再覆盖移动，保留 `.bak`）。读取时缺失字段自动补默认值；遇到坏 JSON 自动备份原文件并恢复默认配置，不会启动崩溃。
- 支持环境变量 `ARROWDECK_CONFIG_DIR` 临时指定配置目录（主要用于自动化测试和调试隔离，普通用户无需设置）。
- 开机启动通过 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下独立的 `ArrowDeck` 值实现（不会触碰或删除名为 `Glyph` 的启动项）。

### 可选：本机使用自己取得的 Helldivers 原版风格方向 SVG

程序默认内置**本项目原创的几何方向箭头**（MIT 许可），因为 Helldivers Wiki 的四个箭头 SVG 经逐个核实带有 **IN COPYRIGHT（Arrowhead EULA）** 及上传者“仅限本 Wiki 使用、转载须先征得作者许可”条款，不能打包再分发。

如果你自己在本机合法取得了方向 SVG（仅供个人本机使用），把以下 4 个文件放入 `%APPDATA%\ArrowDeck\arrows\`：

- `Up.svg`
- `Left.svg`
- `Down.svg`
- `Right.svg`

四个文件齐全时，ArrowDeck 会自动在本机改用 SharpVectors 矢量渲染这些 SVG（保存任意设置即可热切换，无需重启）；缺任何一个文件则回退内置原创箭头，保证风格统一。该目录完全在用户本地，不会被上传到仓库或打进安装包。

## 8. 构建与测试（从源码）

依赖：Windows 11 / 10 x64、.NET SDK（项目目标框架为 `net8.0` / `net8.0-windows`，本仓库基线使用 SDK `9.0.300` 构建验证）。

```powershell
# 还原与构建（Glyph.sln 现包含 4 个上游 src 项目与 2 个测试项目）
dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug --no-restore

# 运行全部自动化测试（单元测试 + Win32 Hook/快捷方式/图标/启动器/对话框测试）
dotnet test Glyph.sln -c Debug --no-build

# 直接运行调试版（输出 ArrowDeck.exe）
dotnet run --project src/Glyph.App/Glyph.App.csproj -c Debug
# 或直接双击根目录 run.bat
```

本地打包 self-contained 发布包（详细参数见 `scripts/publish.ps1`）：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version 0.1.0-alpha.1 -Runtime win-x64
```

打包产物位于 `artifacts/`（zip 内含 `ArrowDeck/` 目录，附带 `LICENSE`、`THIRD-PARTY-NOTICES.md`、`README.txt` 和 `SHA256SUMS` 校验文件）。发布脚本不会把 `assets/local-only/` 或任何未经许可的游戏素材放入包内。

## 9. Git 上游关系与 Fork

当前本地仓库配置：

- `upstream`（fetch）：`https://github.com/HasNate618/Glyph.git`（上游 push URL 已设为 `DISABLED` 防止误推上游）。
- 本地 `master` 分支保持跟踪 `upstream/master` 的干净上游基线（commit `0ae2a02`），未改写上游提交历史；所有 ArrowDeck 提交均在 `main` / `feature/arrowdeck-mvp` 分支线上。
- 由于开发环境无用户 GitHub 授权与 `gh` CLI，暂未配置 `origin` Fork 地址。你在 GitHub 网页上创建自己的 ArrowDeck Fork 后执行：

```powershell
git remote add origin https://github.com/<你的用户名>/ArrowDeck.git
# 拉取该仓库时若本机直连 github.com 不稳定，可按自身网络代理配置添加代理参数
git fetch origin
```

将来同步上游更新（先审查再合并，不要盲目 rebase）：

```powershell
git fetch upstream
git log --oneline HEAD..upstream/master
```

## 10. 已知限制

- **全屏与权限边界**：使用 Windows 标准低级键盘 Hook（`WH_KEYBOARD_LL`）。在普通桌面、无边框窗口应用与游戏中工作正常；但在**独占全屏（Exclusive Fullscreen）游戏**、`UAC 安全桌面`（管理员授权弹窗）中，普通权限的 HUD 可能被遮挡或收不到按键；若目标应用以管理员权限运行而 ArrowDeck 为普通权限，Windows UIPI 机制可能拦截输入事件。程序**不会默认以管理员权限启动目标应用**。
- **键盘注入安全**：软件模拟输入（带 `LLKHF_INJECTED` 标志，如某些远程控制/宏工具发来的模拟按键）会被有意忽略，防止其他软件自动化误触发启动器。
- **支持的目标类型**：MVP 重点支持 `.exe` 与 `.lnk`；也兼容传入 URI 协议目标（如 `ms-settings:`，在编辑对话框手动输入）时走 `UseShellExecute=true` 启动。未专门实现 MSIX/UWP 包枚举界面（可通过开始菜单 `.lnk` 或快捷方式覆盖大部分需求）。
- **托盘与系统主题**：托盘自定义菜单采用固定深色战术配色，在任何 Windows 主题下保持清晰可读。
- **杀毒软件启发式误报（未签名二进制常见现象）**：本机安装的 Avast Antivirus 曾将新编译的未签名 `ArrowDeck.exe`（原生 apphost）误判为 `IDP.Generic` 并隔离（已核实隔离记录，属未签名键盘钩子程序的常见启发式误报，并非病毒）。请在杀毒软件中将 ArrowDeck 所在文件夹加入信任/例外（或将 exe 加入信任）。向杀软厂商提交误报样本也有助于改善识别率。代码与发布包本身不包含任何隐藏钩子或持久化后门。
- **验证范围说明**：110 个自动化测试（含真实 Win32 Hook 注册/注销与 `SendInput` 注入过滤、真实 `.lnk` 解析、图标提取缓存、真实子进程启动、WPF 对话框冲突拦截）与多轮隔离环境下的真机进程集成测试均已实际执行并通过（详见 `docs/TEST-REPORT.md`）。需要物理键盘硬件输入的手工项（例如记事本内不按入口键输入 `wasd` 的观感确认、物理按 F12 后输入序列、独占全屏游戏实测）因模拟输入会被 `LLKHF_INJECTED` 安全规则过滤，留给用户按 `docs/DEVELOPMENT.md` 中的手工清单亲自验证。

## 11. 第三方代码与素材许可说明

- **上游 Glyph**：MIT License，`Copyright (c) 2026 Nathan Espejo`，完整保留在根目录 `LICENSE` 中；ArrowDeck 修改代码同样以 MIT 许可发布。
- **第三方运行库**：
  - `WPF-UI` 4.2.0 — MIT License（设置窗口控件）；
  - `SharpVectors.Wpf` 1.8.5 — **BSD-3-Clause License**（用于可选的用户本地 SVG 箭头渲染，完整 BSD 许可文本已收录在 `THIRD-PARTY-NOTICES.md`）。
- **方向箭头与应用图标**：ArrowDeck 内置四方向箭头和 `assets/app/ArrowDeck.ico` 均为本项目原创几何图形（MIT），**非游戏资产描摹、非 Unicode 文本箭头、非 W/A/S/D 字母**。
- **Helldivers Wiki 箭头**：`Stratagem Arrow Up/Down/Left/Right.svg` 经 MediaWiki API 和文件详情页逐一核实为 `IN COPYRIGHT`（Arrowhead Game Studios, HELLDIVERS™ EULA）+ 上传者 Dogo314 仅限 Wiki 使用条款，**未包含在本仓库或发布包中**。
- 详细逐项来源、作者、URL、许可链接和核查日期见 [`docs/ASSET-SOURCES.md`](docs/ASSET-SOURCES.md) 与 [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md)。
- 开发依赖、调试隔离环境变量与发布步骤见 [`docs/DEVELOPMENT.md`](docs/DEVELOPMENT.md)；原版基线与架构映射见 [`docs/BASELINE.md`](docs/BASELINE.md) 与 [`docs/UPSTREAM-MAP.md`](docs/UPSTREAM-MAP.md)。
