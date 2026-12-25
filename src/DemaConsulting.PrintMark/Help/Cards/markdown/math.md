---
title: TeX math
summary: Inline, display, and numbered TeX equations.
aliases:
  - equations
  - tex
tags:
  - authoring
  - markdown
see-also:
  - markdown
  - markdown/references
  - metadata
  - errors/codes
  - errors/strict
examples:
  - name: document
    kind: source
    language: markdown
    save-as: math.markdown
    description: Inline math, a display equation, a numbered equation with a reference, and amounts that stay text.
    content: |
      # Run time

      The time $T$ of a run is the sum of its stage times $t_i$, and a stage that costs $5 or $6 is no math.

      $$T = \sum_{i=1}^{n} t_i$$

      A run that fails with probability $p$ starts again, so the expected time is

      $$E[T] = \frac{1}{1-p} \sum_{i=1}^{n} t_i$$ {#eq:expected}

      See @eq:expected: a build that fails once in ten runs takes $1.11$ times as long.
---
TeX math is written between dollar signs with the rules of Pandoc (`tex_math_dollars`) and drawn as vector graphics:
paths and real text in the bundled math font, never an image. MathML is a `mathml` fence or an `.mml` file, see
[[markdown/figures]]. The document [[#document]] uses every form.

## Syntax

- `$...$` is inline math. The opening `$` needs a non-space character right after it, the closing `$` needs one right
  before it and must not be followed by a digit. The first `$` after the opening one decides: when it does not
  qualify, there is no math. So `costs $5 and $6` and `$20,000 and $30,000` stay text, and `$a_b*c$` is math, not
  emphasis.
- `$$...$$` is a display equation, with no space rules. It must not be empty and may run over soft line breaks of one
  paragraph. It stands on a row of its own, centered, and splits the paragraph around it.
- A backslash inside math escapes the next character, so `\$` inside an equation is a dollar sign that belongs to the
  equation. Outside math `\$` is a literal dollar sign.
- A `$` with no partner is text. In a code span or a code block `$` is never math.

## Numbered equations

`$$...$$ {#eq:name}` numbers the equation: blanks may come before the brace, and the braces must hold only the id. Any
other attribute block stays text. The number `(1)` stands at the right edge on the baseline of the equation. Only
labeled display equations count; an unlabeled one has no number. `@eq:name` prints "Equation 1" as a link,
`[@eq:a; @eq:b]` prints "Equations 1, 2", and a reference may come before its equation. A label used twice is `PM0040`.
The words come from the theme, see [[markdown/references]].

## Where math is drawn

Math is drawn wherever text is laid out: a paragraph, list items (also task and nested ones), block quotations,
admonitions, footnotes, headings, table cells (pipe, grid, and multi-line), the captions of tables and figures, the
terms and definitions of definition lists, link text, emphasis, and the entries of the table of contents and the lists.
The equation takes the size and color of its text, so a heading's math is bigger than a cell's. It stands on the text
baseline, and a line or table row with a tall equation grows, so other lines do not change. An equation wider than its
room (line, cell, or the room beside the number) is scaled to fit. `$$...$$` where it cannot be a block of its own (a
heading, a cell, a caption) is set as inline math. In link text the equation is part of the link and clickable.

Some places hold only plain text: the bookmarks, the PDF title, the running header, the alternative text of a figure,
heading anchors, and the title of a cross-reference label. There the TeX is shown as typed, with its dollar signs, and
nothing is reported.

## What cannot be drawn

An equation with a syntax error, a TeX command or environment that is not supported (the message names it and its
column), a character that no bundled font has, or more than 20000 characters of TeX is shown as its source, in every
place, and reported as `PM0045` (a numbered one keeps its number). `PM0045` is a warning, and an error in a strict
build.

## Switching math off

The metadata key `canvasnet-math: false` (also `no` or `off`) in the front matter or the project metadata turns math
off: every `$` stays text and nothing is reported. A numbered equation is then not numbered, so an `@eq:` reference has
no target and is `PM0039`. See [[metadata]].

## Accessibility

Each equation is a `Formula` element of the tagged structure, and its TeX is the alternative text and the replacement
text, so a screen reader reads it. PDF/A-3 and PDF/UA accept it, and the same input gives the same output.
