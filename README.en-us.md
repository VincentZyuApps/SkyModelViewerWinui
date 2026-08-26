> **[【📖 English README doc】](README.en-us.md)**
> **[【📖 简体中文 README 文档】](README.md)**

# 🔭 Sky Model Viewer

Sky Model Viewer indexes and previews model resources from a local installation of *Sky: Children of the Light*. This repository offers two ways to use it: a Three.js WebUI for local development and diagnostics, and a WinUI 3 desktop app distributed through GitHub Releases.

## 🌐 WebUI: clone and run locally

The WebUI is supported only when run from a local clone through the Vite development server. This project does not provide GitHub Pages, a hosted demo, or a web bundle containing game models or textures.

Requirements:

- Node.js and npm.
- A Chromium-based browser with the File System Access API, such as Microsoft Edge or Google Chrome.
- Your own legally installed Steam copy of *Sky: Children of the Light*.

```powershell
git clone https://github.com/VincentZyuApps/SkyModelViewerWinui.git
cd SkyModelViewerWinui/SkyModel.Webui
npm install
npm run dev
```

Open `http://127.0.0.1:62019/` as printed by the terminal, then select the Sky installation directory containing both `Sky.exe` and `data/assets`. You can index, filter, select, and render models from there. The browser remembers the directory handle locally, although it may ask for permission again after a refresh or browser restart.

The WebUI provides white, color, wireframe, three-column horizontal, and three-row vertical views, plus orientation arrows, theme switching, and Blender-style viewport controls. Color mode resolves local material definitions and decodes supported KTX/BC4/BC7 textures in the browser.

![WebUI Three.js/WebGL three-view model preview](docs/images/preview/preview.webui.threejs.webgl.png)

Debug logging is disabled by default. Enable it through the same development command when diagnosing a problem:

```powershell
npm run dev -- --debug-console-log --debug-file-log --console-log-level=debug --file-log-level=trace
```

File logs rotate at 10 MiB and retain only the newest five files. Configure their location with `--log-dir`, `SKYMODEL_LOG_DIR`, or the local `temp/private/path.md` file.

## 🪟 WinUI app: download from Releases

1. Open [GitHub Releases](https://github.com/VincentZyuApps/SkyModelViewerWinui/releases).
2. Download the latest `SkyModelViewer-<version>-win-x64.zip`; optionally verify it with the matching `.sha256` file.
3. Extract the complete archive to a local software directory and run `SkyModel.Viewer.exe`.
4. Select `Sky.exe` with the **Find Sky.exe** button, then choose **Index assets**.

The WinUI app stores the Sky path and the System, Light, or Dark theme preference in `settings.yaml` beside the executable. It creates the file automatically on first run when it is missing.

![WinUI Vortice/D3D11 three-view model preview](docs/images/preview/preview.winui.vortice.d3d11.png)

## ⚖️ Scope and legal notice

This project is a local viewer, not an asset exporter, editor, or redistribution tool. Neither the repository nor its Releases contain game binaries, models, textures, audio, levels, or other game assets. Both interfaces only read files already present on the user's machine.

This project is independent and is not affiliated with, endorsed by, sponsored by, or approved by thatgamecompany. *Sky: Children of the Light*, related names, trademarks, software, and assets belong to their respective owners. Use this project only with files you are legally permitted to access. This notice is not legal advice.

## ⚙️ Build automation

A commit containing `[build-action]` or `[build action]` triggers GitHub Actions and uploads a Windows artifact retained for 7 days. On `main`, `[build-release]` or `[build release]` also creates the matching `v<version>` tag and GitHub Release from the same build and marks it as Latest. Versions with a SemVer prerelease identifier are still published as regular GitHub Releases, not GitHub Pre-releases. Release takes precedence when both trigger types are present.

WinUI and WebUI share one product version. Update it with `uv run python scripts/version/bump.py <SemVer>`, then run `uv run python scripts/version/bump.py --check` before committing to verify all three version fields remain synchronized.
