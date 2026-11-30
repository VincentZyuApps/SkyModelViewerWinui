"""Unit tests for the NetEase CN icon map parser (scripts/test/cn_icon_map.py)."""

from __future__ import annotations

import importlib.util
import struct
import sys
import unittest
from pathlib import Path

SCRIPT = Path(__file__).with_name("cn_icon_map.py")
SPEC = importlib.util.spec_from_file_location("cn_icon_map", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


def _str_const(buffer: bytearray, text: str) -> None:
    data = text.encode("utf-8") + b"\x00"
    buffer += struct.pack("<BI", 4, len(data)) + data


def _raw_str(buffer: bytearray, text: str) -> None:
    data = text.encode("utf-8") + b"\x00"
    buffer += struct.pack("<I", len(data)) + data


def _op_self(c_rk: int) -> int:
    return 12 | (c_rk << 14)


def _op_loadk(a: int, bx: int) -> int:
    return 7 | (a << 6) | (bx << 14)


def _op_call(a: int, b: int, c: int) -> int:
    return 29 | (a << 6) | (c << 14) | (b << 23)


def _op_newtable(a: int) -> int:
    return 17 | (a << 6)


def _op_settable(a: int, b_rk: int, c_rk: int) -> int:
    return 16 | (a << 6) | (c_rk << 14) | (b_rk << 23)


def _op_setlist(a: int, b: int, c: int) -> int:
    return 36 | (a << 6) | (c << 14) | (b << 23)


def _op_return(a: int) -> int:
    return 31 | (a << 14)


def build_fixture() -> bytes:
    """Build a minimal NetEase luac with two icons (both atlas encodings).

    Constants:
      0 resourceref, 1 Image, 2 UIPackedAtlas1, 3 resource, 4 ImageRegion,
      5 UiTestIconA, 6 image, 7 uv, 8 0.0, 9 0.5, 10 1.0, 11 UiTestIconB,
      12 UIPackedAtlas2
    """
    code = [
        # Encoding A: atlas index 2 (< 256) embedded as SETTABLE RK.
        _op_self(259), _op_loadk(1, 4), _op_call(0, 2, 2),
        _op_loadk(1, 5), _op_call(0, 2, 2), _op_newtable(1),
        _op_settable(1, 262, 258), _op_newtable(2),
        _op_loadk(3, 8), _op_loadk(4, 8), _op_loadk(5, 9), _op_loadk(6, 9),
        _op_setlist(2, 4, 1), _op_settable(1, 263, 2), _op_call(0, 2, 1),
        # Encoding B: atlas index 12 (>= 256) preloaded via LOADK into R2.
        _op_self(259), _op_loadk(1, 4), _op_call(0, 2, 2),
        _op_loadk(1, 11), _op_call(0, 2, 2), _op_newtable(1),
        _op_loadk(2, 12), _op_settable(1, 262, 2), _op_newtable(2),
        _op_loadk(3, 8), _op_loadk(4, 8), _op_loadk(5, 10), _op_loadk(6, 10),
        _op_setlist(2, 4, 1), _op_settable(1, 263, 2), _op_call(0, 2, 1),
        _op_return(1),
    ]

    constants = bytearray()
    for value in (
        "resourceref", "Image", "UIPackedAtlas1", "resource", "ImageRegion",
        "UiTestIconA", "image", "uv", 0.0, 0.5, 1.0, "UiTestIconB",
        "UIPackedAtlas2",
    ):
        if isinstance(value, str):
            _str_const(constants, value)
        elif isinstance(value, float):
            constants += struct.pack("<B", 3) + struct.pack("<d", value)

    header = b"\x1bLua" + bytes([0x52, 0, 1, 4, 8, 4, 8, 0]) + bytes(
        [0x19, 0x93, 0x0D, 0x0A, 0x1A, 0x0A]
    )

    proto = bytearray()
    proto += struct.pack("<ii", 0, 0)  # line defined / last line
    proto += bytes([0, 1, 3])  # numparams, is_vararg, maxstack
    proto += struct.pack("<I", len(code))
    for ins in code:
        proto += struct.pack("<I", ins & 0xFFFFFFFF)
    proto += struct.pack("<I", 13)  # const count
    proto += constants
    proto += struct.pack("<I", 0)  # proto count
    proto += struct.pack("<I", 1)  # upvalue count
    proto += bytes([0, 0])  # _ENV upvalue (instack=0, idx=0)
    _raw_str(proto, "@")  # source
    proto += struct.pack("<I", 0)  # lineinfo count
    proto += struct.pack("<I", 0)  # local count
    proto += struct.pack("<I", 1)  # upvalue name count
    _raw_str(proto, "_ENV")

    return header + bytes(proto)


class NetEaseIconMapTest(unittest.TestCase):
    def test_extracts_both_atlas_encodings(self) -> None:
        constants, code = MODULE.parse_luac(build_fixture())
        regions = MODULE.extract_regions(constants, code)
        self.assertEqual(
            {
                "UiTestIconA": {"atlas": "UIPackedAtlas1", "uv": [0.0, 0.0, 0.5, 0.5]},
                "UiTestIconB": {"atlas": "UIPackedAtlas2", "uv": [0.0, 0.0, 1.0, 1.0]},
            },
            regions,
        )

    def test_rejects_non_lua_input(self) -> None:
        with self.assertRaises(ValueError):
            MODULE.parse_luac(b"\x00\x01\x02\x03\x04")

    def test_rejects_non_52_version(self) -> None:
        with self.assertRaises(ValueError):
            MODULE.parse_luac(b"\x1bLua" + bytes([0x53]) + b"\x00" * 20)


if __name__ == "__main__":
    unittest.main()
