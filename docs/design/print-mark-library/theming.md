## Theming

![Theming Structure](ThemingView.svg)

The Theming subsystem describes how a document looks: the page geometry and the appearance of every kind of content, as
typed values that layout and rendering read. Its source folder is `Theming/`. The public `PageSize` enumeration
(`PageSize.cs`) belongs to the Compiler unit, because it is an option of the compiler; this subsystem gives it its
meaning by providing the dimensions.

### Overview

The subsystem has two units:

- **Theme**: the immutable value types (`Theme`, `PageSetup`, `Margins`, the style records, `Rgb`, and
  `TextAlignment`). It holds no behavior beyond reading values, deriving the content area, selecting a heading style by
  level, and the color helpers.
- **BuiltInTheme**: the function that creates the default `Theme` for a `PageSize`.

The subsystem is the single source of every presentation choice. Nothing in a theme depends on the document, so one
theme serves any number of compilations; the values are deeply immutable (the lists inside them are private read-only
copies), so that sharing is safe. A variant (for example justified body text or numbered headings) is derived
with a `with` expression and leaves the default untouched; theme values are layered the same way (built-in default,
project theme, per-document overrides).

`PageSize` is a public enumeration of the Compiler unit (`Letter`, `A4`). Letter is 612 by 792 points and A4 is 595.28
by 841.89 points; the dimensions themselves are defined by `BuiltInTheme`, not by the enumeration.

### Interfaces

Exposed (internal to the assembly): `Theme` and its parts, `BuiltInTheme.Create(PageSize)`, the font family name
constants of `BuiltInTheme`, and the color helpers of `Rgb`.

Consumed: nothing outside the .NET base class library. The family names in a theme (`Liberation Sans`, `Liberation
Serif`, `Liberation Mono`) refer to the bundled fonts; resolving a name to a font face is the job of the layout stage,
not of this subsystem.

### Design

`BuiltInTheme.Create` builds the whole `Theme` from the page size alone, using only constants, so the result is the same
on every machine and call. The default appearance is a plain document: sans-serif text at 11 points with generous line
spacing, six bold heading sizes from 26 down to 11 points, fixed-pitch code in a shaded panel, links in a blue that
contrasts well with white, quotations with a bar, bullets that nest through three symbols, a thin rule, the document
title as header, and "Page N of M" as footer, inside one-inch margins. All text colors have a contrast ratio of at least
4.5 to 1 against their background, which a unit test of `BuiltInTheme` verifies using the contrast function of `Rgb`.

The two units do not call each other beyond `BuiltInTheme` constructing `Theme` values. Both are pure, so the subsystem
needs no state, no initialization, and no disposal.
