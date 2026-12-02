from __future__ import annotations

import argparse
import html
import re
import subprocess
from dataclasses import dataclass
from pathlib import Path
from urllib.parse import quote


ROOT = Path(__file__).resolve().parents[2]
PLACEHOLDER_PATTERN = re.compile(r"__[A-Z][A-Z0-9_]*__")
SHA_PATTERN = re.compile(r"[0-9a-fA-F]{40}")
VERSION_PATTERN = re.compile(r"\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?")
CHANGELOG_HEADING = re.compile(r"^## \[([^\]\n]+)\] - \d{4}-\d{2}-\d{2}[ \t]*$", re.MULTILINE)
CONVENTIONAL = re.compile(r"^([a-z]+)(?:\([^)]+\))?!?:\s+")
TRIGGER = re.compile(r"\[(?:build[- ](?:action|release)|pub-page|release-latest)\]")
GROUPS = (
    ("新功能与改进 / Features and improvements", {"feat", "perf", "style", "refactor"}),
    ("修复 / Fixes", {"fix", "revert"}),
    ("文档 / Documentation", {"docs"}),
    ("构建、维护与其他 / Build, maintenance and other changes", set()),
)


class ReleaseNotesError(ValueError):
    pass


@dataclass(frozen=True)
class Commit:
    sha: str
    subject: str
    message: str


def git(root: Path, *args: str) -> str:
    return subprocess.check_output(["git", *args], cwd=root, encoding="utf-8")


def previous_release(root: Path, candidates: list[str], *, version: str, sha: str) -> str:
    # API order is only a tie-breaker when multiple releases share a commit.
    by_commit: dict[str, str] = {}
    for tag in candidates:
        if not tag.startswith("v") or not VERSION_PATTERN.fullmatch(tag[1:]) or tag == f"v{version}":
            continue
        resolved = subprocess.run(
            ["git", "rev-parse", "--verify", "--quiet", f"refs/tags/{tag}^{{commit}}"],
            cwd=root, capture_output=True, text=True, check=False,
        )
        if resolved.returncode == 0:
            by_commit.setdefault(resolved.stdout.strip(), tag)
    if not by_commit:
        return ""
    return next((by_commit[commit] for commit in git(root, "rev-list", "--date-order", sha).splitlines()
                 if commit in by_commit), "")


def read_commits(root: Path, sha: str, previous: str) -> list[Commit]:
    revision = f"refs/tags/{previous}..{sha}" if previous else sha
    raw = git(root, "log", "--no-notes", "--topo-order", "--encoding=UTF-8", "-z",
              "--format=%H%x00%s%x00%B", revision, "--")
    fields = raw.removesuffix("\0").split("\0") if raw else []
    if len(fields) % 3:
        raise ReleaseNotesError("Unexpected Git commit record format")
    return [Commit(*fields[i:i + 3]) for i in range(0, len(fields), 3)]


def changelog_summary(changelog: str, version: str) -> str:
    # Match only the exact release, not Unreleased or a nearby prerelease.
    headings = list(re.finditer(r"^## .+$", changelog, re.MULTILINE))
    for i, heading in enumerate(headings):
        version_heading = CHANGELOG_HEADING.fullmatch(heading.group())
        if version_heading and version_heading[1] == version:
            end = headings[i + 1].start() if i + 1 < len(headings) else len(changelog)
            return changelog[heading.end():end].strip()
    return ""


def summary_from_commits(commits: list[Commit], base: str) -> str:
    sections: list[list[str]] = [[] for _ in GROUPS]
    for commit in commits:
        match = CONVENTIONAL.match(commit.subject)
        kind = match[1] if match else ""
        subject = TRIGGER.sub("", CONVENTIONAL.sub("", commit.subject)).strip() or "无标题 / No subject"
        escaped = re.sub(r"([\\`*_\[\]~|])", r"\\\1", html.escape(subject, quote=False))
        index = next((i for i, (_, kinds) in enumerate(GROUPS) if kind in kinds), len(GROUPS) - 1)
        sections[index].append(f"- {escaped} ([`{commit.sha[:7]}`]({base}/commit/{commit.sha}))")
    return "\n\n".join(f"### {title}\n\n" + "\n".join(items)
                       for (title, _), items in zip(GROUPS, sections) if items) or "暂无变更。 / No changes."


def full_commit_log(commits: list[Commit], base: str) -> str:
    if not commits:
        return "暂无提交记录。 / No commits found."
    entries = []
    for commit in commits:
        # Fence raw Git messages as text; Markdown, trailers and CI tokens stay verbatim.
        message = commit.message.removesuffix("\n")
        longest = max((len(run) for run in re.findall(r"`+", message)), default=0)
        fence = "`" * max(3, longest + 1)
        entries.append(f"[`{commit.sha[:7]}`]({base}/commit/{commit.sha})\n\n{fence}text\n{message}\n{fence}")
    return (f"<details>\n<summary>展开完整提交记录 / Full commit messages ({len(commits)})</summary>\n\n"
            + "\n\n".join(entries) + "\n\n</details>")


def download_links(base: str, tag: str, assets: list[str]) -> str:
    items = []
    for asset in assets:
        if not re.fullmatch(r"[A-Za-z0-9_+.\-]+", asset) or asset in {".", ".."}:
            raise ReleaseNotesError(f"Invalid release asset name: {asset!r}")
        label = ("Windows x64 安装版 / Setup EXE" if asset.endswith("-setup.exe") else
                 "Windows x64 便携版 / Portable ZIP" if asset.endswith(".zip") else
                 "SHA-256 校验 / Checksum" if asset.endswith(".sha256") else "下载 / Download")
        items.append(f"- **{label}** — [`{asset}`]({base}/releases/download/{quote(tag)}/{quote(asset)})")
    return "\n".join(items) or "此版本没有附件。 / No attached assets."


def render(template: str, *, repository: str, version: str, sha: str, previous_tag: str,
           commits: list[Commit], assets: list[str], changelog: str = "") -> str:
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repository):
        raise ReleaseNotesError(f"Invalid GitHub repository: {repository!r}")
    if not VERSION_PATTERN.fullmatch(version):
        raise ReleaseNotesError(f"Invalid product version: {version!r}")
    if not SHA_PATTERN.fullmatch(sha):
        raise ReleaseNotesError("Release commit must be a complete 40-character SHA")
    if previous_tag and not (previous_tag.startswith("v") and VERSION_PATTERN.fullmatch(previous_tag[1:])):
        raise ReleaseNotesError(f"Invalid previous product tag: {previous_tag!r}")

    tag = f"v{version}"
    base = f"https://github.com/{repository}"
    previous = quote(previous_tag)
    history = f"{base}/compare/{previous}...{sha}" if previous else f"{base}/commits/{sha}"
    replacements = {
        "__VERSION__": version,
        "__SHA__": sha.lower(),
        "__COMMIT_URL__": f"{base}/commit/{sha.lower()}",
        "__PREVIOUS_RELEASE__": (f"[`{previous_tag}`]({base}/releases/tag/{previous})" if previous
                                 else "首次发布 / Initial release"),
        "__HISTORY_URL__": history,
        "__HIGHLIGHTS__": changelog_summary(changelog, version) or summary_from_commits(commits, base),
        "__DOWNLOADS__": download_links(base, tag, assets),
        "__COMMIT_LOG__": full_commit_log(commits, base),
    }
    unknown = sorted(set(PLACEHOLDER_PATTERN.findall(template)) - replacements.keys())
    if unknown:
        raise ReleaseNotesError(f"Unknown release template placeholders: {', '.join(unknown)}")
    return PLACEHOLDER_PATTERN.sub(lambda match: replacements[match[0]], template).rstrip() + "\n"


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Render Sky Model Viewer release notes.")
    parser.add_argument("--repository", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--sha", required=True)
    parser.add_argument("--published-tags", required=True, type=Path, help="One published release tag per line")
    parser.add_argument("--asset", action="append", required=True, help="Asset file name; repeat for each asset")
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args(argv)

    try:
        if not SHA_PATTERN.fullmatch(args.sha):
            raise ReleaseNotesError("Release commit must be a complete 40-character SHA")
        candidates = args.published_tags.read_text(encoding="utf-8").splitlines()
        previous = previous_release(ROOT, candidates, version=args.version, sha=args.sha)
        changelog = ROOT / "CHANGELOG.md"
        notes = render(
            (ROOT / ".github" / "release_template.md").read_text(encoding="utf-8"),
            repository=args.repository, version=args.version, sha=args.sha, previous_tag=previous,
            commits=read_commits(ROOT, args.sha, previous), assets=args.asset,
            changelog=changelog.read_text(encoding="utf-8") if changelog.is_file() else "",
        )
        args.output.write_text(notes, encoding="utf-8", newline="\n")
    except (OSError, UnicodeError, ReleaseNotesError, subprocess.CalledProcessError) as exc:
        parser.error(str(exc))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
