# 打包目录说明

- `release/README.txt`：随 ArrowDeck 发布 zip 一起打包进 `ArrowDeck/README.txt` 的简体中文快速使用与许可说明。
- `scoop/` 与 `winget/`：从上游 Glyph 继承的历史包管理器清单，指向 `HasNate618.Glyph` 与上游 Release 地址。**ArrowDeck 不使用这些旧清单发布包**，避免污染上游包 ID 或误指上游下载地址。若将来 ArrowDeck 建立自己的 Winget/Scoop 包，请新建独立的 `ArrowDeck` 包 ID 清单。
- 本地一键打包请使用根目录下的脚本：`scripts/publish.ps1`；GitHub Actions 自动发布流程见 `.github/workflows/release.yml`（推送 `v*` tag 触发）。
