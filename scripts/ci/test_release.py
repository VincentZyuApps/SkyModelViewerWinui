from __future__ import annotations

import importlib.util
import sys
import unittest
from pathlib import Path


SCRIPT = Path(__file__).with_name("release.py")
SPEC = importlib.util.spec_from_file_location("ci_release", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)

TEMPLATE = """[downloads](https://img.shields.io/github/downloads/__REPOSITORY__/__TAG__/total)
[windows portable](__ASSET_URL__)
[windows setup](__SETUP_ASSET_URL__)
version=__VERSION__
sha=__SHA__
previous=__PREVIOUS_RELEASE__
__COMMIT_LOG__
"""
SHA = "0123456789abcdef0123456789abcdef01234567"


class ReleaseNotesTest(unittest.TestCase):
    def test_renders_downloads_build_info_and_commit_log(self) -> None:
        rendered = MODULE.render(
            TEMPLATE,
            repository="VincentZyuApps/SkyModelViewerWinui",
            version="0.2.2-beta.3",
            sha=SHA.upper(),
            previous_tag="v0.2.1-beta.2",
            commits="- [`abc1234`](commit-url) feat: vertical comparison",
        )

        self.assertIn("downloads/VincentZyuApps/SkyModelViewerWinui/v0.2.2-beta.3/total", rendered)
        self.assertIn(
            "releases/download/v0.2.2-beta.3/SkyModelViewer-0.2.2-beta.3-win-x64.zip",
            rendered,
        )
        self.assertIn(
            "releases/download/v0.2.2-beta.3/SkyModelViewer-0.2.2-beta.3-win-x64-setup.exe",
            rendered,
        )
        self.assertIn(f"sha={SHA}", rendered)
        self.assertIn("releases/tag/v0.2.1-beta.2", rendered)
        self.assertIn("feat: vertical comparison", rendered)
        self.assertNotRegex(rendered, MODULE.PLACEHOLDER_PATTERN)

    def test_describes_initial_release_and_empty_log(self) -> None:
        rendered = MODULE.render(
            TEMPLATE,
            repository="owner/repository",
            version="1.0.0",
            sha=SHA,
            previous_tag="",
            commits="",
        )

        self.assertIn("首次发布 / Initial release", rendered)
        self.assertIn("暂无提交记录 / No commits found.", rendered)

    def test_rejects_short_commit_sha(self) -> None:
        with self.assertRaisesRegex(MODULE.ReleaseNotesError, "complete 40-character SHA"):
            MODULE.render(
                TEMPLATE,
                repository="owner/repository",
                version="1.0.0",
                sha="abc1234",
                previous_tag="",
                commits="- commit",
            )

    def test_rejects_unknown_placeholder(self) -> None:
        with self.assertRaisesRegex(MODULE.ReleaseNotesError, "__UNKNOWN__"):
            MODULE.render(
                TEMPLATE + "__UNKNOWN__\n",
                repository="owner/repository",
                version="1.0.0",
                sha=SHA,
                previous_tag="",
                commits="- commit",
            )

    def test_allows_placeholder_like_text_in_commit_titles(self) -> None:
        rendered = MODULE.render(
            TEMPLATE,
            repository="owner/repository",
            version="1.0.0",
            sha=SHA,
            previous_tag="",
            commits="- docs: explain __EXAMPLE__ placeholder",
        )

        self.assertIn("__EXAMPLE__", rendered)


if __name__ == "__main__":
    unittest.main()
