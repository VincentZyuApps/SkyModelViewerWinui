# SkyModelViewer 本地开发约定

## 界面风格
- 桌面界面优先遵循 Windows 11 Fluent / WinUI 规范，再考虑自定义样式。
- 优先使用 WinUI 控件、系统字体、间距、语义图标、命令栏与 `ThemeResource` 颜色。
- 默认视觉应浅色、中性、低眩光，避免接近纯黑的页面背景与装饰性渐变。
- 主题选项固定为 `跟随系统`、`浅色模式`、`深色模式`；切换必须立即生效并持久化。
- 重复操作采用紧凑实用的布局，不堆叠装饰性卡片，也不以文字按钮替代常见图标。

## 本地路径
- 从可选的 `temp/private/path.md` 读取每台机器的路径；文件不存在时复制 `docs/agent/path.example.md`。
- SDK 与已安装工具优先使用软件路径；还原、下载、临时构建与验证输出优先使用缓存路径。
- 常见默认值为软件路径 `D:\SSoftwareFiles`、缓存路径 `E:\cache`，但以本地配置为准。
- 除非工具或任务要求，不要在 `C:` 创建缓存。

## 版本管理
- WinUI 与 WebUI 的产品版本必须保持一致，以根目录 `Directory.Build.props` 为主版本源。
- 修改版本时统一运行 `uv run python scripts/version/bump.py <SemVer>`，不要手工分别编辑版本字段。
- 提交或发布前运行 `uv run python scripts/version/bump.py --check` 校验版本一致性。
