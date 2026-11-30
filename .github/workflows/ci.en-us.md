# Build & Release Workflow

> **[📖 简体中文](ci.md)**

## 📋 Overview

CI is driven by **bracketed commit tags** and split into two pipelines: GitHub Pages deployment for the WebUI, and build/release for WinUI.

## 🌐 WebUI · GitHub Pages deployment

| Trigger | Condition | Action |
|---------|-----------|--------|
| Push to `main` | Changes touch `SkyModel.Webui/**` or `webui-page.yml`, **and** the commit contains `[pub-page]` | `npm ci` → `npm test` → `npm run build` → deploy to GitHub Pages |
| Manual `workflow_dispatch` | The input contains `[pub-page]` | Same as above |

> **Trigger format:** Pages are deployed only when the commit contains the complete bracketed tag `[pub-page]`. Changing `SkyModel.Webui/**` without the tag will not update the live site.

## 🪟 WinUI · Build & release

| Commit tag | Build | Tests | Upload artifact | Create GitHub Release |
|-----------|:---:|:---:|:---:|:---:|
| `[build-action]` (`[build action]`) | ✅ | ✅ | ✅ | ❌ |
| `[build-release]` (`[build release]`) | ✅ | ✅ | ✅ | ✅ (`main` only) |

> **Trigger format:** Only complete bracketed tags such as `[build-release]` trigger CI. Bare keywords, wrong casing (e.g. `[BUILD-RELEASE]`), and lookalike tags do not trigger it.
>
> **Precedence:** `[build-release]` wins over `[build-action]`; when both are present, release is used.

## 🚀 Usage Examples

```bash
# Build + test only, upload artifact (no release)
git commit -m "feat: describe this change [build-action]"

# Build + test + create GitHub Release (main branch only)
git commit -m "release: v<version> [build-release]"

# Deploy WebUI to GitHub Pages
git commit -m "feat(webui): describe this change [pub-page]"

# Regular commit (no build, no release, no page deploy)
git commit -m "docs: describe this change"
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

## 📌 Version

- WinUI and WebUI share one product version; `Directory.Build.props` is the single source of truth.
- Update it with `uv run python scripts/version/bump.py <SemVer>`.
- Verify before releasing with `uv run python scripts/version/bump.py --check`.
- Artifacts are named like `SkyModelViewer-<version>-win-x64.zip` and are kept for 7 days.
