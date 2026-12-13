# System Design

This document provides the system-level design for PrintMarkLibrary, the `DemaConsulting.PrintMark` library that
compiles Markdown into print-ready, tagged PDF documents.

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

## Architecture

PrintMarkLibrary is a pipeline of independent stages that communicate only through plain, immutable data. The stages
that exist so far are:

- **MarkdownParser (unit)**: reads Markdown sources and builds the document model, replacing every construct that
  cannot be rendered yet by readable text and a diagnostic.
- **DocumentModel (unit)**: the format-independent description of a document (blocks and inlines) together with the
  `Diagnostic` type that every stage uses to report problems.
- **Theming (subsystem)**: the typed description of page geometry and appearance (`Theme`) and the default theme for
  each supported paper size (`BuiltInTheme`).
- **Layout (subsystem)**: turns the document and a theme into pages of positioned content (`Paginator`), using the
  bundled fonts (`FontLibrary`), line breaking (`LineBreaker`), and the arrangement of blocks (`BlockLayouter`); its
  result, `PageLayout`, is the contract with the renderer.

The public types of the system are `MarkdownSource` (a named Markdown text, the input of the pipeline), `Diagnostic`
and `DiagnosticSeverity` (the report type), and `PageSize` (the supported paper sizes). Every other type is internal,
so that the model, theme, and later layout and rendering stages can evolve without an API commitment. Each source file
of the system is described by the design document of the unit that owns it; the supporting public types are described in
*DocumentModel Design* (`Diagnostic`, `DiagnosticSeverity`), *MarkdownParser Design* (`MarkdownSource`), and
*Theming Design* (`PageSize`).

The pipeline stages that turn the pages into a tagged PDF file (rendering) and the compiler that drives all stages are
added by later work and extend this design; layout only reads the document model and the theme, which is why both are
plain immutable values, and rendering only reads the layout.

## External Interfaces

- **`MarkdownSource(name, text)`** (inbound, constructor call): `name` non-null and non-empty; `text` non-null.
- **`MarkdownSource.FromFile(path)`** (inbound, method call reading a UTF-8 file): `path` non-null and non-empty; I/O
  errors surface as the standard .NET exceptions.
- **`Diagnostic`** (outbound, immutable record with severity, code, message, source name, and line): codes are stable
  (`PM` and four digits); the message text may change.
- **`DiagnosticSeverity`** (outbound, enumeration `Info`, `Warning`, `Error`): ordered from least to most serious.
- **`PageSize`** (inbound, enumeration `Letter`, `A4`): only the listed values are supported.

All public types are immutable and safe to share between threads.

## Dependencies

PrintMarkLibrary has two runtime dependencies and one bundled data set, each described in its own document:

- **Markdig** (runtime OTS): parses Markdown; see *Markdig Integration Design* (`docs/design/ots/markdig.md`).
- **Liberation Fonts** (runtime OTS): the bundled typefaces that the default theme names, shipped unmodified inside the
  assembly with their license; see *Liberation Fonts Integration Design* (`docs/design/ots/liberation-fonts.md`).
- **PdfKit** (Shared Package): writes the PDF output and loads the bundled fonts; see *PdfKit Integration Design*
  (`docs/design/shared/pdf-kit.md`).

The package references for analyzers, SourceLink, SBOM generation, and ApiMark are private build-time assets that do
not flow to consumers. ApiMark generates the Markdown API reference that ships in the `api/` folder of the package from
the XML documentation comments; the namespace page comes from the internal `NamespaceDoc` class. The OTS tools that
build, test, and document the library never ship; they are the parts of the `Toolchain` described in *OTS Integration
Design* (`docs/design/ots.md`).

## Risk Control Measures

N/A - PrintMarkLibrary is a document-publishing library with no safety-critical functionality that requires risk
control measures (IEC 62304 §5.3.3). Its quality measures are reproducible output, reporting instead of silently
dropping unsupported content, and never emitting an active link to anything but an absolute web or mail address.

## Data Flow

1. **Input**: one or more `MarkdownSource` values (name and Markdown text), in document order.
2. **Parsing**: `MarkdownParser` parses each source with Markdig and converts the syntax tree to the document model,
   producing the blocks of all sources in order plus the diagnostics found.
3. **Theme selection**: `BuiltInTheme` produces the `Theme` for the requested `PageSize`; options such as justification
   are applied by deriving a variant of the theme.
4. **Layout**: `Paginator` lays the document out with the theme and the document title: `BlockLayouter` turns the blocks
   into rows of lines measured with the bundled fonts, and the rows are split over pages, positioned, and given the
   running header and footer. The result is a `PageLayout` (pages of positioned boxes with their structure elements)
   and the diagnostics of the layout, such as characters that the fonts cannot show.
5. **Output (so far)**: the `PageLayout` and the list of `Diagnostic` values, which the rendering stage consumes to
   produce the PDF file.

## Design Constraints

- **Determinism**: every stage is a pure function of its inputs: no clock, random values, machine names, or locale
  influence the result, so the same inputs give the same output.
- **Never fail on Markdown**: Markdown has no syntax errors; unsupported constructs degrade to text and are reported.
- **Quality**: zero compiler warnings, documentation on every member, and every behavior linked to a requirement.
- **Portability**: only the .NET base class library and the runtime dependencies listed above are used; there is no
  native interop and no operating-system-specific API.

### Platform Support

The library targets the following frameworks, covering the supported modern .NET runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The library is supported on the following operating systems:

- **Windows** - primary developer and CI platform
- **Linux** - CI/CD and containerized environments
- **macOS** - developer workstations using Apple platforms

### Integration Patterns

- **NuGet Packaging**: standard .NET library packaging with the bundled font licenses packed under
  `licenses/thirdparty/`
- **CI/CD Integration**: automated build, test, and quality validation
- **Requirements Traceability**: all features linked to passing tests
- **Review Management**: systematic file review using ReviewMark patterns
