"""Fetch the bundled design font (LXGW WenKai) from a GitHub Release.

The TrueType font is intentionally NOT committed to the repository to keep it
small. Instead it lives as an asset on a dedicated release tag and is downloaded
on demand for local builds and CI.

Default source (override with --url or SKY_FONT_URL):
  https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui/releases/download/fonts-v1/LXGWWenKai-Regular.ttf

Usage:
  uv run python scripts/fonts/fetch_fonts.py            # download if missing
  uv run python scripts/fonts/fetch_fonts.py --force    # always re-download
"""
from __future__ import annotations

import argparse
import os
import sys
import urllib.request
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
FONT_DIR = REPO_ROOT / "SkyModel.Viewer" / "Fonts"
FONT_NAME = "LXGWWenKai-Regular.ttf"
DEFAULT_URL = (
    "https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui/"
    "releases/download/fonts-v1/LXGWWenKai-Regular.ttf"
)


def _download(url: str, destination: Path) -> None:
    print(f"  downloading {url}")
    request = urllib.request.Request(url, headers={"User-Agent": "SkyModelViewer-font-fetch"})
    proxy = (
        os.environ.get("HTTPS_PROXY")
        or os.environ.get("https_proxy")
        or os.environ.get("HTTP_PROXY")
        or os.environ.get("http_proxy")
    )
    if proxy:
        # urllib's urlopen honors *_PROXY env vars automatically; install an
        # opener that routes both http and https through the same proxy.
        handler = urllib.request.ProxyHandler({"http": proxy, "https": proxy})
        opener = urllib.request.build_opener(handler)
        response_ctx = opener.open(request, timeout=180)
    else:
        response_ctx = urllib.request.urlopen(request, timeout=180)
    with response_ctx as response:
        data = response.read()
    if len(data) < 1024:
        raise RuntimeError(f"downloaded font is unexpectedly small ({len(data)} bytes)")
    destination.write_bytes(data)
    print(f"  saved {destination} ({len(data):,} bytes)")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--url", default=os.environ.get("SKY_FONT_URL", DEFAULT_URL))
    parser.add_argument("--force", action="store_true", help="re-download even if present")
    args = parser.parse_args(argv)

    FONT_DIR.mkdir(parents=True, exist_ok=True)
    destination = FONT_DIR / FONT_NAME

    if destination.exists() and not args.force:
        print(f"font already present: {destination}")
        return 0

    try:
        _download(args.url, destination)
    except Exception as exc:
        print(f"failed to fetch font: {exc}", file=sys.stderr)
        print(
            "Place the font manually at "
            f"{destination} or set SKY_FONT_URL to a reachable asset.",
            file=sys.stderr,
        )
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
