# 构建与发布工作流

> **[📖 English](ci.en-us.md)**

## 📋 概述

CI 由 **commit 信息中的方括号触发词** 驱动，分为 WebUI 的 GitHub Pages 部署与 WinUI 的构建/发布两条流水线。

## 🌐 WebUI · GitHub Pages 部署

| 触发方式 | 条件 | 行为 |
|---------|------|------|
| 推送到 `main` | 改动涉及 `SkyModel.Webui/**` 或 `webui-page.yml`，且 commit 含 `[pub-page]` | `npm ci` → `npm test` → `npm run build` → 部署到 GitHub Pages |
| 手动 `workflow_dispatch` | 输入参数含 `[pub-page]` | 同上 |

> **触发格式**：只有包含完整方括号触发词 `[pub-page]` 的 commit 才会部署 Pages；即使改动了 `SkyModel.Webui/**`，没有该触发词也不会更新线上页面。

## 🪟 WinUI · 构建与发布

| Commit 触发词 | 构建 | 测试 | 上传 Artifact | 创建 GitHub Release |
|--------------|:---:|:---:|:---:|:---:|
| `[build-action]`（`[build action]`） | ✅ | ✅ | ✅ | ❌ |
| `[build-release]`（`[build release]`） | ✅ | ✅ | ✅ | ✅（仅 `main`） |

> **触发格式**：只有完整的方括号触发词才生效，如 `[build-release]`。裸关键词、大小写不一致（如 `[BUILD-RELEASE]`）或相近标签均不触发。
>
> **优先级**：`[build-release]` 高于 `[build-action]`，两者同时出现时按 Release 处理。

## 🚀 用法示例

```bash
# 仅构建 + 测试，并上传构建产物（不发 Release）
git commit -m "feat: 在此填写本次改动说明 [build-action]"

# 构建 + 测试 + 创建 GitHub Release（仅 main 分支）
git commit -m "release: v<版本号> [build-release]"

# 部署 WebUI 到 GitHub Pages
git commit -m "feat(webui): 在此填写本次改动说明 [pub-page]"

# 常规提交（不触发构建/发布/Pages）
git commit -m "docs: 在此填写本次改动说明"
```

## 📦 本地打包

在 Windows x64 上准备 .NET 10 SDK、Python 和 Inno Setup 6.7.4。在仓库根目录运行（按本机环境替换编译器和输出路径）：

```powershell
uv run python scripts/fonts/fetch_fonts.py
./scripts/package/package-winui.ps1 -OutputDirectory 'D:\temp\codex\SkyModelViewerWinui\package' -InnoCompiler 'C:\path\to\ISCC.exe' -Python (uv python find)
```

脚本从同一次 WinUI 自包含发布生成 `SkyModelViewer-<版本>-win-x64.zip`、`SkyModelViewer-<版本>-win-x64-setup.exe` 和两个 `.sha256` 文件。CI 固定并校验编译器，使用同一打包脚本；两个包及摘要保留在 Actions Artifact 中 7 天，Release 验证摘要后附上 ZIP 和 EXE。

## 📌 版本号

- WinUI 与 WebUI 共用同一产品版本，以根目录 `Directory.Build.props` 为主版本源。
- 修改版本统一运行 `uv run python scripts/version/bump.py <SemVer>`。
- 发布前运行 `uv run python scripts/version/bump.py --check` 校验三处版本一致。
- 带预发布后缀（如 `-beta.1`、`-rc.1`）默认创建 GitHub Pre-release，不替换 Latest。若要保留版本后缀但直接发布为 Latest，在 `[build-release]` 旁加上 `[release-latest]`。

## 📝 Release 说明

发布前可在根目录 `CHANGELOG.md` 添加 `## [版本号] - YYYY-MM-DD`，用几条面向用户的要点概述改动。CI 优先使用这个版本区块；没有匹配区块时按提交类型生成摘要。不论是否手写摘要，Release 都会附上从前一个已发布、且在当前历史中的产品版本开始的比较链接，以及可展开的完整 Git 提交标题和正文。`fonts-v1` 等资源发布不参与版本比较。
