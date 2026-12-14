### Paginator

![Layout Structure](LayoutView.svg)

The Paginator unit places the rows of a document on pages and adds the running header and footer. Its source file is
`Layout/Paginator.cs`. It is the entry point of the Layout subsystem.

#### Purpose

All decisions about where pages end are made here: how much room a page has, which rows may be separated, what repeats
on every page, and where each box lies on the page. The unit combines the rows of the block layouter with the page
geometry of the theme into the `PageLayout` that the renderer draws.

#### Data Model

The unit is a static class with no state. It defines the widow and orphan limits (two lines each), the tolerance for
deciding that a row still fits (0.001 points), and the ellipsis used to shorten running text. Its result is the
`PageLayout` of the *PageLayout Design*: pages of placed items plus the diagnostics.

#### Key Methods

##### Paginator.Paginate(document, theme, fonts, title)

Steps: (1) lay out the blocks with a new `BlockLayouter`; (2) compute the content area; (3) split the rows over pages;
(4) place the rows of each page; (5) add header and footer; (6) return the pages and the diagnostics of the layouter.
Preconditions: no argument is null (`title` may be empty). Postconditions: at least one page, pages numbered from 1, every
row placed exactly once in order; the result depends on the arguments only.

##### Content area

The area lies between the margins. Where a header or footer is placed so that its line box reaches into the margin area
(its distance from the page edge plus its line height exceeds the margin), the content area is reduced at that edge so
that content never overlaps it. The distance of the header is measured from the top edge to the top of its line, the
distance of the footer from the bottom edge to the bottom of its line. Every row lies inside the content area, with one
exception: a row taller than the whole content area cannot fit anywhere, so it is placed alone at the top of a page and
extends beyond the bottom of the content area (the first row of a page is always placed, which also guarantees that
layout progresses). Such a row is the only content that may leave the content area.

##### Splitting rows over pages

A page starts with its first row (always placed, even if it is taller than the content area, so that layout progresses)
and takes the following rows while `used + gap + height` fits. If rows remain, the break is chosen as the latest
position, not after the first row that does not fit, at which a break is allowed: the row before the break must not ask
to stay with the next row (headings do), and when the break lies inside a group of lines (a paragraph or a code block)
at least two lines must stay above it and at least two lines must move below it. When no position is allowed the break
is placed where the content stops fitting. An empty document gets one empty page.

##### Placing rows

Rows are placed one below the other starting at the top of the content area; the space above the first row of a page is
dropped. For each row the panels and rules are added first and the text lines after them, so that panels are drawn
behind text. A panel that joins the row above also covers the space between them, unless the row is the first of its
page. Each text line becomes a `PlacedText`: its runs are laid out from the line origin and every space of a justified
line is widened by `ExtraSpace`, so that the widths of the runs include the added space and the runs are contiguous. For
every stretch of runs that belong to one link a `PlacedLink` with the rectangle of that stretch is added after the text.

##### Running header and footer

The fields `{title}`, `{page}`, and `{pages}` of the template are replaced, white space is folded into single spaces,
the text is made showable (and reported through the layouter), and a text wider than the content width is shortened with
an ellipsis. The text is aligned in the width between the side margins (left, centered, right; justified counts as
left). A text that is empty after this is omitted, and a theme without header or footer produces none. Header and footer
are placed as `PlacedText` items with the role header or footer and no structure element, after the content of the page.

#### Error Handling

Null arguments raise `ArgumentNullException`. No document and theme can make the unit fail or loop: a first row that is
too tall is placed anyway (alone on its page, extending beyond the content area) and, when no allowed break exists, the
break is forced. Problems found in the content
(characters that cannot be shown, unknown blocks) are returned as diagnostics, not as exceptions.

#### Dependencies

- **BlockLayouter**: rows and diagnostics, and showable text for the running text.
- **FontLibrary**: faces for the header and footer and for measuring them.
- **PageLayout**: the result types.
- **Theme** (Theming): page geometry and the header and footer definition.
- **DocumentModel**: the `Document`. **Compiler**: the `Diagnostic` type.

#### Callers

The compiler stage, which calls `Paginate` once per compilation and hands the layout to the renderer.
