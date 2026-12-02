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
              ├─ publish once; package portable ZIP and Setup.exe
              └─ upload artifact
```

## 📦 Local packaging

On Windows x64, install the .NET 10 SDK, Python, and Inno Setup 6.7.4. Run from the repository root and replace the compiler and output paths as needed:

```powershell
uv run python scripts/fonts/fetch_fonts.py
./scripts/package/package-winui.ps1 -OutputDirectory 'D:\temp\codex\SkyModelViewerWinui\package' -InnoCompiler 'C:\path\to\ISCC.exe' -Python (uv python find)
```

The script produces `SkyModelViewer-<version>-win-x64.zip`, `SkyModelViewer-<version>-win-x64-setup.exe`, and their `.sha256` files from one self-contained WinUI publish. CI pins and verifies the compiler, runs the same script, and retains both packages and their checksums in the Actions artifact for seven days. The release job verifies the checksums before attaching the ZIP and EXE to the release.

## 📌 Version

- WinUI and WebUI share one product version; `Directory.Build.props` is the single source of truth.
- Update it with `uv run python scripts/version/bump.py <SemVer>`.
- Verify before releasing with `uv run python scripts/version/bump.py --check`.
- A prerelease suffix such as `-beta.1` or `-rc.1` creates a GitHub pre-release by default. To keep the version suffix but publish the release as Latest, add `[release-latest]` alongside `[build-release]`.

## 📝 Release notes

Before releasing, optionally add a `## [version] - YYYY-MM-DD` section to the root `CHANGELOG.md` with user-facing highlights. CI uses the matching section or falls back to a grouped summary from commit subjects. Every release also links to the comparison against the previous published product version in its Git history and includes the full commit subjects and bodies in a collapsible section. Resource releases such as `fonts-v1` are excluded from product version comparisons.
