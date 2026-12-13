### BuiltInTheme

![Theming Structure](ThemingView.svg)

The BuiltInTheme unit creates the default theme for each supported paper size. Its source file is
`Theming/BuiltInTheme.cs`.

#### Purpose

A document must look finished and be readable without any configuration. The unit holds the default appearance as code,
so it is reviewed and tested like any other behavior; later steps layer theme files on top of it.

#### Data Model

The unit is a static class with no state. It defines three public constants naming the bundled font families
(`Liberation Sans`, `Liberation Serif`, `Liberation Mono`) and two private constants (the one-inch page margin of 72
points and the half-inch distance of the running header and footer from the page edge).

| Aspect | Default |
| --- | --- |
| Page | Letter 612 by 792 points, A4 595.28 by 841.89 points; margins 72 points |
| Body text | Sans, 11 points, line height 1.45, left-aligned, 8 points after |
| Headings 1 to 6 | Sans bold, 26, 21, 17, 14, 12, 11 points, line height 1.25, more space above than below |
| Code | Mono, 10 points, shaded panel, 6 points padding |
| Inline code | Mono at 0.9 of the surrounding size, no panel |
| Links | blue, underlined |
| Quotations | grey text, grey bar 3 points wide, 18 points indent |
| Lists | 20 points indent, bullets for three levels, 2 points between tight items and 8 between loose items |
| Rule | light grey, 0.75 points |
| Header and footer | `{title}` at the left, `Page {page} of {pages}` centered, Sans 9 points, 36 points from the edge |
| Options | headings unnumbered; justification is not set here |

#### Key Methods

##### BuiltInTheme.Create(pageSize)

Builds the complete `Theme` for `pageSize`. The page dimensions come from a switch over the size; everything else is
independent of the size, so the two themes differ only in `Page`. All colors are written as hexadecimal constants and
parsed with `Rgb.FromHex`; the text colors are chosen to reach a contrast ratio of at least 4.5 to 1 against white (and
the code text against its panel). Precondition: `pageSize` is a defined value; otherwise
`ArgumentOutOfRangeException`. Postcondition: the result is complete (six heading styles, a footer, at least one bullet)
and equal in value to the result of any other call with the same size.

#### Error Handling

An undefined `PageSize` is rejected with `ArgumentOutOfRangeException`; there is no fallback because a guessed page
would give wrong output silently. The hexadecimal constants are fixed, so `FromHex` cannot fail at run time (a typo
would fail every test).

#### Dependencies

- **Theme**: the value types it constructs and `Rgb.FromHex`.
- **Liberation Fonts** (runtime OTS): the family names refer to the bundled fonts; see *Liberation Fonts Integration
  Design*.

#### Callers

The compiler stage calls `Create` with the page size of the compilation and derives variants from the result for
options.
