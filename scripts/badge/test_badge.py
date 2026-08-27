# /// script
# requires-python = ">=3.11"
# dependencies = [
#   "pillow==11.3.0",
# ]
# ///

from __future__ import annotations

import base64
import tempfile
import unittest
import urllib.parse
from pathlib import Path

from PIL import ImageFont

import badge


class BadgeToolTests(unittest.TestCase):
    def test_paths_must_be_absolute(self) -> None:
        with self.assertRaisesRegex(badge.BadgeError, "absolute path"):
            badge.absolute_path("relative/logo.svg", label="logo input")

    def test_badge_spec_requires_four_fields(self) -> None:
        self.assertEqual(
            badge.parse_badge("Demo|Label|1.0|0078D4"),
            badge.BadgeSpec("Demo", "Label", "1.0", "0078D4"),
        )
        with self.assertRaisesRegex(badge.BadgeError, "ALT"):
            badge.parse_badge("Label|1.0|0078D4")

    def test_builtin_windows_logos_are_compact_and_distinct(self) -> None:
        white = badge.BUILTIN_LOGOS["windows-white"]
        color = badge.BUILTIN_LOGOS["windows-color"]
        self.assertLess(len(white), 512)
        self.assertLess(len(color), 512)
        self.assertIn(b'#fff', white)
        self.assertIn(b'#F25022', color)
        self.assertIn(b'#00A4EF', color)
        self.assertNotEqual(white, color)

    def test_builtin_logo_writer_rejects_unknown_names(self) -> None:
        with tempfile.TemporaryDirectory() as raw_directory:
            output = Path(raw_directory) / "windows.svg"
            digest = badge.write_builtin_logo("windows-white", output)
            self.assertEqual(digest, badge.sha256(output.read_bytes()))
            with self.assertRaisesRegex(badge.BadgeError, "unknown built-in logo"):
                badge.write_builtin_logo("missing", output)

    def test_svg_path_selection_and_recolor(self) -> None:
        source = b'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 20 10"><path d="M0 0h5v5z"/><path fill="#000" d="M10 0h5v5z"/></svg>'''
        output = badge.normalize_svg(
            source, view_box="10 0 5 5", path_index=1, color="FFFFFF"
        ).decode("utf-8")
        self.assertEqual(output.count("<path"), 1)
        self.assertIn('viewBox="10 0 5 5"', output)
        self.assertIn('fill="#FFFFFF"', output)

    def test_svg_recolor_adds_a_default_fill(self) -> None:
        source = b'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path d="M0 0h10v10z"/></svg>'''
        output = badge.normalize_svg(source, color="FFFFFF").decode("utf-8")
        self.assertIn('fill="#FFFFFF"', output)

    def test_svg_rejects_external_images(self) -> None:
        source = b'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><image href="https://example.com/x.png"/></svg>'''
        with self.assertRaisesRegex(badge.BadgeError, "unsupported SVG element"):
            badge.normalize_svg(source)

    def test_svg_discards_legacy_internal_dtd(self) -> None:
        source = b'''<?xml version="1.0"?><!DOCTYPE svg PUBLIC "legacy" "legacy.dtd" [<!ENTITY ignored "value">]><svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path d="M0 0h10v10z"/></svg>'''
        output = badge.normalize_svg(source)
        self.assertIn(b"<svg", output)
        self.assertNotIn(b"DOCTYPE", output)

    def test_glyph_is_rendered_as_compact_png(self) -> None:
        data = badge.render_glyph(ImageFont.load_default(), "A", size=32, padding=2)
        self.assertTrue(data.startswith(b"\x89PNG\r\n\x1a\n"))
        self.assertLess(len(data), 2048)

    def test_png_normalization_crops_and_pads(self) -> None:
        from PIL import Image
        from io import BytesIO

        source = Image.new("RGBA", (20, 10), (0, 0, 0, 0))
        source.putpixel((19, 9), (255, 255, 255, 255))
        encoded = BytesIO()
        source.save(encoded, format="PNG")
        normalized = badge.normalize_png(encoded.getvalue(), size=16, padding=2)
        image = Image.open(BytesIO(normalized))
        self.assertEqual(image.size, (16, 16))
        self.assertIsNotNone(image.getchannel("A").getbbox())

    def test_markdown_contains_multiple_decodable_logos(self) -> None:
        with tempfile.TemporaryDirectory() as raw_directory:
            directory = Path(raw_directory)
            logo = directory / "logo.svg"
            output = directory / "logo.md"
            logo.write_text(
                '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path fill="#fff" d="M0 0h10v10z"/></svg>',
                encoding="utf-8",
            )
            specs = [
                badge.parse_badge("First|First|1.0|0078D4"),
                badge.parse_badge("Second|Second|2.0|5C2D91"),
            ]
            urls = badge.build_markdown(
                logo,
                output,
                title="Demo",
                source_url="https://example.com/logo.svg",
                license_text="MIT",
                usage_note=None,
                badges=specs,
                preserve=False,
                svg_view_box=None,
                svg_path_index=None,
                color=None,
                png_size=32,
                padding=2,
            )
            self.assertEqual(len(urls), 2)
            encoded = urls[0].split(";base64,", 1)[1]
            decoded = base64.b64decode(urllib.parse.unquote(encoded))
            self.assertIn(b"<svg", decoded)
            self.assertEqual(output.read_text(encoding="utf-8").count("https://img.shields.io"), 4)

    def test_excessively_long_badge_url_is_rejected(self) -> None:
        with tempfile.TemporaryDirectory() as raw_directory:
            directory = Path(raw_directory)
            logo = directory / "logo.svg"
            output = directory / "logo.md"
            logo.write_text(
                '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path d="M0 0h10v10z"/></svg>',
                encoding="utf-8",
            )
            with self.assertRaisesRegex(badge.BadgeError, "limit"):
                badge.build_markdown(
                    logo,
                    output,
                    title="Demo",
                    source_url="https://example.com/logo.svg",
                    license_text="MIT",
                    usage_note=None,
                    badges=[badge.parse_badge("Demo|Demo|1.0|0078D4")],
                    preserve=True,
                    svg_view_box=None,
                    svg_path_index=None,
                    color=None,
                    png_size=32,
                    padding=2,
                    max_url_chars=100,
                )


if __name__ == "__main__":
    unittest.main()
