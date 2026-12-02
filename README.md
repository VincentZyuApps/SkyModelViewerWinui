> **[【📖 English README doc】](README.en-us.md)**
> **[【📖 简体中文 README 文档】](README.md)**
> **[【📝 更新日志】](CHANGELOG.md)**

# 🔭 Sky Model Viewer

Sky Model Viewer 用于在本机索引并预览《Sky: Children of the Light》的模型资源。本仓库提供两种使用方式：适合本地开发与调试的 Three.js WebUI，以及可直接从 GitHub Releases 下载的 WinUI 3 桌面应用。

<p align="center">
  <img src="docs/images/brand/sky-model-viewer.logo.png" alt="Sky Model Viewer 标志" width="360">
</p>

## 🙏 上游项目与致谢

本项目的基础与灵感来自 **kfhammond/SkyModelViewer**：

**上游原始仓库：<https://github.com/kfhammond/SkyModelViewer>**

在此感谢原作者对 Sky 模型查看工具的开源贡献。

> **关于 Fork 关系**：本仓库独立维护。解除与上游的 fork 关系，是为了让仓库搜索、协作者展示和贡献记录更清晰；上游来源与感谢仍保留在上方。

<a id="查找-sky-安装目录"></a>

## 📂 查找 Sky 安装目录

WebUI 和 WinUI 都需要读取本机的《光·遇》安装目录。按你使用的客户端打开对应的文件夹：

**Steam 国际服**：在 Steam「库」中右键「Sky 光遇」→「管理」→「浏览本地文件」。打开的文件夹应包含 `Sky.exe` 和 `data/assets`。

![Steam 库中右键 Sky 光遇，选择管理 → 浏览本地文件](docs/images/tutorial/locate.sky-tgc-global.file.path.png)

**网易国服**：在网易发烧游戏的「我的游戏」中选中「光·遇」，点击右下角菜单 →「查看文件」。打开的文件夹应包含 `Sky.exe` 和 `pak/initial.pak`。

![网易发烧游戏中选中光·遇，点击右下角菜单 → 查看文件](docs/images/tutorial/locate.sky-netease-cn.file.path.png)

文件资源管理器打开后，按 `Alt+D` 选中地址栏里的完整路径，再按 `Ctrl+C` 复制。复制的是 **`Sky.exe` 所在的文件夹**，不是 `Sky.exe` 本身，也不是 `data` 或 `pak` 子目录。

### 🪟 在 WinUI 中选择 `Sky.exe`

在 WinUI 中点击 **选择 Sky 安装目录**。在「寻找 Sky.exe」窗口中按 `Alt+D` 选中地址栏，按 `Ctrl+V` 粘贴刚复制的路径，再按 `Enter` 跳转。

**Steam 国际服**：在 `Sky Children of the Light` 安装目录中选中 `Sky.exe`，点击 **打开**。

![WinUI 寻找 Sky.exe 弹窗：在 Steam 国际服安装目录中选中文件并点击打开](docs/images/tutorial/exporer.find.sky-tgc-global.exe.png)

**网易国服**：在网易客户端的 `sky` 安装目录中选中 `Sky.exe`，点击 **打开**。

![WinUI 寻找 Sky.exe 弹窗：在网易国服安装目录中选中文件并点击打开](docs/images/tutorial/exporer.find.sky-netease-cn.exe.png)

## 🎛️ 在双端预览服装质感

打开 **渲染设置 → 模型比例**，保持高度不变，分别调整宽度 X 和厚度 Z。**默认比例**：WebUI 为 122% / 105%，WinUI 为 112% / 105%；**原始比例** 均为 100% / 100%。在 **视角与辅助** 中可居中查看前、后、左、右、上、下六个方向，也可开关方向箭头及反转旋转。

加载带贴图的模型并切到 **贴图**：光照预设的 **默认** 独占首行，可调明暗、冷暖与灯位。中间两行分别为 **白天冷色 / 白天暖色** 和 **夜晚冷色 / 夜晚暖色**；四种场景光都可调布料柔化、逆光透射和曝光。最后一行的 **自定义** 可找回本次运行中的手动调整。切换 **原始贴图（无光照）** 不会丢失这些参数。

想对比袖口的透光效果？选择 **夜晚冷色**，将 **逆光透射** 从初始的 **35%** 调至 **0%** 再调回。只有已确认薄布区域的模型会响应透射；它不会让衣服变透明。

目前已核对 **Ivory Overalls** 的袖子与裤脚、**Rainbow Dark** 的布边与腰带、**Rainbow Light** 的上衣区域。其他模型或缺少对应遮罩时，只有逆光透射不生效，仍可调节柔化和曝光。这只改变预览，不会修改本地资源，也不复现游戏中的场景光照。

渲染设置只在本次运行中保留，刷新 WebUI 或重启 WinUI 后恢复默认。主题、字体、语言、客户端路径等偏好继续记住，见 [设置记忆指南](docs/guide/settings-persistence.md)。

## 🌐 WebUI：本机运行或静态部署

WebUI 支持通过本机 Vite 开发服务器运行，也可以构建为纯静态页面部署（例如 GitHub Pages）。项目不提供包含游戏模型或贴图的网页构建包，所有模型与贴图均由用户从本机客户端读取。

要求：

- Node.js 与 npm。
- 支持 File System Access API 的 Chromium 系浏览器，例如 Microsoft Edge 或 Google Chrome。
- 用户本人合法安装的 Steam 版或网易国服《Sky: Children of the Light》。

> [!IMPORTANT]
> 目录选择依赖 File System Access API，目前仅 Chrome / Edge 等 Chromium 浏览器支持；Firefox 与 Safari 不支持 `showDirectoryPicker`，会直接提示目录选择失败。WebUI 暂不支持 Firefox，请改用 Chromium 浏览器或 WinUI 桌面版。

```powershell
git clone https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui.git
cd SkyModelViewerWinuiAndWebui/SkyModel.Webui
npm install
npm run dev
```

打开终端显示的 `http://127.0.0.1:62019/` 或下方的 GitHub Pages 在线版，点击 **选择 Sky 安装目录**。在弹出的窗口中按 `Alt+D`，用 `Ctrl+V` 把[复制好的安装路径](#查找-sky-安装目录)粘贴到地址栏，按 `Enter` 跳转，再点击 **选择文件夹**。如果浏览器提示授权，请允许读取该文件夹。

WebUI 会按客户端类型自动选择资源读取方式：Steam 直接读取 `data/assets`，网易国服读取 `pak/*.pak`（标准 ZIP）。网页会在浏览器本地分别记住国际服和国服目录；左侧「恢复国际服 / 恢复网易国服」可切换，启动时默认恢复上次使用的客户端，浏览器可能在刷新或重启后要求重新授权。

WebUI 提供白模、颜色、线框、三栏左右和三栏上下五种视图，以及方向箭头、主题切换和接近 Blender 习惯的视图控制。颜色模式会从本机材质定义解析贴图，并在浏览器中解码支持的 KTX/BC4/BC7 数据。

本地图标：Steam 客户端从 `UIPackedAtlas.lua` 与 `UIPackedAtlas*.ktx` 提取暖色物品图标；网易国服从 pak 内 `UIPackedAtlas.lua.luac` 解析同款图标映射。二者都只读取本机资源，不依赖远程图标服务。

<a id="github-pages"></a>

### 🚀 GitHub Pages

在线入口：<https://vincentzyuapps.github.io/SkyModelViewerWinuiAndWebui/>

该页面只托管查看器代码，不包含游戏模型或贴图；仍需使用 Chrome / Edge 在本地选择 Sky 安装目录。

> WebUI · Three.js / WebGL ↓ 猫头鹰发型白模预览

![WebUI Three.js/WebGL 猫头鹰发型白模预览](docs/images/preview/preview.webui.threejs.webgl.owl-hair.png)

> WebUI · Three.js / WebGL ↓ 向日葵花盆颜色预览

![WebUI Three.js/WebGL 向日葵花盆颜色预览](docs/images/preview/preview.webui.threejs.webgl.sunflower-pot.png)

> WebUI · Three.js / WebGL ↓ Kizuna AI TV 线框预览

![WebUI Three.js/WebGL Kizuna AI TV 线框预览](docs/images/preview/preview.webui.threejs.webgl.kizunaai-tv.png)

> WebUI · Three.js / WebGL ↓ 彩虹斗篷三栏左右预览

![WebUI Three.js/WebGL 彩虹斗篷三栏左右预览](docs/images/preview/preview.webui.threejs.webgl.rainbow-cape.png)

> WebUI · Three.js / WebGL ↓ 鹿头三栏上下预览

![WebUI Three.js/WebGL 鹿头三栏上下预览](docs/images/preview/preview.webui.threejs.webgl.deer-head.png)

> WebUI · Three.js / WebGL ↓ 本地图标面板预览

![WebUI Three.js/WebGL 本地图标面板预览](docs/images/preview/preview.webui.threejs.webgl.icons.png)

调试日志默认关闭。需要排查问题时仍通过开发命令启用：

```powershell
npm run dev -- --debug-console-log --debug-file-log --console-log-level=debug --file-log-level=trace
```

文件日志按 10 MiB 轮转并仅保留最新 5 份；目录可通过 `--log-dir`、`SKYMODEL_LOG_DIR` 或本机的 `temp/private/path.md` 配置。

## 🪟 WinUI 应用：从 Releases 下载

1. 打开 [GitHub Releases](https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui/releases)。
2. **安装版**：运行 `SkyModelViewer-<版本>-win-x64-setup.exe`。首次可选择当前用户可写的空目录，无需管理员权限；安装完成页可勾选创建桌面快捷方式，也可从开始菜单启动。后续安装包自动找到原目录并覆盖升级，保留 `settings.yaml` 和日志。
3. **便携版**：也可以下载 `SkyModelViewer-<版本>-win-x64.zip`，完整解压后运行 `SkyModel.Viewer.exe`。安装器不会扫描或接管手动解压的目录。两种文件的摘要可在 Release 页面查看。
4. 在应用中点击 **选择 Sky 安装目录**。在「寻找 Sky.exe」窗口中按 `Alt+D`，用 `Ctrl+V` 把[复制好的安装路径](#查找-sky-安装目录)粘贴到地址栏，按 `Enter` 跳转。选中 `Sky.exe` 并点击 **打开**，应用会自动开始索引。

WinUI 应用会把 Sky 路径和 `跟随系统`、`浅色模式`、`深色模式`主题设置保存到可执行文件同级的 `settings.yaml`；首次运行且文件不存在时默认使用 `跟随系统` 并自动创建。

WinUI 端同样支持 Steam 国际服与网易国服：两套目录会分别保存在 `settings.yaml`，启动时按上次使用的客户端自动恢复，也可用左侧按钮手动切换。模型列表支持分页、按图标筛选，并可从本地图标面板复制 JSON、复制图片或下载 PNG。

> WinUI 3 · Vortice / Direct3D 11 ↓ 猫头鹰发型白模预览

![WinUI Vortice/D3D11 猫头鹰发型白模预览](docs/images/preview/preview.winui.vortice.d3d11.owl-hair.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ 向日葵花盆颜色预览

![WinUI Vortice/D3D11 向日葵花盆颜色预览](docs/images/preview/preview.winui.vortice.d3d11.sunflower-pot.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ Kizuna AI TV 线框预览

![WinUI Vortice/D3D11 Kizuna AI TV 线框预览](docs/images/preview/preview.winui.vortice.d3d11.kizunaai-tv.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ 彩虹斗篷三栏左右预览

![WinUI Vortice/D3D11 彩虹斗篷三栏左右预览](docs/images/preview/preview.winui.vortice.d3d11.rainbow-cape.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ 鹿头三栏上下预览

![WinUI Vortice/D3D11 鹿头三栏上下预览](docs/images/preview/preview.winui.vortice.d3d11.deer-head.png)

> WinUI 3 · Vortice / Direct3D 11 ↓ 本地图标面板预览

![WinUI Vortice/D3D11 本地图标面板预览](docs/images/preview/preview.winui.vortice.d3d11.icons.png)

## 🧰 技术栈与依赖

技术栈和直接依赖按查看器分组，不列出传递依赖。点击徽章可打开官方文档或对应的包页面。

### 🌐 WebUI

| 徽章 | 技术或包 | 版本或兼容范围 | 用途 |
| --- | --- | --- | --- |
| [![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white)](https://www.typescriptlang.org/docs/) | TypeScript | `~6.0.2` | WebUI 编程语言、类型检查与编译 |
| [![Three.js](https://img.shields.io/badge/Three.js-r185-000000?logo=threedotjs&logoColor=white)](https://threejs.org/docs/) | Three.js | `^0.185.1` | 场景、材质、相机与交互控制 |
| [![WebGL](https://img.shields.io/badge/WebGL-2.0-990000?logo=webgl&logoColor=white)](https://www.khronos.org/webgl/) | WebGL | 2.0 | 浏览器 GPU 渲染 |
| [![File System Access API](https://img.shields.io/badge/File%20System-Access%20API-4285F4?logo=googlechrome&logoColor=white)](https://developer.chrome.com/docs/capabilities/web-apis/file-system-access) | File System Access API | Chromium | 读取用户授权的本机 Sky 安装目录 |
| [![three](https://img.shields.io/badge/three-r185-000000?logo=threedotjs&logoColor=white)](https://www.npmjs.com/package/three) | `three` | `^0.185.1` | Three.js 3D 渲染 |
| [![LXGW WenKai](https://img.shields.io/badge/LXGW%20WenKai-1.0.1-4B5563.svg?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAExElEQVR42s2WW2xVVRCG%2FzmnUEq5tIUgCigkBrlUtCqirYZIJAaJxKjxwUtiRMVoeDDRBw3GiAkqhgeNBngwBgiG%2BCAX0TdjQ2psFBQIXqHeLREQCqUUSk8%2FH%2Fx33N3sU6ovupKTddbas9bMmn9m%2FpH%2B4xHpBRCSCpKQVCvpuNdVkqoljZA0WlKNpDGSRkmq829sap7iMw9K2iopIqIvz4CKftZEIKkEFCRtlzTBRtZY%2BWBHh6TTkuZLek9SEej1wwoRUernASAiAqBO0gxJn0taJOl1SWckHZV0xPNvkuolzfX3bVb4h%2BfOtIJBQQBUREQvsFLSU5JmR8TOcoeApyWtkLRY0geSxtlDdYZuTAqa2pQHC5LeiIhN5TywU1KDpNWS%2BnwwwTnBfqT3iv8AkgT%2FgqSWiLjxnCAEpkj6RtJQb5Xs%2Fh7PpyV1GYpJDrT3JX0mqd0QnJDUadmzPtvtucVnro2I3XlufZS%2FxjpgKvAwcAdwOTAqI7vSslcDNcAm4GXgMeBWYAZQTMk%2FbvkHvC7mGdBioTnASKCPv0cPsA94DigAb3q%2FCZgNtAHd9B%2BHgQo%2FBuCZJN7ylDcBJeAnoMp7I4BZwH3AGuAXoNnfNvjSuZl7hgDT7YnlwDBgN7C8nPJkY5UD5J2I6AYWOh3bJO1zLi91XEjSMAfWMWC1pJsl7bf8HkmtnislLY6IXUAhInrLpdU64HvgMrttDeeOQ46TAPZ77yrgCaAVaM%2FIb3dBy8c8x4jKzLrOwbQIeAH4AnjI314EDgCTciCoNwTX%2FZtCNM%2B5vj0iejKXV7kGHLVsg6Thkg57f7ihGWYeuFDSRU7LtRFxOKk3uVxgIprqItQGdKcqWLWkIc7p74DbvW4ZZCH6WdJ6F6%2FePA8UIqIPmOngkYOq078Tkk5KutOvq4%2BIL4HbJDVJOiXpmLmgwyzaKWmLvTA9Ig4kevLwT4Kl3gG0I0cmgFPO%2BRhETI1w%2Ffg05eGydByZ%2BUyObIPTqtW8camke8yO1eaLGpPPaEmTDVMdUCupY8AYyKyvBD406VSnFBQk3QDUmBcecc%2BQHWcNxV7LTYiIY%2Fb0gAYk%2BTranN%2FlX7ukr1P4VkbEQUkTgakmm073Aj1lUy4H%2F6wBiXUfRcQt58G4SdLFjvBRNrrWTU3yS7JnfURszgvCch4YD9yVyu9q%2F58p6VtJz%2FvitwewsZS6b6KkzQMVomJElIBGSR8PIq8bI%2BITYJakux2Ie80PJ9wzNEraYPmmiNgzUBoWPV%2FvNNwFLABuAq4xw00GxprhKkzLAfxo%2BfGp%2B8a5VAMsPS8fpAxo9KF382SAicAVSe0AhgLP%2BsxJYKFlvvLe2rI9QBkD5vpgp192CDjuZiPdoLyUvhi4F%2FgVOOsZ4DV%2FGzrQ67OWFVLZ0CHpYCoVu7zXJWmvczqcXhuBaZKWperCEeCCiPg99dAKxwn9ClKOB7YOtt0FGoBmn2sDnjR1J7C8Csw%2B3yWJKxfY1ZsdYEOMfdGBl240pwEbU7C8AoxJegtgCfBD6vtOYJkb2apyBixOB2FGYdiQecAWG3oIWAFckr0r6SGA%2B4EdmW6p%2BRw2tIJpduNbGWiSeYkjfKM7pcq04oTxfFdFRsccYJWNma%2F%2Fy%2FgTYje8Sl9pV4AAAAAASUVORK5CYII%3D)](https://www.npmjs.com/package/@free-fonts/lxgw-wenkai) | `@free-fonts/lxgw-wenkai` | `^1.0.1` | 全局霞鹜文楷字体 |
| [![Lucide](https://img.shields.io/badge/Lucide-1.34-F56565?logo=lucide&logoColor=white)](https://www.npmjs.com/package/lucide) | `lucide` | `^1.34.0` | 界面图标 |
| [![lz4js](https://img.shields.io/badge/lz4js-0.2.0-1F6FEB.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHJlY3Qgd2lkdGg9IjIwIiBoZWlnaHQ9IjUiIHg9IjIiIHk9IjMiIHJ4PSIxIiAvPjxwYXRoIGQ9Ik00IDh2MTFhMiAyIDAgMCAwIDIgMmgxMmEyIDIgMCAwIDAgMi0yVjgiIC8%2BPHBhdGggZD0iTTEwIDEyaDQiIC8%2BPC9zdmc%2B)](https://www.npmjs.com/package/lz4js) | `lz4js` | `^0.2.0` | LZ4 数据解压缩 |
| [![texture2ddecoder-wasm](https://img.shields.io/badge/texture2ddecoder--wasm-1.2.2-654FF0?logo=webassembly&logoColor=white)](https://www.npmjs.com/package/texture2ddecoder-wasm) | `texture2ddecoder-wasm` | `1.2.2` | BC4 / BC7 纹理解码 |
| [![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white)](https://www.npmjs.com/package/typescript) | `typescript` | `~6.0.2` | 类型检查与源码编译 |
| [![@types/three](https://img.shields.io/badge/types%2Fthree-0.185.4-3178C6?logo=typescript&logoColor=white)](https://www.npmjs.com/package/@types/three) | `@types/three` | `^0.185.4` | Three.js 类型定义 |
| [![Vite](https://img.shields.io/badge/Vite-8.2-646CFF?logo=vite&logoColor=white)](https://www.npmjs.com/package/vite) | `vite` | `^8.2.2` | 本地开发服务器与生产构建 |
| [![Vitest](https://img.shields.io/badge/Vitest-3.2-6E9F18?logo=vitest&logoColor=white)](https://www.npmjs.com/package/vitest) | `vitest` | `3.2.4` | 单元测试 |

### 🪟 WinUI

| 徽章 | 技术或包 | 版本或目标 | 用途 |
| --- | --- | --- | --- |
| [![C# and .NET](https://img.shields.io/badge/C%23-.NET%2010-512BD4?logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/) | C# / .NET | Viewer `.NET 10` / Core `.NET 9` | 桌面应用与模型解析核心 |
| [![WinUI 3](https://img.shields.io/badge/WinUI-3-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI%2BPHBhdGggZmlsbD0iI0YyNTAyMiIgZD0iTTEgMWgxMHYxMEgxeiIvPjxwYXRoIGZpbGw9IiM3RkJBMDAiIGQ9Ik0xMyAxaDEwdjEwSDEzeiIvPjxwYXRoIGZpbGw9IiMwMEE0RUYiIGQ9Ik0xIDEzaDEwdjEwSDF6Ii8%2BPHBhdGggZmlsbD0iI0ZGQjkwMCIgZD0iTTEzIDEzaDEwdjEwSDEzeiIvPjwvc3ZnPg%3D%3D)](https://learn.microsoft.com/en-us/windows/apps/winui/winui3/) | WinUI 3 | Windows App SDK `2.4.0` | Windows 11 Fluent 桌面界面 |
| [![Direct3D 11](https://img.shields.io/badge/Direct3D-11-107C10.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZlcnNpb249IjEuMSIgdmlld0JveD0iNjQwIDg2IDE0NCAxNzkiIGZpbGw9IiNGRkZGRkYiPjxwYXRoIGQ9Ik03ODMuNTgxLDI2NC4yNDJoLTI1LjQyNmwtNDAuOTI4LTY4LjA4OGMtMS4yNC0yLjA2Ni0yLjYwNC01LjAwMi00LjA5Mi04LjgwN2gtMC40OTZjLTAuODI4LDEuOTA0LTIuMjMyLDQuODM4LTQuMjE3LDguODA3ICBsLTQyLjE2OCw2OC4wODhoLTI1LjU0OWw1OS41MzEtODkuNDJsLTU0LjgxOC04OC40MjloMjUuNTQ5bDM2LjMzOCw2Mi41MDdjMi4zOTgsNC4xMzcsNC41MDYsOC4yNyw2LjMyNiwxMi40MDJoMC40OTYgIGMyLjY0NS01LjQ1Nyw0Ljk2MS05Ljc1NCw2Ljk0NS0xMi44OThsMzcuODI2LTYyLjAxMWgyMy45MzhsLTU1LjkzNiw4OC4xODFMNzgzLjU4MSwyNjQuMjQyeiIgLz48L3N2Zz4%3D)](https://learn.microsoft.com/en-us/windows/win32/direct3d11/atoc-dx-graphics-direct3d-11) | Direct3D 11 | D3D11 | 原生 GPU 模型渲染 |
| [![HLSL](https://img.shields.io/badge/HLSL-Shader%20Model%205-5C2D91.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZlcnNpb249IjEuMSIgdmlld0JveD0iNjQwIDg2IDE0NCAxNzkiIGZpbGw9IiNGRkZGRkYiPjxwYXRoIGQ9Ik03ODMuNTgxLDI2NC4yNDJoLTI1LjQyNmwtNDAuOTI4LTY4LjA4OGMtMS4yNC0yLjA2Ni0yLjYwNC01LjAwMi00LjA5Mi04LjgwN2gtMC40OTZjLTAuODI4LDEuOTA0LTIuMjMyLDQuODM4LTQuMjE3LDguODA3ICBsLTQyLjE2OCw2OC4wODhoLTI1LjU0OWw1OS41MzEtODkuNDJsLTU0LjgxOC04OC40MjloMjUuNTQ5bDM2LjMzOCw2Mi41MDdjMi4zOTgsNC4xMzcsNC41MDYsOC4yNyw2LjMyNiwxMi40MDJoMC40OTYgIGMyLjY0NS01LjQ1Nyw0Ljk2MS05Ljc1NCw2Ljk0NS0xMi44OThsMzcuODI2LTYyLjAxMWgyMy45MzhsLTU1LjkzNiw4OC4xODFMNzgzLjU4MSwyNjQuMjQyeiIgLz48L3N2Zz4%3D)](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl) | HLSL | Shader Model 5.0 | 顶点与像素着色器 |
| [![Windows App SDK](https://img.shields.io/badge/Windows%20App%20SDK-2.4.0-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI%2BPHBhdGggZmlsbD0iI2ZmZiIgZD0iTTAgMGgxMS4zNzd2MTEuMzcySDB6TTEyLjYyMyAwSDI0djExLjM3MkgxMi42MjN6TTAgMTIuNjIzaDExLjM3N1YyNEgwek0xMi42MjMgMTIuNjIzSDI0VjI0SDEyLjYyM3oiLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Microsoft.WindowsAppSDK) | `Microsoft.WindowsAppSDK` | `2.4.0` | WinUI 3 应用模型与运行时 |
| [![Vortice Direct3D11](https://img.shields.io/badge/Vortice.Direct3D11-3.8.3-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHBhdGggZD0iTTIxIDRIMyIgLz48cGF0aCBkPSJNMTggOEg2IiAvPjxwYXRoIGQ9Ik0xOSAxMkg5IiAvPjxwYXRoIGQ9Ik0xNiAxNmgtNiIgLz48cGF0aCBkPSJNMTEgMjBIOSIgLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Vortice.Direct3D11) | `Vortice.Direct3D11` | `3.8.3` | Direct3D 11 托管绑定 |
| [![Vortice D3DCompiler](https://img.shields.io/badge/Vortice.D3DCompiler-3.8.3-5C2D91.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHBhdGggZD0iTTIxIDRIMyIgLz48cGF0aCBkPSJNMTggOEg2IiAvPjxwYXRoIGQ9Ik0xOSAxMkg5IiAvPjxwYXRoIGQ9Ik0xNiAxNmgtNiIgLz48cGF0aCBkPSJNMTEgMjBIOSIgLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Vortice.D3DCompiler) | `Vortice.D3DCompiler` | `3.8.3` | HLSL 着色器编译 |
| [![Vortice WinUI](https://img.shields.io/badge/Vortice.WinUI-3.8.3-0078D4.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHBhdGggZD0iTTIxIDRIMyIgLz48cGF0aCBkPSJNMTggOEg2IiAvPjxwYXRoIGQ9Ik0xOSAxMkg5IiAvPjxwYXRoIGQ9Ik0xNiAxNmgtNiIgLz48cGF0aCBkPSJNMTEgMjBIOSIgLz48L3N2Zz4%3D)](https://www.nuget.org/packages/Vortice.WinUI) | `Vortice.WinUI` | `3.8.3` | D3D 交换链与 WinUI 桥接 |
| [![YamlDotNet](https://img.shields.io/badge/YamlDotNet-16.3-CB171E?logo=yaml&logoColor=white)](https://www.nuget.org/packages/YamlDotNet) | `YamlDotNet` | `16.3.0` | `settings.yaml` 配置读写 |
| [![K4os LZ4](https://img.shields.io/badge/K4os.LZ4-1.3.8-1F6FEB.svg?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCIgZmlsbD0ibm9uZSIgc3Ryb2tlPSIjRkZGRkZGIiBzdHJva2Utd2lkdGg9IjIiIHN0cm9rZS1saW5lY2FwPSJyb3VuZCIgc3Ryb2tlLWxpbmVqb2luPSJyb3VuZCI%2BPHJlY3Qgd2lkdGg9IjIwIiBoZWlnaHQ9IjUiIHg9IjIiIHk9IjMiIHJ4PSIxIiAvPjxwYXRoIGQ9Ik00IDh2MTFhMiAyIDAgMCAwIDIgMmgxMmEyIDIgMCAwIDAgMi0yVjgiIC8%2BPHBhdGggZD0iTTEwIDEyaDQiIC8%2BPC9zdmc%2B)](https://www.nuget.org/packages/K4os.Compression.LZ4) | `K4os.Compression.LZ4` | `1.3.8` | 模型资源 LZ4 解压缩 |
| [![Microsoft .NET Test SDK](https://img.shields.io/badge/.NET%20Test%20SDK-17.14.1-512BD4?logo=dotnet&logoColor=white)](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk) | `Microsoft.NET.Test.Sdk` | `17.14.1` | .NET 测试宿主 |
| [![xUnit](https://img.shields.io/badge/xUnit-2.9.3-5C2D91.svg?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAAHLklEQVR4Xu2dbWsUVxzF91Xeh40JIiGIiAgiggiBwBJJCAQiCH3tK0VBIaUpptBCCy20tEU%2Fy36SaIyJz8%2FPz%2B5mN0ktm9s5izKWGbPu7v%2FmzJ09B%2F4gGHfmnt%2FvjZuZewvbkBPRjBbajTLa7C7wnIymEU2lbQkEH501mh0GmlMf4TtMmxIIftxbA12GDv9zCca%2BCEAZ%2Bxy%2BpQR8%2BPFUvyiB4Fdj6GFKcDoB30ICwY8lQMcZzZloNmPIphIIfjyb6Dps%2BPGsRlPqYfgldBDDJUjAgC8JkvBDleBsAr5PCQQ%2FKQEYkHIuAd%2B%2FBIKfLsE5GnzjqUVzNMfwsbZaDI8vAR9%2BcuooKqfw6wawqRLMJuBzJRD8pASzBPhcCQQ%2FKQEPvr0EkwHDnzSAz5Yghk%2BaNRQZKPw1A5hUCebahd%2FX1%2Bf6%2B%2FsJEuQaPjpFt51IMNcNfNcu%2FHK57BYWFlyxWCRIkEv46BKdottOJMDMbRv8T7l8%2BbIbGBjwIcFUhuFPWcNHh5cuXXIfYy%2BBPfw4i4uLPiRYR9EZhb9uDR8dxvEvwflOoBw%2BfNjV63WHUCXIP3wEXaPzDrsD4%2FTMdwNlYmKCIkEPwkfX3XY33wK%2BvQRXrlxxg4OD1hJsRDNNhI9rbxjCR0ee4ccSJOD7lmBpaYkgQVDw0ZFn%2BEkJLhoDcePj465WqxEkyCd8dIlOrTk12X%2FMhZ6TQPDBvBmKBFevXnVDQ0PWEvwTzYxH%2BDO4hiEEdIAumPD9S7C6uurSsry8TJaADx8dpAWd%2BYefnr%2BsJSiVShQJAoaPzuzhg%2B1X5s%2BcSHDMAP6xXMAH0xahSnDt2jW3c%2BdOHxIc7wL%2BcWv4WOPKygoTPl%2BCarXq0nL9%2BnXPEvDhY41pQSd8%2BOn53VqCsbExigQZho9O7OGDXSKSQPBDkODGjRtu165d1qV8iOabLeDj7z4YQsAasBYa%2FCAkqFQqLi03b970LIF%2F%2BFhDSrBmAnyb%2FGotwejoKEUCInys2R4%2B2LQXSSD4gUhw69YtNzw8bF3avxhDCLhH3CsTfvgSvH%2F%2F3qXl9u3b5hJYw8c9pgRr8gefnJ%2BtARw5csS9e%2FfORgI%2BfKwFa7KHj%2B4JkQSCz5fgzp07bmRkhA0f94B7YcLPvwRv3751abl79y4AUOHjHlKCeybB5%2BdHYwB4Br5NCfjwcc%2F28NGtfSRB%2BPAlwb1799zu3bt9w8c1cC0mfEnw5s0bl5b79%2B8DkFf4uEZacE%2BCn54frEEcOnTIvX792kACE%2Fi4F9yTPXx0l5PMEyQIGz466zyS4MGDB27Pnj3dQsBn4LOyDF8SvHr1yqXl4cOHANgVfHxGSnBNwe8w31uXdvDgwVYSWMPHNe3ho5seyRxBgmzDRyf%2BIgkePXrk9u7d2woCfgY%2FGzJ8SfDy5UuXlsePHwPwlvDxMynBZwq%2Bp3xrvRHlgQMH3IsXL7aSoC34%2BCx8pv1Gjlg7oswSJGDDnyUCkARPnjxx%2B%2Fbtw%2BDPeYYvCZ4%2Ff%2B7S8vTp0%2BakBP9G8HNyFI3bv3%2B%2Fe%2FbsmfvK4Gfxb%2FgHOthHEgi%2BJBB8CSABBF8SCD5NAkX%2FDeRH3wZ%2B%2BiKI%2BS2goq%2BCFf0yyH%2F062D9OlhPBX3tAyFhPw0k%2BHokTA%2BF6qFQPRaux8L1dpDViyHZfitI8PVqmF4O1cuhej1cr4drl5Dt2iBCu4NsFW0RIwl%2BIsLPtwTo1ibaJk7bxIW%2FW2hmNorULqHaKranJfiFBF%2BbRaN7QrRdvLaLp5waEsyBETotREfG5FqC3zIKX4dGgY1NdGycjo3jnx6am4MjdWqojo4NWoI%2FAoWvw6PBLhn%2B8fE4J%2F9%2F0fHx6IR5fDwf%2FsrKCgE%2BR4Ll5WWCBBmGj0KGhoZ8wJ8pdJ8ZYwmw1kxL8HdO4UsCsG2RC9bwx8fHXa1Wo8EPVAJ0hu58SADGfPhLS0s%2B4G8k4NtLsGEsAbogSECGPzg46AP%2BdMF%2Fpo0lQBdUCS72LHxJcNH8rZ2JiQlXr9dp8HMqATpFt97ePpr3DX9xcdEH%2FPXP4ZMkWLeEsmPHDnTlXYIYfpx5n%2FAHBgZ8wJ8q8DNlLAG68iwBWKfnfIfP7VPh96AE3bx3cN58946%2Bvj5XLpcp8HtQAnSNzi13IbGXYGFhwQf8tZbw%2BRKsGUuALk3he5cA8IvFog%2F4k4XsZ9JaAnSJTv3DT%2Ba7aDbblaC%2Fv58AP9cSoNNO4G%2BCIWUXTz788CXg70bKl6BuAJ8tQZ0NP1QJAP9oIfxgDXUWfIIEHPiSIIZPONBB8C0k4B9IwZeg5h0%2BX4IaAX4QEqxGUyrkPyWs1Rw%2BKWchAQ2%2BJNhsMiDnDCTYdviSYLPZfRy%2BBAbwJQEBPkuCajRjBQUdVG3g83M6moY3%2BJKg0ew44zkFCczhS4JGs1uDMCWotIQvCSp%2B4PMlAPzRlgAUdFSxgc%2FPSUjQMXxJ0Gh2GHhOdAhfEqA7z%2FkPEbqM60EUfUYAAAAASUVORK5CYII%3D)](https://www.nuget.org/packages/xunit) | `xunit` | `2.9.3` | 单元测试框架 |
| [![xUnit runner](https://img.shields.io/badge/xUnit%20runner-3.1.5-5C2D91.svg?logo=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAIAAAACACAYAAADDPmHLAAAHLklEQVR4Xu2dbWsUVxzF91Xeh40JIiGIiAgiggiBwBJJCAQiCH3tK0VBIaUpptBCCy20tEU%2Fy36SaIyJz8%2FPz%2B5mN0ktm9s5izKWGbPu7v%2FmzJ09B%2F4gGHfmnt%2FvjZuZewvbkBPRjBbajTLa7C7wnIymEU2lbQkEH501mh0GmlMf4TtMmxIIftxbA12GDv9zCca%2BCEAZ%2Bxy%2BpQR8%2BPFUvyiB4Fdj6GFKcDoB30ICwY8lQMcZzZloNmPIphIIfjyb6Dps%2BPGsRlPqYfgldBDDJUjAgC8JkvBDleBsAr5PCQQ%2FKQEYkHIuAd%2B%2FBIKfLsE5GnzjqUVzNMfwsbZaDI8vAR9%2BcuooKqfw6wawqRLMJuBzJRD8pASzBPhcCQQ%2FKQEPvr0EkwHDnzSAz5Yghk%2BaNRQZKPw1A5hUCebahd%2FX1%2Bf6%2B%2FsJEuQaPjpFt51IMNcNfNcu%2FHK57BYWFlyxWCRIkEv46BKdottOJMDMbRv8T7l8%2BbIbGBjwIcFUhuFPWcNHh5cuXXIfYy%2BBPfw4i4uLPiRYR9EZhb9uDR8dxvEvwflOoBw%2BfNjV63WHUCXIP3wEXaPzDrsD4%2FTMdwNlYmKCIkEPwkfX3XY33wK%2BvQRXrlxxg4OD1hJsRDNNhI9rbxjCR0ee4ccSJOD7lmBpaYkgQVDw0ZFn%2BEkJLhoDcePj465WqxEkyCd8dIlOrTk12X%2FMhZ6TQPDBvBmKBFevXnVDQ0PWEvwTzYxH%2BDO4hiEEdIAumPD9S7C6uurSsry8TJaADx8dpAWd%2BYefnr%2BsJSiVShQJAoaPzuzhg%2B1X5s%2BcSHDMAP6xXMAH0xahSnDt2jW3c%2BdOHxIc7wL%2BcWv4WOPKygoTPl%2BCarXq0nL9%2BnXPEvDhY41pQSd8%2BOn53VqCsbExigQZho9O7OGDXSKSQPBDkODGjRtu165d1qV8iOabLeDj7z4YQsAasBYa%2FCAkqFQqLi03b970LIF%2F%2BFhDSrBmAnyb%2FGotwejoKEUCInys2R4%2B2LQXSSD4gUhw69YtNzw8bF3avxhDCLhH3CsTfvgSvH%2F%2F3qXl9u3b5hJYw8c9pgRr8gefnJ%2BtARw5csS9e%2FfORgI%2BfKwFa7KHj%2B4JkQSCz5fgzp07bmRkhA0f94B7YcLPvwRv3751abl79y4AUOHjHlKCeybB5%2BdHYwB4Br5NCfjwcc%2F28NGtfSRB%2BPAlwb1799zu3bt9w8c1cC0mfEnw5s0bl5b79%2B8DkFf4uEZacE%2BCn54frEEcOnTIvX792kACE%2Fi4F9yTPXx0l5PMEyQIGz466zyS4MGDB27Pnj3dQsBn4LOyDF8SvHr1yqXl4cOHANgVfHxGSnBNwe8w31uXdvDgwVYSWMPHNe3ho5seyRxBgmzDRyf%2BIgkePXrk9u7d2woCfgY%2FGzJ8SfDy5UuXlsePHwPwlvDxMynBZwq%2Bp3xrvRHlgQMH3IsXL7aSoC34%2BCx8pv1Gjlg7oswSJGDDnyUCkARPnjxx%2B%2Fbtw%2BDPeYYvCZ4%2Ff%2B7S8vTp0%2BakBP9G8HNyFI3bv3%2B%2Fe%2FbsmfvK4Gfxb%2FgHOthHEgi%2BJBB8CSABBF8SCD5NAkX%2FDeRH3wZ%2B%2BiKI%2BS2goq%2BCFf0yyH%2F062D9OlhPBX3tAyFhPw0k%2BHokTA%2BF6qFQPRaux8L1dpDViyHZfitI8PVqmF4O1cuhej1cr4drl5Dt2iBCu4NsFW0RIwl%2BIsLPtwTo1ibaJk7bxIW%2FW2hmNorULqHaKranJfiFBF%2BbRaN7QrRdvLaLp5waEsyBETotREfG5FqC3zIKX4dGgY1NdGycjo3jnx6am4MjdWqojo4NWoI%2FAoWvw6PBLhn%2B8fE4J%2F9%2F0fHx6IR5fDwf%2FsrKCgE%2BR4Ll5WWCBBmGj0KGhoZ8wJ8pdJ8ZYwmw1kxL8HdO4UsCsG2RC9bwx8fHXa1Wo8EPVAJ0hu58SADGfPhLS0s%2B4G8k4NtLsGEsAbogSECGPzg46AP%2BdMF%2Fpo0lQBdUCS72LHxJcNH8rZ2JiQlXr9dp8HMqATpFt97ePpr3DX9xcdEH%2FPXP4ZMkWLeEsmPHDnTlXYIYfpx5n%2FAHBgZ8wJ8q8DNlLAG68iwBWKfnfIfP7VPh96AE3bx3cN58946%2Bvj5XLpcp8HtQAnSNzi13IbGXYGFhwQf8tZbw%2BRKsGUuALk3he5cA8IvFog%2F4k4XsZ9JaAnSJTv3DT%2Ba7aDbblaC%2Fv58AP9cSoNNO4G%2BCIWUXTz788CXg70bKl6BuAJ8tQZ0NP1QJAP9oIfxgDXUWfIIEHPiSIIZPONBB8C0k4B9IwZeg5h0%2BX4IaAX4QEqxGUyrkPyWs1Rw%2BKWchAQ2%2BJNhsMiDnDCTYdviSYLPZfRy%2BBAbwJQEBPkuCajRjBQUdVG3g83M6moY3%2BJKg0ew44zkFCczhS4JGs1uDMCWotIQvCSp%2B4PMlAPzRlgAUdFSxgc%2FPSUjQMXxJ0Gh2GHhOdAhfEqA7z%2FkPEbqM60EUfUYAAAAASUVORK5CYII%3D)](https://www.nuget.org/packages/xunit.runner.visualstudio) | `xunit.runner.visualstudio` | `3.1.5` | 测试发现与执行 |

## ⚙️ 自动构建

- **WinUI**：提交信息带 `[build-action]` 构建并上传保留 7 天的 Windows Artifact；`main` 分支带 `[build-release]` 还会创建 `v<版本>` 标签与 GitHub Release。
- **WebUI**：推送到 `main` 时，若本次推送改动了 WebUI、Pages 工作流或版本配置，且最后一条提交带 `[pub-page]`，就构建并部署到 GitHub Pages。

详细的触发词、流水线阶段与版本号规范见 [.github/workflows/ci.md](.github/workflows/ci.md)。

<a id="legal-notice"></a>

## ⚖️ 使用边界与声明

本项目是本地查看器，不是资源导出、编辑或再分发工具。仓库与 Release 均不包含游戏二进制文件、模型、贴图、音频、关卡或其他游戏资源，WebUI 与 WinUI 也只读取用户机器上已有的文件。

本项目与 thatgamecompany 无隶属、赞助、认可或合作关系。《Sky: Children of the Light》及其名称、商标、程序和资源归其权利人所有。请仅处理自己有权访问的文件；本说明不构成法律意见。
