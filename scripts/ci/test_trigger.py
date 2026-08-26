from __future__ import annotations

import importlib.util
import sys
import unittest
from pathlib import Path


SCRIPT = Path(__file__).with_name("trigger.py")
SPEC = importlib.util.spec_from_file_location("ci_trigger", SCRIPT)
assert SPEC is not None and SPEC.loader is not None
MODULE = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = MODULE
SPEC.loader.exec_module(MODULE)


class TriggerTest(unittest.TestCase):
    def test_artifact_tokens(self) -> None:
        self.assertEqual("artifact", MODULE.classify("feat: UI [build-action]"))
        self.assertEqual("artifact", MODULE.classify("feat: UI [build action]"))

    def test_release_tokens(self) -> None:
        self.assertEqual("release", MODULE.classify("release: vNext [build-release]"))
        self.assertEqual("release", MODULE.classify("release: vNext [build release]"))

    def test_release_wins_when_both_are_present(self) -> None:
        message = "[build-action]\n\n[build release]"
        self.assertEqual("release", MODULE.classify(message))

    def test_tokens_are_case_sensitive_and_bracketed(self) -> None:
        for message in (
            "[BUILD-ACTION]",
            "build-action",
            "[build_action]",
            "[build-release-now]",
        ):
            with self.subTest(message=message):
                self.assertEqual("none", MODULE.classify(message))


if __name__ == "__main__":
    unittest.main()
