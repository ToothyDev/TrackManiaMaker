#!/usr/bin/env python3
"""CHANGELOG.md for the release workflow (decision 203).

changelog.py check VERSION [LATEST]  fail if VERSION can't be released: not a version, already in the changelog,
                                     nothing unreleased, or the LATEST released version never got its section
changelog.py notes                   print the unreleased items
changelog.py roll VERSION DATE       move the unreleased items into a section of their own for VERSION
"""
import re
import sys
from pathlib import Path

FILE = Path(__file__).resolve().parent.parent / "CHANGELOG.md"
UNRELEASED = "## [Unreleased]"
# Semantic Versioning without build metadata, which doesn't belong in a tag.
NUMBER = r"(0|[1-9]\d*)"
VERSION = re.compile(rf"{NUMBER}\.{NUMBER}\.{NUMBER}(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?")


def split(text):
    """The text up to and including the Unreleased heading, its items, and the older sections."""
    match = re.search(rf"^{re.escape(UNRELEASED)}[ \t]*\n(.*?)(?=^## |\Z)", text, re.M | re.S)
    if not match:
        sys.exit(f"CHANGELOG.md has no '{UNRELEASED}' section.")
    return text[: match.start()] + UNRELEASED + "\n", match[1].strip(), text[match.end():]


def has_section(text, version):
    return re.search(rf"^## \[{re.escape(version)}\]", text, re.M) is not None


def check(text, version, latest=""):
    if not VERSION.fullmatch(version):
        sys.exit(f"'{version}' is not a version like 1.0.0 or 1.0.0-beta.1 (no 'v' in front).")
    if has_section(text, version):
        sys.exit(f"CHANGELOG.md already has a section for {version}.")
    if latest and not has_section(text, latest):
        sys.exit(f"CHANGELOG.md has no section for the last release, {latest}: merge its changelog branch first.")
    if not re.search(r"^\s*[-*] \S", split(text)[1], re.M):
        sys.exit("Nothing to release: CHANGELOG.md has no items under Unreleased.")


def roll(text, version, date):
    head, items, older = split(text)
    return f"{head}\n## [{version}] - {date}\n\n{items}\n" + (f"\n{older}" if older else "")


def main(args):
    text = FILE.read_text(encoding="utf-8")
    match args:
        case ["check", version, *latest] if len(latest) <= 1:
            check(text, version, *latest)
        case ["notes"]:
            sys.stdout.reconfigure(encoding="utf-8")
            print(split(text)[1])
        case ["roll", version, date]:
            FILE.write_text(roll(text, version, date), encoding="utf-8", newline="\n")
        case _:
            sys.exit(__doc__)


main(sys.argv[1:])
