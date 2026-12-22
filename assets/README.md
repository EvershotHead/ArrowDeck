# ArrowDeck 素材目录说明

本目录只包含**许可清晰、可以公开提交与再分发**的素材，以及明确隔离的本机私有素材目录。

## 可提交目录

- `assets/app/`：ArrowDeck 原创应用图标（`ArrowDeck.ico` 由 `scripts/New-AppIcon.ps1` 纯几何代码生成，MIT 许可）。
- 根目录下的 `LogoBlack.ico`、`LogoWhite.ico`、`LogoText*.svg`：Glyph 上游仓库自带的 Logo 文件，遵循上游 MIT 许可证（Copyright (c) 2026 Nathan Espejo）。ArrowDeck 运行时的 exe 图标、托盘图标与窗口图标均使用 `assets/app/ArrowDeck.ico`，不使用上游 Logo 作为产品图标。
- 默认四方向箭头不放在本目录：它们是原创 `StreamGeometry` 矢量路径，定义在 `src/Glyph.App/UI/Common/DirectionGlyphs.cs` 中并直接内嵌于程序集（避免位图缩放模糊）。

## 禁止提交目录：`assets/local-only/`

- `assets/local-only/` 已在根目录 `.gitignore` 中忽略，**绝不提交到 Git，也绝不包含在 Release 发布包中**。
- 你可以在开发时把自己本机合法取得、仅供个人测试的素材放在这里。例如把 Helldivers Wiki 的四个 SVG 放入 `assets/local-only/arrows/`（文件名 `Up.svg`、`Left.svg`、`Down.svg`、`Right.svg`）供本机运行调试使用——开发模式下程序也会检测该目录作为本机覆盖来源之一（优先级低于 `%APPDATA%\ArrowDeck\arrows\`）。
- 关于 Helldivers Wiki 箭头 SVG 的具体许可核查（IN COPYRIGHT + 上传者仅限 Wiki 使用限制），见 `docs/ASSET-SOURCES.md`。
