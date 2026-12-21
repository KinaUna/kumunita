#!/usr/bin/env python3
"""Write the per-language unreviewed-key lists (ADR 0005; the I15 deliverable).

The bundled de/fr/da baselines are machine-translated. Until a community
translator reviews a key, it is unreviewed: every key of the `en` universe
starts unreviewed for de/fr/da. Each language writes
`Localization/Keys/<lang>/_unreviewed.json` — a JSON array of key strings,
sorted ordinally. The leading underscore marks a bookkeeping file, not a
translation surface: `KnownTranslationKeys.Load` skips `_`-prefixed files
(the loader test pins it), so the list never pollutes the value maps.

`--check` fails if a key is missing from both a language file and the
list's bookkeeping: every `en` key must appear either in the language's
own surface files or in its `_unreviewed.json`. (A key present in a
language file is by definition a present translation; the check catches
the gap where a new `en` key was added but the language's list was not
regenerated — the machine-translated baseline must name every key it
still needs reviewing.)

Usage: python3 tools/society/unreviewed-keys.py [--check]
"""

import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
KEYS_DIR = ROOT / "src" / "Kumunita.Core" / "Localization" / "Keys"
LANGUAGES = ("de", "fr", "da")


def surface_keys(lang: str) -> set[str]:
    """Keys present in a language's surface files (non-underscore files)."""
    keys: set[str] = set()
    for path in sorted((KEYS_DIR / lang).glob("*.json")):
        if path.name.startswith("_"):
            continue
        keys.update(json.loads(path.read_text(encoding="utf-8")))
    return keys


def en_universe() -> set[str]:
    return surface_keys("en")


def unreviewed_keys(lang: str, universe: set[str]) -> list[str]:
    """Every universe key, sorted ordinally (the machine-translated floor).

    The generation is deliberately the whole universe: a new `en` key
    lands unreviewed until a translator edits it, and the generation
    step re-derives the list from the universe, never by hand.
    """
    return sorted(universe)


def write_lists() -> None:
    universe = en_universe()
    for lang in LANGUAGES:
        target = KEYS_DIR / lang / "_unreviewed.json"
        target.write_text(
            json.dumps(unreviewed_keys(lang, universe), indent=2, ensure_ascii=True) + "\n",
            encoding="utf-8",
        )
        print(f"wrote {target.relative_to(ROOT)} ({len(universe)} keys)")


def check() -> int:
    universe = en_universe()
    failures = []
    for lang in LANGUAGES:
        listed_path = KEYS_DIR / lang / "_unreviewed.json"
        if not listed_path.exists():
            failures.append(f"{lang}: _unreviewed.json is missing")
            continue
        listed = set(json.loads(listed_path.read_text(encoding="utf-8")))
        present = surface_keys(lang)
        unaccounted = universe - present - listed
        if unaccounted:
            failures.append(
                f"{lang}: {len(unaccounted)} key(s) missing from both the language "
                f"files and _unreviewed.json (e.g. {sorted(unaccounted)[:3]})"
            )
        stale = listed - universe
        if stale:
            failures.append(f"{lang}: {len(stale)} _unreviewed.json key(s) not in the en universe")
    if failures:
        for failure in failures:
            print(f"FAIL: {failure}")
        return 1
    print("OK: every en key is in a language file or its _unreviewed.json list")
    return 0


if __name__ == "__main__":
    sys.exit(check() if "--check" in sys.argv else (write_lists() or 0))
