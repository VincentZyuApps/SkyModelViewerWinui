# 构建与发布工作流

> **[📖 English](ci.en-us.md)**

## 📋 概述

CI 由 **commit 信息中的方括号触发词** 驱动，分为 WebUI 的 GitHub Pages 部署与 WinUI 的构建/发布两条流水线。

## 🌐 WebUI · GitHub Pages 部署

| 触发方式 | 条件 | 行为 |
|---------|------|------|
| 推送到 `main` | 改动涉及 `SkyModel.Webui/**` 或 `pages.yml` | `npm ci` → `npm test` → `npm run build` → 部署到 GitHub Pages |
| 手动 `workflow_dispatch` | 无 | 同上 |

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
git commit -m "feat: 新增功能 [build-action]"

# 构建 + 测试 + 创建 GitHub Release（仅 main 分支）
git commit -m "release: v0.3.1-beta.2 [build-release]"

# 常规提交（不触发构建/发布）
git commit -m "docs: 更新 README"
```

## 📌 版本号

- WinUI 与 WebUI 共用同一产品版本，以根目录 `Directory.Build.props` 为主版本源。
- 修改版本统一运行 `uv run python scripts/version/bump.py <SemVer>`。
- 发布前运行 `uv run python scripts/version/bump.py --check` 校验三处版本一致。
- Artifact 命名形如 `SkyModelViewer-<版本>-win-x64.zip`，保留 7 天。
