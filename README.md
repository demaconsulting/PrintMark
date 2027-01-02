# ![PrintMark: Print-ready PDF publishing from Markdown][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]
[![NuGet][badge-nuget]][link-nuget]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

PrintMark compiles Markdown files into print-ready, tagged PDF documents in pure C#, without Pandoc, a headless
browser, or WeasyPrint. A project file joins the Markdown files into one document with a cover, a table of contents,
revision history, and signature blocks, and a YAML theme sets the page templates, headers, footers, and styles. It is a
.NET library (`DemaConsulting.PrintMark`) and a command-line tool (`printmark`), for automated documentation builds and
regulated compliance workflows. It is built on [DemaConsulting.PdfKit][link-pdfkit] (PDF writing),
[Markdig][link-markdig] (Markdown parsing), [SharpYaml][link-sharpyaml] (project and theme files),
[DemaConsulting.FileScope][link-filescope] (safe file access), and [CanvasNet][link-canvasnet] (diagrams).

The diagram below shows how the tool or your application calls the library. The library takes Markdown files, a
project file, theme files, and options, runs them through the project, parser, layout, and rendering stages, and
produces a tagged PDF file, optional PDF/A-3 identification and attachments, and diagnostics.

![Architecture of PrintMark: the printmark tool or an application calls the Compiler of the library, which takes
Markdown files, a project file, theme files, and options and runs the Project, MarkdownParser, Layout, and Rendering
stages in order, supported by Navigation and Theming, to produce a tagged PDF file, optional PDF/A-3 identification and
attachments, the page count, and diagnostics; Markdig, SharpYaml, the Fonts packages, PdfKit, FileScope, and
CanvasNet are the runtime dependencies][architecture]

## Features

PrintMark provides:

- 📄 **Markdown to PDF**: Turns Markdown into paginated, print-ready PDF files on US Letter or A4 pages, with named
  character styles for spans of text (`[text]` followed by a class in braces), definition lists, task lists,
  superscript and subscript (also as HTML `<sup>` and `<sub>`), and the Pandoc constructs that older
  documents use: lists with letters and roman numerals, `{-}` and `{.unnumbered}` headings, page breaks, line blocks,
  simple, headerless, and multiline tables, and pictures inside a sentence; a `<br>` or a line ending in a metadata
  value breaks the line
- 📚 **Projects**: A `printmark.yaml` joins files into one document with a cover, contents, lists of tables and
  figures, a revision history, and signatories
- 🎨 **YAML Themes**: Page templates with headers and footers (rule offset, content gap, inset, cell alignment, and
  furniture on covers), fields, theme constants, covers, background layers, margins, a contents without page numbers
  (or with a drawn hairline connector and a solid dot leader), `text-transform`, small capitals, `letter-spacing`, font
  weights (`weight: light` to `black`, and SVG `font-weight`, with a file per weight for your own fonts), a
  column for heading and contents numbers (with text after the number of a level, such as the point of "1."), inline
  code and list typography, space kept above a heading at the top of a
  page, character styles for spans of text in a line, a style of its own for the title of the revision history, the
  signatures, and the lists (`revisions-title`, `signatories-title`, `list-title`), and styles
- 📊 **Tables, Figures, and Diagrams**: Pipe and grid tables with column lines, a frame color, vertical alignment,
  header and column alignment by theme, per side padding, striping, and percentage widths, captioned PNG and JPEG
  figures, and Mermaid, PlantUML, Vega-Lite, MathML, and SVG diagrams that are drawn as vector graphics with real,
  selectable text (a `mathml` fence draws an equation like an `.mml` file; a picture that cannot be vector, such as one
  with a pattern, falls back to pixels with a warning, `PM0038`, which `--strict` makes an error; letter and word
  spacing, font size keywords, and stretched view boxes stay vector, and a filter on a shape draws only that element as
  pixels, with a note); every other picture that CanvasNet draws is accepted too: pages of PDF files
  (`spec.pdf#page=2`), PowerPoint slides, Visio pages (`.vsdx`, `.vsdm`), and OpenSCAD models (a file or an `openscad`
  fence with `.draw`), and an SVG may link to them; the options `theme`, `scale`, `size`, `background`, and `param-NAME`
  (`{scale=0.5}`, `flow.mmd#theme=dark`) change how a picture is drawn (`{page=1 dpi=96}` sets the resolution of a PDF,
  slide, or Visio page, 36 to 1200, not its size), and an option that does nothing is reported (`PM0044`, an error with
  `--strict`); a picture is judged by the size it is placed at, so an SVG that is tens of thousands of units wide is
  drawn, never dropped, and every figure that has a problem is reported at its own line
- 💻 **Code Highlighting**: C#, PowerShell, JSON and JSON Lines, YAML, XML, shell (bash, sh, zsh), TOML, INI, Markdown,
  Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, C, C++, and VHDL, with line numbers, highlighted
  lines, and captions; a project can list code, text, and picture files beside Markdown as listings and figures
  (`{path: src/Parser.cs, caption: "The parser", lines: "10-40"}`), and a fence with `include="src/Parser.cs"` shows a
  file, both read through the same confined file scope
- 🔗 **Links and Bookmarks**: Links between files and headings (a `#heading` link may name a heading of another input
  file, as in Pandoc), clickable contents, and a PDF outline; lettered
  appendices (A, B, C with A.1) by a part key or a `{.appendix}` heading class
- 🏷️ **Tagged and Accessible**: PDF/UA structure and embedded fonts (Liberation, Noto, and Montserrat, a bundled family
  that a theme names with no font file and sets in Light, Regular, Bold, or ExtraBold with `weight:`, a weight or style
  that a family has no face for reported once as `PM0052` with the theme file, style, and key that asked (never for the
  text of pictures), with a fallback
  chain that
  draws symbols and emoji), so the output does not depend on
  installed fonts unless you ask for them: a theme can ship a font for the characters that no bundled font has (CJK,
  Hangul) with `typography.fallback-fonts`, and a program that uses the library can give the bytes of such a font with
  `CompileOptions.FallbackFonts`, drawn only for those characters and the same on every machine, and
  `--system-fonts` lets an installed font that may be embedded draw what is still missing, as the last resort, with a
  note for each font used; the
  sample documents are validated against PDF/UA-1 with veraPDF in CI
- 🗄️ **PDF/A-3**: `--pdfa a3a`, `a3b`, or `a3u` selects the conformance level; `--attach-sources` embeds the Markdown
  sources, and `attachments: {project-files: true}` in the project embeds the project and theme files; a program that
  uses the library can attach files from memory with `CompileOptions.Attachments`; custom properties (a document
  number, a digest) written to XMP keep the file valid PDF/A-3; the sample
  documents are validated against PDF/A-3 with veraPDF in CI
- 🔖 **Custom Properties**: Named facts such as a document number or a digest are written to the XMP metadata of the PDF
  (and, with `info: true`, to the Info dictionary) from the `custom-properties` key of the front matter or the project
  metadata, whose values expand fields like `{docnumber}`, or from `CompileOptions.CustomProperties` in the library; the
  host wins, a fact that is not valid is the error `PM0059`, and a file that you sign afterwards keeps them
- ✍️ **Signatures**: Signature blocks as a table or as stacked rows with signature and date lines (underscores or
  rules, of a stated length), signature fields, and invisible anchors for e-signature services such as DocuSign;
  signers that do not fit a box on a cover continue on the next page, so every signer always appears
- 📥 **Pandoc Import**: Reads a Pandoc `definition.yaml` defaults file and reports the keys it cannot use; paths can
  start at the defaults file (`--pandoc-base`), and an `x-printmark` key can carry a cover, signatories, revisions, and
  a theme
- ♻️ **Reproducible and Verifiable**: The same input and options give the same bytes on any machine and operating
  system, on one .NET runtime (on any runtime with uncompressed streams) and one PrintMark version, with a fixed
  creation date, modification date, and document ID, and
  `printmark --validate --results validation.trx` saves TRX or JUnit results for CI
- ⚠️ **Diagnostics, Not Failures**: Stable `PM` codes for every problem, never renumbered or reused, as public
  `DiagnosticCodes` constants described by `DiagnosticCatalog`; HTML falls back to readable text; set the level of one
  code with `--severity PM0035=warning` (or `SeverityOverrides` in code), which beats `--strict` for that code (a
  `severity` map in the project can only raise a code, never lower one); an input that is not valid UTF-8 (a NUL byte,
  UTF-8 mixed with UTF-16 by a PowerShell 5.1 `>>`) is reported at its file, line, and byte offset (`PM0055`, an error
  with `--strict`), and UTF-16 or UTF-32 with a byte order mark is converted
- 📝 **Footnotes**: Pandoc `[^label]` and `^[inline]` notes stand at the bottom of the page that holds the reference,
  with a rule, links in both directions, and continuation on the next page
- 🔢 **Numbered Cross-References**: pandoc-crossref syntax (`@fig:boot`, `@tbl:timing`, `@sec:design`,
  `[@fig:a; @fig:b]`, `[@fig:boot, page]`) prints linked text such as "Figure 3" or "Appendix A" with the numbers of the
  captions and headings, resolves references to later targets, and reports a label that does not exist (`PM0039`, an
  error with `--strict`)
- ➗ **TeX Math**: `$x^2$` inline and `$$...$$` display equations (Pandoc rules, so `costs $5 and $6` stays text) are
  drawn as vector graphics with real text, wherever text is laid out (paragraphs, headings, table cells, captions,
  lists, footnotes, definition lists, links, and the table of contents), at the size of the text around them, and
  tagged as formulas with their TeX as alternative text; a display equation
  with `{#eq:name}` is numbered "(1)" and `@eq:name` prints "Equation 1"; an equation that cannot be drawn is shown as
  its TeX and reported (`PM0045`, an error with `--strict`), the bookmarks and the title keep the TeX as plain text,
  and `canvasnet-math: false` leaves the dollar signs as text
- ✂️ **Long Tokens**: Test names, requirement ids, namespaces, and paths in table cells and inline code go down a fixed
  ladder, each word only as far as it needs: spaces, then your own break hints (`<wbr>`, a zero-width space, or a soft
  hyphen `&shy;` that draws a hyphen only where the line breaks), then `_ . / \ - :` and camelCase boundaries (never
  between a hyphen and a digit), then, only when the table is crowded, all natural points of a short id such as
  `SYS_REQ-001` (it stays whole at every separator until then), and last between characters (`PM0027`; the widest
  columns are cut first); text is never clipped, extracted text keeps the original token (no hint character,
  no drawn hyphen), and a table with too many columns for the page scales its text down as a last resort; the column
  widths follow the content (the longest word of up to 70 characters at least, the text on one line at most) unless
  the dashes of the separator row of a pipe table differ and ask for a ratio
- 🖥️ **Tool and Library**: `printmark book.md -o book.pdf`, a documented API, and built-in help cards (`printmark help`,
  and `PrintMarkHelp` in the library) that teach people and AI agents how to write projects, Markdown, and themes and
  how to read every diagnostic, and an AI agent skill (`.github/skills/printmark/`)
- 🔄 **Modern .NET**: Works with .NET 10 and .NET 11 on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

Requires .NET 10 or later. Install the command-line tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PrintMark.Tool
```

Or add the library to a project:

```bash
dotnet add package DemaConsulting.PrintMark
```

## Getting Started

Compile one or more Markdown files into a PDF file:

```bash
# One file
printmark guide.md --output guide.pdf

# Several files, in this order, on A4 pages with a title and numbered headings
printmark intro.md usage.md -o manual.pdf --title "User Manual" --page-size a4 --number-headings

# Document properties, a fixed language, and justified text
printmark guide.md -o guide.pdf --author "A. Writer" --keywords "manual,build" --language de-DE --justify

# Check that the tool works on this machine; add --results to save TRX (.trx) or JUnit (.xml) results
printmark --validate
printmark --validate --results validation.trx
```

For a document with a cover, a contents page, and its own look, write a project file, and optionally a theme file. A
project lists the parts of the document; a theme defines the page templates, headers, footers, and styles (name it in
the project with `theme: [guide.theme.yaml]`, or on the command line with `--theme`). The folder
[samples][link-samples] has nine complete projects with their themes, each with the command that builds it:

```yaml
# printmark.yaml
printmark: 1
output: guide.pdf
metadata:
  title: Gateway Guide
  author: A. Writer
  company: Example Corp
parts:
  - {id: cover, kind: cover}
  - {id: contents, kind: toc, title: Contents, depth: 2, start: next}
  - {id: guide, files: [intro.md, usage.md], start: next}
```

```bash
# Build a project (paths in it are relative to the project folder)
printmark --project printmark.yaml

# Add a theme file after the project's themes, embed the sources, and write PDF/A-3u; warnings become errors
printmark printmark.yaml --theme brand.theme.yaml --pdfa a3u --attach-sources --strict -o build/guide.pdf

# Strict, but a character that no font has stays a warning; a broken word in a table fails the build
printmark printmark.yaml --strict --severity PM0035=warning --severity PM0027=error -o build/guide.pdf

# Set metadata values from the command line
printmark printmark.yaml --meta docnumber=GW-0042 --meta status=Released

# Keep the name that the project gives the file (its `output` template, filled from the metadata), choose the folder
# (the project must set `output`; Markdown files on the command line need --output)
printmark printmark.yaml --meta docnumber=GW-0042 --output-dir build/documents
```

PrintMark never reads the clock, so the same sources and options give the same bytes on any machine and operating
system, on the same .NET runtime, and with the same PrintMark version (which the file records as its producer). The PDF
file gets a creation date only from `--creation-date`, the `SOURCE_DATE_EPOCH` environment variable, or a `date` in the
metadata (PDF/A and attachments record 1970-01-01 without one); `--modification-date` and `--document-id` fix the
modification date and the first part of the file identifier. .NET 10 and .NET 11 give equivalent files that are
byte-identical only with uncompressed streams (`CompressStreams = false` in the library). The names of attachments are
paths relative to the project folder (or the common folder of the input files), so they do not depend on the folder in
which you build (see [Reproducible output][link-guide-reproducible]). A Pandoc `definition.yaml` defaults file can be
given in place of a `printmark.yaml`; keys that PrintMark cannot use are reported. Its paths are relative to the working
folder as in Pandoc, or to the defaults file with `--pandoc-base defaults-file`, and its `x-printmark` key can hold the
project settings of a full document.

The tool prints diagnostics for Markdown it cannot render, such as HTML, and exits `0` unless there is
an error such as a missing input file, which exits `1`.

Choose how the tool treats symbolic links and junctions with `--file-access` (`follow`, the default, `within`, or
`block`) and the folders or files that the content of a document may be in with `--allow-root`, for example when you
compile a tree that you do not fully trust:

```bash
# Read the content only below the working folder, and follow only links that stay inside it
printmark guide.md -o guide.pdf --file-access within

# Allow two folders, and refuse every link
printmark docs/guide.md -o build/guide.pdf --file-access block --allow-root docs --allow-root build

# Allow one folder and one file outside it (a root that is a file allows exactly that file, read-only)
printmark docs/overview/definition.yaml --allow-root docs --allow-root README.md -o build/overview.pdf
```

Without `--allow-root`, `within` and `block` allow the working folder and the folder of the project file and of each
Markdown input, so a shared project outside them (the `../theme/` of a collection that you build from its own folder) is
refused: run from the repository root, or add `--allow-root docs`. The options are read by FileScope and their messages
are its messages, see *Paths and File Access* in the user guide. A network share and a hard-linked file are refused by
`within` and `block`, with no switch (use `--file-access follow`).

These options confine the content of a document (Markdown files, the files a project names, pictures, diagram data). The
files that you choose for the run are not confined, because a document cannot name them: the `--theme` files with the
fonts and images beside them, the project file of `--project`, and the `--output` file, the `--output-dir` folder, and
the `--log` and `--results` files. A theme reads only the folder of its own file. This is the one deliberate relaxation
of the policy. A run never replaces or truncates a file that it read: the PDF file, the log, and the results file are
written to a temporary file beside the target and replace it at the end of the run only when it is not one of the files
that the run read (an input, a project, a theme, an include, a picture, diagram data, a font, ...), so the log appears
at its path when the run ends, and a library caller can pass a `FileReadLog` to ask the same question:

```bash
# The project, the theme, and the output may be outside the one folder that the content may use
printmark --project docs/printmark.yaml --allow-root docs --theme themes/brand.theme.yaml -o build/guide.pdf
```

Diagrams are written as vector graphics in memory (no temporary folder), under every file access mode (`follow`,
`within`, `block`, and `--allow-root` alike). The files that a picture names (the data file of a chart, an include, a
link of an SVG) are read through the same scope, so a confined mode refuses one outside the allowed roots.

Use the library from C#. The library reads and writes files only through a [FileScope][link-filescope] `Scope` that you
create, or, for the content of a document, through a resolver that you provide: the resolver of
`CompileOptions.Resources` (a `Scope`, a `MemoryResources` that holds files in memory, or a resolver of your own) reads
the pictures, the files that they name, and the fonts and images of themes, and the optional scope of the overload that
writes a file is used only to write the PDF destination. So you choose the base folder, the link mode, and the roots of
every file it touches, or you serve the content yourself. A theme and a project
file that the invoker chose can be read through a second, host scope (`ThemeSource.FromHostFile`,
`PrintMarkProject.Load(host, content, ...)`), with a theme's assets limited to its own folder:

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
var compiler = new PrintMarkCompiler(new CompileOptions { Title = "User Guide", PageSize = PageSize.A4 });
CompileResult result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], scope, "guide.pdf");

Console.WriteLine($"{result.PageCount} pages");
foreach (Diagnostic diagnostic in result.Diagnostics)
{
    Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
}
```

To compile with no file at all, give the Markdown as `MarkdownSource` text and the pictures as a `MemoryResources` (or
any resolver) in `CompileOptions.Resources`; the PDF file comes back as bytes or a stream.

To compile a project (the library takes the files, the metadata, and the themes from the project file), load it first
and check it for errors:

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
PrintMarkProject project = PrintMarkProject.Load(scope, "printmark.yaml");
if (!project.HasErrors)
{
    // The output path comes from the 'output' key of the project; pass a path to override it
    CompileResult result = new PrintMarkCompiler().Compile(project, scope);
    Console.WriteLine($"{result.PageCount} pages");
}
```

To stop a load or a compilation that nobody waits for any more, or to show where a long one is, use the overloads that
take a `CancellationToken` (`PrintMarkProject.Load(scope, path, null, token)`, `Compile(sources, stream, null, token)`)
and, for `Compile`, an `IProgress<CompileProgress>` (the phase, the part, and the page). The signatures of earlier
versions are kept, so existing binaries keep working. A cancelled call throws an `OperationCanceledException` and writes
nothing; see [Library usage][link-guide-library].

To style a document from code, give the compiler a theme as text (a `ThemeSource` can also be read from a stream or a
file; `ProjectOverrides.Themes` does the same for a project):

```csharp
using DemaConsulting.PrintMark;

var brand = new ThemeSource("brand-theme", "printmark-theme: 1\npage-templates:\n  default:\n    size: a4\n");
var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [brand] });
byte[] pdf = compiler.Compile([new MarkdownSource("guide.md", "# Guide")], out CompileResult result);
```

## Help for AI Tools

The library embeds help cards that explain how to write a project file, the Markdown of a document, a theme, signatory
blocks, and PDF/A output, and how to read every diagnostic code. The cards hold no command-line text, so any host can
serve them: `printmark help` prints them with the command line added, and an editor or an AI agent reads them through
`PrintMarkHelp`, which gives a ready `HelpCatalog` and a `HelpSource` to compose with the cards of your own:

```csharp
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.PrintMark.Help;

HelpCatalog catalog = PrintMarkHelp.Catalog;
Console.WriteLine(catalog.Render(catalog.Find("project")!));

// A view of only the cards about the Markdown that a document contains, leaving out the cards for hosts
HelpCatalog markdown = catalog.Filter([HelpTags.Markdown], [HelpTags.Hosting]);
```

Every key of a theme is documented in the cards, each with a working example: most examples compile, and the ones that
need font or picture files, or that exclude each other (the line connector of the contents page), are checked by
binding them as a theme. An agent that has only the tool
finds the right card with `printmark help --all` (every card), `printmark help --tag theme` (the cards with a tag),
`printmark help --search "header footer"` (a search by words), and `printmark help theme/header-footer --examples`
(the examples of a card); a local tool is run as `dotnet printmark help ...`.

AI agents in any repository that uses PrintMark can use the skill in this repository: copy the folder
`.github/skills/printmark/` into the skills folder of that repository. The skill routes the agent to `printmark help`
instead of repeating the documentation, so it stays correct as the tool changes.

## API Reference

The library NuGet package includes a Markdown API reference, generated by [ApiMark][link-apimark] from the XML
documentation comments. It is in the `api/` folder at the root of the package: start at `api/api.md` (the index), open
a namespace page, which is a guide with compiling examples for the common tasks (Markdown in memory, themes from text,
projects, metadata, diagnostics, file access, and serving the help cards), then follow the links to the type and member
pages you need; every option and override states its default and precedence. After a restore, the files are in the
NuGet global-packages folder, for example
`~/.nuget/packages/demaconsulting.printmark/<version>/api/api.md` (run
`dotnet nuget locals global-packages --list` to find the folder), so an IDE or a coding agent can read them
without network access. For example, the `PrintMarkCompiler` page lists the constructor and the `Compile`
overloads. The reference describes the API; the help cards (see *Help for AI Tools*) describe the formats, so an
agent reads both.

## Learn More

The [User Guide][link-guide] covers everything else:

- [Command-line usage and options][link-guide-cli]
- [Library usage][link-guide-library]
- [Supported Markdown][link-guide-markdown]
- [A visual theme tutorial, step by step][link-guide-tutorial]
- [Diagnostics and their codes][link-guide-diagnostics]
- [Accessibility][link-guide-accessibility]
- [Reproducible output][link-guide-reproducible]

## Documentation

Generated documentation includes:

- **Build Notes**: Release information and changes
- **User Guide**: Comprehensive usage documentation
- **Code Quality Report**: CodeQL and SonarCloud analysis results
- **Requirements**: Functional and non-functional requirements
- **Requirements Justifications**: Detailed requirement rationale
- **Trace Matrix**: Requirements to test traceability

## Contributing

Contributions are welcome. See [CONTRIBUTING.md][link-contributing] for development setup, coding
standards, and the pull request process.

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

PrintMark gets its fonts from the DemaConsulting.Fonts packages: the [Liberation Fonts][link-liberation] (SIL Open Font
License 1.1 with a Reserved Font Name, `OFL-1.1-RFN`), the [Noto fonts][link-noto], and [Montserrat][link-montserrat]
(SIL Open Font License 1.1 without one, `OFL-1.1-no-RFN`). Their license texts travel in
those packages and in the `printmark` tool package under `licenses/thirdparty/`, and the PDF files embed only subsets
of the fonts.

<!-- Image References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/PrintMark/main/docs/images/hero.png
[architecture]: https://raw.githubusercontent.com/demaconsulting/PrintMark/main/docs/images/architecture.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/PrintMark?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/PrintMark?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/PrintMark?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/PrintMark?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/PrintMark/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_PrintMark&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_PrintMark&metric=security_rating
[badge-nuget]: https://img.shields.io/nuget/v/DemaConsulting.PrintMark?style=plastic

<!-- Link References -->
[link-filescope]: https://github.com/demaconsulting/FileScope
[link-canvasnet]: https://github.com/demaconsulting/CanvasNet
[link-sharpyaml]: https://github.com/xoofx/SharpYaml
[link-samples]: https://github.com/demaconsulting/PrintMark/tree/main/samples
[link-forks]: https://github.com/demaconsulting/PrintMark/network/members
[link-stars]: https://github.com/demaconsulting/PrintMark/stargazers
[link-contributors]: https://github.com/demaconsulting/PrintMark/graphs/contributors
[link-license]: https://github.com/demaconsulting/PrintMark/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/PrintMark/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_PrintMark
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_PrintMark
[link-nuget]: https://www.nuget.org/packages/DemaConsulting.PrintMark
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-apimark]: https://github.com/demaconsulting/ApiMark
[link-pdfkit]: https://github.com/demaconsulting/PdfKit
[link-markdig]: https://github.com/xoofx/markdig
[link-liberation]: https://github.com/liberationfonts/liberation-fonts
[link-noto]: https://github.com/notofonts
[link-montserrat]: https://github.com/JulietaUla/Montserrat
[link-contributing]: https://github.com/demaconsulting/PrintMark/blob/main/CONTRIBUTING.md
[link-guide]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/introduction.md
[link-guide-cli]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/command-line.md
[link-guide-library]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/library.md
[link-guide-markdown]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/markdown.md
[link-guide-tutorial]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/theme-tutorial.md
[link-guide-diagnostics]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/diagnostics.md
[link-guide-accessibility]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/pdf-output.md#accessibility
[link-guide-reproducible]: https://github.com/demaconsulting/PrintMark/blob/main/docs/user_guide/pdf-output.md#reproducible-output
