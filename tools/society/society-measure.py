#!/usr/bin/env python3
"""Report and ratchet the society-scale counts tracked by the IMPROVE-SOCIETY lane.

Scale A (inclusion) of the IMPROVE round — the findings E1–E11 in
`docs/plans-milestones/plan-improve-society.md`. Mirror of tools/ux/ux-measure.py:
the baseline is a ratchet (a tracked count may only go DOWN), and every
`expect` entry in the baseline must measure true.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
BASELINE = ROOT / "tools/society/society-baseline.json"
TRACKED = (
    "html_lang_static",
    "ugc_render_no_lang",
    "email_bound_account_paths",
    "kiosk_no_pause",
    "guide_long_sentences_en",
)

# I05–I07 (plan-improve-society.md): the views that render user-authored text
# (an authored-in language, ADR 0018) and must carry `lang`/`dir` on the
# content. A file added to SURVIVORS is excluded from the count and MUST
# carry a one-line comment in this file justifying why it has no stored
# language (per I07).
UGC_VIEWS = (
    # I05 — batch 1
    "Posts/Detail.cshtml",
    "Shared/_PostReply.cshtml",
    "Groups/PostDetail.cshtml",
    "Groups/_GroupPostReplies.cshtml",
    "Announcement/Detail.cshtml",
    "Event/Detail.cshtml",
    "Groups/EventDetail.cshtml",
    # I06 — batch 2
    "Page/Show.cshtml",
    "StaticPages/Page.cshtml",
    "Projects/ProjectDetail.cshtml",
    "Todos/TodoDetail.cshtml",
    "Todos/_TodoComments.cshtml",
    "Todos/_TodoDisplay.cshtml",
    "Boards/BoardDetail.cshtml",
    # I07 — batch 3
    "Shared/_BoardCard.cshtml",
    "Inventory/Detail.cshtml",
    "Directory/Detail.cshtml",
    "Notes/Index.cshtml",
    "Notifications/Index.cshtml",
    "Event/Calendar.cshtml",
    "Shared/_MentionRenderer.cshtml",
)
SURVIVORS: tuple[str, ...] = (
    # I07 — justified survivors: surfaces with no stored authored-in language,
    # so they render no lang=/dir= by design (the card's "no stored language
    # passes none" clause). Each MUST carry its one-line justification here.
    # Personal notes store no LanguageCode (PersonalNote is deliberately a
    # D1/D2/D4 private surface — the service doc pins "no LanguageCode"); a
    # note is the resident's own raw writing, not a language-tagged doc.
    "Notes/Index.cshtml",  # no stored language: PersonalNote carries none by design (D1/D2/D4)
)  # S00 was empty; I07 added the justified survivors


def files_under(path: Path, pattern: str) -> list[Path]:
    return sorted(path.rglob(pattern)) if path.exists() else []


def count_html_lang_static() -> int:
    """E1 — 1 if a shared layout still hard-codes `<html lang="...">`."""
    static_lang = re.compile(r"<html\b[^>]*\blang\s*=\s*\"[^\"]*\"")
    for file in files_under(ROOT / "src/Kumunita.Web/Views/Shared", "*.cshtml"):
        if static_lang.search(file.read_text(encoding="utf-8")):
            return 1
    return 0


LANG_DIR = re.compile(r"\b(?:lang|dir)\s*=")


def count_ugc_render_no_lang() -> int:
    """E2 — UGC views that render authored-in content with no lang/dir."""
    count = 0
    for name in UGC_VIEWS:
        if name in SURVIVORS:
            continue
        file = ROOT / "src/Kumunita.Web/Views" / name
        if not file.exists():
            continue  # a renamed view should be re-listed here, not silently dropped
        if not LANG_DIR.search(file.read_text(encoding="utf-8")):
            count += 1
    return count


EMAIL_PARAM = re.compile(
    r"\bstring\s*\??\s+(?:email|emailAddress|email_address)\b", re.IGNORECASE
)
ACCOUNT_SEAMS = (
    "src/Kumunita.Core/Identity/IIdentityService.cs",
    "src/Kumunita.Core/Identity/IInvitationService.cs",
)
METHOD_SIG = re.compile(
    r"(?m)^\s*Task(?:<[^>]*>)?\s+(\w+)\s*\("
)


def count_email_bound_account_paths() -> int:
    """E3 — account-creation seams that require the person's own email.

    A Register*/ *Invite* interface method with an email parameter counts,
    unless its name contains "Managed" (the I31 managed-account lane).
    """
    count = 0
    for name in ACCOUNT_SEAMS:
        file = ROOT / name
        if not file.exists():
            continue
        text = file.read_text(encoding="utf-8")
        for match in METHOD_SIG.finditer(text):
            method = match.group(1)
            if "Managed" in method:
                continue
            if not (method.startswith("Register") or "Invite" in method):
                continue
            # take the argument list of this signature (balanced parens)
            end = text.find(")", match.end())
            if end < 0:
                continue
            args = text[match.end() : end]
            if EMAIL_PARAM.search(args):
                count += 1
    return count


PAUSE_AFFORDANCE = re.compile(r"kiosk-pause\b|\bKeyS\b|\"Space\"|'Space'")


def count_kiosk_no_pause() -> int:
    """E10 — 1 if the kiosk has no viewer pause affordance (WCAG 2.2.2).

    A pause control exposes a kiosk-pause hook or a Space (KeyS) toggle.
    The fullscreen button's aria-pressed is NOT a pause affordance (it does
    not stop cycling), so a bare aria-pressed match is deliberately not
    counted.
    """
    file = ROOT / "src/Kumunita.Web/client/lib/kiosk.ts"
    if not file.exists():
        return 0
    return 0 if PAUSE_AFFORDANCE.search(file.read_text(encoding="utf-8")) else 1


CODE_FENCE = re.compile(r"^```.*?^```[ \t]*$", re.MULTILINE | re.DOTALL)
HEADING = re.compile(r"(?m)^\s*#.*$")
LIST_MARKER = re.compile(r"(?m)^\s*(?:[-*+]\s+|\d+\.\s+)")
SENTENCE_END = re.compile(r"(?<=[.!?])\s+(?=[A-Z0-9\"'(])")


def count_guide_long_sentences_en() -> int:
    """E8 — guide sentences over 25 words (prose only, en).

    Sentence-final punctuation splits sentences; code fences, headings and
    list markers are not prose. Baseline 3e88224: 89 (the plan's E8).
    """
    long = 0
    for file in files_under(ROOT / "src/Kumunita.Core/Bootstrap/GuidePages/en", "*.md"):
        text = CODE_FENCE.sub("", file.read_text(encoding="utf-8"))
        text = HEADING.sub("", text)
        text = LIST_MARKER.sub("", text)
        for line in text.splitlines():
            for sentence in SENTENCE_END.split(line):
                words = sentence.split()
                if len(words) > 25:
                    long += 1
    return long


def measure() -> dict[str, int]:
    return {
        "html_lang_static": count_html_lang_static(),
        "ugc_render_no_lang": count_ugc_render_no_lang(),
        "email_bound_account_paths": count_email_bound_account_paths(),
        "kiosk_no_pause": count_kiosk_no_pause(),
        "guide_long_sentences_en": count_guide_long_sentences_en(),
    }


# ── Expectations (baseline "expect") ──────────────────────────────────────
# Later units add names here and then flip the baseline value to true:
# skip_link (I08), print_stylesheet (I21), rtl_dir_support (I03),
# managed_account_path (I31), delegation_surface (I36).

SKIP_LINK = re.compile(r"visually-hidden-focusable|skip[\s_-]?to")


def truth_skip_link() -> bool:
    """I08 — the layout carries a skip-to-content link."""
    file = ROOT / "src/Kumunita.Web/Views/Shared/_Layout.cshtml"
    return file.exists() and bool(SKIP_LINK.search(file.read_text(encoding="utf-8")))


PRINT_STYLESHEET = re.compile(r"@media\s+print")


def truth_print_stylesheet() -> bool:
    """I21 — a print stylesheet exists."""
    for file in files_under(ROOT / "src/Kumunita.Web/wwwroot/css", "*.css"):
        if PRINT_STYLESHEET.search(file.read_text(encoding="utf-8")):
            return True
    return False


def truth_rtl_dir_support() -> bool:
    """I03 — `<html dir>` driven by the content direction + RTL build wiring."""
    layout = ROOT / "src/Kumunita.Web/Views/Shared/_Layout.cshtml"
    if not layout.exists():
        return False
    text = layout.read_text(encoding="utf-8")
    return "dir=" in text and "bootstrap.rtl" in text


def truth_managed_account_path() -> bool:
    """I31 — a Register*Managed* seam exists in the identity surface."""
    file = ROOT / "src/Kumunita.Core/Identity/IIdentityService.cs"
    return file.exists() and "RegisterManagedAccountAsync" in file.read_text(encoding="utf-8")


def truth_delegation_surface() -> bool:
    """I35/I36 — grant write seams exist in the user-info surface."""
    file = ROOT / "src/Kumunita.Core/UserInfo/IUserInfoService.cs"
    if not file.exists():
        return False
    text = file.read_text(encoding="utf-8")
    return "CreateGrantAsync" in text and "RevokeGrantAsync" in text


def truths() -> dict[str, bool]:
    return {
        "skip_link": truth_skip_link(),
        "print_stylesheet": truth_print_stylesheet(),
        "rtl_dir_support": truth_rtl_dir_support(),
        "managed_account_path": truth_managed_account_path(),
        "delegation_surface": truth_delegation_surface(),
    }


def report(counts: dict[str, int], truth_values: dict[str, bool]) -> None:
    print("IMPROVE-SOCIETY measurements (report-only)")
    print(f"{'Category':<28} Count")
    print("-" * 36)
    for category in TRACKED:
        print(f"{category:<28} {counts[category]}")
    if truth_values:
        print("-" * 36)
        for name, value in truth_values.items():
            print(f"{name:<28} {'true' if value else 'false'}")


def check(baseline_path: Path, counts: dict[str, int], truth_values: dict[str, bool]) -> bool:
    try:
        baseline = json.loads(baseline_path.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError) as error:
        print(f"Society baseline could not be read: {error}", file=sys.stderr)
        return False
    limits = baseline.get("counts")
    if not isinstance(limits, dict):
        print("Society baseline has no counts object", file=sys.stderr)
        return False

    failures = []
    for category in TRACKED:
        limit = limits.get(category)
        if not isinstance(limit, int) or limit < 0:
            failures.append(f"{category}: invalid or missing baseline ({limit!r})")
        elif counts[category] > limit:
            failures.append(f"{category}: {counts[category]} exceeds baseline {limit}")
    for name, expected in (baseline.get("expect") or {}).items():
        actual = truth_values.get(name)
        if expected is not True:
            failures.append(f"expect {name}: baseline requires true (baseline {expected!r})")
        elif actual is not True:
            failures.append(f"expect {name}: required true, measured {actual!r}")
    if failures:
        print("Society baseline check failed:", file=sys.stderr)
        for failure in failures:
            print(f"  {failure}", file=sys.stderr)
        return False
    print("Society baseline check passed (no tracked count increased, all expectations true).")
    return True


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="fail if a tracked count exceeds baseline or an expectation is false")
    parser.add_argument("--baseline", type=Path, default=BASELINE, help=argparse.SUPPRESS)
    args = parser.parse_args()

    counts = measure()
    truth_values = truths()
    report(counts, truth_values)
    if args.check:
        return 0 if check(args.baseline, counts, truth_values) else 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
