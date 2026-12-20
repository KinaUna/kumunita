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
    "dir_not_direction",
)

# The UGC render-site scan (ADR 0018): every view under
# src/Kumunita.Web/Views that renders user-authored text must carry
# `lang`/`dir` on the content. The scan counts render sites, not files:
# a view that wraps one render and leaves another bare is not clean, and
# a view added later is scanned without being listed here. A survivor
# MUST carry a one-line justification here; survivors are of two kinds:
# whole files with no stored authored-in language, and single fail-safe
# `else` branches (keyed "file:line" of the guarded bare render) that
# render only when the stored language code is blank.
SURVIVORS: tuple[str, ...] = (
    # I07 — justified survivors: surfaces with no stored authored-in language,
    # so they render no lang=/dir= by design (the card's "no stored language
    # passes none" clause). Personal notes store no LanguageCode (PersonalNote
    # is deliberately a D1/D2/D4 private surface — the service doc pins "no
    # LanguageCode"); a note is the resident's own raw writing, not a
    # language-tagged doc.
    "Notes/Index.cshtml",  # no stored language: PersonalNote carries none by design (D1/D2/D4)
    # Fail-safe else branches: each renders bare only when the stored
    # authored-in language code is blank/whitespace, so there is no language
    # to attribute; the guarded branch above it carries lang="@.
    "StaticPages/Page.cshtml:25",  # fail-safe: else of `bodyLang is not null` guard (blank code)
    "Todos/_TodoDisplay.cshtml:67",  # fail-safe: else of `trBodyLang is not null` guard (blank code)
    "Boards/BoardDetail.cshtml:214",  # fail-safe: else of `boardBodyLang is not null` guard (blank code)
    "Boards/BoardDetail.cshtml:248",  # fail-safe: else of `trBodyLang is not null` guard (blank code)
    "Groups/EventDetail.cshtml:129",  # fail-safe: else of `eventBodyLang is not null` guard (blank code)
    "Todos/TodoDetail.cshtml:389",  # fail-safe: else of `todoBodyLang is not null` guard (blank code)
    # _MentionRenderer.cshtml renders its `final` string (the MarkdownRenderer
    # output plus the mention pass), not RenderHtml( directly; its call sites
    # are covered by the MentionBodyModel language-argument rule and its own
    # contentLang wrapper.
    "Shared/_MentionRenderer.cshtml",  # renders `final`, not RenderHtml(; covered by MentionBodyModel rule + contentLang wrapper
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


def _view_rel(file: Path, views_root: Path) -> str:
    return file.relative_to(views_root).as_posix()


def _is_survivor(file: Path, views_root: Path, lineno: int | None) -> bool:
    """True when `file` (whole-file survivor) or `file:lineno` (fail-safe
    `else` branch) is listed in SURVIVORS."""
    rel = _view_rel(file, views_root)
    if rel in SURVIVORS:
        return True
    return lineno is not None and f"{rel}:{lineno}" in SURVIVORS


def _top_level_arg_count(text: str, open_paren: int) -> int:
    """Number of top-level arguments in the call whose `(` is at `open_paren`.

    Commas nested in calls, brackets, or string literals do not count, so
    `new MentionBodyModel(Join("a, b", "c"), author, "en")` has 3 arguments.
    """
    depth = 0
    in_string = False
    escaped = False
    args = 0
    seen = False
    for i in range(open_paren, len(text)):
        char = text[i]
        if in_string:
            if escaped:
                escaped = False
            elif char == "\\":
                escaped = True
            elif char == '"':
                in_string = False
            continue
        if char == '"':
            in_string = True
            seen = True
        elif char in "([{":
            depth += 1
        elif char in ")]}":
            depth -= 1
            if depth == 0:
                return args + 1 if seen else 0
        elif char == "," and depth == 1:
            args += 1
            seen = True
        elif not char.isspace():
            seen = True
    return 0


def _enclosing_tag_has_lang(text: str, call_pos: int) -> bool:
    """True when the opening tag enclosing the call at `call_pos` carries a
    language: `lang="@` (the inline shape), or `lang=\\"` (the interpolated
    `Html.Raw($"lang=\\"..\\"")` shape) — the tag starting at the nearest
    `<` before the call, through its closing `>` (or the end of the prefix
    when the tag spans lines and is still open). A closing tag `</...>`
    before the call means no enclosing opening tag was found."""
    prefix = text[:call_pos]
    tag_start = prefix.rfind("<")
    if tag_start < 0 or prefix[tag_start : tag_start + 2] == "</":
        return False
    close = prefix.find(">", tag_start)
    tag = prefix[tag_start:] if close < 0 else prefix[tag_start : close + 1]
    return 'lang="@' in tag or 'lang=\\"' in tag


def _in_local_function_definition(line: str, call_pos: int) -> bool:
    """True when the call sits on a local-function definition line in the
    expression-bodied form, e.g.
    `string CommentBodyHtml(string body) => ...RenderHtml(...)`: the
    definition is not a render site, the call site is."""
    before = line[:call_pos]
    return bool(
        re.search(
            r"(?m)(?:^|;)\s*(?:[\w<>\[\],\s]*\s+)?\w+\s*\([^()]*\)\s*=>",
            before,
        )
    )


MENTION_MODEL_CALL = re.compile(r"\bnew\s+MentionBodyModel\s*\(")
RENDER_HTML_CALL = re.compile(r"\bMarkdownRenderer\.RenderHtml\s*\(")


def count_ugc_render_no_lang(views_root: Path | None = None) -> int:
    """E2 — UGC render sites that render authored-in content with no lang.

    Scans every `*.cshtml` under `views_root` (default
    `src/Kumunita.Web/Views`) and counts, per render site:

    1. `new MentionBodyModel(` with fewer than 3 top-level arguments —
       the record's third parameter is the authored-in language
       (ADR 0018), and its empty default is exactly the bug.
    2. `MarkdownRenderer.RenderHtml(` whose enclosing opening tag does not
       carry `lang="@`. Definitions inside a local function are not render
       sites; whole-file and `file:line` SURVIVORS are not counted.
    """
    if views_root is None:
        views_root = ROOT / "src/Kumunita.Web/Views"
    count = 0
    for file in files_under(views_root, "*.cshtml"):
        if _is_survivor(file, views_root, None):
            continue
        text = file.read_text(encoding="utf-8")
        for match in MENTION_MODEL_CALL.finditer(text):
            if _top_level_arg_count(text, match.end() - 1) < 3:
                count += 1
        offset = 0
        for line in text.splitlines(keepends=True):
            for match in RENDER_HTML_CALL.finditer(line):
                if not _in_local_function_definition(line, match.start()):
                    if not _is_survivor(file, views_root, text.count("\n", 0, offset) + 1) and not _enclosing_tag_has_lang(text, offset + match.start()):
                        count += 1
            offset += len(line)
        # Local-function wrappers: a `RenderHtml(` inside a `string F(...) =>`
        # definition is not itself a site, but each `F(` call site renders
        # the body, so judge it on its enclosing element like a direct call.
        for func_match in LOCAL_FUNCTION_DEF.finditer(text):
            func_name, definition = func_match.group(1), func_match.group(0)
            if not RENDER_HTML_CALL.search(definition):
                continue
            for call in re.finditer(r"\b" + re.escape(func_name) + r"\s*\(", text):
                if func_match.start() <= call.start() < func_match.end() or _is_survivor(file, views_root, text.count("\n", 0, call.start()) + 1):
                    continue
                if not _enclosing_tag_has_lang(text, call.start()):
                    count += 1
    return count


LOCAL_FUNCTION_DEF = re.compile(
    r"(?m)^\s*(?:[\w<>\[\],\s]*\s+)?(\w+)\s*\([^()]*\)\s*=>.*$"
)


DIR_ATTR = re.compile(r'\bdir\s*=\s*"([^"]*)"')
TEXT_DIRECTION_FOR = re.compile(r"\bTextDirection\.For\s*\(")


def _strip_code_blocks(text: str) -> str:
    """Blank out `@{ ... }` code blocks and `@functions { ... }` blocks
    (both brace-balanced) and `@* ... *@` comments, preserving offsets,
    so attribute scans see markup only. `@if`/`@foreach` openers keep
    their markup and are not stripped."""
    chars = list(text)
    for opener, closer in (("@{", None), ("@functions", None), ("@*", "*@")):
        start = 0
        while True:
            i = text.find(opener, start)
            if i < 0:
                break
            if closer is not None:
                end = text.find(closer, i + len(opener))
                if end < 0:
                    break
                end += len(closer)
            else:
                # Brace-balanced: skip whitespace to the first `{`, then
                # count from there (`@functions` has a space before it).
                end = text.find("{", i + len(opener))
                if end < 0:
                    break
                depth = 0
                while end < len(text):
                    if text[end] == "{":
                        depth += 1
                    elif text[end] == "}":
                        depth -= 1
                        if depth == 0:
                            end += 1
                            break
                    end += 1
            for j in range(i, end):
                if chars[j] != "\n":
                    chars[j] = " "
            start = end
    return "".join(chars)


def count_dir_not_direction(views_root: Path | None = None) -> int:
    """`dir` values not produced by TextDirection.For (the single source
    of truth for direction, ADR 0018 / the TextDirection seam).

    Counts every `dir="..."` attribute whose value is not a
    `TextDirection.For(...)` call (inline, in `@(...)`, or as a
    `Html.Raw($"dir=\\"..." dir from TextDirection.For")` interpolation),
    nor a bare variable the file assigns from `TextDirection.For`. A
    hard-coded `dir="rtl"` or a raw language-derived value counts.
    Unquoted `dir=@...` renderings (the layout's expression form) are
    not attribute values and are not counted. Matches inside `@{ }` code
    blocks (e.g. a `sb.Append("dir=")` URL builder) are not attributes
    and are skipped.
    """
    if views_root is None:
        views_root = ROOT / "src/Kumunita.Web/Views"
    count = 0
    for file in files_under(views_root, "*.cshtml"):
        text = file.read_text(encoding="utf-8")
        assigned = set(re.findall(r"\b(\w+)\s*=[^;\n]*TextDirection\.For\s*\(", text))
        markup = _strip_code_blocks(text)
        for match in DIR_ATTR.finditer(markup):
            value = match.group(1)
            if TEXT_DIRECTION_FOR.search(value):
                continue
            bare = value.lstrip("@(").rstrip(")")
            if re.fullmatch(r"[A-Za-z_]\w*", bare) and bare in assigned:
                continue
            count += 1
        # Interpolated `Html.Raw($"lang=\"..\" dir=\"{TextDirection.For(..)}\"")`
        # shapes: the quoted `dir="` is inside a string literal, so DIR_ATTR
        # cannot see it. A `dir=\"` whose interpolation contains no
        # TextDirection.For before its closing `}` counts.
        for match in re.finditer(r'dir=\\"\s*\{', text):
            end = text.find("}", match.end())
            if end >= 0 and not TEXT_DIRECTION_FOR.search(text[match.end() : end]):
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
        "dir_not_direction": count_dir_not_direction(),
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
