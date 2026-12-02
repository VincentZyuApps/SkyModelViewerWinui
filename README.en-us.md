> **[【📖 English README doc】](README.en-us.md)**
> **[【📖 简体中文 README 文档】](README.md)**
> **[【📝 Changelog】](CHANGELOG.md)**

# 🔭 Sky Model Viewer

Sky Model Viewer indexes and previews model resources from a local installation of *Sky: Children of the Light*. This repository offers two ways to use it: a Three.js WebUI for local development and diagnostics, and a WinUI 3 desktop app distributed through GitHub Releases.

<p align="center">
  <img src="docs/images/brand/sky-model-viewer.logo.png" alt="Sky Model Viewer logo" width="360">
</p>

## 🙏 Upstream project and credits

This project is based on and inspired by **kfhammond/SkyModelViewer**:

**Upstream repository: <https://github.com/kfhammond/SkyModelViewer>**

Thank you to the original author for open-sourcing this Sky model viewer.

> **About the fork relationship**: this repository is maintained independently. Leaving the upstream fork network keeps repository search, collaborator display, and contribution history clear; the upstream source and credit remain in this section.

<a id="find-the-sky-installation-folder"></a>

## 📂 Find the Sky installation folder

Both the WebUI and WinUI app read your local copy of *Sky: Children of the Light*. Open the folder for your client:

**Steam (global):** In your Steam Library, right-click *Sky: Children of the Light* → **Manage (管理)** → **Browse local files (浏览本地文件)**. The folder should contain `Sky.exe` and `data/assets`.

![Steam Library: right-click Sky, then choose Manage → Browse local files](docs/images/tutorial/locate.sky-tgc-global.file.path.png)

**NetEase (China):** In the NetEase launcher, open **My Games (我的游戏)**, select **光·遇**, then open the menu in the lower-right corner and click **View files (查看文件)**. The folder should contain `Sky.exe` and `pak/initial.pak`.

![NetEase launcher: select Sky, open the lower-right menu, and choose View files](docs/images/tutorial/locate.sky-netease-cn.file.path.png)

When File Explorer opens, press `Alt+D` to select the full path in the address bar, then `Ctrl+C` to copy it. Copy **the folder containing `Sky.exe`**, not the executable itself or the `data` or `pak` subfolder.

### 🪟 Select `Sky.exe` in WinUI

In WinUI, click **Choose Sky folder**. In the **Find Sky.exe** dialog, press `Alt+D` to select the address bar, press `Ctrl+V` to paste the path you just copied, then press `Enter` to go there.

**Steam (global):** Select `Sky.exe` in the `Sky Children of the Light` installation folder and click **Open**.

![WinUI Find Sky.exe dialog with Sky.exe selected in the Steam installation folder](docs/images/tutorial/exporer.find.sky-tgc-global.exe.png)

**NetEase (China):** Select `Sky.exe` in the NetEase client's `sky` installation folder and click **Open**.

![WinUI Find Sky.exe dialog with Sky.exe selected in the NetEase installation folder](docs/images/tutorial/exporer.find.sky-netease-cn.exe.png)

## 🎛️ Preview cloth in either viewer

Open **Render settings → Model proportions** to adjust width (X) and depth (Z) without changing height. **Default proportions** are 122% / 105% in WebUI and 112% / 105% in WinUI; **Original proportions** are 100% / 100% in both. In **View & guides**, you can frame the model from the front, back, left, right, top, or bottom, toggle axis arrows, and invert orbit controls.

Load a textured model and switch to **Texture**. In the lighting presets, **Default** has its own row for light levels, warmth and direction. The next two rows offer **Day · Cool / Day · Warm** and **Night · Cool / Night · Warm**. All four scene lights support softness, transmission and exposure. **Custom** on the last row recalls your manual lighting adjustments from this session. Toggling **Raw texture (no lighting)** preserves them.

To compare light passing through a sleeve, choose **Night · Cool** and move **Backlight transmission** from **35%** to **0%** and back. Only models with verified thin-fabric regions respond to transmission; the fabric stays opaque.

Verified regions include the sleeves and hems of **Ivory Overalls**, the trim and sash of **Rainbow Dark**, and the shirt of **Rainbow Light**. On other models or when the mask is missing, only transmission has no effect; softness and exposure still work. This changes only the preview, not your local assets, and does not reproduce the game's scene lighting.

Render settings reset when you refresh the WebUI or restart the WinUI app. Theme, font, language, client folders and other preferences are still remembered; see the [settings persistence guide](docs/guide/settings-persistence.en-us.md).

## 🌐 WebUI: run locally or deploy statically

The WebUI can run through the local Vite development server, or be built as a static site and deployed (for example, to GitHub Pages). The project does not ship a web bundle containing game models or textures; all models and textures are read from your local client.

Requirements:

- Node.js and npm.
- A Chromium-based browser with the File System Access API, such as Microsoft Edge or Google Chrome.
- Your own legally installed Steam or NetEase (China) copy of *Sky: Children of the Light*.

> [!IMPORTANT]
> Directory selection relies on the File System Access API, which is currently supported only by Chromium browsers such as Chrome and Edge; Firefox and Safari do not support `showDirectoryPicker` and will report a selection failure. The WebUI does not support Firefox for now; use a Chromium browser or the WinUI desktop app.

```powershell
git clone https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui.git
cd SkyModelViewerWinuiAndWebui/SkyModel.Webui
npm install
npm run dev
```

Open `http://127.0.0.1:62019/` as printed by the terminal, or use the GitHub Pages link below. Click **Choose Sky folder**. In the dialog, press `Alt+D` and use `Ctrl+V` to paste the [copied installation path](#find-the-sky-installation-folder) into the address bar. Press `Enter` to go there, then click **Select Folder**. If your browser asks for permission, allow it to read the folder.

The WebUI selects the reader automatically: Steam reads `data/assets`, while NetEase China reads `pak/*.pak` (standard ZIP). The browser remembers the Steam and NetEase directories separately; use the left-side "Restore Steam" / "Restore NetEase" buttons to switch, and startup restores the last used client by default. The browser may ask for permission again after a refresh or browser restart.

The WebUI provides white, color, wireframe, three-column horizontal, and three-row vertical views, plus orientation arrows, theme switching, and Blender-style viewport controls. Color mode resolves local material definitions and decodes supported KTX/BC4/BC7 textures in the browser.

Local icons: Steam clients extract warm item icons from `UIPackedAtlas.lua` and `UIPackedAtlas*.ktx`; NetEase clients parse the same mapping from `UIPackedAtlas.lua.luac` inside the pak. Both read only local files and do not depend on a remote icon service.

<a id="github-pages"></a>

### 🚀 GitHub Pages

Online entry: <https://vincentzyuapps.github.io/SkyModelViewerWinuiAndWebui/>

The hosted page contains only the viewer code, not game models or textures. Use Chrome or Edge and select your local Sky installation directory there.

> WebUI · Three.js / WebGL ↓ Owl hairstyle white model preview

![WebUI Three.js/WebGL owl hairstyle white model preview](docs/images/preview/preview.webui.threejs.webgl.owl-hair.png)

> WebUI · Three.js / WebGL ↓ Sunflower pot color preview

![WebUI Three.js/WebGL sunflower pot color preview](docs/images/preview/preview.webui.threejs.webgl.sunflower-pot.png)

> WebUI · Three.js / WebGL ↓ Kizuna AI TV wireframe preview

![WebUI Three.js/WebGL Kizuna AI TV wireframe preview](docs/images/preview/preview.webui.threejs.webgl.kizunaai-tv.png)

> WebUI · Three.js / WebGL ↓ Rainbow cape horizontal three-view preview

![WebUI Three.js/WebGL rainbow cape horizontal three-view preview](docs/images/preview/preview.webui.threejs.webgl.rainbow-cape.png)

> WebUI · Three.js / WebGL ↓ Deer head vertical three-view preview

![WebUI Three.js/WebGL deer head vertical three-view preview](docs/images/preview/preview.webui.threejs.webgl.deer-head.png)

> WebUI · Three.js / WebGL ↓ Local icon panel preview

![WebUI Three.js/WebGL local icon panel preview](docs/images/preview/preview.webui.threejs.webgl.icons.png)

Debug logging is disabled by default. Enable it through the same development command when diagnosing a problem:

```powershell
npm run dev -- --debug-console-log --debug-file-log --console-log-level=debug --file-log-level=trace
```

File logs rotate at 10 MiB and retain only the newest five files. Configure their location with `--log-dir`, `SKYMODEL_LOG_DIR`, or the local `temp/private/path.md` file.

## 🪟 WinUI app: download from Releases

1. Open [GitHub Releases](https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui/releases).
2. **Installer:** Run `SkyModelViewer-<version>-win-x64-setup.exe`. You can choose an empty, writable folder on first install without administrator rights. Launch from the Start menu, or opt into a desktop shortcut on the final setup page. Later installers reuse the original directory and preserve `settings.yaml` and logs.
3. **Portable:** Alternatively, download `SkyModelViewer-<version>-win-x64.zip`, extract the complete archive, and run `SkyModel.Viewer.exe`. Setup does not scan for or take over extracted copies. GitHub shows the digest for both files on the Release page.
4. Click **Choose Sky folder**. In the **Find Sky.exe** dialog, press `Alt+D` and use `Ctrl+V` to paste the [copied installation path](#find-the-sky-installation-folder) into the address bar. Press `Enter` to go there, then select `Sky.exe` and click **Open**. The app starts indexing automatically.

The WinUI app stores the Sky path and the System, Light, or Dark theme preference in `settings.yaml` beside the executable. It defaults to System on first run and creates the file automatically when it is missing.

The WinUI app also supports both Steam and NetEase (China) clients. It stores the two directories separately in `settings.yaml`, restores the last used client on startup, and offers left-side buttons for manual switching. The model list supports paging and icon-only filtering, and the local icon panel can copy JSON, copy an image, or download a PNG.

> WinUI 3 · Vortice / Direct3D 11 ↓ Owl hairstyle white model preview

![WinUI Vortice/D3D11 owl hairstyle white model preview](docs/images/preview/preview.winui.vortice.d3d11.owl-hair.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ Sunflower pot color preview

![WinUI Vortice/D3D11 sunflower pot color preview](docs/images/preview/preview.winui.vortice.d3d11.sunflower-pot.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ Kizuna AI TV wireframe preview

![WinUI Vortice/D3D11 Kizuna AI TV wireframe preview](docs/images/preview/preview.winui.vortice.d3d11.kizunaai-tv.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ Rainbow cape horizontal three-view preview

![WinUI Vortice/D3D11 rainbow cape horizontal three-view preview](docs/images/preview/preview.winui.vortice.d3d11.rainbow-cape.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ Deer head vertical three-view preview

![WinUI Vortice/D3D11 deer head vertical three-view preview](docs/images/preview/preview.winui.vortice.d3d11.deer-head.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ Local icon panel preview

![WinUI Vortice/D3D11 local icon panel preview](docs/images/preview/preview.winui.vortice.d3d11.icons.png)

## 🧰 Technology stack and dependencies

Technologies and direct dependencies are grouped by viewer. Transitive dependencies are omitted. Click a badge to open its official documentation or package page.

### 🌐 WebUI

| Badge | Technology or package | Version or compatibility | Purpose |
| --- | --- | --- | --- |
| [![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/docs/) | TypeScript | `~6.0.2` | WebUI language, type checking, and compilation |
| [![Three.js](https://img.shields.io/badge/Three.js-r185-000000?logo=threedotjs&logoColor=white)](https://threejs.org/docs/) | Three.js | `^0.185.1` | Scenes, materials, cameras, and viewport controls |
| [![WebGL](https://img.shields.io/badge/WebGL-2.0-990000?logo=webgl&logoColor=white)](https://www.khronos.org/webgl/) | WebGL | 2.0 | Browser GPU rendering |
| [![File System Access API](https://img.shields.io/badge/File%20System-Access%20API-4285F4?logo=googlechrome&logoColor=white)](https://developer.chrome.com/docs/capabilities/web-apis/file-system-access) | File System Access API | Chromium | Read the user-authorized local Sky installation |
| [![three](https://img.shields.io/badge/three-r185-000000?logo=threedotjs&logoColor=white)](https://www.npmjs.com/package/three) | `three` | `^0.185.1` | Three.js 3D rendering |
| [![LXGW WenKai](https://img.shields.io/badge/LXGW%20WenKai-1.0.1-4B5563.svg?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAExElEQVR42s2WW2xVVRCG%2FzmnUEq5tIUgCigkBrlUtCqirYZIJAaJxKjxwUtiRMVoeDDRBw3GiAkqhgeNBngwBgiG%2BCAX0TdjQ2psFBQIXqHeLREQCqUUSk8%2FH%2Fx33N3sU6ovupKTddbas9bMmn9m%2FpH%2B4xHpBRCSCpKQVCvpuNdVkqoljZA0WlKNpDGSRkmq829sap7iMw9K2iopIqIvz4CKftZEIKkEFCRtlzTBRtZY%2BWBHh6TTkuZLek9SEej1wwoRUernASAiAqBO0gxJn0taJOl1SWckHZV0xPNvkuolzfX3bVb4h%2BfOtIJBQQBUREQvsFLSU5JmR8TOcoeApyWtkLRY0geSxtlDdYZuTAqa2pQHC5LeiIhN5TywU1KDpNWS%2BnwwwTnBfqT3iv8AkgT%2FgqSWiLjxnCAEpkj6RtJQb5Xs%2Fh7PpyV1GYpJDrT3JX0mqd0QnJDUadmzPtvtucVnro2I3XlufZS%2FxjpgKvAwcAdwOTAqI7vSslcDNcAm4GXgMeBWYAZQTMk%2FbvkHvC7mGdBioTnASKCPv0cPsA94DigAb3q%2FCZgNtAHd9B%2BHgQo%2FBuCZJN7ylDcBJeAnoMp7I4BZwH3AGuAXoNnfNvjSuZl7hgDT7YnlwDBgN7C8nPJkY5UD5J2I6AYWOh3bJO1zLi91XEjSMAfWMWC1pJsl7bf8HkmtnislLY6IXUAhInrLpdU64HvgMrttDeeOQ46TAPZ77yrgCaAVaM%2FIb3dBy8c8x4jKzLrOwbQIeAH4AnjI314EDgCTciCoNwTX%2FZtCNM%2B5vj0iejKXV7kGHLVsg6Thkg57f7ihGWYeuFDSRU7LtRFxOKk3uVxgIprqItQGdKcqWLWkIc7p74DbvW4ZZCH6WdJ6F6%2FePA8UIqIPmOngkYOq078Tkk5KutOvq4%2BIL4HbJDVJOiXpmLmgwyzaKWmLvTA9Ig4kevLwT4Kl3gG0I0cmgFPO%2BRhETI1w%2Ffg05eGydByZ%2BUyObIPTqtW8camke8yO1eaLGpPPaEmTDVMdUCupY8AYyKyvBD406VSnFBQk3QDUmBcecc%2BQHWcNxV7LTYiIY%2Fb0gAYk%2BTranN%2FlX7ukr1P4VkbEQUkTgakmm073Aj1lUy4H%2F6wBiXUfRcQt58G4SdLFjvBRNrrWTU3yS7JnfURszgvCch4YD9yVyu9q%2F58p6VtJz%2FvitwewsZS6b6KkzQMVomJElIBGSR8PIq8bI%2BITYJakux2Ie80PJ9wzNEraYPmmiNgzUBoWPV%2FvNNwFLABuAq4xw00GxprhKkzLAfxo%2BfGp%2B8a5VAMsPS8fpAxo9KF382SAicAVSe0AhgLP%2BsxJYKFlvvLe2rI9QBkD5vpgp192CDjuZiPdoLyUvhi4F%2FgVOOsZ4DV%2FGzrQ67OWFVLZ0CHpYCoVu7zXJWmvczqcXhuBaZKWperCEeCCiPg99dAKxwn9ClKOB7YOtt0FGoBmn2sDnjR1J7C8Csw%2B3yWJKxfY1ZsdYEOMfdGBl240pwEbU7C8AoxJegtgCfBD6vtOYJkb2apyBixOB2FGYdiQecAWG3oIWAFckr0r6SGA%2B4EdmW6p%2BRw2tIJpduNbGWiSeYkjfKM7pcq04oTxfFdFRsccYJWNma%2F%2Fy%2FgTYje8Sl9pV4AAAAAASUVORK5CYII%3D)](https://www.npmjs.com/package/@free-fonts/lxgw-wenkai) | `@free-fonts/lxgw-wenkai` | `^1.0.1` | Global LXGW WenKai font |
| [![Lucide](https://img.shields.io/badge/Lucide-1.34-F56565?logo=lucide&logoColor=white)](https://www.npmjs.com/package/lucide) | `lucide` | `^1.34.0` | Interface icons |
| [![lz4js](https://img.shields.io/badge/lz4js-0.2.0-1F6FEB.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHJlY3Qgd2lkdGg9IjIwIiBoZWlnaHQ9IjUiIHg9IjIiIHk9IjMiIHJ4PSIxIiAvPjxwYXRoIGQ9Ik00IDh2MTFhMiAyIDAgMCAwIDIgMmgxMmEyIDIgMCAwIDAgMi0yVjgiIC8%2BPHBhdGggZD0iTTEwIDEyaDQiIC8%2BPC9zdmc%2B)](https://www.npmjs.com/package/lz4js) | `lz4js` | `^0.2.0` | LZ4 data decompression |
| [![texture2ddecoder-wasm](https://img.shields.io/badge/texture2ddecoder--wasm-1.2.2-654FF0?logo=webassembly&logoColor=white)](https://www.npmjs.com/package/texture2ddecoder-wasm) | `texture2ddecoder-wasm` | `1.2.2` | BC4 / BC7 texture decoding |
| [![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white)](https://www.npmjs.com/package/typescript) | `typescript` | `~6.0.2` | Type checking and source compilation |
| [![@types/three](https://img.shields.io/badge/types%2Fthree-0.185.4-3178C6?logo=typescript&logoColor=white)](https://www.npmjs.com/package/@types/three) | `@types/three` | `^0.185.4` | Three.js type definitions |
| [![Vite](https://img.shields.io/badge/Vite-8.2-646CFF?logo=vite&logoColor=white)](https://www.npmjs.com/package/vite) | `vite` | `^8.2.2` | Local development server and production build |
| [![Vitest](https://img.shields.io/badge/Vitest-3.2-6E9F18?logo=vitest&logoColor=white)](https://www.npmjs.com/package/vitest) | `vitest` | `3.2.4` | Unit testing |

### 🪟 WinUI

| Badge | Technology or package | Version or target | Purpose |
| --- | --- | --- | --- |
| [![C# and .NET](https://img.shields.io/badge/C%23-.NET%2010-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/) | C# / .NET | Viewer `.NET 10` / Core `.NET 9` | Desktop app and model parsing core |
| [![WinUI 3](https://img.shields.io/badge/WinUI-3-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI%2BPHBhdGggZmlsbD0iI0YyNTAyMiIgZD0iTTEgMWgxMHYxMEgxeiIvPjxwYXRoIGZpbGw9IiM3RkJBMDAiIGQ9Ik0xMyAxaDEwdjEwSDEzeiIvPjxwYXRoIGZpbGw9IiMwMEE0RUYiIGQ9Ik0xIDEzaDEwdjEwSDF6Ii8%2BPHBhdGggZmlsbD0iI0ZGQjkwMCIgZD0iTTEzIDEzaDEwdjEwSDEzeiIvPjwvc3ZnPg%3D%3D)](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/) | WinUI 3 | Windows App SDK `2.4.0` | Windows 11 Fluent desktop interface |
| [![Direct3D 11](https://img.shields.io/badge/Direct3D-11-107C10.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZlcnNpb249IjEuMSIgdmlld0JveD0iNjQwIDg2IDE0NCAxNzkiIGZpbGw9IiNGRkZGRkYiPjxwYXRoIGQ9Ik03ODMuNTgxLDI2NC4yNDJoLTI1LjQyNmwtNDAuOTI4LTY4LjA4OGMtMS4yNC0yLjA2Ni0yLjYwNC01LjAwMi00LjA5Mi04LjgwN2gtMC40OTZjLTAuODI4LDEuOTA0LTIuMjMyLDQuODM4LTQuMjE3LDguODA3ICBsLTQyLjE2OCw2OC4wODhoLTI1LjU0OWw1OS41MzEtODkuNDJsLTU0LjgxOC04OC40MjloMjUuNTQ5bDM2LjMzOCw2Mi41MDdjMi4zOTgsNC4xMzcsNC41MDYsOC4yNyw2LjMyNiwxMi40MDJoMC40OTYgIGMyLjY0NS01LjQ1Nyw0Ljk2MS05Ljc1NCw2Ljk0NS0xMi44OThsMzcuODI2LTYyLjAxMWgyMy45MzhsLTU1LjkzNiw4OC4xODFMNzgzLjU4MSwyNjQuMjQyeiIgLz48L3N2Zz4%3D)](https://learn.microsoft.com/en-us/windows/win32/direct3d11/atoc-dx-graphics-direct3d-11) | Direct3D 11 | D3D11 | Native GPU model rendering |
| [![HLSL](https://img.shields.io/badge/HLSL-Shader%20Model%205-5C2D91.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZlcnNpb249IjEuMSIgdmlld0JveD0iNjQwIDg2IDE0NCAxNzkiIGZpbGw9IiNGRkZGRkYiPjxwYXRoIGQ9Ik03ODMuNTgxLDI2NC4yNDJoLTI1LjQyNmwtNDAuOTI4LTY4LjA4OGMtMS4yNC0yLjA2Ni0yLjYwNC01LjAwMi00LjA5Mi04LjgwN2gtMC40OTZjLTAuODI4LDEuOTA0LTIuMjMyLDQuODM4LTQuMjE3LDguODA3ICBsLTQyLjE2OCw2OC4wODhoLTI1LjU0OWw1OS41MzEtODkuNDJsLTU0LjgxOC04OC40MjloMjUuNTQ5bDM2LjMzOCw2Mi41MDdjMi4zOTgsNC4xMzcsNC41MDYsOC4yNyw2LjMyNiwxMi40MDJoMC40OTYgIGMyLjY0NS01LjQ1Nyw0Ljk2MS05Ljc1NCw2Ljk0NS0xMi44OThsMzcuODI2LTYyLjAxMWgyMy45MzhsLTU1LjkzNiw4OC4xODFMNzgzLjU4MSwyNjQuMjQyeiIgLz48L3N2Zz4%3D)](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl) | HLSL | Shader Model 5.0 | Vertex and pixel shaders |
| [![Windows App SDK](https://img.shields.io/badge/Windows%20App%20SDK-2.4.0-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI%2BPHBhdGggZmlsbD0iI2ZmZiIgZD0iTTAgMGgxMS4zNzd2MTEuMzcySDB6TTEyLjYyMyAwSDI0djExLjM3MkgxMi42MjN6TTAgMTIuNjIzaDExLjM3N1YyNEgwek0xMi42MjMgMTIuNjIzSDI0VjI0SDEyLjYyM3oiLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Microsoft.WindowsAppSDK) | `Microsoft.WindowsAppSDK` | `2.4.0` | WinUI 3 app model and runtime |
| [![Vortice Direct3D11](https://img.shields.io/badge/Vortice.Direct3D11-3.8.3-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHBhdGggZD0iTTIxIDRIMyIgLz48cGF0aCBkPSJNMTggOEg2IiAvPjxwYXRoIGQ9Ik0xOSAxMkg5IiAvPjxwYXRoIGQ9Ik0xNiAxNmgtNiIgLz48cGF0aCBkPSJNMTEgMjBIOSIgLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Vortice.Direct3D11) | `Vortice.Direct3D11` | `3.8.3` | Managed Direct3D 11 bindings |
| [![Vortice D3DCompiler](https://img.shields.io/badge/Vortice.D3DCompiler-3.8.3-5C2D91.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHBhdGggZD0iTTIxIDRIMyIgLz48cGF0aCBkPSJNMTggOEg2IiAvPjxwYXRoIGQ9Ik0xOSAxMkg5IiAvPjxwYXRoIGQ9Ik0xNiAxNmgtNiIgLz48cGF0aCBkPSJNMTEgMjBIOSIgLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Vortice.D3DCompiler) | `Vortice.D3DCompiler` | `3.8.3` | HLSL shader compilation |
| [![Vortice WinUI](https://img.shields.io/badge/Vortice.WinUI-3.8.3-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHBhdGggZD0iTTIxIDRIMyIgLz48cGF0aCBkPSJNMTggOEg2IiAvPjxwYXRoIGQ9Ik0xOSAxMkg5IiAvPjxwYXRoIGQ9Ik0xNiAxNmgtNiIgLz48cGF0aCBkPSJNMTEgMjBIOSIgLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Vortice.WinUI) | `Vortice.WinUI` | `3.8.3` | Bridge between the D3D swap chain and WinUI |
| [![YamlDotNet](https://img.shields.io/badge/YamlDotNet-16.3-CB171E?logo=yaml&logoColor=white)](https://www.nuget.org/packages/YamlDotNet) | `YamlDotNet` | `16.3.0` | Read and write `settings.yaml` |
| [![K4os LZ4](https://img.shields.io/badge/K4os.LZ4-1.3.8-1F6FEB.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHJlY3Qgd2lkdGg9IjIwIiBoZWlnaHQ9IjUiIHg9IjIiIHk9IjMiIHJ4PSIxIiAvPjxwYXRoIGQ9Ik00IDh2MTFhMiAyIDAgMCAwIDIgMmgxMmEyIDIgMCAwIDAgMi0yVjgiIC8%2BPHBhdGggZD0iTTEwIDEyaDQiIC8%2BPC9zdmc%2B)](https://www.nuget.org/packages/K4os.Compression.LZ4) | `K4os.Compression.LZ4` | `1.3.8` | LZ4 model resource decompression |
| [![Microsoft .NET Test SDK](https://img.shields.io/badge/.NET%20Test%20SDK-17.14.1-512BD4?logo=dotnet&logoColor=white)](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk) | `Microsoft.NET.Test.Sdk` | `17.14.1` | .NET test host |
| [![xUnit](https://img.shields.io/badge/xUnit-2.9.3-5C2D91.svg?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAAHLklEQVR4Xu2dbWsUVxzF91Xeh40JIiGIiAgiggiBwBJJCAQiCH3tK0VBIaUpptBCCy20tEU%2Fy36SaIyJz8%2FPz%2B5mN0ktm9s5izKWGbPu7v%2FmzJ09B%2F4gGHfmnt%2FvjZuZewvbkBPRjBbajTLa7C7wnIymEU2lbQkEH501mh0GmlMf4TtMmxIIftxbA12GDv9zCca%2BCEAZ%2Bxy%2BpQR8%2BPFUvyiB4Fdj6GFKcDoB30ICwY8lQMcZzZloNmPIphIIfjyb6Dps%2BPGsRlPqYfgldBDDJUjAgC8JkvBDleBsAr5PCQQ%2FKQEYkHIuAd%2B%2FBIKfLsE5GnzjqUVzNMfwsbZaDI8vAR9%2BcuooKqfw6wawqRLMJuBzJRD8pASzBPhcCQQ%2FKQEPvr0EkwHDnzSAz5Yghk%2BaNRQZKPw1A5hUCebahd%2FX1%2Bf6%2B%2FsJEuQaPjpFt51IMNcNfNcu%2FHK57BYWFlyxWCRIkEv46BKdottOJMDMbRv8T7l8%2BbIbGBjwIcFUhuFPWcNHh5cuXXIfYy%2BBPfw4i4uLPiRYR9EZhb9uDR8dxvEvwflOoBw%2BfNjV63WHUCXIP3wEXaPzDrsD4%2FTMdwNlYmKCIkEPwkfX3XY33wK%2BvQRXrlxxg4OD1hJsRDNNhI9rbxjCR0ee4ccSJOD7lmBpaYkgQVDw0ZFn%2BEkJLhoDcePj465WqxEkyCd8dIlOrTk12X%2FMhZ6TQPDBvBmKBFevXnVDQ0PWEvwTzYxH%2BDO4hiEEdIAumPD9S7C6uurSsry8TJaADx8dpAWd%2BYefnr%2BsJSiVShQJAoaPzuzhg%2B1X5s%2BcSHDMAP6xXMAH0xahSnDt2jW3c%2BdOHxIc7wL%2BcWv4WOPKygoTPl%2BCarXq0nL9%2BnXPEvDhY41pQSd8%2BOn53VqCsbExigQZho9O7OGDXSKSQPBDkODGjRtu165d1qV8iOabLeDj7z4YQsAasBYa%2FCAkqFQqLi03b970LIF%2F%2BFhDSrBmAnyb%2FGotwejoKEUCInys2R4%2B2LQXSSD4gUhw69YtNzw8bF3avxhDCLhH3CsTfvgSvH%2F%2F3qXl9u3b5hJYw8c9pgRr8gefnJ%2BtARw5csS9e%2FfORgI%2BfKwFa7KHj%2B4JkQSCz5fgzp07bmRkhA0f94B7YcLPvwRv3751abl79y4AUOHjHlKCeybB5%2BdHYwB4Br5NCfjwcc%2F28NGtfSRB%2BPAlwb1799zu3bt9w8c1cC0mfEnw5s0bl5b79%2B8DkFf4uEZacE%2BCn54frEEcOnTIvX792kACE%2Fi4F9yTPXx0l5PMEyQIGz466zyS4MGDB27Pnj3dQsBn4LOyDF8SvHr1yqXl4cOHANgVfHxGSnBNwe8w31uXdvDgwVYSWMPHNe3ho5seyRxBgmzDRyf%2BIgkePXrk9u7d2woCfgY%2FGzJ8SfDy5UuXlsePHwPwlvDxMynBZwq%2Bp3xrvRHlgQMH3IsXL7aSoC34%2BCx8pv1Gjlg7oswSJGDDnyUCkARPnjxx%2B%2Fbtw%2BDPeYYvCZ4%2Ff%2B7S8vTp0%2BakBP9G8HNyFI3bv3%2B%2Fe%2FbsmfvK4Gfxb%2FgHOthHEgi%2BJBB8CSABBF8SCD5NAkX%2FDeRH3wZ%2B%2BiKI%2BS2goq%2BCFf0yyH%2F062D9OlhPBX3tAyFhPw0k%2BHokTA%2BF6qFQPRaux8L1dpDViyHZfitI8PVqmF4O1cuhej1cr4drl5Dt2iBCu4NsFW0RIwl%2BIsLPtwTo1ibaJk7bxIW%2FW2hmNorULqHaKranJfiFBF%2BbRaN7QrRdvLaLp5waEsyBETotREfG5FqC3zIKX4dGgY1NdGycjo3jnx6am4MjdWqojo4NWoI%2FAoWvw6PBLhn%2B8fE4J%2F9%2F0fHx6IR5fDwf%2FsrKCgE%2BR4Ll5WWCBBmGj0KGhoZ8wJ8pdJ8ZYwmw1kxL8HdO4UsCsG2RC9bwx8fHXa1Wo8EPVAJ0hu58SADGfPhLS0s%2B4G8k4NtLsGEsAbogSECGPzg46AP%2BdMF%2Fpo0lQBdUCS72LHxJcNH8rZ2JiQlXr9dp8HMqATpFt97ePpr3DX9xcdEH%2FPXP4ZMkWLeEsmPHDnTlXYIYfpx5n%2FAHBgZ8wJ8q8DNlLAG68iwBWKfnfIfP7VPh96AE3bx3cN58946%2Bvj5XLpcp8HtQAnSNzi13IbGXYGFhwQf8tZbw%2BRKsGUuALk3he5cA8IvFog%2F4k4XsZ9JaAnSJTv3DT%2Ba7aDbblaC%2Fv58AP9cSoNNO4G%2BCIWUXTz788CXg70bKl6BuAJ8tQZ0NP1QJAP9oIfxgDXUWfIIEHPiSIIZPONBB8C0k4B9IwZeg5h0%2BX4IaAX4QEqxGUyrkPyWs1Rw%2BKWchAQ2%2BJNhsMiDnDCTYdviSYLPZfRy%2BBAbwJQEBPkuCajRjBQUdVG3g83M6moY3%2BJKg0ew44zkFCczhS4JGs1uDMCWotIQvCSp%2B4PMlAPzRlgAUdFSxgc%2FPSUjQMXxJ0Gh2GHhOdAhfEqA7z%2FkPEbqM60EUfUYAAAAASUVORK5CYII%3D)](https://www.nuget.org/packages/xunit) | `xunit` | `2.9.3` | Unit test framework |
| [![xUnit runner](https://img.shields.io/badge/xUnit%20runner-3.1.5-5C2D91.svg?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAAHLklEQVR4Xu2dbWsUVxzF91Xeh40JIiGIiAgiggiBwBJJCAQiCH3tK0VBIaUpptBCCy20tEU%2Fy36SaIyJz8%2FPz%2B5mN0ktm9s5izKWGbPu7v%2FmzJ09B%2F4gGHfmnt%2FvjZuZewvbkBPRjBbajTLa7C7wnIymEU2lbQkEH501mh0GmlMf4TtMmxIIftxbA12GDv9zCca%2BCEAZ%2Bxy%2BpQR8%2BPFUvyiB4Fdj6GFKcDoB30ICwY8lQMcZzZloNmPIphIIfjyb6Dps%2BPGsRlPqYfgldBDDJUjAgC8JkvBDleBsAr5PCQQ%2FKQEYkHIuAd%2B%2FBIKfLsE5GnzjqUVzNMfwsbZaDI8vAR9%2BcuooKqfw6wawqRLMJuBzJRD8pASzBPhcCQQ%2FKQEPvr0EkwHDnzSAz5Yghk%2BaNRQZKPw1A5hUCebahd%2FX1%2Bf6%2B%2FsJEuQaPjpFt51IMNcNfNcu%2FHK57BYWFlyxWCRIkEv46BKdottOJMDMbRv8T7l8%2BbIbGBjwIcFUhuFPWcNHh5cuXXIfYy%2BBPfw4i4uLPiRYR9EZhb9uDR8dxvEvwflOoBw%2BfNjV63WHUCXIP3wEXaPzDrsD4%2FTMdwNlYmKCIkEPwkfX3XY33wK%2BvQRXrlxxg4OD1hJsRDNNhI9rbxjCR0ee4ccSJOD7lmBpaYkgQVDw0ZFn%2BEkJLhoDcePj465WqxEkyCd8dIlOrTk12X%2FMhZ6TQPDBvBmKBFevXnVDQ0PWEvwTzYxH%2BDO4hiEEdIAumPD9S7C6uurSsry8TJaADx8dpAWd%2BYefnr%2BsJSiVShQJAoaPzuzhg%2B1X5s%2BcSHDMAP6xXMAH0xahSnDt2jW3c%2BdOHxIc7wL%2BcWv4WOPKygoTPl%2BCarXq0nL9%2BnXPEvDhY41pQSd8%2BOn53VqCsbExigQZho9O7OGDXSKSQPBDkODGjRtu165d1qV8iOabLeDj7z4YQsAasBYa%2FCAkqFQqLi03b970LIF%2F%2BFhDSrBmAnyb%2FGotwejoKEUCInys2R4%2B2LQXSSD4gUhw69YtNzw8bF3avxhDCLhH3CsTfvgSvH%2F%2F3qXl9u3b5hJYw8c9pgRr8gefnJ%2BtARw5csS9e%2FfORgI%2BfKwFa7KHj%2B4JkQSCz5fgzp07bmRkhA0f94B7YcLPvwRv3751abl79y4AUOHjHlKCeybB5%2BdHYwB4Br5NCfjwcc%2F28NGtfSRB%2BPAlwb1799zu3bt9w8c1cC0mfEnw5s0bl5b79%2B8DkFf4uEZacE%2BCn54frEEcOnTIvX792kACE%2Fi4F9yTPXx0l5PMEyQIGz466zyS4MGDB27Pnj3dQsBn4LOyDF8SvHr1yqXl4cOHANgVfHxGSnBNwe8w31uXdvDgwVYSWMPHNe3ho5seyRxBgmzDRyf%2BIgkePXrk9u7d2woCfgY%2FGzJ8SfDy5UuXlsePHwPwlvDxMynBZwq%2Bp3xrvRHlgQMH3IsXL7aSoC34%2BCx8pv1Gjlg7oswSJGDDnyUCkARPnjxx%2B%2Fbtw%2BDPeYYvCZ4%2Ff%2B7S8vTp0%2BakBP9G8HNyFI3bv3%2B%2Fe%2FbsmfvK4Gfxb%2FgHOthHEgi%2BJBB8CSABBF8SCD5NAkX%2FDeRH3wZ%2B%2BiKI%2BS2goq%2BCFf0yyH%2F062D9OlhPBX3tAyFhPw0k%2BHokTA%2BF6qFQPRaux8L1dpDViyHZfitI8PVqmF4O1cuhej1cr4drl5Dt2iBCu4NsFW0RIwl%2BIsLPtwTo1ibaJk7bxIW%2FW2hmNorULqHaKranJfiFBF%2BbRaN7QrRdvLaLp5waEsyBETotREfG5FqC3zIKX4dGgY1NdGycjo3jnx6am4MjdWqojo4NWoI%2FAoWvw6PBLhn%2B8fE4J%2F9%2F0fHx6IR5fDwf%2FsrKCgE%2BR4Ll5WWCBBmGj0KGhoZ8wJ8pdJ8ZYwmw1kxL8HdO4UsCsG2RC9bwx8fHXa1Wo8EPVAJ0hu58SADGfPhLS0s%2B4G8k4NtLsGEsAbogSECGPzg46AP%2BdMF%2Fpo0lQBdUCS72LHxJcNH8rZ2JiQlXr9dp8HMqATpFt97ePpr3DX9xcdEH%2FPXP4ZMkWLeEsmPHDnTlXYIYfpx5n%2FAHBgZ8wJ8q8DNlLAG68iwBWKfnfIfP7VPh96AE3bx3cN58946%2Bvj5XLpcp8HtQAnSNzi13IbGXYGFhwQf8tZbw%2BRKsGUuALk3he5cA8IvFog%2F4k4XsZ9JaAnSJTv3DT%2Ba7aDbblaC%2Fv58AP9cSoNNO4G%2BCIWUXTz788CXg70bKl6BuAJ8tQZ0NP1QJAP9oIfxgDXUWfIIEHPiSIIZPONBB8C0k4B9IwZeg5h0%2BX4IaAX4QEqxGUyrkPyWs1Rw%2BKWchAQ2%2BJNhsMiDnDCTYdviSYLPZfRy%2BBAbwJQEBPkuCajRjBQUdVG3g83M6moY3%2BJKg0ew44zkFCczhS4JGs1uDMCWotIQvCSp%2B4PMlAPzRlgAUdFSxgc%2FPSUjQMXxJ0Gh2GHhOdAhfEqA7z%2FkPEbqM60EUfUYAAAAASUVORK5CYII%3D)](https://www.nuget.org/packages/xunit.runner.visualstudio) | `xunit.runner.visualstudio` | `3.1.5` | Test discovery and execution |

## ⚙️ Build automation

- **WinUI**: a commit containing `[build-action]` builds and uploads a Windows artifact retained for 7 days; on `main`, `[build-release]` also creates the matching `v<version>` tag and GitHub Release.
- **WebUI**: a push to `main` builds and deploys to GitHub Pages when it changes the WebUI, the Pages workflow, or version configuration and the final commit includes `[pub-page]`.

See [.github/workflows/ci.md](.github/workflows/ci.md) for the full triggers, pipeline stages, and versioning rules.

<a id="legal-notice"></a>

## ⚖️ Scope and legal notice

This project is a local viewer, not an asset exporter, editor, or redistribution tool. Neither the repository nor its Releases contain game binaries, models, textures, audio, levels, or other game assets. Both interfaces only read files already present on the user's machine.

This project is independent and is not affiliated with, endorsed by, sponsored by, or approved by thatgamecompany. *Sky: Children of the Light*, related names, trademarks, software, and assets belong to their respective owners. Use this project only with files you are legally permitted to access. This notice is not legal advice.
