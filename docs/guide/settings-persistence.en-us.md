# ⚙️ Which settings are remembered?

[简体中文](settings-persistence.md) · [Back to the README](../../README.en-us.md)

As of `0.5.1-rc.2`, **neither WebUI nor WinUI saves render settings between sessions**. Adjustments stay in effect when you switch models or Sky clients, or close the settings pane. Refresh or reopen the WebUI, or restart WinUI, to start from the defaults. Older saved lighting, custom presets, and orbit inversions are no longer read.

## 💾 Remembered preferences

| Setting | WebUI | WinUI |
| --- | --- | --- |
| Theme, font, and interface language | ✅ | ✅ |
| Steam and NetEase installation folders, last used client, and auto-load toggle | ✅ | ✅ |
| Auto-render, show only models with icons, and model list page size | ✅ | ✅ |
| Window size | Managed by your browser | ✅ |

The WebUI keeps these preferences in your browser's site data. A local development page and GitHub Pages do not share that data. If your browser did not retain permission to access a saved folder, you may need to grant it again. WinUI stores preferences in `settings.yaml` beside the executable.

## 🔄 Settings that reset

| Render setting | After refreshing or restarting |
| --- | --- |
| Lighting preset, exposure, warmth, fabric softness, and backlighting | Default lighting; Custom is unavailable until you make a manual adjustment |
| Raw texture (no lighting) | Off |
| Model proportions | Width (X): **122%** in WebUI, **112%** in WinUI. Depth (Z) is **105%** and height (Y) is unchanged in both. |
| Axis arrows | On (visible when a model is loaded) |
| Horizontal and vertical orbit inversion | Both off |
| Render settings pane and its expandable sections | Collapsed |

The selected model, search and current page, display mode, and camera orbit, pan, and zoom are not restored either. This does not prevent the app from automatically loading your last used client folder next time.

## 📐 Compare without restarting

- **Model proportions → Original proportions** sets both percentages to **100%** without changing the lighting settings.
- **Reset lighting** restores default lighting and exits raw texture mode. It leaves the proportions and the session's custom lighting intact.
- **View & guides → Front / Back / Left / Right / Top / Bottom** centers and frames the model in all comparison panes. You can still orbit the camera. These perspective views do not necessarily match the game's equipped pose, camera, or scene lighting.
