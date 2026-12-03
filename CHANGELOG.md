# 更新日志 / Changelog

这里记录对用户可见的变化，尚未发布的改动单列在「未发布」。每个版本的完整提交记录和下载文件见 [GitHub Releases](https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui/releases)。日期使用北京时间（UTC+08:00）。

This log records user-facing changes. Changes not yet in a release are listed under Unreleased. See GitHub Releases for downloads and full commit messages. Dates use UTC+08:00.

## [0.5.1] - 2026-12-04

- **双端贴图通知：** 初次加载和切换贴图模式都显示模型名与贴图格式、尺寸；白模回退时说明是没有关联材质、找不到文件、读取失败还是解码失败。此版没有更改材质匹配规则，已知的房屋模型仍可能回退为白模。 / Both viewers report texture format and dimensions on success, or the specific fallback reason. Material matching is unchanged; some house meshes may still fall back to white.
- **模型信息对齐：** 模型名下方固定显示分类和资源相对路径，摘要统一显示顶点、三角面、UV 和贴图状态；复制模型信息和清空预览有一致的反馈。 / Both viewers keep the category and relative path under the model name, summarize vertices, triangles, UVs and texture status, and give consistent feedback when copying or clearing.
- **WebUI 国服路径：** 模型和贴图的详情及复制 JSON 显示实际来源包和原始包内条目，而不是国际服的目录前缀。 / NetEase model and texture paths in the details and copied JSON now point to their actual archive and original entry.

## [0.5.1-rc.2] - 2026-12-03

- **双端模型比例：** 高度不变，宽度 X、厚度 Z 可独立调整（50–150%）。默认 WebUI 122% / 105%、WinUI 112% / 105%；WebUI 略加宽以更接近 WinUI 默认视角下的外观。两端均可切回 100% / 100% 对照原始网格。白模、贴图、线框和三视图均实时更新。 / Both viewers now adjust width and depth independently at a fixed height. WebUI defaults to 122% / 105% for a closer visual match to WinUI (112% / 105%) under their default cameras. Both can reset to the original 100% / 100%.
- **六向取景：** 在「视角与辅助」中切到前、后、左、右、上或下方，并自动居中。三视图同步，仍可拖动旋转；方向箭头和两个反转开关也移到这里。 / Six centered, orbitable perspective views apply to all comparison panes. Axis arrows and both orbit inversion switches moved into View & guides.
- **渲染设置仅在本次运行保留：** 切换模型、客户端或收起侧栏不会重置；刷新或重启后恢复默认。主题、语言、路径等其他偏好照常记住，见 [设置记忆指南](docs/guide/settings-persistence.md)。 / Render settings stay in memory until you refresh or restart; other app preferences are still saved.
- **WebUI 箭头修复：** 横向和纵向三视图的三个子视口现在都响应方向箭头开关，切换显示模式或加载贴图后不会自行重新显示。 / The axis-arrows toggle now works in every comparison pane and stays in sync when changing modes or loading textures.
- **WebUI 侧栏滚动条：** 改为随深浅主题变化的细滚动条，轨道透明。展开「高级光照」或调整窗口高度时，滚动条出现或消失都不会挤动滑条和输入框。 / The render drawer now uses a thin, theme-matched scrollbar with a transparent track, and its controls keep the same width as the scrollbar appears or disappears.

## [0.5.0-rc.1] - 2026-12-02

- **WebUI 预览不再闪空：** 展开或收起渲染设置时，画布在调整尺寸的同一帧重绘模型，单视图和横、纵三视图都保留原有侧栏动画。 / The WebUI redraws the model in the same frame as each canvas resize, preventing blank frames during the drawer animation in single and comparison views.
- **双端补全网易国服资源：** 合并国服装扮、放置物和图集的补充数据，恢复美西螈斗篷和背饰的配色与衣柜图标，以及云音乐联动物品的图标；从本地客户端读取，无需在线获取。 / Both viewers read supplemental NetEase assets from the local client, restoring axolotl colors and wardrobe icons and Cloud Music item icons.
- **双端加入四种场景光：** 可切换白天、夜晚的冷暖预设；保留默认与自定义设置。薄布逆光仅照亮已验证的布料区域，不会让模型变透明。 / Four day/night, cool/warm presets complement Default and Custom. Experimental backlighting only brightens verified fabric regions and does not make the model transparent.
- **WinUI 字体覆盖：** 设计字体扩展到搜索、分页、滚动列表和弹层，仍可一键切回系统字体。 / The WinUI design font now covers search, paging, scrolling lists and popovers, with the system font still available.

## [0.5.0-beta.4] - 2026-12-02

- **国服装扮不再因漏读补充表而只有白模或问号。** 两端按装扮键合并通用定义与国服字段，并从通用、网易两套本地图集取图标；不依赖在线下载。 / Both viewers now resolve regional materials and icons from the local NetEase client, preserving inherited fields on shared items.
- 补上云音乐耳机和摆件使用的 BC7 图集：读取 RGB 中的灰度轮廓，而不是几乎全白的 alpha。 / The Cloud Music BC7 atlas now renders its grayscale coverage instead of an opaque tile.
- **美西螈斗篷与背饰：** 在国服打开「只显示有图标」，分别搜索 `Wing_CapeMC`、`Prop_MCAxolotl`。两件物品在缺少 KTX 方向标记时使用经过截图核对的取色方向；其他使用同一图集的衣服不受影响。 / Both axolotl wearables now use verified diffuse UVs without changing the entire atlas.
- [国服装扮与放置物逐项清单、Steam 对照和离线复现方法 / Regional inventory and reproducible audit](docs/dev/20261202/20261202.netease-extra.md)。清单区分本地文件命中与已确认外观；原本没有衣柜图标的 NPC 不补造图标。

## [0.5.0-beta.3] - 2026-12-02

- WinUI「设计字体」现在也覆盖搜索框、分页、滚动后出现的列表项、渲染设置和弹出菜单；切回系统字体立即生效，图标仍用原来的字形。 / The WinUI design-font toggle now covers inputs, pagination, virtualized items, render settings and flyouts. Switching back to the system font is immediate and preserves icon glyphs.
- 两端增加白天冷色、白天暖色、夜晚冷色、夜晚暖色四种场景光；默认和自定义各占一行。旧布料设置按原效果恢复。 / Both viewers add four day/night, cool/warm presets while preserving saved legacy cloth lighting.
- 夜晚冷色的逆光透射初始为 35%，其余场景为 0%；只作用于已核对的薄布区域，不改变透明度。 / Night · Cool starts at 35% transmission; the other scenes start at zero. Only verified fabric regions are affected.

## [0.5.0-beta.1] - 2026-12-02

- **服装质感（实验）：** 两端均可在渲染设置中选择双色光照，并用 0–100% 布料柔化强度调节暗部散射与柔和高光。原始贴图可随时对照，现有预设外观不变。 / Both viewers add an opt-in experimental cloth preset with two-tone lighting and adjustable shadow scattering and sheen. Raw texture comparison and the existing presets are unchanged.
- **已知限制：** 本版布料仍是完全不透明的预览，尚未模拟薄布逆光透射。 / The cloth preview remains opaque; light transmission through backlit fabric is not simulated in this beta.
- **双端渲染设置：** 从预览标题旁打开可收起的右侧面板，实时调整环境光、主光、曝光和整体冷暖。窄窗口改用抽屉；「原始贴图（无光照）」可检查贴图原色，不会清除光照参数。 / Both viewers offer a collapsible render-settings pane with live lighting, exposure, and overall warmth controls. Raw texture mode bypasses lighting without discarding your settings.
- **光照预设和高级设置：** 两端统一提供默认、柔光、暖光和可恢复的自定义设置。展开「高级光照」可分别控制环境光和主光的冷暖，以及调整主光角度。 / Both viewers offer matching Default, Soft light and Warm light presets and recall your last custom settings. Advanced lighting adds independent light tints and key light angles.
- **预览色彩：** 两端使用相同的贴图预览光照默认值；WebUI 按 KTX 格式识别线性与 sRGB 贴图并直接上传解码像素。预览不模拟游戏角色着色器或场景光照。 / Both viewers share textured-preview lighting defaults; WebUI now respects KTX color space and uploads decoded pixels directly. The preview does not emulate the game's avatar shaders or scene lighting.

## [0.3.6] - 2026-12-01

- **双端图标索引：** 弹窗固定每页 100 个图标，支持翻页并显示匹配总数；重新打开或修改搜索会回到第一页。 / The icon browser shows 100 icons per page, includes pagination and a total match count, and returns to the first page when reopened or filtered.
- **WebUI 版本显示：** 「关于」直接从项目版本读取并随构建打包，避免开发服务器沿用旧版本；Pages 部署前校验双端版本一致。 / About reads the project version directly at build time and no longer keeps a stale dev-server version; Pages checks that both viewers agree before deploying.
- **使用与发布文档：** 新增 Steam 与网易国服的安装目录截图教程，精简双语 README 的徽章表格；Release 提供更新亮点与完整提交记录。 / Added illustrated Steam and NetEase installation-folder instructions, consolidated the badge tables, and improved release notes with highlights and full commit messages.

## [0.3.5] - 2026-12-01

- **WinUI 安装版：** 新增 Windows x64 Setup EXE，支持选目录、原地升级并保留设置，完成页可选带 Sky Logo 的桌面快捷方式。便携 ZIP 继续提供。 / New Windows x64 installer with a custom folder, in-place upgrades that preserve settings, and an optional branded desktop shortcut. The portable ZIP is still available.
- **双端体验：** 对齐顶部操作、列表分页和预览工具栏；资源索引、模型预览、本地图标各自显示阶段进度，有可计数的工作量时显示百分比。 / Aligned the controls, paging and preview toolbar across both viewers; indexing, previews and local icons show separate progress, with percentages where work can be counted.
- **加载与文档：** WebUI 将网格解析和压缩纹理解码移到 Worker；重扫失败时保留原预览。修复中英文 README 的截图链接。 / WebUI parses meshes and decodes compressed textures in a worker; a failed rescan keeps the previous preview. Fixed screenshot links in both READMEs.

## [0.3.4] - 2026-11-30

- **双端界面：** 新增「关于」及简体中文、繁體中文、English 切换。 / Added an About panel and UI language switching between Simplified Chinese, Traditional Chinese and English on both viewers.
- **WinUI 显示：** 支持每显示器 DPI 感知，并可复制显示诊断信息。 / Added per-monitor DPI awareness and copyable display diagnostics to WinUI.

## [0.3.3] - 2026-11-30

- **双端工具与外观：** 完善客户端信息浮层（包含可读取的游戏版本）、顶部按钮、设计字体与系统字体切换。 / Improved client details (including the game version when available), top-bar controls and switching between the bundled design font and the system font.
- **WinUI：** 改进本地图标显示、模型列表滚轮和分页操作，修复部分图标缺字及每页数量文字裁切。 / Refined local icon display, model-list scrolling and pagination, fixing missing glyphs and clipped page-size values.
- **分发：** WinUI 发布随包提供设计字体；补充双端本地图标预览和构建文档。 / WinUI releases bundle the design font, and the documentation adds local icon previews and build instructions.

## [0.3.1-rc.1] - 2026-11-30

- **双端客户端支持：** 可从 Steam 国际服和网易国服读取模型，分别记住两个客户端的路径并恢复上次选择。 / Both viewers can read Steam and NetEase China models, remember their folders separately and restore the last client.
- **本地图标：** 可从本地图集解析图标，在模型列表中展示并按是否有图标筛选；WebUI 图标卡还支持复制 JSON、复制图片和下载。 / Added local atlas icons, model-list icons and icon-only filtering; WebUI icon cards can also copy JSON or images and download images.
- **WebUI 与构建：** 增加分页、紧凑列表和 GitHub Pages 构建；修复资源目录被忽略导致的 CI 缺文件问题。 / Added WebUI pagination, a denser model list and GitHub Pages builds; fixed CI builds missing ignored source assets.

## [0.2.4-beta.1] - 2026-09-02

- **双端加载反馈：** 切换模型时显示三个加载阶段，操作通知展示进度和结果，完成后自动淡出；连续操作不再被旧结果覆盖。 / Added three-stage model loading and auto-dismissing operation notifications; stale results no longer overwrite a newer selection.
- **WebUI：** 修复加载遮罩无法消失的问题，并改进 KTX 纹理上传与首帧诊断。 / Fixed a stuck loading overlay and improved KTX texture upload and first-frame diagnostics.

## [0.2.3] - 2026-09-01

- 将 0.2.3 系列升级为正式版，保留候选版的 Sky 品牌图标和紧凑列表；中英文 README 首屏加入品牌 Logo。 / Promoted the 0.2.3 release candidates to stable, retaining the Sky icons and compact list; both READMEs now feature the logo.

## [0.2.3-rc.3] - 2026-08-29

- **WinUI：** 修复便携发布包缺少标题栏品牌图片的问题，构建时检查 PNG、ICO 和 PRI。 / Fixed a missing title-bar logo in the portable WinUI build and added checks for PNG, ICO and PRI resources.
- **WebUI：** 收紧模型列表的行间距和内边距，一屏可看更多模型。 / Reduced spacing in the WebUI model list so more models fit on screen.

## [0.2.3-rc.2] - 2026-08-28

- **品牌：** 为 WinUI 应用、任务栏和标题栏，以及 WebUI 顶栏和浏览器标签页配置 Sky Logo；同时压缩顶栏占用。 / Added Sky branding to the desktop app, taskbar and title bar, and to the WebUI header and favicon; tightened the header layout.
- **开发服务：** WebUI 重复启动时能识别已有实例并提示访问地址。 / Starting the WebUI dev server again now reports the existing instance and its address.

## [0.2.2-rc.1] - 2026-08-28

- **主题：** WinUI 首次启动默认跟随系统，旧版未标记的设置迁移到新默认值；已保存的偏好适用时继续保留。 / WinUI now defaults to the system theme, migrating unversioned legacy settings while retaining saved preferences where applicable.

## [0.2.2-beta.3] - 2026-08-27

- **WinUI 预览：** 增加横向和纵向三视图，与 WebUI 对齐为五种预览模式。 / Added horizontal and vertical comparison views to WinUI, matching all five WebUI preview modes.
- **WebUI 快捷键与显示：** 可用方向键或 `W`/`S` 切换模型、`A`/`D` 切换渲染模式；修复高 DPI 下比较视图错位。 / Arrow keys or `W`/`S` switch models, and `A`/`D` cycle render modes; fixed misaligned comparison views at high DPI.

## [0.2.1-beta.2] - 2026-08-27

- **桌面版：** 用 WinUI 3／Direct3D 11 重构本地模型预览，提供模型列表、自动渲染和主题、路径、窗口设置持久化。 / Rebuilt the local desktop viewer with WinUI 3 and Direct3D 11, including a model list, automatic rendering and persisted settings.
- **WebUI：** 新增基于 Three.js 的本地资源浏览、模型详情及多视图对比。 / Introduced a Three.js WebUI with local asset browsing, model details and comparison views.

## [fonts-v1] - 2026-11-30

- **构建资源，不是应用版本。** 提供 WinUI 构建用的 LXGW WenKai Regular 字体；许可证为 SIL Open Font License 1.1，见 [OFL.txt](OFL.txt)。 / **Build resource, not an app version.** Provides LXGW WenKai Regular for WinUI builds under the SIL Open Font License 1.1.
