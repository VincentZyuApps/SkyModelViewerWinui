# /// script
# requires-python = ">=3.11"
# dependencies = [
#   "pillow==11.3.0",
# ]
# ///
"""Build compact Base64 logos for Shields.io static badges.

All input and output paths must be absolute. Generated assets are intentionally
kept under the ignored ``temp/badge`` directory; only this reusable tool and its
tests belong in source control.

Reproducible PowerShell recipes (run from the repository root):

  $root = (Resolve-Path .).Path
  $download = "$root\\temp\\badge\\download"
  $output = "$root\\temp\\badge\\output"

  uv run scripts/badge/badge.py builtin windows-color "$download\\windows-color.svg"
  uv run scripts/badge/badge.py build "$download\\windows-color.svg" "$output\\winui.md" --title "WinUI 3 Windows logo" --source-url "https://www.microsoft.com/legal/intellectualproperty/trademarks" --license "Microsoft trademark; use is nominative and does not imply endorsement" --preserve --badge "WinUI 3|WinUI|3|0078D4"
  uv run scripts/badge/badge.py builtin windows-white "$download\\windows-white.svg"
  uv run scripts/badge/badge.py build "$download\\windows-white.svg" "$output\\windows-app-sdk.md" --title "Windows App SDK logo" --source-url "https://www.microsoft.com/legal/intellectualproperty/trademarks" --license "Microsoft trademark; use is nominative and does not imply endorsement" --preserve --badge "Windows App SDK|Windows App SDK|2.4.0|0078D4"

  uv run scripts/badge/badge.py download "https://raw.githubusercontent.com/lxgw/LxgwWenKai/main/fonts/TTF/LXGWWenKai-Regular.ttf" "$download\\lxgw-wenkai-regular.ttf" --expected-sha256 39ad71264b588165b469e35e6afb162a378dacd1f95348160240ba9038ac3009
  uv run scripts/badge/badge.py glyph "$download\\lxgw-wenkai-regular.ttf" "$output\\lxgw-wenkai-glyph.png" --character 霞 --size 32 --padding 1 --color FFFFFF
  uv run scripts/badge/badge.py build "$output\\lxgw-wenkai-glyph.png" "$output\\lxgw-wenkai.md" --title "LXGW WenKai" --source-url "https://github.com/lxgw/LxgwWenKai" --license "OFL-1.1" --preserve --badge "LXGW WenKai|LXGW WenKai|1.0.1|4B5563"

  uv run scripts/badge/badge.py download "https://raw.githubusercontent.com/lucide-icons/lucide/main/icons/archive.svg" "$download\\lucide-archive.svg" --expected-sha256 78c732e34e232db63af06a2330b4448045cfdf49b48b59f2d31922df54c7bb17
  uv run scripts/badge/badge.py build "$download\\lucide-archive.svg" "$output\\lz4.md" --title "LZ4 semantic logo" --source-url "https://lucide.dev/icons/archive" --license "ISC" --color FFFFFF --badge "lz4js|lz4js|0.2.0|1F6FEB" --badge "K4os LZ4|K4os.LZ4|1.3.8|1F6FEB"

  uv run scripts/badge/badge.py download "https://upload.wikimedia.org/wikipedia/commons/3/3f/Microsoft-DirectX-11-Logo-wordmark.svg" "$download\\directx-11-wordmark.svg" --expected-sha256 0d928b925df2335401d50050eb463d653cf099e97c663c54d344cd325899c5be
  uv run scripts/badge/badge.py build "$download\\directx-11-wordmark.svg" "$output\\directx.md" --title "DirectX 11 X" --source-url "https://commons.wikimedia.org/wiki/File:Microsoft-DirectX-11-Logo-wordmark.svg" --license "Public domain; Microsoft trademarks remain with Microsoft" --svg-path-index 15 --svg-view-box "640 86 144 179" --color FFFFFF --badge "Direct3D 11|Direct3D|11|107C10" --badge "HLSL|HLSL|Shader Model 5|5C2D91"

  uv run scripts/badge/badge.py download "https://raw.githubusercontent.com/lucide-icons/lucide/main/icons/tornado.svg" "$download\\lucide-tornado.svg" --expected-sha256 2ea4fd5494915851a055eb80e6e715169582f5d3b482cb2297f856b368e273ff
  uv run scripts/badge/badge.py build "$download\\lucide-tornado.svg" "$output\\vortice.md" --title "Vortice semantic logo" --source-url "https://lucide.dev/icons/tornado" --license "ISC" --color FFFFFF --badge "Vortice Direct3D11|Vortice.Direct3D11|3.8.3|0078D4" --badge "Vortice D3DCompiler|Vortice.D3DCompiler|3.8.3|5C2D91" --badge "Vortice WinUI|Vortice.WinUI|3.8.3|0078D4"

  uv run scripts/badge/badge.py download "https://raw.githubusercontent.com/xunit/media/main/logo-128-transparent.png" "$download\\xunit-logo.png" --expected-sha256 bf9c034bc8a7080f0cece43c8969a39e8e480671c5b7b7282289fc8fc9194e94
  uv run scripts/badge/badge.py build "$download\\xunit-logo.png" "$output\\xunit.md" --title "xUnit.net official logo" --source-url "https://github.com/xunit/media" --license "Only for direct references to xUnit.net; no modification" --preserve --badge "xUnit|xUnit|2.9.3|5C2D91" --badge "xUnit runner|xUnit runner|3.1.5|5C2D91"

Repeat ``--badge`` when one processed logo is shared by several badges. The
output Markdown records source terms, hashes, processing notes, previews, and
copy-ready markup. ``temp/badge`` remains ignored by Git.
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import io
import os
import re
import sys
import tempfile
import urllib.parse
import urllib.error
import urllib.request
import xml.etree.ElementTree as ET
from copy import deepcopy
from dataclasses import dataclass
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


MAX_DOWNLOAD_BYTES = 64 * 1024 * 1024
MAX_BADGE_URL_CHARS = 8192
COLOR_PATTERN = re.compile(r"^[0-9A-Fa-f]{3,8}$")
SHA256_PATTERN = re.compile(r"^[0-9A-Fa-f]{64}$")
SVG_NAMESPACE = "http://www.w3.org/2000/svg"
FORBIDDEN_SVG_TAGS = {"foreignObject", "image", "script", "use"}
ET.register_namespace("", SVG_NAMESPACE)

BUILTIN_LOGOS = {
    "windows-white": b'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#fff" d="M0 0h11.377v11.372H0zM12.623 0H24v11.372H12.623zM0 12.623h11.377V24H0zM12.623 12.623H24V24H12.623z"/></svg>',
    "windows-color": b'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#F25022" d="M1 1h10v10H1z"/><path fill="#7FBA00" d="M13 1h10v10H13z"/><path fill="#00A4EF" d="M1 13h10v10H1z"/><path fill="#FFB900" d="M13 13h10v10H13z"/></svg>',
}


class BadgeError(ValueError):
    pass


@dataclass(frozen=True)
class BadgeSpec:
    alt: str
    label: str
    message: str
    color: str


def absolute_path(value: str | Path, *, label: str) -> Path:
    path = Path(value)
    if not path.is_absolute():
        raise BadgeError(f"{label} must be an absolute path: {path}")
    return path


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def write_builtin_logo(name: str, destination: Path) -> str:
    try:
        data = BUILTIN_LOGOS[name]
    except KeyError as exc:
        available = ", ".join(sorted(BUILTIN_LOGOS))
        raise BadgeError(f"unknown built-in logo {name!r}; choose one of: {available}") from exc
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_bytes(data)
    return sha256(data)


def download(
    url: str,
    destination: Path,
    *,
    expected_sha256: str | None = None,
    max_bytes: int = MAX_DOWNLOAD_BYTES,
) -> str:
    parsed = urllib.parse.urlparse(url)
    if parsed.scheme not in {"http", "https"} or not parsed.netloc:
        raise BadgeError("download URL must use HTTP or HTTPS")
    if expected_sha256 and SHA256_PATTERN.fullmatch(expected_sha256) is None:
        raise BadgeError("expected SHA-256 must contain exactly 64 hexadecimal characters")

    request = urllib.request.Request(url, headers={"User-Agent": "SkyModelViewer-badge-tool/1"})
    destination.parent.mkdir(parents=True, exist_ok=True)
    temporary: Path | None = None
    try:
        with urllib.request.urlopen(request, timeout=60) as response:
            content_length = response.headers.get("Content-Length")
            if content_length and int(content_length) > max_bytes:
                raise BadgeError(f"download exceeds {max_bytes} bytes")
            with tempfile.NamedTemporaryFile(
                mode="wb", prefix=f".{destination.name}.", suffix=".tmp", dir=destination.parent, delete=False
            ) as stream:
                temporary = Path(stream.name)
                digest = hashlib.sha256()
                total = 0
                while chunk := response.read(64 * 1024):
                    total += len(chunk)
                    if total > max_bytes:
                        raise BadgeError(f"download exceeds {max_bytes} bytes")
                    stream.write(chunk)
                    digest.update(chunk)
        actual = digest.hexdigest()
        if expected_sha256 and actual.lower() != expected_sha256.lower():
            raise BadgeError(f"SHA-256 mismatch: expected {expected_sha256.lower()}, received {actual}")
        os.replace(temporary, destination)
        temporary = None
        return actual
    except (OSError, urllib.error.URLError) as exc:
        raise BadgeError(f"unable to download {url}: {exc}") from exc
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


def render_glyph(
    font: ImageFont.FreeTypeFont | ImageFont.ImageFont,
    character: str,
    *,
    size: int = 32,
    padding: int = 2,
    color: str = "FFFFFF",
) -> bytes:
    if len(character) != 1:
        raise BadgeError("glyph character must contain exactly one Unicode character")
    if size < 8 or padding < 0 or padding * 2 >= size:
        raise BadgeError("glyph size and padding leave no drawable area")
    if COLOR_PATTERN.fullmatch(color) is None or len(color) not in {6, 8}:
        raise BadgeError("glyph color must be RRGGBB or RRGGBBAA")

    bounds = font.getbbox(character)
    if bounds is None:
        raise BadgeError(f"font does not contain a drawable glyph for {character!r}")
    left, top, right, bottom = bounds
    mask = Image.new("L", (max(right - left, 1), max(bottom - top, 1)), 0)
    ImageDraw.Draw(mask).text((-left, -top), character, font=font, fill=255)
    content = mask.getbbox()
    if content is None:
        raise BadgeError(f"font rendered an empty glyph for {character!r}")
    mask = mask.crop(content)

    available = size - padding * 2
    scale = min(available / mask.width, available / mask.height)
    resized = mask.resize(
        (max(1, round(mask.width * scale)), max(1, round(mask.height * scale))),
        Image.Resampling.LANCZOS,
    )
    rgba = tuple(bytes.fromhex(color))
    if len(rgba) == 3:
        rgba += (255,)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    glyph = Image.new("RGBA", resized.size, rgba)
    glyph.putalpha(Image.eval(resized, lambda alpha: alpha * rgba[3] // 255))
    canvas.alpha_composite(glyph, ((size - resized.width) // 2, (size - resized.height) // 2))
    output = io.BytesIO()
    canvas.save(output, format="PNG", optimize=True)
    return output.getvalue()


def glyph_file(
    font_path: Path,
    destination: Path,
    *,
    character: str,
    size: int,
    padding: int,
    color: str,
) -> str:
    try:
        font = ImageFont.truetype(str(font_path), size=size * 8)
        data = render_glyph(font, character, size=size, padding=padding, color=color)
        destination.parent.mkdir(parents=True, exist_ok=True)
        destination.write_bytes(data)
        return sha256(data)
    except (OSError, ValueError) as exc:
        raise BadgeError(f"unable to render glyph from {font_path}: {exc}") from exc


def _local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _sanitize_svg(root: ET.Element) -> None:
    for element in root.iter():
        if _local_name(element.tag) in FORBIDDEN_SVG_TAGS:
            raise BadgeError(f"unsupported SVG element: {_local_name(element.tag)}")
        for name, value in element.attrib.items():
            local = _local_name(name).lower()
            if local.startswith("on"):
                raise BadgeError(f"unsupported SVG event attribute: {local}")
            if local == "href" and not value.startswith("#"):
                raise BadgeError("external SVG references are not supported")


def normalize_svg(
    data: bytes,
    *,
    view_box: str | None = None,
    path_index: int | None = None,
    color: str | None = None,
) -> bytes:
    text = data.decode("utf-8-sig")
    doctype_start = text.upper().find("<!DOCTYPE")
    if doctype_start >= 0:
        svg_start = text.lower().find("<svg", doctype_start)
        if svg_start < 0:
            raise BadgeError("SVG document type is not followed by an <svg> root")
        text = text[:doctype_start] + text[svg_start:]
    try:
        root = ET.fromstring(text)
    except ET.ParseError as exc:
        raise BadgeError(f"invalid SVG: {exc}") from exc
    if _local_name(root.tag) != "svg":
        raise BadgeError("SVG input must have an <svg> root element")
    _sanitize_svg(root)

    if path_index is not None:
        paths = [element for element in root.iter() if _local_name(element.tag) == "path"]
        if path_index < 0 or path_index >= len(paths):
            raise BadgeError(f"SVG path index {path_index} is outside 0..{len(paths) - 1}")
        selected = deepcopy(paths[path_index])
        new_root = ET.Element(f"{{{SVG_NAMESPACE}}}svg")
        for key in ("version", "viewBox"):
            if key in root.attrib:
                new_root.set(key, root.attrib[key])
        new_root.append(selected)
        root = new_root

    root.attrib.pop("width", None)
    root.attrib.pop("height", None)
    if view_box:
        values = view_box.split()
        if len(values) != 4:
            raise BadgeError("SVG view box must contain four space-separated numbers")
        try:
            [float(value) for value in values]
        except ValueError as exc:
            raise BadgeError("SVG view box values must be numeric") from exc
        root.set("viewBox", " ".join(values))
    if "viewBox" not in root.attrib:
        raise BadgeError("SVG input requires a viewBox or --svg-view-box")

    if color:
        if COLOR_PATTERN.fullmatch(color) is None or len(color) not in {6, 8}:
            raise BadgeError("SVG color must be RRGGBB or RRGGBBAA")
        replacement = f"#{color.upper()}"
        if root.get("fill") is None and root.get("stroke") is None:
            root.set("fill", replacement)
        for element in root.iter():
            for attribute in ("fill", "stroke"):
                value = element.get(attribute)
                if value and value.lower() != "none":
                    element.set(attribute, replacement)
            if element.text and "currentColor" in element.text:
                element.text = element.text.replace("currentColor", replacement)
        serialized = ET.tostring(root, encoding="unicode").replace("currentColor", replacement)
    else:
        serialized = ET.tostring(root, encoding="unicode")
    serialized = re.sub(r">\s+<", "><", serialized).strip()
    return serialized.encode("utf-8")


def normalize_png(data: bytes, *, size: int = 32, padding: int = 2) -> bytes:
    if size < 8 or padding < 0 or padding * 2 >= size:
        raise BadgeError("PNG size and padding leave no drawable area")
    try:
        source = Image.open(io.BytesIO(data)).convert("RGBA")
    except (OSError, ValueError) as exc:
        raise BadgeError(f"invalid PNG: {exc}") from exc
    bounds = source.getchannel("A").getbbox()
    if bounds is None:
        raise BadgeError("PNG is fully transparent")
    source = source.crop(bounds)
    available = size - padding * 2
    scale = min(available / source.width, available / source.height)
    source = source.resize(
        (max(1, round(source.width * scale)), max(1, round(source.height * scale))),
        Image.Resampling.LANCZOS,
    )
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.alpha_composite(source, ((size - source.width) // 2, (size - source.height) // 2))
    output = io.BytesIO()
    canvas.save(output, format="PNG", optimize=True)
    return output.getvalue()


def parse_badge(value: str) -> BadgeSpec:
    parts = value.split("|")
    if len(parts) != 4 or any(not part.strip() for part in parts):
        raise BadgeError("badge must use ALT|LABEL|MESSAGE|COLOR")
    alt, label, message, color = (part.strip() for part in parts)
    if COLOR_PATTERN.fullmatch(color) is None:
        raise BadgeError(f"invalid badge color: {color!r}")
    return BadgeSpec(alt=alt, label=label, message=message, color=color.upper())


def _badge_path_value(value: str) -> str:
    escaped = value.replace("-", "--").replace("_", "__")
    return urllib.parse.quote(escaped, safe="")


def badge_url(spec: BadgeSpec, mime_type: str, logo: bytes) -> str:
    encoded = urllib.parse.quote(base64.b64encode(logo).decode("ascii"), safe="")
    mime = mime_type.replace("+", "%2B")
    path = f"{_badge_path_value(spec.label)}-{_badge_path_value(spec.message)}-{spec.color}.svg"
    return f"https://img.shields.io/badge/{path}?logo=data:{mime};base64,{encoded}"


def build_markdown(
    logo_path: Path,
    output_path: Path,
    *,
    title: str,
    source_url: str,
    license_text: str,
    usage_note: str | None,
    badges: list[BadgeSpec],
    preserve: bool,
    svg_view_box: str | None,
    svg_path_index: int | None,
    color: str | None,
    png_size: int,
    padding: int,
    max_url_chars: int = MAX_BADGE_URL_CHARS,
) -> list[str]:
    if not title.strip() or not source_url.strip() or not license_text.strip():
        raise BadgeError("title, source URL, and license text are required")
    if not badges:
        raise BadgeError("at least one --badge is required")
    source = logo_path.read_bytes()
    suffix = logo_path.suffix.lower()
    if suffix == ".svg":
        if preserve and any(value is not None for value in (svg_view_box, svg_path_index, color)):
            raise BadgeError("--preserve cannot be combined with SVG transformations")
        logo = source if preserve else normalize_svg(
            source, view_box=svg_view_box, path_index=svg_path_index, color=color
        )
        mime_type = "image/svg+xml"
    elif suffix == ".png":
        if any(value is not None for value in (svg_view_box, svg_path_index, color)):
            raise BadgeError("SVG transformation options require an SVG input")
        logo = source if preserve else normalize_png(source, size=png_size, padding=padding)
        mime_type = "image/png"
    else:
        raise BadgeError("logo input must be an SVG or PNG file")

    urls = [badge_url(spec, mime_type, logo) for spec in badges]
    for url in urls:
        if len(url) > max_url_chars:
            raise BadgeError(f"generated badge URL is {len(url)} characters; limit is {max_url_chars}")

    output_path.parent.mkdir(parents=True, exist_ok=True)
    normalized_path = output_path.with_suffix(suffix)
    normalized_path.write_bytes(logo)
    processing = "preserved without visual changes" if preserve else "normalized for Shields.io"
    lines = [
        f"# {title}",
        "",
        f"- Source: {source_url}",
        f"- License or usage terms: {license_text}",
        f"- Input SHA-256: `{sha256(source)}`",
        f"- Processed SHA-256: `{sha256(logo)}`",
        f"- Processing: {processing}",
    ]
    if usage_note:
        lines.append(f"- Note: {usage_note}")
    lines.extend(["", "## Badge previews", ""])
    markdown = [f"![{spec.alt}]({url})" for spec, url in zip(badges, urls, strict=True)]
    lines.extend(markdown)
    lines.extend(["", "## Markdown", "", "```markdown", *markdown, "```", ""])
    output_path.write_text("\n".join(lines), encoding="utf-8", newline="\n")
    return urls


def _add_path_argument(parser: argparse.ArgumentParser, name: str, help_text: str) -> None:
    parser.add_argument(name, type=lambda value: absolute_path(value, label=help_text), help=help_text)


def create_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)

    download_parser = commands.add_parser("download", help="Download one source asset")
    download_parser.add_argument("url")
    _add_path_argument(download_parser, "output", "download output")
    download_parser.add_argument("--expected-sha256")

    builtin_parser = commands.add_parser("builtin", help="Write one compact built-in SVG logo")
    builtin_parser.add_argument("name", choices=sorted(BUILTIN_LOGOS))
    _add_path_argument(builtin_parser, "output", "built-in logo output")

    glyph_parser = commands.add_parser("glyph", help="Render one font glyph to a compact PNG")
    _add_path_argument(glyph_parser, "font", "font input")
    _add_path_argument(glyph_parser, "output", "glyph output")
    glyph_parser.add_argument("--character", required=True)
    glyph_parser.add_argument("--size", type=int, default=32)
    glyph_parser.add_argument("--padding", type=int, default=2)
    glyph_parser.add_argument("--color", default="FFFFFF")

    build_parser = commands.add_parser("build", help="Generate Markdown using a Base64 logo")
    _add_path_argument(build_parser, "logo", "logo input")
    _add_path_argument(build_parser, "output", "Markdown output")
    build_parser.add_argument("--title", required=True)
    build_parser.add_argument("--source-url", required=True)
    build_parser.add_argument("--license", dest="license_text", required=True)
    build_parser.add_argument("--usage-note")
    build_parser.add_argument("--badge", action="append", type=parse_badge, required=True)
    build_parser.add_argument("--preserve", action="store_true")
    build_parser.add_argument("--svg-view-box")
    build_parser.add_argument("--svg-path-index", type=int)
    build_parser.add_argument("--color")
    build_parser.add_argument("--png-size", type=int, default=32)
    build_parser.add_argument("--padding", type=int, default=2)
    return parser


def main(argv: list[str] | None = None) -> int:
    parser = create_parser()
    args = parser.parse_args(argv)
    try:
        if args.command == "download":
            digest = download(args.url, args.output, expected_sha256=args.expected_sha256)
            print(f"Downloaded {args.output} (SHA-256 {digest})")
        elif args.command == "builtin":
            digest = write_builtin_logo(args.name, args.output)
            print(f"Generated {args.name} at {args.output} (SHA-256 {digest})")
        elif args.command == "glyph":
            digest = glyph_file(
                args.font,
                args.output,
                character=args.character,
                size=args.size,
                padding=args.padding,
                color=args.color,
            )
            print(f"Rendered {args.character!r} to {args.output} (SHA-256 {digest})")
        else:
            urls = build_markdown(
                args.logo,
                args.output,
                title=args.title,
                source_url=args.source_url,
                license_text=args.license_text,
                usage_note=args.usage_note,
                badges=args.badge,
                preserve=args.preserve,
                svg_view_box=args.svg_view_box,
                svg_path_index=args.svg_path_index,
                color=args.color,
                png_size=args.png_size,
                padding=args.padding,
            )
            print(f"Generated {args.output} with {len(urls)} badge(s)")
    except (BadgeError, OSError, UnicodeError) as exc:
        print(f"badge error: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
