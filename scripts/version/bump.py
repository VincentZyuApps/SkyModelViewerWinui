from __future__ import annotations

import argparse
import json
import os
import re
import sys
import tempfile
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path


SEMVER_PATTERN = re.compile(
    r"^(?P<major>0|[1-9]\d*)\."
    r"(?P<minor>0|[1-9]\d*)\."
    r"(?P<patch>0|[1-9]\d*)"
    r"(?:-(?P<prerelease>"
    r"(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)"
    r"(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*"
    r"))?"
    r"(?:\+(?P<metadata>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$"
)

PROPS_FIELDS = (
    "VersionPrefix",
    "Version",
    "AssemblyVersion",
    "FileVersion",
    "InformationalVersion",
)


class VersionError(ValueError):
    pass


@dataclass(frozen=True)
class SemanticVersion:
    text: str
    major: int
    minor: int
    patch: int
    prerelease: str | None
    metadata: str | None

    @property
    def core(self) -> str:
        return f"{self.major}.{self.minor}.{self.patch}"

    @property
    def assembly(self) -> str:
        return f"{self.core}.0"


def parse_semver(value: str) -> SemanticVersion:
    match = SEMVER_PATTERN.fullmatch(value)
    if match is None:
        raise VersionError(f"Invalid SemVer version: {value!r}")
    return SemanticVersion(
        text=value,
        major=int(match.group("major")),
        minor=int(match.group("minor")),
        patch=int(match.group("patch")),
        prerelease=match.group("prerelease"),
        metadata=match.group("metadata"),
    )


def _local_name(tag: str) -> str:
    return tag.rsplit("}", 1)[-1]


def _load_props(path: Path) -> tuple[ET.ElementTree, dict[str, ET.Element]]:
    try:
        tree = ET.parse(path)
    except (OSError, ET.ParseError) as exc:
        raise VersionError(f"Unable to read {path}: {exc}") from exc

    found: dict[str, list[ET.Element]] = {name: [] for name in PROPS_FIELDS}
    for element in tree.getroot().iter():
        name = _local_name(element.tag)
        if name in found:
            found[name].append(element)

    invalid = [name for name, elements in found.items() if len(elements) != 1]
    if invalid:
        details = ", ".join(f"{name}={len(found[name])}" for name in invalid)
        raise VersionError(f"Expected one product version field in {path}: {details}")
    return tree, {name: elements[0] for name, elements in found.items()}


def _load_json(path: Path) -> dict[str, object]:
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, json.JSONDecodeError) as exc:
        raise VersionError(f"Unable to read {path}: {exc}") from exc
    if not isinstance(value, dict):
        raise VersionError(f"Expected a JSON object in {path}")
    return value


def _load_package_files(root: Path) -> tuple[dict[str, object], dict[str, object]]:
    package_path = root / "SkyModel.Webui" / "package.json"
    lock_path = root / "SkyModel.Webui" / "package-lock.json"
    package = _load_json(package_path)
    lock = _load_json(lock_path)

    if not isinstance(package.get("version"), str):
        raise VersionError(f"Expected a string version in {package_path}")
    if not isinstance(lock.get("version"), str):
        raise VersionError(f"Expected a string root version in {lock_path}")
    packages = lock.get("packages")
    if not isinstance(packages, dict) or not isinstance(packages.get(""), dict):
        raise VersionError(f"Expected packages[''] in {lock_path}")
    if not isinstance(packages[""].get("version"), str):
        raise VersionError(f"Expected a string packages[''].version in {lock_path}")
    return package, lock


def _json_text(value: dict[str, object]) -> str:
    return json.dumps(value, ensure_ascii=False, indent=2) + "\n"


def render_version_files(root: Path, version: SemanticVersion) -> dict[Path, str]:
    props_path = root / "Directory.Build.props"
    package_path = root / "SkyModel.Webui" / "package.json"
    lock_path = root / "SkyModel.Webui" / "package-lock.json"

    tree, fields = _load_props(props_path)
    fields["VersionPrefix"].text = version.core
    fields["Version"].text = version.text
    fields["AssemblyVersion"].text = version.assembly
    fields["FileVersion"].text = version.assembly
    fields["InformationalVersion"].text = version.text
    ET.indent(tree, space="  ")
    props_text = ET.tostring(tree.getroot(), encoding="unicode") + "\n"

    package, lock = _load_package_files(root)
    package["version"] = version.text
    lock["version"] = version.text
    packages = lock["packages"]
    assert isinstance(packages, dict)
    root_package = packages[""]
    assert isinstance(root_package, dict)
    root_package["version"] = version.text

    return {
        props_path: props_text,
        package_path: _json_text(package),
        lock_path: _json_text(lock),
    }


def _atomic_write(outputs: dict[Path, str]) -> None:
    temporary: list[tuple[Path, Path]] = []
    try:
        for destination, content in outputs.items():
            descriptor, raw_path = tempfile.mkstemp(
                prefix=f".{destination.name}.", suffix=".tmp", dir=destination.parent
            )
            temp_path = Path(raw_path)
            with os.fdopen(descriptor, "w", encoding="utf-8", newline="\n") as stream:
                stream.write(content)
                stream.flush()
                os.fsync(stream.fileno())
            temporary.append((temp_path, destination))

        for temp_path, destination in temporary:
            os.replace(temp_path, destination)
    finally:
        for temp_path, _ in temporary:
            temp_path.unlink(missing_ok=True)


def bump(root: Path, version: SemanticVersion) -> None:
    _atomic_write(render_version_files(root, version))


def check(root: Path) -> SemanticVersion:
    props_path = root / "Directory.Build.props"
    package_path = root / "SkyModel.Webui" / "package.json"
    lock_path = root / "SkyModel.Webui" / "package-lock.json"
    _, fields = _load_props(props_path)
    package, lock = _load_package_files(root)

    full = fields["Version"].text or ""
    version = parse_semver(full)
    expected_props = {
        "VersionPrefix": version.core,
        "Version": version.text,
        "AssemblyVersion": version.assembly,
        "FileVersion": version.assembly,
        "InformationalVersion": version.text,
    }
    for name, expected in expected_props.items():
        actual = fields[name].text or ""
        if actual != expected:
            raise VersionError(
                f"{props_path}: {name} is {actual!r}, expected {expected!r}"
            )

    packages = lock["packages"]
    assert isinstance(packages, dict)
    root_package = packages[""]
    assert isinstance(root_package, dict)
    version_sources = {
        f"{package_path}: version": package["version"],
        f"{lock_path}: version": lock["version"],
        f"{lock_path}: packages[''].version": root_package["version"],
    }
    for source, actual in version_sources.items():
        if actual != version.text:
            raise VersionError(f"{source} is {actual!r}, expected {version.text!r}")
    return version


def repository_root() -> Path:
    return Path(__file__).resolve().parents[2]


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Update or verify the shared WinUI and WebUI product version."
    )
    parser.add_argument("version", nargs="?", help="A complete Semantic Version")
    parser.add_argument(
        "--check", action="store_true", help="Verify all product versions are synchronized"
    )
    args = parser.parse_args(argv)
    if args.check == (args.version is not None):
        parser.error("provide either VERSION or --check")

    try:
        if args.check:
            print(check(repository_root()).text)
        else:
            version = parse_semver(args.version)
            bump(repository_root(), version)
            print(f"Updated product version to {check(repository_root()).text}")
    except VersionError as exc:
        print(f"version error: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
