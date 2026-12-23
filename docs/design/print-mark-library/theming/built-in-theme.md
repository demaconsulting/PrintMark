### BuiltInTheme

![Theming Structure](ThemingView.svg)

The BuiltInTheme unit creates the default theme for each supported paper size, and holds the same default as a theme
file. Its source files are `Theming/BuiltInTheme.cs` and `Theming/BuiltInThemeYaml.cs`.

#### Purpose

A document must look finished and be readable without any configuration. The unit holds the default appearance as code,
so it is reviewed and tested like any other behavior, and as a theme file named `default`, so that every theme can be
layered over it and a theme file can extend it.

#### Data Model

The unit has two static classes with no state. `BuiltInTheme` defines three public constants naming the bundled font
families (`Liberation Sans`, `Liberation Serif`, `Liberation Mono`) and two private constants (the one-inch page margin
of 72 points and the half-inch distance of the running header and footer from the page edge).

| Aspect | Default |
| --- | --- |
| Page | Letter 612 by 792 points, A4 595.28 by 841.89 points; margins 72 points |
| Body text | Sans, 11 points, line height 1.45, left-aligned, 8 points after |
| Headings 1 to 6 | Sans bold, 26, 21, 17, 14, 12, 11 points, line height 1.25, more space above than below |
| Code | Mono, 10 points, shaded panel, 6 points padding |
| Inline code | Mono at 0.9 of the surrounding size, no panel |
| Links | blue, underlined |
| Quotations | gray text, gray bar 3 points wide, 18 points indent |
| Lists | 20 points indent, bullets for three levels, 2 points between tight items and 8 between loose items |
| Rule | light gray, 0.75 points |
| Header and footer | `{title}` at the left, `Page {page} of {pages}` centered, Sans 9 points, 36 points from the edge |
| Options | headings unnumbered; justification is not set here |

The values of the other kinds of content (tables and captions, figures, navigation, signatories, revisions, admonitions,
code token colors, typography, the definition list style, and the task boxes of lists) are not set by `Create`: the
theme has the defaults that the *Theme Design* describes, so that the default document has a style for everything and
the two sources of the default cannot differ. The theme made by `Create` has no page templates; they exist in the theme
file.

`BuiltInThemeYaml` is a static class with two public constants: `Name`, the name `default` that a theme file writes in
`extends` to start from the built-in theme, and `Text`, the built-in theme written as a theme file. The file has a
palette (ink, muted, running, link, panel, hairline, bar), the typography switches (kerning on, not justified, two widow
and two orphan lines), the heading number format, the styles named above with the same values as `Create`, the part
templates (`body` for content, `cover`, and `toc`), and the page templates. The `default` page template is Letter,
portrait, with one-inch margins and the running text style at 36 points from the edges, the document title at the left
of the header, and "Page N of M" centered in the footer; the `body` template is the same, and the `cover` and `toc`
templates have neither header nor footer.

The built-in theme file defines exactly these four masters, and the part kinds map onto them as follows. A part uses the
`body` master (the `content` default) unless it is a cover, a back cover, or a table of contents or list: signatory
parts, revision history parts, appendix parts, and every other content part have no master of their own and are laid out
on `body`. A back cover has no master of its own either; it is laid out like the default master without header and
footer, as a cover is. A landscape master and an appendix master with other margins are not part of the built-in file: a
theme adds them as page templates (`orientation: landscape`, or `inherits: body` with its own margins) and they inherit
the page, header, and footer of the master that they name or of `default`. The built-in file does not define them
because a landscape page or an appendix look is a design choice, and the plain default document needs neither.

#### Key Methods

##### BuiltInTheme.Create(pageSize)

Builds the complete `Theme` for `pageSize`. The page dimensions come from a switch over the size; everything else is
independent of the size, so the two themes differ only in `Page`. All colors are written as hexadecimal constants and
parsed with `Rgb.FromHex`; the text colors are chosen to reach a contrast ratio of at least 4.5 to 1 against white (and
the code text against its panel). Precondition: `pageSize` is a defined value; otherwise
`ArgumentOutOfRangeException`. Postcondition: the result is complete (six heading styles, a footer, at least one bullet)
and equal in value to the result of any other call with the same size.

The theme file is not computed: `Text` is a constant. Its agreement with `Create` is not enforced by construction; a
unit test binds the file as a theme and compares every part of the look with the result of `Create` for Letter, and a
second test reads the text as a theme file. Layering and binding of the file are the job of *ThemeLayers Design* and
*ThemeBinder Design*.

#### Error Handling

An undefined `PageSize` is rejected with `ArgumentOutOfRangeException`; there is no fallback because a guessed page
would give wrong output silently. The hexadecimal constants are fixed, so `FromHex` cannot fail at run time (a typo
would fail every test). The theme file is a constant that is read at run time by the layering; a mistake in it makes the
layering raise an exception that says the built-in theme is not valid, and the tests of this unit fail on it first.

#### Dependencies

- **Theme**: the value types it constructs and `Rgb.FromHex`.
- **Compiler**: the public `PageSize` enumeration that selects the paper size; see *Compiler Design*.
- **Fonts** (Shared Package): the family names refer to the faces of the font packages; see *Fonts Integration
  Design*.

The source of the unit uses nothing else. The theme file is read by *ThemeLayers Design* and typed by *ThemeBinder
Design* (with the page template values of *PageTemplate Design*), so the unit tests that check the file read it through
those units; this is a dependency of the verification, not of the source.

#### Callers

The compiler stage and the project loader call `Create` with the page size of the compilation and derive variants from
the result for options. `ThemeBinder` uses the result as the baseline of values that a theme does not give, and the
font library uses the family name constants. `ThemeLayers` reads `BuiltInThemeYaml.Text` as the lowest layer of every
theme and uses `BuiltInThemeYaml.Name` to resolve `extends: default`.
