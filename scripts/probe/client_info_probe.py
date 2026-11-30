"""Explore Sky client version metadata (Steam / NetEase) for the WinUI viewer.

Both clients ship a ``data/AppInfo.tgc`` file whose first lines encode the game
version, build number, channel/branch and a commit hash:

    Steam   G:\\GGames\\Steam\\steamapps\\common\\Sky Children of the Light\\data\\AppInfo.tgc
    NetEase G:\\GGames\\FeverApps\\sky\\data\\AppInfo.tgc

This script prints the parsed fields and any other version hints found on disk.
"""
from __future__ import annotations

import json
import struct
from pathlib import Path

STEAM_ROOT = Path(r"G:\GGames\Steam\steamapps\common\Sky Children of the Light")
NETEASE_ROOT = Path(r"G:\GGames\FeverApps\sky")


def parse_app_info(path: Path) -> dict[str, str]:
    lines = path.read_text(encoding="utf-8").splitlines()
    fields = {
        "appId": lines[0] if len(lines) > 0 else "",
        "environment": lines[1] if len(lines) > 1 else "",
        "branch": lines[2] if len(lines) > 2 else "",
        "channel": lines[3] if len(lines) > 3 else "",
        "version": lines[4] if len(lines) > 4 else "",
        "buildNumber": lines[5] if len(lines) > 5 else "",
    }
    # The commit hash is the second-to-last non-empty line.
    non_empty = [line for line in lines if line.strip()]
    if len(non_empty) >= 2:
        fields["commitHash"] = non_empty[-2]
    return fields


def main() -> None:
    for label, root in (("Steam", STEAM_ROOT), ("NetEase", NETEASE_ROOT)):
        info_path = root / "data" / "AppInfo.tgc"
        print(f"== {label} ==")
        if info_path.exists():
            for key, value in parse_app_info(info_path).items():
                print(f"  {key}: {value}")
        else:
            print("  AppInfo.tgc missing")

        # Steam has an appmanifest_*.acf carrying buildid; NetEase has config.json.
        if label == "Steam":
            manifest = Path(r"G:\GGames\Steam\steamapps\appmanifest_2325290.acf")
            if manifest.exists():
                text = manifest.read_text(encoding="utf-8")
                for line in text.splitlines():
                    if "buildid" in line:
                        print(f"  steamBuildId: {line.strip()}")
        else:
            config = root / "data" / "config.json"
            if config.exists():
                data = json.loads(config.read_text(encoding="utf-8"))
                for key in ("UpdateChannel", "ServerId", "environmentFlag"):
                    if key in data:
                        print(f"  config.{key}: {data[key]}")


if __name__ == "__main__":
    main()
