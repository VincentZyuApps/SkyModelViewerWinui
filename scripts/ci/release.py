from __future__ import annotations

import argparse
import re
from pathlib import Path


PLACEHOLDER_PATTERN = re.compile(r"__[A-Z][A-Z0-9_]*__")
SHA_PATTERN = re.compile(r"[0-9a-fA-F]{40}")


class ReleaseNotesError(ValueError):
    pass


def render(
    template: str,
    *,
    repository: str,
    version: str,
    sha: str,
    previous_tag: str,
    commits: str,
) -> str:
    if repository.count("/") != 1 or any(char.isspace() for char in repository):
        raise ReleaseNotesError(f"Invalid GitHub repository: {repository!r}")
    if not version or any(char.isspace() for char in version):
        raise ReleaseNotesError(f"Invalid product version: {version!r}")
    if SHA_PATTERN.fullmatch(sha) is None:
        raise ReleaseNotesError("Release commit must be a complete 40-character SHA")

    tag = f"v{version}"
    asset_base = f"SkyModelViewer-{version}-win-x64"
    release_base = f"https://github.com/{repository}/releases"
    downloads = f"{release_base}/download/{tag}"
    previous_release = (
        f"[`{previous_tag}`]({release_base}/tag/{previous_tag})"
        if previous_tag
        else "首次发布 / Initial release"
    )
    replacements = {
        "__REPOSITORY__": repository,
        "__VERSION__": version,
        "__TAG__": tag,
        "__SHA__": sha.lower(),
        "__ASSET_URL__": f"{downloads}/{asset_base}.zip",
        "__SETUP_ASSET_URL__": f"{downloads}/{asset_base}-setup.exe",
        "__PREVIOUS_RELEASE__": previous_release,
        "__COMMIT_LOG__": commits.strip() or "- 暂无提交记录 / No commits found.",
    }
    unknown = sorted(set(PLACEHOLDER_PATTERN.findall(template)) - replacements.keys())
    if unknown:
        raise ReleaseNotesError(f"Unknown release template placeholders: {', '.join(unknown)}")

    rendered = template
    for placeholder, value in replacements.items():
        rendered = rendered.replace(placeholder, value)
    return rendered.rstrip() + "\n"


def repository_root() -> Path:
    return Path(__file__).resolve().parents[2]


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Render Sky Model Viewer release notes.")
    parser.add_argument("--repository", required=True)
    parser.add_argument("--version", required=True)
    parser.add_argument("--sha", required=True)
    parser.add_argument("--previous-tag", default="")
    parser.add_argument("--commits", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args(argv)

    try:
        template = (repository_root() / ".github" / "release_template.md").read_text(
            encoding="utf-8"
        )
        notes = render(
            template,
            repository=args.repository,
            version=args.version,
            sha=args.sha,
            previous_tag=args.previous_tag,
            commits=args.commits,
        )
        args.output.write_text(notes, encoding="utf-8", newline="\n")
    except (OSError, UnicodeError, ReleaseNotesError) as exc:
        parser.error(str(exc))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
