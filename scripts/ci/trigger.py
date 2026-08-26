from __future__ import annotations

import argparse


ARTIFACT_TOKENS = ("[build-action]", "[build action]")
RELEASE_TOKENS = ("[build-release]", "[build release]")


def classify(message: str) -> str:
    if any(token in message for token in RELEASE_TOKENS):
        return "release"
    if any(token in message for token in ARTIFACT_TOKENS):
        return "artifact"
    return "none"


def main() -> None:
    parser = argparse.ArgumentParser(description="Classify a CI commit-message trigger.")
    parser.add_argument("--message", required=True)
    args = parser.parse_args()
    print(classify(args.message))


if __name__ == "__main__":
    main()
