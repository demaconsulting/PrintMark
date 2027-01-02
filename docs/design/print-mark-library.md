# System Design

This document provides the system-level design for PrintMarkLibrary, the `DemaConsulting.PrintMark` library that
compiles Markdown into print-ready, tagged PDF documents.

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

## Architecture

PrintMarkLibrary is a pipeline of independent stages that communicate only through plain, immutable data:

- **Compiler (unit)**: the public entry point. It validates the sources and options, loads a project through the
  `Project` subsystem, runs the stages in order, collects their diagnostics, identifies the file as PDF/A and embeds
  attachments when asked, checks the finished file for accessibility problems, and delivers the PDF file. It also owns
  the public supporting types (`MarkdownSource`, `ThemeSource`, `AttachmentSource`, `FontSource`, `CompileOptions`,
  `CompileResult`, `Diagnostic`, `DiagnosticSeverity`, `PageSize`, `PdfALevel`, `PrintMarkProject`, and
  `ProjectOverrides`).
- **MarkdownParser (unit)**: reads Markdown sources and builds the document model (including tables, figures, code
  options, and admonitions), replacing every construct that cannot be rendered by readable text and a diagnostic.
- **PandocPreprocessor (unit)**: rewrites the Pandoc list markers that Markdown does not know into ordinary ones of the
  same width before a source is parsed, records the style of each list for the parser, and cuts the Pandoc simple,
  headerless, and multiline tables into cells behind a placeholder line.
- **DocumentModel (unit)**: the format-independent description of a document (blocks and inlines).
- **CodeHighlighter (unit)**: the dependency-free scanner that splits code into colored tokens for the layout.
- **PrintMarkHelp (unit)**: the help of the library, embedded Markdown help cards with a closed vocabulary of tags
  (`PrintMarkHelp` and `HelpTags`) that explain how to write projects, Markdown, and themes and how to read every
  diagnostic. It is not a stage of the pipeline; it never compiles anything, and a host serves its cards.
- **Project (subsystem)**: describes one document as a project: a native project file or a Pandoc defaults file is read
  through the file scope of the caller (`YamlReader`, `ProjectFile`, `ProjectLoader`, `PandocImport`), with the
  metadata of the document resolved by precedence (`DocumentMetadata`). Every mistake in the project files is a
  diagnostic with a file and a line.
- **Navigation (subsystem)**: the places that bookmarks and links go to: GitHub-compatible anchors of headings
  (`AnchorSlug`) and the targets of links between files, with strict mode (`LinkTargets`).
- **Theming (subsystem)**: the typed description of appearance (`Theme`), the default theme (`BuiltInTheme`), the
  layering of the built-in theme, the themes of a project, and the overrides of the caller (`ThemeLayers`), the typing
  of the YAML of a theme with diagnostics (`ThemeBinder`), the page templates (`PageTemplate`), and the fields of
  headers and footers (`FieldTemplate`).
- **Layout (subsystem)**: turns the document and a theme into pages of positioned content (`Paginator`, `PageNumbering`,
  `PageLayerPainter`, `BoxMath`), using the fonts (`FontLibrary`), line breaking (`LineBreaker`), the arrangement of
  blocks (`BlockLayouter`, with `TableLayouter`, `ImageLibrary`, `MathRenderer`, and `SignatoryModel`); its result,
  `PageLayout`, is the
  contract with the renderer.
- **Rendering (subsystem)**: draws the pages of the layout into a tagged PDF file (`PdfRenderer`), recording the
  structure of the document as tags (`StructureTagger`) and everything that is not content as artifacts, and writes the
  outline, the named destinations, the page labels, the attachments, the PDF/A identification, and the signature
  fields.

The public types of the system are `PrintMarkCompiler`, `CompileOptions`, `CompileResult`, `MarkdownSource`,
`ThemeSource`, `AttachmentSource`, `AttachmentRelationship`, `FontSource`, `Diagnostic`, `DiagnosticSeverity`,
`PageSize`, `PdfALevel`, `PrintMarkProject`, and `ProjectOverrides`, all described by *Compiler Design*, and
`PrintMarkHelp` and `HelpTags`, described by *PrintMarkHelp Design*. Every other type is internal, so that the model,
theme, and the stages can evolve without an API commitment. Each source file of the system is described by the design
document of the unit that owns it. Layout only reads the document model and the theme, and rendering only reads the
layout, which is why those are plain immutable values.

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
- **`MarkdownSource(name, text)`** (inbound, constructor call): `name` non-null and not empty or white space (it is the
  source of every diagnostic about the text, which is never empty); `text` non-null.
- **`MarkdownSource.FromFile(scope, path)`** (inbound, method call reading a file as UTF-8 text through the scope, with
  `TextDecoder`: a byte order mark honored, a UTF-16 or UTF-32 file with one converted, and a file that is not clean
  text reported as PM0055 when it is compiled): `scope` non-null; `path` non-null and not empty or white space (checked
  before anything is read); a relative path is resolved against the base folder of the scope, and the link mode and
  roots of the scope decide whether the file may be read; I/O and access errors surface as the standard .NET exceptions.
- **`ThemeSource(name, text)`** (inbound, constructor call): `name` non-null and not empty or white space; `text`
  non-null (empty text is reported when the theme is applied); the `BaseFolder` property (default the base folder of the
  scope) is non-null. **`ThemeSource.FromStream(name, stream)`** reads UTF-8 text from a readable stream and leaves it
  open; **`ThemeSource.FromFile(scope, path)`** reads a UTF-8 file through the scope like `MarkdownSource.FromFile` (the
  same decoder) and sets
  the base folder to the folder of the file. **`ThemeSource.FromHostFile(hostScope, path)`** refers to a theme file that
  the invoker chose (a host input): it is read through the host scope, which need not be the scope that confines the
  content, and a file that cannot be read is a PM0012 diagnostic when the theme is applied, not an exception. A theme
  source is a theme file in memory: the fonts and images it names are found in its base folder through the scope of the
  compilation; those of a host file are read from the folder of the file (and of each theme it extends) only.
- **`CompileOptions`** (inbound, immutable object with `init` properties): title, author, subject, keywords, language,
  paper size, justification, heading numbers, creation date, stream compression, PDF/A level, attaching the sources, the
  scope for pictures, the base address for links, the themes given as text (for compilations without a project), the
  files held in memory that are embedded as associated files (`Attachments`), the fonts held in memory that draw
  the characters no bundled font has (`FallbackFonts`; both for compilations with and without a
  project), and the named facts that are written as custom properties (`CustomProperties`, with
  `CustomPropertyNamespace`, `CustomPropertyPrefix`, and `CustomPropertiesInInfo`; see the Compiler and DocumentMetadata
  designs), all optional.
- **`FontSource(name, content)`** (inbound, constructor call): `name` non-null and not empty or white space (the source
  of the diagnostics about the font); `content` is copied. **`FontSource.FromStream(name, stream)`** reads the rest of a
  readable stream and leaves it open; **`FontSource.FromFile(scope, path)`** reads the file through the scope of the
  host (never the scope of the content) and keeps its identity for the read log. The fonts go in
  `CompileOptions.FallbackFonts`: they draw the characters that no bundled font and no fallback font of the theme has,
  after the fonts of the theme and before the installed fonts, are never read through the content scope, and are not
  families that a name can select. A font that cannot be used is not an exception but the diagnostic PM0018 of the
  compilation, and the font is left out.
- **`AttachmentSource(name, content)`** (inbound, constructor call): `name` non-null and not empty or white space;
  `content` is copied (a later change of the caller's array has no effect); the `MediaType` (default: from the extension
  of the name), `Description`, and `Relationship` (default `Supplement`; a value that is not defined throws) are
  `init` properties. **`AttachmentSource.FromStream(name, stream)`** reads the rest of a readable stream and leaves it
  open; **`AttachmentSource.FromFile(scope, path, name)`** reads the file through the scope (the scope decides; a
  refusal is an exception) and keeps its identity for the read log. The bytes are read when the source is made, so a
  compilation does no input or output for them. A name that is not a relative path of names, a media type that is
  not `type/subtype`, or a name that is already used is not an exception but the diagnostic PM0058 of the compilation,
  and the entry is left out. The entries are embedded after the Markdown sources and the files of the project, in list
  order, with the date of the document.
- **`PrintMarkProject.Load(scope, path, overrides)`**,
  **`PrintMarkProject.Load(hostScope, contentScope, path, overrides)`**, and
  **`PrintMarkProject.LoadFiles(scope, paths)`** (inbound, method calls reading a native project file or a Pandoc
  defaults file, or a list of Markdown files, through the scope; the second form reads the root project file through the
  host scope and everything it names through the content scope, and requires both to share their base folder): the
  result carries its diagnostics (a project with errors cannot be compiled); `ProjectOverrides` carries the settings of
  the command line (title, author, metadata values, strict mode, output, the output folder, theme files, and themes
  given as text) that win over the project.
- **`Compile(project, ...)`** (inbound, method calls): the same three delivery forms as for sources, for a loaded
  project; the options that are set win over the metadata of the project.
- **`CompileResult`** and **`Diagnostic`** (outbound, immutable records): the diagnostics have a severity, a stable code
  (`PM` and four digits), a message, and an optional source name and line; the message text may change, the code does
  not.
- **`DiagnosticSeverity`** (outbound, enumeration `Info`, `Warning`, `Error`): ordered from least to most serious.
- **`PageSize`** (inbound, enumeration `Letter`, `A4`): only the listed values are supported.
- **`PdfALevel`** (inbound, enumeration `None`, `A3a`, `A3b`, `A3u`): the PDF/A-3 conformance level to write.
- **`AttachmentRelationship`** (inbound, enumeration `Unspecified`, `Source`, `Data`, `Alternative`, `Supplement`): how
  an attached file relates to the document.
- **`PrintMarkHelp`** and **`HelpTags`** (outbound, static classes): `PrintMarkHelp.Source` is the `HelpSource` of the
  help cards that are embedded in the assembly, `PrintMarkHelp.Catalog` is a ready, immutable `HelpCatalog` of them,
  `PrintMarkHelp.Configure(builder)` adds the source and the closed tag vocabulary to the catalog builder of a host, and
  `HelpTags` lists the tags. Reading them performs no file access and no compilation, and they are safe to use from
  several threads.
- **PDF file** (outbound): a tagged PDF file with embedded font subsets, the title, language, and metadata that were
  asked for, bookmarks, named destinations, page labels, and optionally PDF/A-3 identification, attachments, and empty
  signature fields, and no date unless one was given (the exception is PDF/A and attachments, which record the date of
  the metadata or else the fixed date 1970-01-01, reported as PM0033, and never the clock). A PDF/A level together with
  empty signature fields is an error and the file then carries no PDF/A identification, because an empty field has no
  appearance.

The result and value types of the API (`CompileResult`, `Diagnostic`, `MarkdownSource`, `ThemeSource`,
`AttachmentSource`, and `FontSource`) are
immutable, and `CompileOptions` and `ProjectOverrides` copy the lists that the caller gives them, so the caller cannot
change them afterwards. One `PrintMarkCompiler` can be used from several threads at the same time and gives the same
output (the compiler keeps no state between calls); the `Scope` that the caller supplies is governed by the guarantees
of FileScope, and the other public types make no further promise.

## Dependencies

PrintMarkLibrary has seven runtime package dependencies (Markdig, HelpCards, SharpYaml, PdfKit, Fonts, FileScope, and
CanvasNet), each described in its own document (Fonts is the `DemaConsulting.Fonts` package with its six data
packages, and the library ships no font file of its own):

- **Markdig** (runtime OTS): parses Markdown; see *Markdig Integration Design* (`docs/design/ots/markdig.md`).
- **HelpCards** (runtime OTS): loads the help cards that are embedded in the assembly and serves them as a source and a
  catalog (the `PrintMarkHelp` unit); the library references the package directly because only a direct reference
  embeds the cards, and its public API exposes the types of the package; see *HelpCards Integration Design*
  (`docs/design/ots/help-cards.md`).
- **SharpYaml** (runtime OTS): reads the YAML of project files, Pandoc defaults, and themes into a model of nodes that
  the project reader turns into a tree; see *SharpYaml Integration Design* (`docs/design/ots/sharp-yaml.md`).
- **Fonts** (Shared Package): the Liberation, Noto, and Montserrat font files with their license texts, the resolution
  of font family names (the families that the default theme names, and common names such as Arial), and the fallback
  from one face to another for each character (check marks, arrows, mathematical symbols, and monochrome emoji); see
  *Fonts Integration Design* (`docs/design/shared/fonts.md`).
- **PdfKit** (Shared Package): writes the PDF output, loads and subsets the fonts, and provides outlines, named
  destinations, page labels, attachments, PDF/A-3, and (through `PdfKit.Signing`) empty signature fields; see *PdfKit
  Integration Design* (`docs/design/shared/pdf-kit.md`).
- **FileScope** (Shared Package): every file that the library reads or writes goes through a `Scope` that the caller
  creates and owns, so the base folder, the link mode, and the roots of the caller govern it, and the content of a
  document (pictures, the files that pictures name, theme fonts and images) is read through one content resolver of the
  compilation (`CompileOptions.Resources`: a `Scope` is one, so is `MemoryResources`, and so is an overlay of the two or
  a resolver of the caller), limited by `CompileOptions.ResourceLimits`. The one deliberate relaxation of confinement is
  a host input: the theme and the root project file that the invoker chose may be read through a host scope
  (`ThemeSource.FromHostFile`, `PrintMarkProject.Load(hostScope, contentScope, ...)`), with the assets of a theme
  limited to the folder of its own file and nothing else of the document reachable through it; see *FileScope
  Integration Design* (`docs/design/shared/file-scope.md`). The library has no file access of its own: the vector
  drawing of a diagram is made in memory (see *Vector pictures* in the quality attributes and *CanvasNet Integration
  Design*), so a diagram is drawn under every file access, and a compilation of Markdown given as text from files in
  memory touches no file. The library project enables the banned-API list of FileScope, so the build fails when library
  code uses a `System.IO` file API that bypasses a scope.
- **CanvasNet** (Shared Package): decodes raster pictures into pixels, draws SVG pictures and diagram sources (for
  example Mermaid) into pixels where a vector drawing is not possible, and writes the SVG of a diagram that PrintMark
  draws as vector graphics, reading every file that a picture names through the resolver of the compilation, and lays
  out and draws TeX math as SVG with its baseline (the `MathRenderer` unit); see
  *CanvasNet Integration Design* (`docs/design/shared/canvas-net.md`).

The package references for analyzers, SourceLink, SBOM generation (SbomMark), and ApiMark are private build-time assets
that do not flow to consumers. ApiMark generates the Markdown API reference that ships in the `api/` folder of the
package from the XML documentation comments; the namespace page comes from the internal `NamespaceDoc` class. The OTS
tools that build, test, and document the library never ship; they are the parts of the `Toolchain` described in *OTS
Integration Design* (`docs/design/ots.md`).

## Risk Control Measures

N/A - PrintMarkLibrary is a document-publishing library with no safety-critical functionality that requires risk
control measures (IEC 62304 §5.3.3). Its quality measures are reproducible output, reporting instead of silently
dropping unsupported content, and never emitting an active link to anything but an absolute web or mail address or a
destination inside the document.

## Data Flow

1. **Input**: one or more `MarkdownSource` values (name and Markdown text), in document order, or a loaded
   `PrintMarkProject` (the project file, the Pandoc defaults, or the list of files, read through the scope of the
   caller), and the `CompileOptions`.
2. **Validation**: the `Compiler` rejects a missing, empty, or ambiguous list of sources before anything else happens,
   and a project with errors.
3. **Project loading**: the `Project` subsystem reads the project files with the YAML reader, expands the file patterns,
   resolves the metadata by precedence, loads the theme files and fonts, and reports every mistake with file and line.
4. **Parsing**: `MarkdownParser` parses each source with Markdig and converts the syntax tree to the document model
   (using the anchors and link targets of the `Navigation` subsystem), producing the blocks of all sources in order
   plus the diagnostics found.
5. **Theme selection**: `ThemeLayers` layers the built-in theme, the themes of the project, the themes that the caller
   supplied as text, and the overrides of the
   caller, and `ThemeBinder` types the result as a `Theme` for the requested `PageSize`.
6. **Layout**: `Paginator` lays the document out with the theme, the page templates, and the document title:
   `BlockLayouter` turns the blocks into rows of lines measured with the fonts (tables, figures, code with highlighted
   tokens, admonitions, signatories, contents lists, and TeX math included), and the rows are split over pages,
   numbered, positioned, and given the furniture and the layers of their page template. The result is a `PageLayout`
   (pages of positioned boxes with their structure elements, destinations, and outline) and the diagnostics of the
   layout.
7. **Rendering**: `PdfRenderer` draws the pages with PdfKit and the `StructureTagger` records the structure; the
   outline, destinations, page labels, attachments, PDF/A identification, and signature fields are written; the
   metadata is written; the result is the bytes of the PDF file and the diagnostics of rendering.
8. **Checks**: the finished bytes are opened and checked for accessibility (and for PDF/A when asked); each finding
   becomes a warning, or an error in strict mode.
9. **Output**: the bytes are returned, written to the stream, or written to the file through the scope of the caller
   (which replaces the destination in one step only on success), together with the `CompileResult` (the diagnostics in
   the order of the stages, and the page count).

## Design Constraints

- **Determinism**: every stage is a pure function of its inputs: no clock, random values, machine names, user names,
  time zone, culture, or working folder influence the result, and the file is written in creation order. Identical
  sources and options give byte-identical output for one library version (the version is written to the file as the
  producer, so two versions never write the same file) with the package versions it was built with, on every machine and
  operating system, and on the same .NET runtime. A creation date is recorded only when the caller supplies one (the
  command-line tool takes it from `--creation-date`, else `SOURCE_DATE_EPOCH`); the one exception is PDF/A and
  attachments, which need a date and then record the date of the metadata, else the fixed date 1970-01-01 with an
  information (PM0033), so that the clock is still never used (the files of `CompileOptions.Attachments` get that date,
  and are embedded in list order, so they add no clock, random value, or ordering by time).
  `CompileOptions.ModificationDate` (default: the effective creation date, written to the information dictionary and the
  XMP packet alike) and `CompileOptions.DocumentId` (32 hexadecimal digits, validated when the compiler is created, the
  permanent part of the file identifier; the changing part stays derived from the content by the PDF library) fix the
  other values that a host wants to control. Across runtimes the output is byte-identical only with
  `CompileOptions.CompressStreams` `false`: .NET 10 and .NET 11 can compress the streams of the file differently (both
  results are valid and decode to the same content), so with compression only the decoded content is promised across
  runtimes. The library does not work around this with its own compression encoder. The fonts are part of the guarantee
  (the bundled subsets), the fonts of the machine (`UseSystemFonts`) are not, and neither is a comparison across library
  versions. A test pins the SHA-256 digest of an uncompressed file, which CI checks on Windows, Linux, and macOS with
  both runtimes.
- **Never fail on Markdown**: Markdown has no syntax errors; unsupported constructs and unusable pictures degrade to
  text and are reported (a comment of HTML is the one construct that is dropped without a report). Mistakes in project
  and theme files are reported with a file and a line. A character that none of the fonts has (neither the font of the
  text nor any face of the fallback chain, so not a check mark, an arrow, a mathematical symbol, or an emoji, and not a
  character of a font that the theme names in `typography.fallback-fonts`) is
  replaced by a question mark, and each distinct such character is reported once as a warning (`PM0035`, an error in a
  strict project); the zero-width characters that only allow or forbid a line break, and the soft hyphen, are not
  reported.
- **Code is reproduced, not reflowed**: the characters, spaces, and blank lines of a code block are kept (tabs expand to
  four-column tab stops, and trailing blank lines at the end of the block are dropped); a line wider than the content
  area is wrapped (at a space under a hanging indent where it has one, otherwise between characters) instead of being
  clipped, and a code block continues over page breaks without losing a line.
- **Page furniture**: the default page template prints the document title and "Page N of M" on every page that uses it;
  a page template may define none (the templates of a cover, a contents page, and a back cover), and a page of such a
  template carries no header and no footer. A theme can place the rule of a header or footer at a stated distance from
  its row, set the row and rule in from or out of the width of the body text, align the lines of a cell, and let a
  cover or contents template show the header and footer of the template it inherits (`header: inherit`); a theme that
  does not use these keys is drawn exactly as before.
- **Contents and text transform**: a theme can print the table of contents and the lists of figures and tables without
  page labels, put a glyph (or drawn hairlines) before the entries of chosen levels, and offset each level by its own
  length; a project can leave the headings of a content, signatories, or revisions part out of the contents
  (`toc: false`); and a style can draw its text in capitals or lower case (`text-transform`), which changes the text
  that is measured, drawn, and extracted (an inline code span follows the text around it) but never code blocks,
  numbers, page labels, or the outline. A theme and a project that do not use these keys are drawn exactly as before.
- **Table options**: a theme can draw a table with the frame and the lines between its columns only
  (`borders: vertical`), give the frame a color of its own (`outer-border-color`), align the text of the cells at the
  top, middle, or bottom of the row (`valign`), pad each side separately (`padding` with four numbers), start the
  stripes at the first body row (`stripe-start: odd`), and make a table a percentage of the content width
  (`width: 80%`). A theme that states none of these, or states them at their defaults, produces the same file byte for
  byte, which the tests prove for the tables of the text, the signatories, and the revision history.
- **Text fidelity**: a theme can add extra space after every character of a style (`letter-spacing`, in points or ems;
  every width of the layout includes it and the file sets the character spacing around the spaced run only, so the lines
  of a code block are never spaced, a code span in running text follows the spacing of the line that holds it, and the
  text a reader extracts is unchanged), start the title of a numbered heading and of a contents entry at a stated
  distance from its number (`heading-numbers.gap`, `navigation.toc.number-gap`, a list gives one distance for each
  level; a heading title never comes closer than the number and one space, a contents title never closer than the widest
  number of its level plus one space, and a long title hangs in that column), set code spans at an absolute size or a
  scale, in a color, and on a panel in Markdown content (`styles.inline-code`; a code span keeps the panel of the
  character style around it when the theme states none), give the paragraphs of list items their own line height
  (`styles.list.line-height`), and state the space between the rule of a header or footer and the body
  (`rule.content-gap`). A theme that states none of these, or states them at their defaults, produces the same file byte
  for byte, which the tests prove (a heading gap that states no more than the number needs places the title where it is
  without a gap; the number of such a heading is drawn as a column of its own, so that case is proved by position).
- **Character styles**: a theme names character styles under `styles.spans` (a font, a size in points or relative to the
  text around it, bold, italic, a color, a background panel, a text transform, and a letter spacing), and text names one
  with a span, `[text]{.class}`, in Markdown (paragraphs, headings, list items, table cells, and captions) and in the
  text of header and footer cells, text layers, and the titles (also the title of a signatories part, which is made of
  text and span pieces when the part is generated), group headings, and empty texts of the signatories, so
  that a label, a placeholder, and a value can stand in one line in three styles. The notation is read by PrintMark
  itself (Markdig's own attribute syntax would swallow every `{field}` that a document writes), the markers never reach
  the words that a reader extracts, brackets and braces that do not form a span stay text, an undefined class is an
  error with file and line in a theme and a warning (`PM0036`) in Markdown, and a document that does not use the
  notation, or a theme that defines classes that nothing names, produces the same file byte for byte.
- **Stacked signatories**: a theme (or a signatories layer of a cover) can set the signers as one block of rows for each
  signer instead of a table (`signatories.layout: stacked`): the rows come from row templates with fields of the signer
  and of the document, character styles, and signature and date lines of a stated length (`{signature-line:44ch}`, as a
  drawn rule or as underscores). The lines and the invisible e-signature anchors are artifacts, the signature field is a
  form element, the texts are tagged in reading order, a block stays on one page (a block that does not fit moves as a
  whole, and one that is taller than a page continues where it stops fitting without losing a row), and the empty text
  of a group can be aligned and inset in the block or between two columns, or (`empty-rows`) laid out by row templates
  like a signer, so that its label and text line up with the signers (never with a line, an anchor, or a signature
  field). A theme that states none of this lays out
  the signers as the table it always had, byte for byte.
- **Fidelity polish**: six more settings of a theme, each with a default that is the output of before. The contents can
  draw the connector of its entries as hairlines instead of a glyph (`navigation.toc.connector` with `style: line`, a
  `width`, and a `length`: a stem from the entry above to a tick before the number, drawn as rectangles that are
  artifacts), and set the distance between the dots of its leader (`navigation.toc.leader` as a map with a `glyph` and a
  `spacing`, which ends the leader of every entry at one place); a stated `number-gap` is never narrower than the widest
  number and one space (the one change of existing output: a theme that stated a gap between that and the old 0.6 em
  gets a narrower column). The stacked signatories can open the rows of a signer (`signatories.row-gap`, never above the
  first row, and nothing for a row that is left out). A text style or a character style can draw its lower case letters
  as capitals of a smaller size (`font-variant: small-caps`, `small-caps-size`, 80% by default): the capitals are
  measured and drawn at the size that they have, so lines break by what is drawn, and the text that a reader extracts
  has capitals, as for `text-transform`. A text style can keep the space before a block when the block is at the top of
  a page (`keep-space-at-top`), where it was always dropped. A theme that states none of these, or states them at their
  defaults, produces the same file byte for byte, which the tests prove; a wrong value is an error (`PM0012`) and a key
  that a style does not take is a warning (`PM0013`), each with the file and the line.
- **Accessibility**: everything drawn is tagged content or an artifact, headings follow the outline, and the title and
  language are always set; the result is checked with the accessibility checker of PdfKit (the PDF/UA checks that
  PdfKit implements, with the pass condition "no finding"), which finds common problems and is not a conformance
  validator.
- **Quality**: zero compiler warnings, documentation on every member, and every behavior linked to a requirement.
- **Portability**: only the .NET base class library and the runtime dependencies listed above are used; there is no
  native interop and no operating-system-specific API.
- **Vector pictures**: diagrams (Mermaid, PlantUML, and Vega-Lite) and SVG pictures are written into the PDF file as
  vector graphics (paths and real text in the embedded fonts, inside the figure element, so they are sharp at any zoom,
  and their labels can be selected and searched), at the same size and place as pixels would take, wherever that can be
  done exactly (including letter and word spacing, the font size keywords, a view box that is stretched by
  `preserveAspectRatio="none"` (at the width and height that the SVG declares when they differ in proportion from its
  view box) or an uneven transform, whose strokes are distorted as SVG renderers do, and a filter on an element, which
  is drawn as one image of that element alone, with an information note, while the rest of the picture stays vector).
  What cannot (patterns, masks, a filter that is not defined, a CSS filter function, or a filter inside a use or a
  marker, an image that is not embedded, a gradient on an outline, a character that no font has, or too many drawing
  operations) is drawn as pixels, so no picture is lost, and the warning `PM0038` (an error in a strict project) says
  why. A diagram is drawn in memory (CanvasNet gives its SVG text, with no file and no folder of the tool), so the
  library makes no file access of its own and a diagram is a vector drawing under every file access (no resolver, a file
  scope that confines file access, a trusted one, or files held in memory). The files that a picture names (the data of
  a chart, an include, the images of an SVG) are read through the content resolver of the compilation, relative to the
  picture, and are judged by it alone. An SVG file is a vector drawing with any resolver. See *SvgTranslator Design* for
  the investigation, the options, and the decisions.
- **Picture options**: the attributes after an image or a diagram fence, and the fragment of its address, carry the
  options of the picture (`theme`, `scale`, `size`, `background`, `param-NAME`, `define-NAME`, `display`, and the page,
  slide, or view). The parser keeps them, the `ImageLibrary` gives them to CanvasNet, which applies them to the kinds
  that use them (and completes the size and the background of an SVG file itself, with the `SvgTranslator`), the natural
  size that a `scale` or `size` gives is the size the layout places the picture at, and the options are part of what a
  picture is remembered under. An option that does nothing (an attribute that nothing reads, an option that the kind
  does not use) is `PM0044`, a warning and an error in a strict project, so a picture never differs silently from what
  was asked for; a value that cannot be used is `PM0025`.
- **TeX math**: `$...$` (inline) and `$$...$$` (display) are TeX math with the rules of the Pandoc extension
  `tex_math_dollars` (a dollar sign that has a space on the wrong side, or a digit after the closing sign, is text, so
  prices stay text; never inside code). The parser reads them wherever text is read (`TexMathSyntax`, `InlineMath`, and
  `MathBlock`), the `MathRenderer` has CanvasNet lay them out at the size of the text of their place and translates the
  SVG into paths and text of the bundled math font, so that they are vector graphics, never images, the `BlockLayouter`
  puts an inline equation on the baseline of its line in a paragraph, a list item, a quotation, an admonition, a
  footnote, a heading, a table cell, a caption, a definition term, link text, and the table of contents and the lists
  (the row grows up and down to hold it), sets a display equation that cannot be a block as inline math, centers a
  display equation that stands alone on a row of its own, and prints the number `(n)` of an equation that has a label
  (`{#eq:name}`) at the right edge and registers the label for `@eq:name` references. Every equation is a `Formula`
  element in the element of its place with its TeX as alternative text and as the replacement text of its drawing, so
  the file stays PDF/A and accessible; an equation in link text is inside the link, whose clickable area covers it. An
  equation that cannot be drawn (a syntax error, a command that is not supported, a character that no font has, an
  equation that is too large) is shown as its TeX source with the dollar signs and reported as `PM0045`, a warning and
  an error in a strict project, in every place. The places that only hold plain text (the bookmarks, the title of the
  document, the running header and footer, the alternative text of a figure, the identifier of a heading, the title of a
  cross-reference label) show the TeX source as typed, with the dollar signs, and report nothing. The metadata key
  `canvasnet-math: false` turns math off, so that the dollar signs are plain text and nothing is reported. The output is
  the same for the same input.
- **Not supported**: multi-column layout, the "(Section x, page y)" link suffix, row spans of tables (the cell is
  written once, in its own row, and reported with an information) are not provided. A picture inside the text of a
  paragraph is drawn on the line; one in a table cell is replaced by its alternative text and reported.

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

- **NuGet Packaging**: standard .NET library packaging; the font files and their license texts come from the NuGet
  packages of the Fonts Shared Package, which the library package depends on, and the tool package ships their license
  files under `licenses/thirdparty/`
- **CI/CD Integration**: automated build, test, and quality validation
- **Requirements Traceability**: all features linked to passing tests
- **Review Management**: systematic file review using ReviewMark patterns
