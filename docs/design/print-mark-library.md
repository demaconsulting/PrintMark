# System Design

This document provides the system-level design for PrintMarkLibrary, the `DemaConsulting.PrintMark` library that
compiles Markdown into print-ready, tagged PDF documents.

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

## Architecture

PrintMarkLibrary is a pipeline of independent stages that communicate only through plain, immutable data:

- **Compiler (unit)**: the public entry point. It validates the sources and options, runs the stages in order, collects
  their diagnostics, checks the finished file for accessibility problems, and delivers the PDF file. It also owns the
  public supporting types (`MarkdownSource`, `CompileOptions`, `CompileResult`, `Diagnostic`, `DiagnosticSeverity`,
  `PageSize`).
- **MarkdownParser (unit)**: reads Markdown sources and builds the document model, replacing every construct that
  cannot be rendered by readable text and a diagnostic.
- **DocumentModel (unit)**: the format-independent description of a document (blocks and inlines).
- **Theming (subsystem)**: the typed description of page geometry and appearance (`Theme`) and the default theme for
  each supported paper size (`BuiltInTheme`).
- **Layout (subsystem)**: turns the document and a theme into pages of positioned content (`Paginator`), using the
  bundled fonts (`FontLibrary`), line breaking (`LineBreaker`), and the arrangement of blocks (`BlockLayouter`); its
  result, `PageLayout`, is the contract with the renderer.
- **Rendering (subsystem)**: draws the pages of the layout into a tagged PDF file (`PdfRenderer`), recording the
  structure of the document as tags (`StructureTagger`) and everything that is not content as artifacts.

The public types of the system are `PrintMarkCompiler`, `CompileOptions`, `CompileResult`, `MarkdownSource`,
`Diagnostic`, `DiagnosticSeverity`, and `PageSize`, all described by *Compiler Design*. Every other type is internal, so
that the model, theme, and the stages can evolve without an API commitment. Each source file of the system is described
by the design document of the unit that owns it. Layout only reads the document model and the theme, and rendering only
reads the layout, which is why those are plain immutable values.

## External Interfaces

- **`new PrintMarkCompiler(options)`** (inbound, constructor call): `options` may be null (the defaults); the title, if
  given, is not empty; the language is a language tag; the paper size and the keywords are valid.
- **`Compile(sources, out result)`**, **`Compile(sources, stream)`**, and **`Compile(sources, scope, path)`** (inbound,
  method calls): `sources` is a non-empty list without null entries and without repeated names; the result gives the
  diagnostics and the page count, the bytes are the PDF file, a stream is written and left open, and a file is written
  through the FileScope `Scope` that the caller supplies, which writes a temporary file in the folder of the path and
  replaces the destination only after success (a failure leaves an existing destination untouched and leaves no
  temporary file; the missing folders are created, and a link or hard link at the path is replaced and never written
  through). The stream must not be null and must be writable, the scope must not be null, and the path must not be
  null, empty, or white space.
- **`MarkdownSource(name, text)`** (inbound, constructor call): `name` non-null and non-empty; `text` non-null.
- **`MarkdownSource.FromFile(scope, path)`** (inbound, method call reading a UTF-8 file through the scope): `scope`
  non-null; `path` non-null and non-empty; a relative path is resolved against the base folder of the scope, and the
  link mode and roots of the scope decide whether the file may be read; I/O and access errors surface as the standard
  .NET exceptions.
- **`CompileOptions`** (inbound, immutable object with `init` properties): title, author, subject, keywords, language,
  paper size, justification, heading numbers, creation date, and stream compression, all optional.
- **`CompileResult`** and **`Diagnostic`** (outbound, immutable records): the diagnostics have a severity, a stable code
  (`PM` and four digits), a message, and an optional source name and line; the message text may change, the code does
  not.
- **`DiagnosticSeverity`** (outbound, enumeration `Info`, `Warning`, `Error`): ordered from least to most serious.
- **`PageSize`** (inbound, enumeration `Letter`, `A4`): only the listed values are supported.
- **PDF file** (outbound): a tagged PDF file with embedded font subsets, the title, language, and metadata that were
  asked for, and no date unless one was given.

All public types are immutable and safe to share between threads.

## Dependencies

PrintMarkLibrary has three runtime dependencies and one bundled data set, each described in its own document:

- **Markdig** (runtime OTS): parses Markdown; see *Markdig Integration Design* (`docs/design/ots/markdig.md`).
- **Liberation Fonts** (runtime OTS): the bundled typefaces that the default theme names, shipped unmodified inside the
  assembly with their license; see *Liberation Fonts Integration Design* (`docs/design/ots/liberation-fonts.md`).
- **PdfKit** (Shared Package): writes the PDF output and loads the bundled fonts; see *PdfKit Integration Design*
  (`docs/design/shared/pdf-kit.md`).
- **FileScope** (Shared Package): every file that the library reads or writes goes through a `Scope` that the caller
  creates and owns, so the base folder, the link mode, and the roots of the caller govern it; see *FileScope
  Integration Design* (`docs/design/shared/file-scope.md`). The library project enables the banned-API list of
  FileScope, so the build fails when library code uses a `System.IO` file API that bypasses a scope.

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

1. **Input**: one or more `MarkdownSource` values (name and Markdown text), in document order, and the `CompileOptions`.
2. **Validation**: the `Compiler` rejects a missing, empty, or ambiguous list of sources before anything else happens.
3. **Parsing**: `MarkdownParser` parses each source with Markdig and converts the syntax tree to the document model,
   producing the blocks of all sources in order plus the diagnostics found.
4. **Theme selection**: `BuiltInTheme` produces the `Theme` for the requested `PageSize`; the options justification and
   heading numbers are applied by deriving a variant of the theme.
5. **Layout**: `Paginator` lays the document out with the theme and the document title: `BlockLayouter` turns the blocks
   into rows of lines measured with the bundled fonts, and the rows are split over pages, positioned, and given the
   running header and footer. The result is a `PageLayout` (pages of positioned boxes with their structure elements)
   and the diagnostics of the layout, such as characters that the fonts cannot show.
6. **Rendering**: `PdfRenderer` draws the pages with PdfKit and the `StructureTagger` records the structure; the
   metadata is written; the result is the bytes of the PDF file and the diagnostics of rendering.
7. **Accessibility check**: the finished bytes are opened and checked; each finding becomes a warning.
8. **Output**: the bytes are returned, written to the stream, or written to the file through the scope of the caller
   (which replaces the destination in one step only on success), together with the `CompileResult` (the diagnostics in
   the order of the stages, and the page count).

## Design Constraints

- **Determinism**: every stage is a pure function of its inputs: no clock, random values, machine names, user names, or
  locale influence the result. Identical sources and options on the same .NET runtime give byte-identical output. A
  creation date is recorded only when the caller supplies one (the command-line tool takes it from
  `SOURCE_DATE_EPOCH`). Across runtimes the output is equivalent but not necessarily byte-identical: .NET 10 and .NET 11
  can compress the streams of the file differently (both results are valid and decode to the same content), so only
  the decoded content is promised across runtimes. The library does not work around this with its own compression
  encoder.
- **Never fail on Markdown**: Markdown has no syntax errors; unsupported constructs degrade to text and are reported.
- **Code is reproduced, not reflowed**: the characters, spaces, and blank lines of a code block are kept (tabs expand to
  four-column tab stops, and trailing blank lines at the end of the block are dropped) and no word is moved from one
  line to another; a line wider than the content area is wrapped at the content edge between characters instead of being
  clipped, and a code block continues over page breaks without losing a line.
- **Accessibility**: everything drawn is tagged content or an artifact, headings follow the outline, and the title and
  language are always set; the result is checked with the accessibility checker of PdfKit, which finds common problems
  and is not a conformance validator.
- **Quality**: zero compiler warnings, documentation on every member, and every behavior linked to a requirement.
- **Portability**: only the .NET base class library and the runtime dependencies listed above are used; there is no
  native interop and no operating-system-specific API.
- **Not supported**: the library does not yet produce outlines, named destinations, page labels, attachments, or
  PDF/A, and does not claim those features, although PdfKit can write them.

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
