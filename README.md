<p align="center">
  <img src="assets/app/ArrowDeck.ico" alt="ArrowDeck Logo" width="96" />
</p>

<h1 align="center">ArrowDeck</h1>

<p align="center">
  <strong>《绝地潜兵》战备风格的 Windows 四方向指令启动器</strong><br/>
  按一下入口键，输入 W / A / S / D 方向序列，即刻启动你的应用。
</p>

<p align="center">
  <a href="README.en.md">English</a> | <strong>简体中文</strong>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-blue" alt="Platform" />
  <img src="https://img.shields.io/badge/.NET-8.0-512BD4" alt=".NET 8.0" />
  <img src="https://img.shields.io/badge/license-MIT-green" alt="License MIT" />
</p>

> **非官方声明**：ArrowDeck 是一款独立开发的第三方效率工具，灵感来自《HELLDIVERS 2》（绝地潜兵 2）的战备指令交互，与 Arrowhead Game Studios 或 Sony Interactive Entertainment 无任何隶属、授权或背书关系。项目未使用游戏官方 Logo、纹理或受限图标素材。

---

## ✨ 功能亮点

- **纯四方向输入**：序列只由 `W / A / S / D` 四个物理按键组成，映射固定为 `W → ↑`、`A → ←`、`S → ↓`、`D → →`。界面中一律显示清晰的方向箭头图标，而不是字母。
- **丰富的入口键选择**：默认使用键盘 `F12` 呼出，可自定义为其他键盘按键，**也支持鼠标侧键（后退键 X1 / 前进键 X2）**——在设置里点“录制按键”后直接按一下鼠标侧键即可绑定。把入口设为鼠标侧键时，`WH_MOUSE_LL` 鼠标钩子会自动按需挂载，按侧键进入输入不会被浏览器当成“后退/前进”，改回键盘入口时鼠标钩子自动卸载。
- **托盘一键“暂停 / 恢复”（游戏免冲突）**：游玩《绝地潜兵 2》等把鼠标侧键绑定为游戏功能的游戏时，右键托盘图标点 **暂停** 即可在不退出程序的情况下完全卸载键盘与鼠标全局钩子并隐藏 HUD，侧键与所有按键直接交给游戏；暂停后菜单变为 **恢复**。暂停只对本次运行有效（不写入配置），下次启动自动恢复正常监听。
- **右侧纵向应用清单 HUD**：军事终端风格的深色半透明面板，始终展示已启用应用的**图标、名称和对应方向箭头序列**，无需死记快捷键。
  - 支持**常驻显示**与**呼出时显示**两种模式。
  - 实时输入进度高亮：已输入的方向变为琥珀色高亮，匹配候选行同步高亮，其他行轻微淡出。
  - 支持 `READY` / `LISTENING` / `CONFIRMED` / `INVALID` / `TIMEOUT` 等状态反馈与配色主题。
  - **绝不抢键盘焦点**（`WS_EX_NOACTIVATE`），支持多显示器选择、150%/高 DPI 缩放与越界自动回退。
- **强大的中文应用管理**：
  - 支持添加 `.exe`、`.lnk` 快捷方式，或从**开始菜单应用列表**搜索多选添加。
  - 自动解析显示名称、目标路径、启动参数、工作目录与快捷方式图标；图标多级缓存（内存 + PNG 磁盘缓存），支持自定义 PNG/ICO 图标。
  - 新应用自动分配**确定性、无前缀冲突**的 4 位序列（3–6 位可调）；手动编辑支持点击箭头按钮或键盘输入、自动分配、一键重分配，**绝不改动其他已有应用的指令**。
  - 严格冲突检测：禁止启用中的应用出现重复或互为前缀的序列，冲突时阻止保存并明确提示冲突应用名称。
  - 支持启用/禁用、拖拽排序、双击编辑、搜索列表；配置基于稳定 `Guid` 主键，重命名不丢序列，关闭重开不覆盖配置。
- **键盘主权与安全防护**：
  - 不按入口键时，`W / A / S / D` 完全正常输入，绝不拦截。
  - 仅输入模式拦截 `W / A / S / D`（及入口键、`Esc` 取消、`Backspace` 撤销）；其他按键在输入模式下也不会被乱吞。
  - 忽略软件注入的键盘/鼠标模拟事件（`LLKHF_INJECTED` / `LLMHF_INJECTED`），长按去重，按下/抬起配对跟踪避免卡键。
  - 单实例运行、配置损坏自动备份恢复、日志自动滚动清理。
- **完整中文界面，可选 English**：设置、对话框、托盘菜单与 HUD 文案集中本地化，支持实时切换 `简体中文` / `English`。

---

## 📸 运行截图

### 右侧常驻战备清单（READY 与 LISTENING）

| 常驻就绪 (READY) | 监听输入中 (LISTENING) |
|---|---|
| ![HUD READY](docs/screenshots/hud-ready.png) | ![HUD LISTENING](docs/screenshots/hud-listening.png) |

### 输入进度高亮与成功反馈

| 部分输入高亮 (`W`、`S`) | 匹配成功 (CONFIRMED) |
|---|---|
| ![HUD Partial](docs/screenshots/hud-partial-input.png) | ![HUD Success](docs/screenshots/hud-success.png) |

### 应用管理与编辑应用（含方向箭头编辑器）

| 应用管理设置页 | 编辑应用对话框 |
|---|---|
| ![Settings Apps](docs/screenshots/settings-app-manager.png) | ![Edit App](docs/screenshots/edit-application.png) |

### 鼠标侧键入口录制

![Mouse Side Button Activation](docs/screenshots/settings-mouse-side-button.png)

> 截图均来自真实运行中的 `ArrowDeck.exe`（Windows 11、150% DPI 下渲染），示例应用为 Windows 系统自带程序。

---

## 🚀 下载与安装

### 使用自包含发布包（推荐，无需安装 .NET）

1. 在 GitHub [**Releases 页面**](https://github.com/EvershotHead/ArrowDeck/releases)下载对应架构的压缩包（当前预发布版：[v0.1.0-alpha.1](https://github.com/EvershotHead/ArrowDeck/releases/tag/v0.1.0-alpha.1)）：
   - `ArrowDeck-win-x64-v*.zip`（大多数 64 位 Intel/AMD 电脑选择这个）
   - `ArrowDeck-win-arm64-v*.zip`（Windows ARM64 设备）
2. 解压出 `ArrowDeck` 文件夹到任意位置（例如 `D:\Apps\ArrowDeck`）。
3. 双击运行文件夹中的 **`ArrowDeck.exe`**。包内已内嵌 .NET 运行时与依赖（self-contained 单文件），无需另外安装运行库。
4. 文件夹中同时附带 `LICENSE`、`THIRD-PARTY-NOTICES.md` 和中文快速说明 `README.txt`。可以用同目录的 `SHA256SUMS.txt` 校验下载完整性。

> **杀毒软件提示**：ArrowDeck 需要注册系统全局键盘/鼠标钩子来监听入口键和方向键，未做代码签名的个人构建版本有可能被杀毒软件（例如 Avast 的 `IDP.Generic` 启发式规则）误判。这属于键盘监听类工具常见的误报。如果遇到拦截，请在你信任的杀毒软件中将 `ArrowDeck.exe` 恢复并加入信任/例外列表；切勿使用来路不明的修改版程序。

---

## 🎮 快速上手

1. **启动**：双击 `ArrowDeck.exe`，程序会常驻在系统右下角托盘（图标为 ArrowDeck），首次运行会自动弹出设置窗口。
   - **双击托盘图标**：打开设置。
   - **右键托盘图标**：打开设置、显示/隐藏指令面板、进入/退出指令输入、**暂停/恢复**、切换开机启动、打开配置/日志目录、关于、退出。
2. **添加应用**：在设置的 **“应用管理”** 标签页点击：
   - `添加 EXE`：选择程序主程序；
   - `添加快捷方式 (.lnk)`：选择桌面或开始菜单里的快捷方式；
   - `从开始菜单添加`：直接搜索已安装应用。
   程序会自动分配一条 4 位方向指令并在右侧 HUD 立即显示。双击任意行可修改。
3. **呼出与输入指令**：
   - 按一下入口键（默认 **`F12`**，或你绑定的**鼠标侧键**）进入输入状态（面板边框变为琥珀色，底部显示 `LISTENING`）。
   - 依次按下 `W` / `A` / `S` / `D`，HUD 上对应方向的箭头会高亮。
   - 序列匹配成功后应用立即启动，并自动退出输入状态。

### 入口键与序列按键映射

| 物理按键 | 内部方向 | HUD 显示 | 说明 |
|---|---|---|---|
| `W` | `Up` | 上箭头图标 | 仅在输入模式下作为方向 |
| `A` | `Left` | 左箭头图标 | 仅在输入模式下作为方向 |
| `S` | `Down` | 下箭头图标 | 仅在输入模式下作为方向 |
| `D` | `Right` | 右箭头图标 | 仅在输入模式下作为方向 |

### 输入状态控制键

| 操作 | 效果 |
|---|---|
| 按一下入口键（默认 `F12` / 鼠标侧键） | 进入指令输入模式 (`Listening`) |
| 输入中再按一次入口键 | 退出输入模式回到 `READY` |
| `Esc` | 取消本次输入并退出（清空当前序列） |
| `Backspace` | 撤销最后一个方向并更新候选行（空序列按 Backspace 不会退出） |
| 输入超时（默认 1200ms 未输入方向） | 清空当前序列、提示超时，**保持输入模式**继续等待 |
| 输入无效序列 | 短暂红框提示 `INVALID`、清空当前序列，**保持输入模式**可立即重新输入 |
| 其他按键（数字、其他字母、`Ctrl+W` 等） | 输入模式下不加入序列、不被拦截（直接放行给当前应用） |

> **为什么不能把 W/A/S/D 设成入口键？** 如果按 `W` 就呼出面板，你就没法正常打字了。因此 `W/A/S/D`、`Esc`、`Backspace`、空格以及 Ctrl/Alt/Shift/Win 修饰键被保留，不能用作入口键；鼠标左、中、右键因影响正常点击也不能作为入口键（**鼠标后退/前进侧键 `X1` / `X2` 完全支持**）。

### 玩游戏时临时暂停（避免侧键/呼出键冲突）

如果你的游戏内键位也用到了鼠标侧键（例如在 Helldivers 2 中用侧键执行游戏操作），不希望按侧键呼出 ArrowDeck：

1. **暂停**：右键右下角托盘图标 → 点击 **暂停**。程序**继续驻留托盘但不退出**，同时：
   - **彻底卸载** `WH_KEYBOARD_LL` 键盘钩子和 `WH_MOUSE_LL` 鼠标钩子（不仅仅是忽略按键），游戏内的侧键、F12、WASD 等所有输入 100% 直达游戏；
   - 自动结束当前输入状态、清空按键跟踪并**隐藏右侧指令面板**（即使在“常驻显示”模式下也隐藏）；
   - 托盘图标悬停提示变为 `ArrowDeck（已暂停）`，再次右键时菜单项显示琥珀色 **恢复**；暂停期间“打开设置 / 开机启动 / 打开配置与日志目录 / 关于 / 退出”仍然可用，设置页中的 Hook 状态也会如实显示“已暂停（钩子已卸载）”。
2. **恢复**：玩完后右键托盘图标 → 点击 **恢复**，键盘与鼠标钩子按当前设置自动重新挂载，面板按原显示模式恢复。
3. **作用范围**：暂停**只针对本次运行有效**，不会写入 `config.json`；下次重新启动 ArrowDeck 时总是默认处于正常监听状态。暂停期间在设置窗口中保存新入口键也不会提前挂载钩子，会在点击“恢复”后按新设置生效。

---

## 🛠 应用与指令管理细则

- **指令长度**：3–6 个方向；自动分配优先使用 4 位，空间不足时才考虑其他长度，全同方向（如 `↑↑↑↑`）排在分配优先级末尾。
- **冲突规则**：
  - 任意两个**启用中**应用的序列不能完全相同，也不能一个是另一个的前缀（例如 `↑ ↓ ←` 和 `↑ ↓ ← →` 冲突；`↑ ↓ ← →` 和 `↑ ↓ → ←` 不冲突）。
  - 因为严格保证无前缀冲突，输入到完整序列的**最后一位就会立即执行**，不需要额外等待或按确认键。
  - 保存为“禁用”状态时允许暂时重叠并给出警告；之后启用时仍会强制检查冲突。
- **排序与显示**：通过“上移/下移”按钮或直接**拖拽列表行**调整顺序，HUD 从上到下按该顺序显示。禁用或删除后 HUD 实时刷新，无需重启。

---

## ⚙️ 配置、日志与自定义素材

默认全部存放在当前用户目录（**与 Glyph 原版的数据完全隔离，互不影响**）：

| 文件/目录 | 路径 |
|---|---|
| 主配置文件 | `%APPDATA%\ArrowDeck\config.json` |
| 上次正常配置备份 | `%APPDATA%\ArrowDeck\config.json.bak` |
| 损坏/不兼容配置自动备份 | `%APPDATA%\ArrowDeck\config.corrupt-*.json` / `config.unsupported-*.json` |
| 日志 | `%APPDATA%\ArrowDeck\logs\arrowdeck_YYYY-MM-DD.log` |
| 图标缓存 | `%APPDATA%\ArrowDeck\icons\` |
| 可选本地自定义方向箭头 SVG | `%APPDATA%\ArrowDeck\arrows\` |

配置文件示例（`schemaVersion` 为 `1`）：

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

- `activationKey` 也可设为 `"MouseX1"`（鼠标后退侧键）或 `"MouseX2"`（鼠标前进侧键）。
- `hudMode` 支持 `"AlwaysVisible"`（常驻）和 `"OnInvoke"`（呼出时显示）。`hudAnchor` 支持 `LeftTop` / `LeftCenter` / `LeftBottom` / `RightTop` / `RightCenter` / `RightBottom`。
- **可选自定义方向 SVG（仅限本机使用）**：默认内置方向箭头为本项目原创几何矢量图形（MIT）。如果你自己合法取得了箭头 SVG 素材，可将 `Up.svg`、`Left.svg`、`Down.svg`、`Right.svg` 四个文件放入 `%APPDATA%\ArrowDeck\arrows\`，四个齐全时程序会自动在本机矢量渲染它们（仅留在本地，绝不上传或打包）。

---

## ⚠️ 已知限制

- **权限与全屏环境**：ArrowDeck 使用标准 Windows 全局钩子（`WH_KEYBOARD_LL` / `WH_MOUSE_LL`）。在普通桌面、无边框窗口游戏与办公软件中工作良好；在**独占全屏（Exclusive Fullscreen）游戏**、`UAC` 安全桌面（权限弹窗）中，普通权限的 HUD 可能被遮挡或收不到输入；若前台游戏以管理员权限运行，也建议按需运行 ArrowDeck（程序本身**不会**默认以管理员权限启动被添加的应用）。
- **不支持鼠标左/中/右键作为入口键**：避免影响正常鼠标点击操作。
- **本机自定义 SVG 颜色**：用户自带 SVG 内部填充色由 SVG 文件决定，当使用本地 SVG 时，键帽状态通过边框颜色与底色深浅表达，以保证对比度。

---

## 💻 从源码构建与测试

环境要求：Windows 10 22H2+ / Windows 11（x64 或 ARM64），安装 .NET SDK（项目目标框架为 `net8.0` / `net8.0-windows`，使用 .NET 8 或 9 SDK 均可构建）。

```powershell
# 克隆你的 Fork
git clone https://github.com/<你的用户名>/ArrowDeck.git
cd ArrowDeck

# 还原、构建与测试
dotnet restore Glyph.sln
dotnet build Glyph.sln -c Debug
dotnet test Glyph.sln -c Debug --no-build

# 运行开发版（或双击根目录 run.bat）
dotnet run --project src/Glyph.App/Glyph.App.csproj -c Debug
```

本地生成 self-contained 单文件发布包：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version "0.1.0-alpha.1" -Runtime win-x64
# 可选 ARM64：
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\publish.ps1 -Version "0.1.0-alpha.1" -Runtime win-arm64
```

产物生成在 `artifacts/` 下。GitHub Actions 工作流也已配置：
- `.github/workflows/ci-dotnet.yml`：每次 push / PR 到 `master` 或 `main` 时自动构建并运行全部测试；
- `.github/workflows/release.yml`：推送 `v*` 标签（如 `v0.1.0-alpha.1`）时自动构建、测试、打包 win-x64 与 win-arm64 自包含 zip（含许可与说明文件），并创建 GitHub Release 和 `SHA256SUMS.txt`。

技术架构与接手开发说明：

- **核心层（`src/Glyph.Core`）**：`Direction` / `DirectionKeyMap`（唯一映射源）、`SequenceValidator` / `SequenceGenerator` / `SequenceMatcher`、`DirectionInputController`（纯内存输入状态机）、`ApplicationRepository`（JSON 原子持久化）。
- **Win32 层（`src/Glyph.Win32`）**：`KeyboardHook`（`WH_KEYBOARD_LL`）、`MouseHook`（`WH_MOUSE_LL`，按需挂载）、`MonitorHelper`（多显示器工作区枚举）。
- **应用层（`src/Glyph.App`）**：`ArrowDeckHost`（组合输入适配器与状态机、管理鼠标钩子生命周期）、`StratagemHudWindow`（无焦点 HUD）、`SettingsWindow` 与 `ApplicationEditDialog`（应用管理与箭头编辑器）、`ApplicationLauncher`、`ShellIconProvider`、`ShellLinkReader`、`Localizer`（内嵌 JSON 中英文资源）。
- 更详细的开发指南、诊断测试桥用法、源码映射和交接说明见：
  - [docs/DEVELOPMENT.md](docs/DEVELOPMENT.md)（开发调试指南）
  - [docs/AGENT-HANDOVER.md](docs/AGENT-HANDOVER.md)（面向后续 Agent 的详细交接文档）
  - [docs/UPSTREAM-MAP.md](docs/UPSTREAM-MAP.md)（上游模块映射）
  - [docs/ASSET-SOURCES.md](docs/ASSET-SOURCES.md)（素材许可核查明细）
  - [docs/TEST-REPORT.md](docs/TEST-REPORT.md)（测试报告）

---

## 🙏 致谢与许可证

- **代码许可证**：本项目遵循 **MIT License**（见根目录 [LICENSE](LICENSE)）。
- **上游项目**：ArrowDeck 基于 [Glyph](https://github.com/HasNate618/Glyph)（作者 **Nathan Espejo**，MIT License，`Copyright (c) 2026 Nathan Espejo`）二次开发。感谢原作者在 Windows 全局键盘钩子、托盘驻留、开机启动、日志与发布流程方面的开源基础。
  - 如果你也想基于 Glyph 开发自己的 Fork，欢迎保留其 MIT 声明。
- **第三方运行库许可**（完整条款见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)）：
  - [WPF UI (`WPF-UI` 4.2.0)](https://github.com/lepoco/wpfui) — MIT License（设置窗口控件库）；
  - [SharpVectors (`SharpVectors.Wpf` 1.8.5)](https://github.com/ElinamLLC/SharpVectors) — BSD-3-Clause License（仅用于用户本地自定义 SVG 箭头渲染）；
  - 测试框架：`xunit`（Apache-2.0，仅测试使用不随包分发）。
- **箭头与应用图标**：内置四方向箭头与 `ArrowDeck.ico` 均为本项目原创几何图形（MIT）。Helldivers Wiki 上的方向箭头 SVG 因受 Arrowhead 版权（IN COPYRIGHT / EULA）及上传者“仅限该 Wiki 使用”条款限制，**未包含在本仓库或发布包中**。
- `HELLDIVERS` 及相关名称归其各自权利人所有，此处仅作交互风格描述之用。
