# 第三方与自有素材来源及许可核查记录（ASSET-SOURCES）

> 本文件按指南第 7 节要求，对每一个非纯代码素材逐项记录来源与许可结论。
> **核心原则**：Glyph 的 MIT License（`Copyright (c) 2026 Nathan Espejo`）只覆盖 Glyph 开源代码，**不覆盖**《HELLDIVERS 2》游戏素材、商标或 Wiki 用户描摹图标。

## 0. 总体结论速览

| 素材 | 状态 | 是否进入公开 Git 仓库 | 是否进入 Release 发布包 |
|---|---|---|---|
| Glyph 上游代码 | MIT（已核实，根目录 `LICENSE`） | 是 | 是（附 `LICENSE`） |
| ArrowDeck 自绘原创方向箭头（默认内置） | 本项目原创几何矢量图形，MIT | 是 | 是（附 MIT 许可） |
| Helldivers Wiki 4 个方向箭头 SVG（`Stratagem Arrow *.svg`） | **IN COPYRIGHT + Arrowhead EULA + 上传者“仅限本 Wiki 使用”限制 → DO NOT REDISTRIBUTE** | **否** | **否** |
| 用户自行放置到 `%APPDATA%\ArrowDeck\arrows\` 或 `assets/local-only/` 的本地素材 | 用户自行负责许可；程序仅在本机运行时加载 | **否**（`.gitignore` 已忽略） | **否** |
| ArrowDeck 应用图标（`assets/app/`） | 本项目原创几何图形，MIT | 是 | 是 |

---

## 1. Helldivers Wiki 方向箭头 SVG（仅核验记录，未打包）

以下 4 个文件**逐个**通过 MediaWiki API（`prop=imageinfo` 与 `prop=revisions&rvprop=content|user|timestamp`）以及渲染后的 HTML 文件详情页核实。

### 1.1 共同核查结果

- 四个文件详情页 wikitext **完全相同**（仅文件名对应标题不同）：
  - `origin = game2`（来源标注为 Helldivers 2 游戏资产）
  - 描述原文：`Hand traced from game asset by [[User:Dogo314]]. {{FileAuthor|user=Dogo314}}`
  - 描述内附加说明原文：
    > Use of these icons is permitted exclusively for free and publicly accessible content. Any use in non-free, proprietary, or access-restricted materials is strictly forbidden.
    > If you wish to utilize this file on a different site, we request that you attribute the retrieval to the uploader and to the [[Helldivers Wiki.gg]].
  - 许可模板：`{{License/Arrowhead}}`
- `{{FileAuthor}}` 模板（已通过 API 拉取 `Template:FileAuthor` 源码核实）渲染文本原文：
  > The creator of this image, User:Dogo314, has provided this image with the condition that it only be used for this wiki. Please ask permission from this user before uploading it elsewhere.
- `{{License/Arrowhead}}` 模板（已通过 API 拉取源码与渲染页面核实）渲染结果：
  - 图标徽标：**IN COPYRIGHT**（链接 `https://rightsstatements.org/page/InC/1.0/`），**不是 CC BY-NC-SA 4.0**。
  - 文本原文：`Arrowhead Game Studios and its licensors; licensed under the HELLDIVERS™ EULA. All trademarks and registered trademarks are their property.`（EULA 链接 `https://store.steampowered.com/eula/553850_eula_0`）。
- 注意区分：Wiki 页脚写“Page content is under CC BY-NC-SA 4.0 License **unless otherwise noted**”，而这些文件页已通过 `{{License/Arrowhead}}` 与 `{{FileAuthor}}` **明确另行声明（otherwise noted）**，因此页脚的默认 CC 许可**不适用**于这 4 个 SVG 图像文件。
- 核查日期（Date checked）：`2026-12-23`。

### 1.2 逐文件记录

#### 文件 1
```text
Asset name: Stratagem Arrow Up.svg
Local path: 未保存到仓库（许可核验时临时下载至 %TEMP% 仅核对矢量内容与 size=442B 后不留入仓库）
Source URL: https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Up.svg
Original file URL: https://helldivers.wiki.gg/images/Stratagem_Arrow_Up.svg?a4dca2
Author/uploader: User:Dogo314（手工描摹自游戏资产）；原始权利方标注为 Arrowhead Game Studios and its licensors
License: IN COPYRIGHT (https://rightsstatements.org/page/InC/1.0/) + HELLDIVERS™ EULA + 上传者 FileAuthor “仅限本 Wiki 使用，转载须先征得作者许可” + 仅限免费公开内容使用条件
License URL: https://store.steampowered.com/eula/553850_eula_0 ; https://rightsstatements.org/page/InC/1.0/
Attribution required: 是（即使满足条件也要求署名 Dogo314 与 Helldivers Wiki.gg）
Redistribution allowed: 否（未获上传者转载许可，且底层版权标记为 IN COPYRIGHT）
Commercial use allowed: 否 / 未授权（明确禁止 non-free / proprietary 用途）
Modification allowed: 未授权转载与再许可；不得将其混入 MIT 许可
Date checked: 2026-12-23
Notes: Status = DO NOT REDISTRIBUTE。512×512 SVG。原始绘制路径为简单几何箭头（含 translate/scale transform）。本项目仓库与发布包均不包含该文件。
```

#### 文件 2
```text
Asset name: Stratagem Arrow Down.svg
Local path: 未保存到仓库
Source URL: https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Down.svg
Original file URL: https://helldivers.wiki.gg/images/Stratagem_Arrow_Down.svg?52db2a
Author/uploader: User:Dogo314；原始权利方 Arrowhead Game Studios and its licensors
License: IN COPYRIGHT + HELLDIVERS™ EULA + FileAuthor 仅限本 Wiki 使用限制 + 仅限免费公开内容使用条件（与文件 1 同一 wikitext 模板组合）
License URL: https://store.steampowered.com/eula/553850_eula_0 ; https://rightsstatements.org/page/InC/1.0/
Attribution required: 是
Redistribution allowed: 否
Commercial use allowed: 否 / 未授权
Modification allowed: 未授权再分发
Date checked: 2026-12-23
Notes: Status = DO NOT REDISTRIBUTE。512×512 SVG。不进入仓库和发布包。
```

#### 文件 3
```text
Asset name: Stratagem Arrow Left.svg
Local path: 未保存到仓库
Source URL: https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Left.svg
Original file URL: https://helldivers.wiki.gg/images/Stratagem_Arrow_Left.svg?de4f99
Author/uploader: User:Dogo314；原始权利方 Arrowhead Game Studios and its licensors
License: IN COPYRIGHT + HELLDIVERS™ EULA + FileAuthor 仅限本 Wiki 使用限制 + 仅限免费公开内容使用条件
License URL: https://store.steampowered.com/eula/553850_eula_0 ; https://rightsstatements.org/page/InC/1.0/
Attribution required: 是
Redistribution allowed: 否
Commercial use allowed: 否 / 未授权
Modification allowed: 未授权再分发
Date checked: 2026-12-23
Notes: Status = DO NOT REDISTRIBUTE。512×512 SVG。不进入仓库和发布包。
```

#### 文件 4
```text
Asset name: Stratagem Arrow Right.svg
Local path: 未保存到仓库
Source URL: https://helldivers.wiki.gg/wiki/File:Stratagem_Arrow_Right.svg
Original file URL: https://helldivers.wiki.gg/images/Stratagem_Arrow_Right.svg?46975a
Author/uploader: User:Dogo314；原始权利方 Arrowhead Game Studios and its licensors
License: IN COPYRIGHT + HELLDIVERS™ EULA + FileAuthor 仅限本 Wiki 使用限制 + 仅限免费公开内容使用条件
License URL: https://store.steampowered.com/eula/553850_eula_0 ; https://rightsstatements.org/page/InC/1.0/
Attribution required: 是
Redistribution allowed: 否
Commercial use allowed: 否 / 未授权
Modification allowed: 未授权再分发
Date checked: 2026-12-23
Notes: Status = DO NOT REDISTRIBUTE。512×512 SVG。不进入仓库和发布包。
```

### 1.3 程序如何兼顾“本机原版观感”与“公开再分发合规”

1. **默认内置**：程序内置 ArrowDeck 原创设计的四方向几何箭头（位于 `ArrowDeckDirectionGlyphs` 矢量资源），采用深色方形键帽 + 锐利箭头的军事终端视觉风格，默认白色箭头，输入进度高亮琥珀黄、成功绿、错误红。方向映射固定 `W→↑ / A→← / S→↓ / D→→`，绝不显示 W/A/S/D 字母，也不使用普通 Unicode 文本箭头。
2. **用户本地覆盖（可选）**：若用户自己在本机合法取得方向 SVG 文件，按如下文件名放到用户数据目录即可自动加载（程序通过上游已有的 `SharpVectors.Wpf` 直接渲染矢量 SVG，不转成模糊 PNG）：
   - `%APPDATA%\ArrowDeck\arrows\Up.svg`
   - `%APPDATA%\ArrowDeck\arrows\Left.svg`
   - `%APPDATA%\ArrowDeck\arrows\Down.svg`
   - `%APPDATA%\ArrowDeck\arrows\Right.svg`
   - 开发环境下也可放在 `<仓库>/assets/local-only/arrows/`（该目录已在 `.gitignore` 中忽略，发布脚本亦明确排除）。
   - 若 4 个文件齐全则全部使用本地 SVG；不齐或加载失败时回退内置原创箭头，并在日志中提示。加载本地 SVG 时建议将键帽配色与素材箭头颜色保持对比（程序对本地 SVG 使用自适应底色）。

---

## 2. 自有素材与上游图标说明

```text
Asset name: ArrowDeck 内置四方向箭头矢量几何（Up / Left / Down / Right）
Local path: src/Glyph.App/UI/Hud/DirectionGlyphs.xaml（原创 PathGeometry）
Source URL: 本项目原创（非描摹、非复制上述任何 SVG 路径坐标）
Author/uploader: ArrowDeck contributors
License: MIT License（随本仓库代码许可）
License URL: 本仓库 LICENSE
Attribution required: 按 MIT 保留版权与许可声明
Redistribution allowed: 是
Commercial use allowed: 是
Modification allowed: 是
Date checked: 2026-12-23
Notes: 使用 100×100 视图坐标系手工设计的对称几何块箭头（箭头头部与箭杆比例自行设定），与 Dogo314 的 transform 坐标路径不同源。
```

```text
Asset name: ArrowDeck 应用图标（ICO，多尺寸）
Local path: assets/app/ArrowDeck.ico
Source URL: 本项目原创（由 scripts/New-AppIcon.ps1 使用几何绘制生成，不含游戏 Logo）
Author/uploader: ArrowDeck contributors
License: MIT License
License URL: 本仓库 LICENSE
Attribution required: 按 MIT
Redistribution allowed: 是
Commercial use allowed: 是
Modification allowed: 是
Date checked: 2026-12-23
Notes: 深色方形战术底 + 四向方位刻度与中心箭头标识，不使用 Helldivers 官方 Logo、骷髅/翅膀徽标或游戏字体。
```

```text
Asset name: Glyph 上游 Logo 图标（LogoBlack.ico / LogoWhite.ico / LogoText*.svg）
Local path: assets/LogoBlack.ico 等（上游原文件）
Source URL: https://github.com/HasNate618/Glyph
Author/uploader: Nathan Espejo（HasNate618）
License: MIT License
License URL: https://github.com/HasNate618/Glyph/blob/master/LICENSE
Attribution required: 保留 LICENSE 中 `Copyright (c) 2026 Nathan Espejo`
Redistribution allowed: 是（按 MIT）
Commercial use allowed: 是（按 MIT）
Modification allowed: 是（按 MIT）
Date checked: 2026-12-23
Notes: 仅作为上游仓库原始文件保留；ArrowDeck 的应用 exe 图标、托盘图标和设置标题栏改用自有 ArrowDeck 图标，避免与上游 Glyph 品牌混淆。
```

## 3. 字体与面板纹理

- **字体**：不打包任何第三方字体文件；使用 Windows 系统自带字体回退链（`Segoe UI Variable, Microsoft YaHei UI, Segoe UI, sans-serif`），无字体再分发问题。
- **HUD 面板纹理**：不使用游戏解包纹理、截图贴图或来历不明“素材包”。全部面板、细边框、分隔线、角标装饰与状态灯由 WPF 矢量矩形/线条原创绘制。
