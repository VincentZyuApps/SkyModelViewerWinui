from __future__ import annotations

import subprocess
import tempfile
import unittest
from pathlib import Path

from release import ROOT, Commit, ReleaseNotesError, changelog_summary, previous_release, read_commits, render


TEMPLATE = (ROOT / ".github" / "release_template.md").read_text(encoding="utf-8")
SHA = "0123456789abcdef0123456789abcdef01234567"


class ReleaseNotesTest(unittest.TestCase):
    def render(self, **overrides) -> str:
        args = dict(repository="owner/repository", version="0.3.5", sha=SHA.upper(),
                    previous_tag="v0.3.4", commits=[], assets=["SkyModelViewer-0.3.5-win-x64.zip"])
        args.update(overrides)
        return render(TEMPLATE, **args)

    def test_curated_highlights_take_precedence_over_generated_groups(self) -> None:
        changelog = "## [0.3.5] - 2026-12-01\n\n- Curated highlight\n\n## [0.3.4] - 2026-11-30\n- Older"
        notes = self.render(changelog=changelog, commits=[Commit(SHA, "feat: upgrade", "feat: upgrade\n")])
        self.assertIn("- Curated highlight", notes)
        self.assertNotIn("- Older", notes)
        self.assertNotIn("Features and improvements", notes)
        self.assertIn("feat: upgrade", notes)

    def test_changelog_requires_exact_version_and_stops_at_next_section(self) -> None:
        content = "## [0.3.5-rc.1] - 2026-12-01\n\n- Exact\n\n## Unreleased\n\n- Not shipped yet"
        self.assertEqual(changelog_summary(content, "0.3.5-rc.1"), "- Exact")
        self.assertEqual(changelog_summary(content, "0.3.5"), "")

    def test_automatic_summary_and_full_commit_fence(self) -> None:
        original = "feat(ui): 中文 [build-release] [release-latest]\n\nDetails __VERSION__\n```\n</details>\n\nSigned-off-by: A"
        commits = [Commit(SHA, original.splitlines()[0], original + "\n"),
                   Commit("f" * 40, "fix: repair [ui]", "fix: repair [ui]\n")]
        notes = self.render(commits=commits)
        summary, log = notes.split("<details>", 1)
        self.assertIn("Features and improvements", summary)
        self.assertIn("### 修复 / Fixes", summary)
        self.assertIn("- 中文 (", summary)
        self.assertIn(r"- repair \[ui\]", summary)
        self.assertNotIn("[build-release]", summary)
        self.assertNotIn("[release-latest]", summary)
        self.assertIn(f"````text\n{original}\n````", log)
        self.assertIn("Full commit messages (2)", log)

    def test_uses_actual_downloads_and_build_links(self) -> None:
        notes = self.render(assets=["setup-0.3.5-setup.exe", "portable.zip", "portable.zip.sha256"])
        self.assertIn("releases/download/v0.3.5/setup-0.3.5-setup.exe", notes)
        self.assertIn("releases/download/v0.3.5/portable.zip.sha256", notes)
        self.assertIn("releases/tag/v0.3.4", notes)
        self.assertIn(f"compare/v0.3.4...{SHA.upper()}", notes)
        self.assertIn(f"commit/{SHA}", notes)
        self.assertNotIn("Setup EXE", self.render())

    def test_initial_release_and_empty_log(self) -> None:
        notes = self.render(previous_tag="")
        self.assertIn("Initial release", notes)
        self.assertIn("No commits found", notes)
        self.assertIn(f"/commits/{SHA.upper()}", notes)

    def test_rejects_invalid_sha_asset_and_placeholder(self) -> None:
        with self.assertRaisesRegex(ReleaseNotesError, "complete 40-character SHA"):
            self.render(sha="abc1234")
        with self.assertRaisesRegex(ReleaseNotesError, "Invalid release asset name"):
            self.render(assets=["../setup.exe"])
        with self.assertRaisesRegex(ReleaseNotesError, "__UNKNOWN__"):
            render("__UNKNOWN__", repository="owner/repo", version="0.3.5", sha=SHA,
                   previous_tag="", commits=[], assets=[])


class GitHistoryTest(unittest.TestCase):
    def test_ignores_resource_and_unreachable_tags_and_preserves_commit_body(self) -> None:
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)

            def git(*args: str) -> str:
                return subprocess.check_output(
                    ["git", "-c", "user.name=Test", "-c", "user.email=test@example.invalid",
                     "-c", "commit.gpgsign=false", *args], cwd=root, encoding="utf-8",
                ).strip()

            git("init", "--quiet")
            git("commit", "--quiet", "--allow-empty", "-m", "first")
            git("tag", "v0.3.3")
            git("commit", "--quiet", "--allow-empty", "-m", "previous")
            git("tag", "v0.3.4")
            git("commit", "--quiet", "--allow-empty", "-m", "feat: preview", "-m", "Body line 1\nBody line 2")
            git("tag", "fonts-v1")
            head = git("rev-parse", "HEAD")
            git("tag", "v0.3.5")
            git("commit", "--quiet", "--allow-empty", "-m", "future")
            git("tag", "v9.0.0")

            previous = previous_release(root, ["v9.0.0", "fonts-v1", "v0.3.5", "v0.3.3", "v0.3.4"],
                                        version="0.3.5", sha=head)
            self.assertEqual(previous, "v0.3.4")
            self.assertEqual(read_commits(root, head, previous), [
                Commit(head, "feat: preview", "feat: preview\n\nBody line 1\nBody line 2\n"),
            ])


if __name__ == "__main__":
    unittest.main()
