> **[【📖 English README doc】](README.en-us.md)**
> **[【📖 简体中文 README 文档】](README.md)**

# 🔭 Sky Model Viewer

Sky Model Viewer 用于在本机索引并预览《Sky: Children of the Light》的模型资源。本仓库提供两种使用方式：适合本地开发与调试的 Three.js WebUI，以及可直接从 GitHub Releases 下载的 WinUI 3 桌面应用。

## 🌐 WebUI：克隆源码后在本机运行

WebUI 只支持从本仓库克隆源码后，通过本机 Vite 开发服务器运行。项目不提供 GitHub Pages、在线演示或包含游戏模型与贴图的网页构建包。

要求：

- Node.js 与 npm。
- 支持 File System Access API 的 Chromium 系浏览器，例如 Microsoft Edge 或 Google Chrome。
- 用户本人合法安装的 Steam 版《Sky: Children of the Light》。

```powershell
git clone https://github.com/VincentZyuApps/SkyModelViewerWinui.git
cd SkyModelViewerWinui/SkyModel.Webui
npm install
npm run dev
```

打开终端显示的 `http://127.0.0.1:62019/`，选择包含 `Sky.exe` 与 `data/assets` 的 Sky 安装目录，然后索引、筛选并渲染模型。网页会在浏览器本地记住目录句柄，但浏览器可能在刷新或重启后要求重新授权。

WebUI 提供白模、颜色、线框、三栏左右和三栏上下五种视图，以及方向箭头、主题切换和接近 Blender 习惯的视图控制。颜色模式会从本机材质定义解析贴图，并在浏览器中解码支持的 KTX/BC4/BC7 数据。

![WebUI Three.js/WebGL 彩虹斗篷三栏模型预览](docs/images/preview/preview.rainbow-cape.webui.threejs.webgl.png)

![WebUI Three.js/WebGL 向日葵花盆三栏模型预览](docs/images/preview/preview.sunflower-pot.webui.threejs.webgl.png)

调试日志默认关闭。需要排查问题时仍通过开发命令启用：

```powershell
npm run dev -- --debug-console-log --debug-file-log --console-log-level=debug --file-log-level=trace
```

文件日志按 10 MiB 轮转并仅保留最新 5 份；目录可通过 `--log-dir`、`SKYMODEL_LOG_DIR` 或本机的 `temp/private/path.md` 配置。

## 🪟 WinUI 应用：从 Releases 下载

1. 打开 [GitHub Releases](https://github.com/VincentZyuApps/SkyModelViewerWinui/releases)。
2. 下载最新的 `SkyModelViewer-<版本>-win-x64.zip`，需要时用同名 `.sha256` 文件校验下载内容。
3. 将压缩包完整解压到本地软件目录，然后运行 `SkyModel.Viewer.exe`。
4. 在应用中点击“寻找 Sky.exe”，选择 Steam 安装目录中的 `Sky.exe`，再点击“索引资源”。

WinUI 应用会把 Sky 路径和 `跟随系统`、`浅色模式`、`深色模式`主题设置保存到可执行文件同级的 `settings.yaml`；首次运行且文件不存在时会自动创建。

![WinUI Vortice/D3D11 彩虹斗篷三栏模型预览](docs/images/preview/preview.rainbow-cape.winui.vortice.d3d11.png)

![WinUI Vortice/D3D11 向日葵花盆三栏模型预览](docs/images/preview/preview.sunflower-pot.winui.vortice.d3d11.png)

## 🧰 技术栈与依赖

平台能力与直接依赖分开展示；这里只列出项目清单中显式声明的 npm 与 NuGet 包，不展开传递依赖。

### 🌐 WebUI

#### 🧱 平台与图形栈

| 徽章 | 技术 | 版本或兼容范围 | 用途 |
| --- | --- | --- | --- |
| ![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white) | TypeScript | `~6.0.2` | WebUI 编程语言、类型检查与编译 |
| ![Three.js](https://img.shields.io/badge/Three.js-r185-000000?logo=threedotjs&logoColor=white) | Three.js | `^0.185.1` | 场景、材质、相机与交互控制 |
| ![WebGL](https://img.shields.io/badge/WebGL-2.0-990000?logo=webgl&logoColor=white) | WebGL | 2.0 | 浏览器 GPU 渲染 |
| ![File System Access API](https://img.shields.io/badge/File%20System-Access%20API-4285F4?logo=googlechrome&logoColor=white) | File System Access API | Chromium | 读取用户授权的本机 Sky 安装目录 |

#### 📦 npm 运行依赖

| 徽章 | 包 | 版本 | 用途 |
| --- | --- | --- | --- |
| ![three](https://img.shields.io/badge/three-r185-000000?logo=threedotjs&logoColor=white) | `three` | `^0.185.1` | Three.js 3D 渲染 |
| ![LXGW WenKai](https://img.shields.io/badge/LXGW%20WenKai-1.0.1-4B5563) | `@free-fonts/lxgw-wenkai` | `^1.0.1` | 全局霞鹜文楷字体 |
| ![Lucide](https://img.shields.io/badge/Lucide-1.34-F56565?logo=lucide&logoColor=white) | `lucide` | `^1.34.0` | 界面图标 |
| ![lz4js](https://img.shields.io/badge/lz4js-0.2.0-1F6FEB) | `lz4js` | `^0.2.0` | LZ4 数据解压缩 |
| ![texture2ddecoder-wasm](https://img.shields.io/badge/texture2ddecoder--wasm-1.2.2-654FF0?logo=webassembly&logoColor=white) | `texture2ddecoder-wasm` | `1.2.2` | BC4 / BC7 纹理解码 |

#### 🧪 npm 开发与测试依赖

| 徽章 | 包 | 版本 | 用途 |
| --- | --- | --- | --- |
| ![TypeScript](https://img.shields.io/badge/TypeScript-6.0-3178C6?logo=typescript&logoColor=white) | `typescript` | `~6.0.2` | 类型检查与源码编译 |
| ![@types/three](https://img.shields.io/badge/types%2Fthree-0.185.4-3178C6?logo=typescript&logoColor=white) | `@types/three` | `^0.185.4` | Three.js 类型定义 |
| ![Vite](https://img.shields.io/badge/Vite-8.2-646CFF?logo=vite&logoColor=white) | `vite` | `^8.2.2` | 本地开发服务器与生产构建 |
| ![Vitest](https://img.shields.io/badge/Vitest-3.2-6E9F18?logo=vitest&logoColor=white) | `vitest` | `3.2.4` | 单元测试 |

### 🪟 WinUI

#### 🧱 平台与图形栈

| 徽章 | 技术 | 版本或目标 | 用途 |
| --- | --- | --- | --- |
| ![C# and .NET](https://img.shields.io/badge/C%23-.NET%2010-512BD4?logo=dotnet&logoColor=white) | C# / .NET | Viewer `.NET 10` / Core `.NET 9` | 桌面应用与模型解析核心 |
| ![WinUI 3](https://img.shields.io/badge/WinUI-3-0078D4?logo=windows11&logoColor=white) | WinUI 3 | Windows App SDK `2.4.0` | Windows 11 Fluent 桌面界面 |
| ![Direct3D 11](https://img.shields.io/badge/Direct3D-11-107C10) | Direct3D 11 | D3D11 | 原生 GPU 模型渲染 |
| ![HLSL](https://img.shields.io/badge/HLSL-Shader%20Model%205-5C2D91) | HLSL | Shader Model 5.0 | 顶点与像素着色器 |

#### 📦 NuGet 运行依赖

| 徽章 | 包 | 版本 | 用途 |
| --- | --- | --- | --- |
| ![Windows App SDK](https://img.shields.io/badge/Windows%20App%20SDK-2.4.0-0078D4?logo=windows&logoColor=white) | `Microsoft.WindowsAppSDK` | `2.4.0` | WinUI 3 应用模型与运行时 |
| ![Vortice Direct3D11](https://img.shields.io/badge/Vortice.Direct3D11-3.8.3-0078D4) | `Vortice.Direct3D11` | `3.8.3` | Direct3D 11 托管绑定 |
| ![Vortice D3DCompiler](https://img.shields.io/badge/Vortice.D3DCompiler-3.8.3-5C2D91) | `Vortice.D3DCompiler` | `3.8.3` | HLSL 着色器编译 |
| ![Vortice WinUI](https://img.shields.io/badge/Vortice.WinUI-3.8.3-0078D4) | `Vortice.WinUI` | `3.8.3` | D3D 交换链与 WinUI 桥接 |
| ![YamlDotNet](https://img.shields.io/badge/YamlDotNet-16.3-CB171E?logo=yaml&logoColor=white) | `YamlDotNet` | `16.3.0` | `settings.yaml` 配置读写 |
| ![K4os LZ4](https://img.shields.io/badge/K4os.LZ4-1.3.8-1F6FEB) | `K4os.Compression.LZ4` | `1.3.8` | 模型资源 LZ4 解压缩 |

#### 🧪 NuGet 开发与测试依赖

| 徽章 | 包 | 版本 | 用途 |
| --- | --- | --- | --- |
| ![Microsoft .NET Test SDK](https://img.shields.io/badge/.NET%20Test%20SDK-17.14.1-512BD4?logo=dotnet&logoColor=white) | `Microsoft.NET.Test.Sdk` | `17.14.1` | .NET 测试宿主 |
| ![xUnit](https://img.shields.io/badge/xUnit-2.9.3-5C2D91) | `xunit` | `2.9.3` | 单元测试框架 |
| ![xUnit runner](https://img.shields.io/badge/xUnit%20runner-3.1.5-5C2D91) | `xunit.runner.visualstudio` | `3.1.5` | 测试发现与执行 |

## ⚖️ 使用边界与声明

本项目是本地查看器，不是资源导出、编辑或再分发工具。仓库与 Release 均不包含游戏二进制文件、模型、贴图、音频、关卡或其他游戏资源，WebUI 与 WinUI 也只读取用户机器上已有的文件。

本项目与 thatgamecompany 无隶属、赞助、认可或合作关系。《Sky: Children of the Light》及其名称、商标、程序和资源归其权利人所有。请仅处理自己有权访问的文件；本说明不构成法律意见。

## ⚙️ 自动构建

提交信息包含 `[build-action]` 或 `[build action]` 时，GitHub Actions 会构建并上传保留 7 天的 Windows Artifact。`main` 分支的提交包含 `[build-release]` 或 `[build release]` 时，同一次构建还会自动创建与仓库版本一致的 `v<版本>` 标签和 GitHub Release，并将其标记为 Latest；即使 SemVer 包含预发布标识，也不会创建 GitHub Pre-release。两类标记同时存在时按 Release 处理。

WinUI 与 WebUI 共用同一产品版本。修改版本时运行 `uv run python scripts/version/bump.py <SemVer>`，提交前可用 `uv run python scripts/version/bump.py --check` 检查三处版本是否一致。
