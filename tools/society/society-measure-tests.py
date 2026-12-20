#!/usr/bin/env python3
"""Tests for the F15 render-site scan in society-measure.py.

Dependency-free (stdlib only). Builds temp view trees with planted render
sites and asserts the per-site rules: MentionBodyModel language argument,
RenderHtml enclosing `lang="@`, fail-safe `else` survivors, local-function
definitions, and `dir` values produced by TextDirection.For (ADR 0018).
Run: python3 tools/society/society-measure-tests.py
"""

from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
_SPEC = importlib.util.spec_from_file_location(
    "society_measure", ROOT / "tools/society/society-measure.py"
)
assert _SPEC and _SPEC.loader
measure = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(measure)


def write_view(root: Path, rel: str, text: str) -> None:
    file = root / rel
    file.parent.mkdir(parents=True, exist_ok=True)
    file.write_text(text, encoding="utf-8")


class MentionBodyModelRule(unittest.TestCase):
    def test_two_argument_construction_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Posts/Detail.cshtml",
                '<partial name="_MentionRenderer" model="new MentionBodyModel(Model.Body, Model.AuthorSubjectId)" />',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 1)

    def test_three_argument_construction_does_not_count(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Posts/Detail.cshtml",
                '<partial name="_MentionRenderer" model="new MentionBodyModel(Model.Body, Model.AuthorSubjectId, Model.OriginalLanguageCode)" />',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_commas_inside_arguments_are_not_top_level(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            # Two real arguments, but one holds a comma inside a call.
            write_view(
                Path(tmp),
                "Posts/Detail.cshtml",
                'new MentionBodyModel(Join("a, b", "c"), Model.AuthorSubjectId)',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 1)
            write_view(
                Path(tmp),
                "Posts/Detail.cshtml",
                'new MentionBodyModel(Join("a, b", "c"), Model.AuthorSubjectId, "en")',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)


class RenderHtmlRule(unittest.TestCase):
    def test_bare_render_html_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Directory/Detail.cshtml",
                '<div class="rc-body">@Html.Raw(MarkdownRenderer.RenderHtml(Model.Bio))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 1)

    def test_lang_enclosing_tag_does_not_count(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Directory/Detail.cshtml",
                '<div class="rc-body" lang="@bioLang">@Html.Raw(MarkdownRenderer.RenderHtml(Model.Bio))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_multiline_enclosing_tag_with_lang_does_not_count(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Shared/_BoardCard.cshtml",
                '<div class="rc-body" lang="@cardBodyLang" dir="@Kumunita.Core.Localization.TextDirection.For(cardBodyLang)">\n'
                "    @Html.Raw(MarkdownRenderer.RenderHtml(card.Body))\n</div>",
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_fail_safe_else_in_survivor_file_does_not_count(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            # Pad so the guarded `else` RenderHtml( sits on the survivor line
            # (25) recorded in SURVIVORS for StaticPages/Page.cshtml.
            block = (
                "@if (bodyLang is not null)\n{\n"
                '    <div lang="@bodyLang">@Html.Raw(MarkdownRenderer.RenderHtml(Model.Body))</div>\n}\n'
                "else\n{\n"
                "    @Html.Raw(MarkdownRenderer.RenderHtml(Model.Body))\n}"
            )
            write_view(Path(tmp), "StaticPages/Page.cshtml", "\n" * 18 + block)
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_bare_render_in_survivor_file_outside_else_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "StaticPages/Page.cshtml",
                '<div class="rc-body">@Html.Raw(MarkdownRenderer.RenderHtml(Model.Body))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 1)

    def test_notes_index_is_a_whole_file_survivor(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Notes/Index.cshtml",
                '<div class="pn-note-body markdown mt-1">@Html.Raw(MarkdownRenderer.RenderHtml(row.Body))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_local_function_definition_is_not_a_render_site(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            # The definition line itself is not a site; the call site is
            # judged on its enclosing element — here it carries lang="@.
            write_view(
                Path(tmp),
                "Announcement/Detail.cshtml",
                "@{\n"
                "    string CommentBodyHtml(string body) => Kumunita.Web.Security.MarkdownRenderer.RenderHtml(body);\n}\n"
                '<div class="rc-body mt-1" lang="@commentLang">@Html.Raw(CommentBodyHtml(c.Body))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_local_function_call_site_without_lang_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Announcement/Detail.cshtml",
                "@{\n"
                "    string CommentBodyHtml(string body) => Kumunita.Web.Security.MarkdownRenderer.RenderHtml(body);\n}\n"
                '<div class="rc-body mt-1">@Html.Raw(CommentBodyHtml(c.Body))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 1)

    def test_mention_renderer_partial_is_excluded_from_rule_two(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Shared/_MentionRenderer.cshtml",
                "final = MarkdownRenderer.RenderHtml(Model.Body);",
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 0)

    def test_new_view_not_in_any_fixed_list_is_scanned(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "BrandNew/Thing.cshtml",
                '<div class="rc-body">@Html.Raw(MarkdownRenderer.RenderHtml(Model.Body))</div>',
            )
            self.assertEqual(measure.count_ugc_render_no_lang(Path(tmp)), 1)


class DirNotDirectionRule(unittest.TestCase):
    def test_text_direction_for_inline_does_not_count(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Notice/Index.cshtml",
                '<div lang="@bodyLang" dir="@Kumunita.Core.Localization.TextDirection.For(bodyLang)">x</div>',
            )
            self.assertEqual(measure.count_dir_not_direction(Path(tmp)), 0)

    def test_parenthesised_text_direction_for_does_not_count(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Event/Calendar.cshtml",
                '<div lang="@calBodyLang" dir="@(TextDirection.For(calBodyLang))">x</div>',
            )
            self.assertEqual(measure.count_dir_not_direction(Path(tmp)), 0)

    def test_bare_variable_assigned_from_text_direction_for_does_not_count(
        self,
    ) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Shared/_MentionRenderer.cshtml",
                'string? contentDir = contentLang is null ? null : Kumunita.Core.Localization.TextDirection.For(contentLang);\n'
                '<div lang="@contentLang" dir="@contentDir">x</div>',
            )
            self.assertEqual(measure.count_dir_not_direction(Path(tmp)), 0)

    def test_bare_variable_without_assignment_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Shared/_MentionRenderer.cshtml",
                '<div lang="@contentLang" dir="@contentDir">x</div>',
            )
            self.assertEqual(measure.count_dir_not_direction(Path(tmp)), 1)

    def test_hard_coded_dir_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Notice/Index.cshtml",
                '<div lang="@bodyLang" dir="rtl">x</div>',
            )
            self.assertEqual(measure.count_dir_not_direction(Path(tmp)), 1)

    def test_language_code_as_dir_counts(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            write_view(
                Path(tmp),
                "Notice/Index.cshtml",
                '<div dir="@bodyLang">x</div>',
            )
            self.assertEqual(measure.count_dir_not_direction(Path(tmp)), 1)


if __name__ == "__main__":
    unittest.main()
