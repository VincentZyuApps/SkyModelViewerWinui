"""Generate Sky Model Viewer desktop and web icon assets from the tracked 03d master."""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

try:
    from PIL import Image, ImageChops, ImageDraw
except ImportError as error:
    raise SystemExit("Pillow is required. Run with the repository .venv after installing Pillow.") from error


ROOT = Path(__file__).resolve().parents[2]
DEFAULT_SOURCE = ROOT / "docs" / "images" / "brand" / "sky-model-viewer.logo-03d.png"
VIEWER_ICON = ROOT / "SkyModel.Viewer" / "Assets" / "Brand" / "SkyModelViewer.ico"
VIEWER_TITLEBAR_LOGO = ROOT / "SkyModel.Viewer" / "Assets" / "Brand" / "SkyModelViewer.64.png"
WEB_ICON_32 = ROOT / "SkyModel.Webui" / "public" / "brand" / "sky-model-viewer-32.png"
WEB_ICON_64 = ROOT / "SkyModel.Webui" / "public" / "brand" / "sky-model-viewer-64.png"
WEB_FAVICON = ROOT / "SkyModel.Webui" / "public" / "favicon.ico"
WINDOWS_ICON_SIZES = (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)
FAVICON_SIZES = (16, 32, 48, 64)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=DEFAULT_SOURCE, help="Path to the square PNG master.")
    parser.add_argument("--check", action="store_true", help="Validate generated assets without writing files.")
    return parser.parse_args()


def load_master(source: Path) -> Image.Image:
    if not source.is_file():
        raise FileNotFoundError(f"Logo master not found: {source}")

    image = Image.open(source).convert("RGBA")
    if image.width != image.height:
        raise ValueError(f"Logo master must be square, got {image.width}x{image.height}")

    # Remove the exported preview's black outer gutter, then retain the rounded app-icon canvas as alpha.
    trim = round(image.width * 0.022)
    canvas = image.crop((trim, trim, image.width - trim, image.height - trim))
    mask = Image.new("L", canvas.size)
    ImageDraw.Draw(mask).rounded_rectangle(
        (0, 0, canvas.width - 1, canvas.height - 1),
        radius=round(canvas.width * 0.14),
        fill=255,
    )
    canvas.putalpha(ImageChops.multiply(canvas.getchannel("A"), mask))
    return canvas


def render(master: Image.Image, size: int) -> Image.Image:
    return master.resize((size, size), Image.Resampling.LANCZOS)


def save_png(master: Image.Image, size: int, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    render(master, size).save(path, format="PNG", optimize=True)


def save_ico(master: Image.Image, sizes: tuple[int, ...], path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    render(master, max(sizes)).save(path, format="ICO", sizes=[(size, size) for size in sizes])


def build(source: Path) -> None:
    master = load_master(source)
    save_ico(master, WINDOWS_ICON_SIZES, VIEWER_ICON)
    save_png(master, 64, VIEWER_TITLEBAR_LOGO)
    save_png(master, 32, WEB_ICON_32)
    save_png(master, 64, WEB_ICON_64)
    save_ico(master, FAVICON_SIZES, WEB_FAVICON)


def check_png(path: Path, size: int) -> None:
    if not path.is_file():
        raise FileNotFoundError(f"Missing generated asset: {path}")
    image = Image.open(path)
    if image.format != "PNG" or image.size != (size, size) or image.mode != "RGBA":
        raise ValueError(f"Invalid PNG asset: {path}")
    alpha = image.getchannel("A")
    if alpha.getextrema()[0] != 0:
        raise ValueError(f"PNG asset is missing transparent rounded corners: {path}")


def check_ico(path: Path, sizes: tuple[int, ...]) -> None:
    if not path.is_file():
        raise FileNotFoundError(f"Missing generated asset: {path}")
    image = Image.open(path)
    actual_sizes = tuple(sorted(size[0] for size in image.ico.sizes()))
    if actual_sizes != sizes:
        raise ValueError(f"ICO sizes for {path} are {actual_sizes}, expected {sizes}")


def check() -> None:
    check_ico(VIEWER_ICON, WINDOWS_ICON_SIZES)
    check_png(VIEWER_TITLEBAR_LOGO, 64)
    check_png(WEB_ICON_32, 32)
    check_png(WEB_ICON_64, 64)
    check_ico(WEB_FAVICON, FAVICON_SIZES)


def main() -> None:
    args = parse_args()
    if not args.check:
        build(args.source.resolve())
    check()
    print("Validated Sky Model Viewer icon assets.")


if __name__ == "__main__":
    main()
