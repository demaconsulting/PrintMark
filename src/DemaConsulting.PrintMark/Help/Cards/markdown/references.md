---
title: Cross-references
summary: References such as Figure 3.
aliases:
  - cross-references
  - crossref
  - pandoc-crossref
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/figures
  - markdown/tables
  - markdown/code
  - markdown/links
  - markdown/math
  - theme/references
  - navigation
  - errors/codes
examples:
  - name: document
    kind: source
    language: markdown
    save-as: guide.markdown
    description: A figure, a table, a listing, and sections with labels, and references to them in every form; it is compiled strict.
    content: |
      # Orchard Guide {#sec:guide}

      @sec:rules come first, then @fig:map and @Tbl:yield. Both [@fig:map; @tbl:yield] fit on one
      page, and [-@fig:map] is the same figure without its word. The code is in @lst:count, and
      the figure is on [@fig:map, page].

      ![The orchard map](map.svg){#fig:map width=40%}

      Table: Yield by year {#tbl:yield}

      | Year | Crates |
      | --- | --- |
      | 2023 | 410 |
      | 2024 | 820 |

      ```python {#lst:count caption="Counting crates"}
      total = 410 + 820
      ```

      ## Rules {#sec:rules}

      Back to @sec:guide. Write to office@orchard.example, not @ the front desk.
  - name: map
    kind: source
    language: xml
    save-as: map.svg
    description: The picture of the figure.
    content: |
      <svg xmlns="http://www.w3.org/2000/svg" width="120" height="60"><rect width="120" height="60" fill="#8CC084"/></svg>
  - name: project
    kind: source
    language: yaml
    save-as: printmark.yaml
    description: A strict project that numbers the headings.
    content: |
      printmark: 1
      strict: true
      heading-numbers: {enabled: true}
      metadata: {title: Orchard Guide}
      files: [guide.markdown]
---
A cross-reference is written where a number is needed and printed as linked text such as "Figure 1": the word comes
from the theme, the number from the caption or heading. The syntax is that of pandoc-crossref. The document
[[#document]] (with the picture [[#map]] and the project [[#project]]) uses every form.

## Labels

A label is `{#prefix:name}` on the target; the prefix says what it is:

| Prefix | Target | Where the label goes |
| --- | --- | --- |
| `fig:` | A figure | In the attributes after the image or diagram: `![Caption](a.png){#fig:a width=50%}` |
| `tbl:` | A table | At the end of its caption: `Table: Caption {#tbl:a}` |
| `lst:` | A code listing | In the attributes of the fence, with a `caption`: `{#lst:a caption="Text"}` |
| `sec:` | A section or appendix | At the end of the heading: `## Title {#sec:a}` |
| `eq:` | An equation | After a display equation: `$$E = mc^2$$ {#eq:energy}`, see [[markdown/math]] |

## References

- `@fig:a`, `@tbl:a`, `@lst:a`, `@sec:a`, `@eq:a` print the word and the number: "Figure 1", "Equation 1" (the number
  beside a numbered display equation). A reference ends at
  the last letter, digit, or underscore of its name, so `see @fig:a.` ends the sentence normally.
- `@Fig:a` capitalizes every word of the prefix, which matters when the theme writes it in lower case.
- `[@fig:a; @fig:b]` is a group: "Figures 1, 2". Three or more consecutive numbers collapse to a range, "Figures
  1-3" (`ranges`). References of different kinds are separated by the same delimiter: "Figure 1, Table 2".
- `[-@fig:a]` leaves out the word and prints only the number: "1".
- `[Panel @fig:a]` replaces the word with its own text: "Panel 1".
- `[@fig:a, page]` adds the page of the target ("Figure 1 on page 7"); the wording is the `page` key of the theme.
  This form is PrintMark's own.

Numbers are those that the captions, the lists of figures and tables, and the headings print, so a reference never
disagrees with them. An appendix prints "Appendix A" (a level-1 heading of an appendix) or "Section A.1". A reference
may come before its target.

Only the five prefixes make a reference. An e-mail address, a lone `@`, `@name`, `[@smith2020]`, a link, a footnote
reference, and anything in a code span stay as written.

## What is reported

- `PM0039`: no label has that name. The reference prints "Figure ??". With `canvasnet-math: false` no equation is
  numbered, so an `@eq:` reference has no label either.
- `PM0040`: two targets have the same label; references go to the first.
- `PM0041`: the target has no number (its headings are not numbered, or the caption is not numbered or is missing).
  The reference prints the title of the target.

All three are errors in a strict build. See [[errors/codes]].
