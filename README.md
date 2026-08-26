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

![WebUI Three.js/WebGL 三栏模型预览](docs/images/preview/preview.webui.threejs.webgl.png)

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

![WinUI Vortice/D3D11 三栏模型预览](docs/images/preview/preview.winui.vortice.d3d11.png)

## ⚖️ 使用边界与声明

本项目是本地查看器，不是资源导出、编辑或再分发工具。仓库与 Release 均不包含游戏二进制文件、模型、贴图、音频、关卡或其他游戏资源，WebUI 与 WinUI 也只读取用户机器上已有的文件。

本项目与 thatgamecompany 无隶属、赞助、认可或合作关系。《Sky: Children of the Light》及其名称、商标、程序和资源归其权利人所有。请仅处理自己有权访问的文件；本说明不构成法律意见。

## ⚙️ 自动构建

提交信息包含 `[build-action]` 或 `[build action]` 时，GitHub Actions 会构建并上传保留 7 天的 Windows Artifact。`main` 分支的提交包含 `[build-release]` 或 `[build release]` 时，同一次构建还会自动创建与仓库版本一致的 `v<版本>` 标签和 GitHub Release，并将其标记为 Latest；即使 SemVer 包含预发布标识，也不会创建 GitHub Pre-release。两类标记同时存在时按 Release 处理。

WinUI 与 WebUI 共用同一产品版本。修改版本时运行 `uv run python scripts/version/bump.py <SemVer>`，提交前可用 `uv run python scripts/version/bump.py --check` 检查三处版本是否一致。
