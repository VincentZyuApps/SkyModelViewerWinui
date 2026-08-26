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

![WebUI Three.js/WebGL rainbow cape three-view model preview](docs/images/preview/preview.rainbow-cape.webui.threejs.webgl.png)

![WebUI Three.js/WebGL sunflower pot three-view model preview](docs/images/preview/preview.sunflower-pot.webui.threejs.webgl.png)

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

![WinUI Vortice/D3D11 rainbow cape three-view model preview](docs/images/preview/preview.rainbow-cape.winui.vortice.d3d11.png)

![WinUI Vortice/D3D11 sunflower pot three-view model preview](docs/images/preview/preview.sunflower-pot.winui.vortice.d3d11.png)

## 🧰 Technology stack and dependencies

Platform capabilities and direct dependencies are listed separately. Only explicitly declared npm and NuGet packages are included; transitive dependencies are omitted.

### 🌐 WebUI

#### 🧱 Platform and graphics stack

| Badge | Technology | Version or compatibility | Purpose |
| --- | --- | --- | --- |
| ![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white) | TypeScript | `~6.0.2` | WebUI language, type checking, and compilation |
| ![Three.js](https://img.shields.io/badge/Three.js-r185-000000?logo=threedotjs&logoColor=white) | Three.js | `^0.185.1` | Scenes, materials, cameras, and viewport controls |
| ![WebGL](https://img.shields.io/badge/WebGL-2.0-990000?logo=webgl&logoColor=white) | WebGL | 2.0 | Browser GPU rendering |
| ![File System Access API](https://img.shields.io/badge/File%20System-Access%20API-4285F4?logo=googlechrome&logoColor=white) | File System Access API | Chromium | Read the user-authorized local Sky installation |

#### 📦 npm runtime dependencies

| Badge | Package | Version | Purpose |
| --- | --- | --- | --- |
| ![three](https://img.shields.io/badge/three-r185-000000?logo=threedotjs&logoColor=white) | `three` | `^0.185.1` | Three.js 3D rendering |
| ![LXGW WenKai](https://img.shields.io/badge/LXGW%20WenKai-1.0.1-4B5563) | `@free-fonts/lxgw-wenkai` | `^1.0.1` | Global LXGW WenKai font |
| ![Lucide](https://img.shields.io/badge/Lucide-1.34-F56565?logo=lucide&logoColor=white) | `lucide` | `^1.34.0` | Interface icons |
| ![lz4js](https://img.shields.io/badge/lz4js-0.2.0-1F6FEB) | `lz4js` | `^0.2.0` | LZ4 data decompression |
| ![texture2ddecoder-wasm](https://img.shields.io/badge/texture2ddecoder--wasm-1.2.2-654FF0?logo=webassembly&logoColor=white) | `texture2ddecoder-wasm` | `1.2.2` | BC4 / BC7 texture decoding |

#### 🧪 npm development and test dependencies

| Badge | Package | Version | Purpose |
| --- | --- | --- | --- |
| ![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white) | `typescript` | `~6.0.2` | Type checking and source compilation |
| ![@types/three](https://img.shields.io/badge/types%2Fthree-0.185.4-3178C6?logo=typescript&logoColor=white) | `@types/three` | `^0.185.4` | Three.js type definitions |
| ![Vite](https://img.shields.io/badge/Vite-8.2-646CFF?logo=vite&logoColor=white) | `vite` | `^8.2.2` | Local development server and production build |
| ![Vitest](https://img.shields.io/badge/Vitest-3.2-6E9F18?logo=vitest&logoColor=white) | `vitest` | `3.2.4` | Unit testing |

### 🪟 WinUI

#### 🧱 Platform and graphics stack

| Badge | Technology | Version or target | Purpose |
| --- | --- | --- | --- |
| ![C# and .NET](https://img.shields.io/badge/C%23-.NET%2010-512BD4?logo=dotnet&logoColor=white) | C# / .NET | Viewer `.NET 10` / Core `.NET 9` | Desktop app and model parsing core |
| ![WinUI 3](https://img.shields.io/badge/WinUI-3-0078D4?logo=windows11&logoColor=white) | WinUI 3 | Windows App SDK `2.4.0` | Windows 11 Fluent desktop interface |
| ![Direct3D 11](https://img.shields.io/badge/Direct3D-11-107C10) | Direct3D 11 | D3D11 | Native GPU model rendering |
| ![HLSL](https://img.shields.io/badge/HLSL-Shader%20Model%205-5C2D91) | HLSL | Shader Model 5.0 | Vertex and pixel shaders |

#### 📦 NuGet runtime dependencies

| Badge | Package | Version | Purpose |
| --- | --- | --- | --- |
| ![Windows App SDK](https://img.shields.io/badge/Windows%20App%20SDK-2.4.0-0078D4?logo=windows&logoColor=white) | `Microsoft.WindowsAppSDK` | `2.4.0` | WinUI 3 app model and runtime |
| ![Vortice Direct3D11](https://img.shields.io/badge/Vortice.Direct3D11-3.8.3-0078D4) | `Vortice.Direct3D11` | `3.8.3` | Managed Direct3D 11 bindings |
| ![Vortice D3DCompiler](https://img.shields.io/badge/Vortice.D3DCompiler-3.8.3-5C2D91) | `Vortice.D3DCompiler` | `3.8.3` | HLSL shader compilation |
| ![Vortice WinUI](https://img.shields.io/badge/Vortice.WinUI-3.8.3-0078D4) | `Vortice.WinUI` | `3.8.3` | Bridge between the D3D swap chain and WinUI |
| ![YamlDotNet](https://img.shields.io/badge/YamlDotNet-16.3-CB171E?logo=yaml&logoColor=white) | `YamlDotNet` | `16.3.0` | Read and write `settings.yaml` |
| ![K4os LZ4](https://img.shields.io/badge/K4os.LZ4-1.3.8-1F6FEB) | `K4os.Compression.LZ4` | `1.3.8` | LZ4 model resource decompression |

#### 🧪 NuGet development and test dependencies

| Badge | Package | Version | Purpose |
| --- | --- | --- | --- |
| ![Microsoft .NET Test SDK](https://img.shields.io/badge/.NET%20Test%20SDK-17.14.1-512BD4?logo=dotnet&logoColor=white) | `Microsoft.NET.Test.Sdk` | `17.14.1` | .NET test host |
| ![xUnit](https://img.shields.io/badge/xUnit-2.9.3-5C2D91) | `xunit` | `2.9.3` | Unit test framework |
| ![xUnit runner](https://img.shields.io/badge/xUnit%20runner-3.1.5-5C2D91) | `xunit.runner.visualstudio` | `3.1.5` | Test discovery and execution |

## ⚖️ Scope and legal notice

This project is a local viewer, not an asset exporter, editor, or redistribution tool. Neither the repository nor its Releases contain game binaries, models, textures, audio, levels, or other game assets. Both interfaces only read files already present on the user's machine.

This project is independent and is not affiliated with, endorsed by, sponsored by, or approved by thatgamecompany. *Sky: Children of the Light*, related names, trademarks, software, and assets belong to their respective owners. Use this project only with files you are legally permitted to access. This notice is not legal advice.

## ⚙️ Build automation

A commit containing `[build-action]` or `[build action]` triggers GitHub Actions and uploads a Windows artifact retained for 7 days. On `main`, `[build-release]` or `[build release]` also creates the matching `v<version>` tag and GitHub Release from the same build and marks it as Latest. Versions with a SemVer prerelease identifier are still published as regular GitHub Releases, not GitHub Pre-releases. Release takes precedence when both trigger types are present.

WinUI and WebUI share one product version. Update it with `uv run python scripts/version/bump.py <SemVer>`, then run `uv run python scripts/version/bump.py --check` before committing to verify all three version fields remain synchronized.
