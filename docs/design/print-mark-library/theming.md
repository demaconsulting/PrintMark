## Theming

![Theming Structure](ThemingView.svg)

The Theming subsystem describes how a document looks: the page masters (page geometry, margins, running header and
footer, and artwork layers) and the appearance of every kind of content, as typed values that layout and rendering read.
A theme is written in YAML, layered over a complete built-in default, and bound into those typed values. Its source
folder is `Theming/`. The public `PageSize` enumeration (`PageSize.cs`) belongs to the Compiler unit, because it is an
option of the compiler; this subsystem gives it its meaning by providing the dimensions.

### Overview

The subsystem has six units:

- **Theme**: the immutable value types (`Theme`, `PageSetup`, `Insets`, the style records for text, blocks, code,
  tokens, admonitions, tables, figures, navigation, signatories, and revisions, `Length`, `Rgb`, and `TextAlignment`).
  It holds no behavior beyond reading values, deriving the content area, selecting a heading style by level, and the
  color and length helpers.
- **BuiltInTheme**: the default `Theme` for a `PageSize`, and the embedded YAML text of the default theme, which a test
  keeps equal to it.
- **ThemeLayers**: reading theme files and text into trees of keys, merging the layers (built-in theme, theme files and
  their `extends` chains, overrides, command-line options), and finding the files that a theme names.
- **ThemeBinder**: binding a merged tree into a `Theme`, reporting unknown and invalid keys.
- **PageTemplate**: the page master values (geometry, margins, header and footer cells, layers), heading numbers, and
  the typographic switches.
- **FieldTemplate**: the expansion of fields (`{title}`, `{docnumber}`, `{version}`, `{date}`, `{page}`, `{pages}`,
  `{section}`, and any metadata key) in running text, page layers, and other template text.

The subsystem is the single source of every presentation choice. Nothing in a theme depends on the document, so one
theme serves any number of compilations; the values are deeply immutable, so that sharing is safe. A variant (for
example justified body text or numbered headings) is derived with a `with` expression and leaves the default untouched.

`PageSize` is a public enumeration of the Compiler unit (`Letter`, `A4`); a theme can also name other paper sizes, and
the dimensions themselves are defined by the theme, not by the enumeration.

### Interfaces

Exposed (internal to the assembly): `Theme` and its parts, `BuiltInTheme.Create(PageSize)`, `ThemeLayers` (`BuiltIn`,
`LoadFile`, `FromText`, `Layer`, `CommandLine`, `HeadingNumbers`), `ThemeBinder.Bind(tree, diagnostics)`, the page
master records, and `FieldTemplate.Expand` with its `FieldContext`.

Consumed: the YAML node trees of the Project subsystem (see *Project Design*), the file scope of the FileScope Shared
Package for reading theme files and finding fonts and images, the diagnostic types and codes of the Compiler unit, and
the metadata values of the document. The family names in a theme (`Liberation Sans`, `Liberation Serif`,
`Liberation Mono`, and the families a theme defines) refer to fonts; resolving a name to a font face is the job of the
layout stage, not of this subsystem.

### Design

The compiler (or the project loader) builds the theme in two steps that this subsystem provides. First `ThemeLayers`
produces a tree: the built-in tree is the lowest layer, then the theme files of the project and of the command line
(each preceded by its `extends` chain), then the overrides of the project, then the options of the command line (page
size, justification, heading numbers), which count only when given. Layers merge by key, so a layer changes only what it
names. Second `ThemeBinder.Bind` types the merged tree into a `Theme`: every key it does not find is taken from the
built-in values, every key it does not know is reported (`PM0013`, a warning that names the closest known key) and
ignored, a key that a later release will honor is reported and ignored (`PM0017`), and every wrong value is reported as
an error that names the source and line and keeps the built-in value, so a usable theme always results.

The page masters bound by the binder are `PageTemplate` values that layout reads by name; the header and footer rows of
a master hold text with fields, which `FieldTemplate` expands where the text is used (by the page layer painter, the
signatory layout, and the project loader). Fields that are known only when a page is placed (`{page}`, `{pages}`,
`{section}`) are expanded with the page context; in a place that has no page they are reported (`PM0016`).

`BuiltInTheme.Create` still builds the whole default `Theme` from the page size alone, using only constants, so the
result is the same on every machine and call; the embedded YAML text describes the same theme and a unit test keeps the
two equal. The default appearance is a plain document: sans-serif text at 11 points with generous line spacing, six bold
heading sizes from 26 down to 11 points, fixed-pitch code in a shaded panel, links in a blue that contrasts well with
white, quotations with a bar, bullets that nest through three symbols, a thin rule, the document title as header, and
"Page N of M" as footer, inside one-inch margins. All text colors have a contrast ratio of at least 4.5 to 1 against
their background.

The units depend on one another in one direction apart from a value-type cycle: `ThemeBinder` uses `ThemeLayers`,
`BuiltInTheme`, `Theme`, `PageTemplate`, and `FieldTemplate`; `ThemeLayers` uses `BuiltInTheme`; `Theme` carries
`PageTemplate` values and `PageTemplate` uses the color and length values of `Theme`. Everything is pure except the
reading of theme files, so the subsystem needs no state, no initialization, and no disposal.
