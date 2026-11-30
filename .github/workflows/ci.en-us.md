# Build & Release Workflow

> **[📖 简体中文](ci.md)**

## 📋 Overview

CI is driven entirely by **bracketed commit tags**. Push to the repository and GitHub Actions will build, test, or release based on the tag.

## 🔑 Keywords

| Keyword in commit message | Build WinUI | Build WebUI | Tests | Upload artifact | Create GitHub Release | Deploy GitHub Pages |
|--------------------------|:---:|:---:|:---:|:---:|:---:|:---:|
| `[build-action]` (`[build action]`) | ✅ | ✅ | ✅ | ✅ | ❌ | ❌ |
| `[build-release]` (`[build release]`) | ✅ | ✅ | ✅ | ✅ | ✅ (`main` only) | ❌ |

> **Trigger format:** Only complete bracketed tags such as `[build-release]` trigger CI. Bare keywords, wrong casing (e.g. `[BUILD-RELEASE]`), and lookalike tags do not trigger it.
>
> **Precedence:** `[build-release]` wins over `[build-action]`; when both are present, release is used.

## 🚀 Usage Examples

```bash
# Build + test only, upload artifact (no release)
git commit -m "feat: new feature [build-action]"

# Build + test + create GitHub Release (main branch only)
git commit -m "release: v0.3.1-beta.2 [build-release]"

# Regular commit (no build, no release)
git commit -m "docs: update README"
```

## 📦 Pipeline Stages

```
prepare ──→ build ──→ release (only [build-release])
              │
              ├─ restore / build / test (.NET solution)
              ├─ npm ci / test / build (WebUI)
              ├─ publish (WinUI self-contained)
              └─ upload artifact
```

## 🌐 GitHub Pages

`webui.yml` triggers automatically on **push to `main`** when the changes touch `SkyModel.Webui/**`, building the static site and deploying it to GitHub Pages. It can also be triggered manually via `workflow_dispatch`.

## 📌 Version

- WinUI and WebUI share one product version; `Directory.Build.props` is the single source of truth.
- Update it with `uv run python scripts/version/bump.py <SemVer>`.
- Verify before releasing with `uv run python scripts/version/bump.py --check`.
- Artifacts are named like `SkyModelViewer-<version>-win-x64.zip` and are kept for 7 days.
