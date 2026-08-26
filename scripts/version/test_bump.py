from __future__ import annotations

import importlib.util
import json
import sys
import tempfile
import unittest
from pathlib import Path


SCRIPT = Path(__file__).with_name("bump.py")
SPEC = importlib.util.spec_from_file_location("version_bump", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


class VersionBumpTest(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.root = Path(self.temporary.name)
        webui = self.root / "SkyModel.Webui"
        webui.mkdir()
        (self.root / "Directory.Build.props").write_text(
            """<Project>
  <PropertyGroup>
    <VersionPrefix>0.1.0</VersionPrefix>
    <Version>0.1.0</Version>
    <AssemblyVersion>0.1.0.0</AssemblyVersion>
    <FileVersion>0.1.0.0</FileVersion>
    <InformationalVersion>0.1.0</InformationalVersion>
    <Product>Sky Model Viewer</Product>
  </PropertyGroup>
</Project>
""",
            encoding="utf-8",
        )
        self.package = {
            "name": "skymodel-webui",
            "version": "0.1.0",
            "dependencies": {"three": "^0.185.1"},
        }
        self.lock = {
            "name": "skymodel-webui",
            "version": "0.1.0",
            "lockfileVersion": 3,
            "packages": {
                "": {
                    "name": "skymodel-webui",
                    "version": "0.1.0",
                    "dependencies": {"three": "^0.185.1"},
                },
                "node_modules/three": {"version": "0.185.1"},
            },
        }
        self._write_json(webui / "package.json", self.package)
        self._write_json(webui / "package-lock.json", self.lock)

    def tearDown(self) -> None:
        self.temporary.cleanup()

    @staticmethod
    def _write_json(path: Path, value: dict[str, object]) -> None:
        path.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")

    def _bump(self, value: str) -> None:
        MODULE.bump(self.root, MODULE.parse_semver(value))

    def test_updates_stable_version_sources(self) -> None:
        self._bump("0.2.0")
        version = MODULE.check(self.root)
        self.assertEqual("0.2.0", version.text)
        props = (self.root / "Directory.Build.props").read_text(encoding="utf-8")
        self.assertIn("<AssemblyVersion>0.2.0.0</AssemblyVersion>", props)

    def test_supports_prerelease_and_build_metadata(self) -> None:
        self._bump("1.4.0-rc.2+windows.7")
        version = MODULE.check(self.root)
        self.assertEqual("1.4.0-rc.2+windows.7", version.text)
        self.assertEqual("1.4.0", version.core)

    def test_rejects_invalid_semver(self) -> None:
        for value in ("1.2", "v1.2.3", "01.2.3", "1.2.3-01", "1.2.3+"):
            with self.subTest(value=value):
                with self.assertRaises(MODULE.VersionError):
                    MODULE.parse_semver(value)

    def test_check_detects_unsynchronized_package(self) -> None:
        package_path = self.root / "SkyModel.Webui" / "package.json"
        package = json.loads(package_path.read_text(encoding="utf-8"))
        package["version"] = "9.9.9"
        self._write_json(package_path, package)
        with self.assertRaisesRegex(MODULE.VersionError, "expected '0.1.0'"):
            MODULE.check(self.root)

    def test_dependency_versions_are_unchanged(self) -> None:
        self._bump("2.0.0-beta.1")
        package = json.loads(
            (self.root / "SkyModel.Webui" / "package.json").read_text(encoding="utf-8")
        )
        lock = json.loads(
            (self.root / "SkyModel.Webui" / "package-lock.json").read_text(
                encoding="utf-8"
            )
        )
        self.assertEqual(self.package["dependencies"], package["dependencies"])
        self.assertEqual(
            self.lock["packages"]["node_modules/three"],
            lock["packages"]["node_modules/three"],
        )


if __name__ == "__main__":
    unittest.main()
