# Introduction

The diagram below shows how the `printmark` command-line tool, or your own application, calls the PrintMark library:
Markdown files and options go in, and a tagged PDF file, the page count, and diagnostics come out. The library stages
are the Markdown parser, the layout engine, and the PDF renderer, which are built on Markdig, the Liberation Fonts, and
DemaConsulting.PdfKit.

![Architecture of PrintMark: the printmark tool or an application calls the Compiler of the library, which runs the
Markdown parser, the layout engine, and the PDF renderer, and returns a tagged PDF file, the page count, and
diagnostics](architecture.svg)

## Purpose

This document is the user guide for PrintMark, which compiles Markdown files into print-ready, tagged PDF documents in
pure C#, without Pandoc, a headless browser, or WeasyPrint. It explains how to install the `printmark` tool and the
`DemaConsulting.PrintMark` library, how to compile documents with them, which Markdown they render, and how to read the
diagnostics they report.

## Scope

This user guide covers:

- Installation of the tool and the library
- Command-line usage, options, built-in help, self-validation, and exit codes
- Library usage with examples, including error handling
- The Markdown constructs that are rendered, and how
- Page layout, accessibility, reproducible output, and fonts
- The diagnostics and their codes

# Continuous Compliance

PrintMark follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build
- **Continuous Integration**: GitHub Actions workflows run the quality checks, builds, and xUnit v3 tests
  on Windows, Linux, and macOS, and test the installed tool on each of them

# Installation

PrintMark needs .NET 10 or later. It is tested on .NET 10 and .NET 11 on Windows, Linux, and macOS.

## Tool

Install the `printmark` command-line tool globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PrintMark.Tool
```

To pin the tool to one repository or to a CI pipeline, install it as a local tool instead, and commit the tool
manifest:

```bash
dotnet new tool-manifest
dotnet tool install --local DemaConsulting.PrintMark.Tool
dotnet tool restore
dotnet printmark --version
```

## Library

Add the library to a project using the .NET CLI:

```bash
dotnet add package DemaConsulting.PrintMark
```

The library depends on Markdig and DemaConsulting.PdfKit.Core, which NuGet restores with it.

# Command-Line Usage

## Compile a Document

Name the Markdown files to compile and the PDF file to write:

```bash
printmark guide.md --output guide.pdf
```

The tool prints its banner and the result:

```text
PrintMark version x.y.z
Copyright (c) DEMA Consulting

Wrote guide.pdf (12 pages)
```

The folder of the output file is created when it does not exist. The PDF file is written only when the compilation has
no error: it is written to a temporary file in the output folder and moved into place when complete, so a failed run
leaves an existing output file as it was and no partial file behind. The tool never replaces an input file: an output
path that names one of the input files is an error, also when the two paths differ only in case on a file system that
ignores case.

## Compile Several Files

When several files are named, they are joined into one document in the order given. Every file keeps its name, so a
diagnostic points at the file and line that caused it:

```bash
printmark intro.md usage.md reference.md -o manual.pdf --title "User Manual" --page-size a4 --number-headings
```

## Document Properties

The title, author, subject, keywords, and language are written to the PDF file. The title is also printed in the running
header and shown by PDF readers. Without `--title`, the tool uses the text of the first level-1 heading, then the name
of the first input file without its folder and extension (`docs/guide.md` gives `guide`), then `Untitled`:

```bash
printmark guide.md -o guide.pdf --title "Release Guide" --author "DEMA Consulting" --subject "Release process" \
  --keywords "release,process" --language en-US
```

## Layout Options

`--page-size` chooses `letter` (the default) or `a4`. `--justify` stretches the lines of each paragraph to the full text
width, except its last line. `--number-headings` prints section numbers (1, 1.1, 1.1.1, and so on) before the headings.

## Command-Line Options

The following command-line options are supported:

| Option | Description |
| ------------------------------------- | ------------------------------------------------------------ |
| `<input.md>...` | Markdown files to compile, joined in the order given |
| `-o`, `--output <file>` | PDF file to write (required) |
| `--title <text>` | Document title (default: first level-1 heading, else first file name) |
| `--author <text>` | Document author |
| `--subject <text>` | Document subject |
| `--keywords <list>` | Comma-separated keywords; repeating the option adds more |
| `--language <tag>` | Document language tag (default: `en-US`) |
| `--page-size <size>` | `letter` (default) or `a4` |
| `--justify` | Justify the body text |
| `--number-headings` | Number the headings |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--log <file>` | Write output to log file |
| `--file-access <mode>` | How links are treated: `follow` (default), `within`, or `block` |
| `--allow-root <folder>` | A folder files may be in (repeatable; implies `within`) |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write validation results to file (TRX or JUnit format) |
| `--depth <#>` | Set heading depth for markdown output (default: 1) |

An argument that does not start with a dash is a Markdown input file.

## File Access and Links

By default the tool acts with the permissions of the person who runs it and follows symbolic links and junctions
wherever they lead, as it always did. When you compile a tree that you do not fully trust, such as a pull request from a
fork, a link inside it could make the tool read a file outside the tree, or write the PDF file or the log over a file
elsewhere. `--file-access` lets you decide, for every file that the tool reads or writes (the Markdown files, the PDF
file, the log file, and the results file):

| Value | Meaning |
| ---------- | -------------------------------------------------- |
| `follow` | The default. Links are followed wherever they lead, and no folder is enforced. |
| `within` | A link is followed only when its final target is inside an allowed root. Every path must be in a root. |
| `block` | Every link is refused. Every path must be in a root. |

`--allow-root <folder>` names a folder that files may be in; repeat it for several folders. `--allow-root` alone implies
`within`, and it cannot be combined with `--file-access follow`. A relative root is relative to the working folder.
With `within` or `block` and no `--allow-root`, the only root is the working folder. The values are not case-sensitive,
and if you give `--file-access` twice, the last value wins. For example:

```bash
printmark docs/guide.md -o build/guide.pdf --file-access block --allow-root docs --allow-root build
```

A path that the choice refuses is an error (`Error: ...`, exit code 1) and nothing is written. A mistake in the options
(an unknown value, a root that does not exist, `--allow-root` with `follow`) is reported before any input is read. These
options are the same in every tool of DEMA Consulting that is built on FileScope. Whatever the mode, the tool never
overwrites an input: the output file, the log file, and the results file must not be the same file as an input file,
also through a link or a hard link, and the files are written as a whole (to a temporary file that replaces the old
file), so a link or hard link at an output path is replaced and never written through.

## Diagnostics on the Command Line

Markdown that PrintMark cannot render is replaced by readable text and reported on standard error with the file,
the line, and a stable code. A warning does not change the exit code. For example, a file with a table and an image
reports:

```text
Warning: g.md:5: PM0001: Tables are not rendered; each row was written as one line of text.
Warning: g.md:9: PM0002: Images are not rendered; the image 'logo.png' was replaced by its alternative text.
Wrote out/g.pdf (1 page)
```

Notes are printed as `Info:` on standard output. The section on diagnostics lists every code.

## Exit Codes

| Exit code | Meaning |
| ---------- | ------------------------------------------------------------ |
| `0` | The PDF file was written (warnings do not matter), or the version, help, or validation succeeded |
| `1` | An error of any kind, such as a bad argument, a missing file, an unknown help topic, or a failed validation |

An error is an unknown argument, a missing value, no input file, no output file, a missing input file, an unusable
option value, or a failed validation. It prints a line that starts with `Error:` and writes no PDF file:

```text
Error: Input file 'missing.md' was not found
```

Argument errors are found before `--silent` and `--log` take effect, so they are always printed and never logged.
Other errors, such as a missing input file, are hidden from the console by `--silent`, written to the log file by
`--log`, and still give exit code 1.

## Built-in Help

The `help` command prints help topics with worked examples, for people and for AI agents that have only the installed
tool. List the topics, then print one:

```bash
printmark help
printmark help command-line
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and `--json` to get any
help answer as JSON. `help` is a command, not an option: it must be the first argument, and `--silent` and `--log` do
not apply to it.

## Self-Validation

Self-validation produces a report demonstrating that PrintMark is functioning correctly on the machine where it runs.
This is useful in regulated industries where tool validation evidence is required:

```bash
printmark --validate
printmark --validate --results results.trx
```

The format of the results file is chosen by its extension: `.trx` for TRX (MSTest) format, or `.xml` for JUnit format.
The folder of the results file is created when it does not exist. Use `--depth <#>` to set the heading level of the
report (default `1`) when you embed it into a larger Markdown document. When a validation test fails, the tool exits
with code 1.

The validation report contains the tool version, machine name, operating system version, .NET runtime version, time
stamp, and test results. Each test has a stable name:

- **`PrintMark_VersionDisplay`**: `--version` prints a valid version string.
- **`PrintMark_HelpDisplay`**: `--help` prints the usage and options.
- **`PrintMark_CompileSample`**: a built-in Markdown sample compiles into a PDF file that starts with the PDF
  signature, has at least one page, and raises no warning.
- **`PrintMark_DeterministicOutput`**: compiling the same sample twice gives identical bytes.

## Silent Mode and Logging

`--silent` suppresses console output. `--log <file>` writes the output to a log file, creating its folder when needed.
The log file must not be one of the input files or the output file: the tool then reports an error and exits with code 1
before it opens the log file, so no file is replaced. An existing log file is replaced, not appended to. They combine:
`printmark guide.md -o guide.pdf --silent --log artifacts/logs/printmark.log`.

## Use in a CI Pipeline

Install the tool as a local tool, and compile the documents as a build step. The step fails on an error, and the
warnings stay in the log:

```yaml
- name: Set up .NET
  uses: actions/setup-dotnet@v4
  with:
    dotnet-version: 10.x
- name: Restore the local .NET tools
  run: dotnet tool restore
- name: Compile the document
  run: dotnet printmark README.md docs/guide.md --output guide.pdf --title "Guide"
```

# Library Usage

## Compile a File

Create a `Scope` (a [FileScope](https://github.com/demaconsulting/FileScope) type, which the library reads and
writes every file through), create a `PrintMarkCompiler` with the options you want, and call `Compile` with the Markdown
sources, the scope, and the PDF file to write:

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();

var compiler = new PrintMarkCompiler(new CompileOptions
{
    Title = "User Guide",
    Author = "DEMA Consulting",
    PageSize = PageSize.A4,
    NumberHeadings = true,
});

CompileResult result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], scope, "guide.pdf");

Console.WriteLine($"{result.PageCount} pages, success: {result.Success}");
foreach (Diagnostic diagnostic in result.Diagnostics)
{
    Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code} {diagnostic.Source}:{diagnostic.Line}: {diagnostic.Message}");
}
```

`MarkdownSource.FromFile` reads a file as UTF-8 text and uses its path as the source name. The output file is replaced,
and its missing folders are created. The scope writes the PDF file to a temporary file in that folder and moves it over
the destination only when the compilation and the write succeeded, so a failure leaves an existing file as it was and no
temporary file behind, and a symbolic link or hard link at the destination is replaced and never written through.

## Choose What the Library May Touch

The library never reads or writes a file except through the `Scope` that you pass in, and never uses the working
directory of the process. The scope holds three choices, which govern every file the library touches:

- the **base folder** that relative paths are resolved against (`Scope.Trusted()` takes the working directory once, and
  `Scope.Trusted(folder)` takes a folder that you name);
- the **link mode**: `LinkMode.Follow` (links are followed wherever they lead), `LinkMode.Within` (a link is followed
  only when its target is inside a root), or `LinkMode.Block` (every link is refused);
- the **roots**, the folders that files must be in for `Within` and `Block`.

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

// Read and write only below the "work" folder, and refuse every link
using var scope = Scope.Contained("/work", ["."], LinkMode.Block);

var compiler = new PrintMarkCompiler();
compiler.Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], scope, "build/guide.pdf");
```

A path that the scope refuses throws an `UnauthorizedAccessException` (a `PathAccessException`), and a malformed path an
`ArgumentException` (a `PathException`). You own the scope and dispose it when you are done. The overloads that take
a stream or return bytes touch no file, so they need no scope. See the documentation of FileScope for everything that a
scope offers.

## Compile Text in Memory

A `MarkdownSource` is a name and a text, so Markdown that you build or download needs no file. The `Compile` overload
with an `out` parameter returns the bytes of the PDF file, and a third overload writes to a stream:

```csharp
using DemaConsulting.PrintMark;

var sources = new[]
{
    new MarkdownSource("chapter-1", "# Chapter 1\n\nFirst chapter.\n"),
    new MarkdownSource("chapter-2", "# Chapter 2\n\nSecond chapter.\n"),
};

var compiler = new PrintMarkCompiler();

// The bytes of the PDF file, and the result of the compilation
byte[] pdf = compiler.Compile(sources, out CompileResult result);

// Or write to any writable stream, for example an HTTP response; the stream is not closed
using var stream = File.Create("book.pdf");
compiler.Compile(sources, stream);
```

The sources are compiled as one document in the order of the list, and each source needs a distinct name.

## Compile Options

`CompileOptions` holds the choices of a compilation. Every one is optional and has a default that gives a complete,
readable document:

| Property | Default | Meaning |
| ------------ | ------------------------------ | -------------------------------------------------- |
| `Title` | first heading, else first source name | Title for the metadata and the running header |
| `Author` | none | Author for the metadata |
| `Subject` | none | Subject for the metadata |
| `Keywords` | empty | Keywords for the metadata |
| `Language` | `en-US` | Language tag of the text, for screen readers |
| `PageSize` | `PageSize.Letter` | `PageSize.Letter` or `PageSize.A4` |
| `Justify` | `false` | Justify paragraphs |
| `NumberHeadings` | `false` | Print section numbers before headings |
| `CreationDate` | none | Creation date to record; none keeps the output identical |
| `CompressStreams` | `true` | Compress the streams; `false` gives a larger file |

Without a title, the compiler uses the text of the first level-1 heading, then the name of the first source without its
folder and extension (`docs/guide.md` gives `guide`), then `Untitled`. The options are set when the object is created,
and the keyword list is copied at that moment, so one instance can be shared and a list that you change later has no
effect. Without compression the file is larger, but identical on every runtime.

## The Result and Diagnostics

`Compile` returns a `CompileResult` with the `PageCount`, the `Diagnostics`, and `Success`, which is `false` when a
diagnostic has the severity `Error`. A `Diagnostic` has a `Severity` (`Info`, `Warning`, or `Error`), a stable `Code`
such as `PM0001`, a `Message`, and, where it applies, the `Source` name and the `Line` of the text that caused it. Match
on the `Code` rather than on the message text.

A compilation never fails because of the content of the Markdown. Markdown has no syntax errors, and constructs that
PrintMark cannot render are replaced by readable text and reported as diagnostics.

## Error Handling

Misuse of the API is a programming error and throws before anything is written:

```csharp
try
{
    compiler.Compile([], scope, "guide.pdf");
}
catch (ArgumentException ex)
{
    Console.WriteLine(ex.Message); // At least one source is needed. (Parameter 'sources')
}
```

A null or empty list of sources, a null source, two sources with the same name, a missing output (a null stream, a
stream that cannot be written, a null scope, or a null, empty, or white-space path), and invalid options (an empty
title, a language that is not a language tag, a null keyword, or an unknown page size) throw `ArgumentException` or one
of its subclasses. A source file that does not exist throws `FileNotFoundException`, a path that the scope refuses
throws an `UnauthorizedAccessException`, and a file that cannot be written throws an `IOException` or an
`UnauthorizedAccessException`.

## Thread Safety

A `PrintMarkCompiler` and its options are immutable. One instance is safe to use from several threads at once, and every
compilation works on its own data.

## API Reference

The library package includes a Markdown API reference, generated by [ApiMark](https://github.com/demaconsulting/ApiMark)
from the XML documentation comments. It is in the `api/` folder of the package: start at `api/api.md`.

# Supported Markdown

PrintMark parses CommonMark with strikethrough, autolinks, and pipe tables, and skips a YAML front matter block at the
start of a source. The constructs below are rendered. Everything else falls back to readable text and is reported as
described in the section on diagnostics.

| Markdown | Rendering |
| ------------------------------ | ------------------------------------------------------------ |
| Headings, `#` to `######` or underlined | Bold, 26 down to 11 points; numbered with `NumberHeadings` |
| Paragraphs | Wrapped at spaces and after hyphens; justified with `Justify`; long words are split |
| Emphasis and strong emphasis | Italic and bold faces of the body font |
| Strikethrough | A line through the text |
| Code spans | The fixed-pitch font, slightly smaller than the text |
| Hard and soft line breaks | A hard break starts a new line; a soft break is a space |
| Bulleted and numbered lists | Nested to any depth, with a marker for every item |
| Block quotations | Indented with a bar, and may contain other blocks |
| Fenced and indented code blocks | Verbatim, fixed-pitch, gray background; long lines wrap at the margin |
| Horizontal rules | A line across the text width |
| Links, autolinks, and bare addresses | Blue, underlined, clickable `http`, `https`, and `mailto` links |

Tabs in code blocks are expanded to four-column tab stops, trailing blank lines at the end of a block are dropped, every
other space and blank line is kept as written, and no character is lost when a long line wraps. Words in code are never
moved from one line to the next; a line wider than the page is cut between characters at the margin, not clipped. A
comment in HTML (`<!-- ... -->`) is dropped silently, because it is invisible by definition. Anything else gets a
fallback:

| Markdown | Fallback | Code |
| -------------- | ---------------------------------------- | -------- |
| Tables | Each row is written as one line of text | `PM0001` |
| Images | The alternative text is written | `PM0002` |
| HTML blocks | Only the text content is written | `PM0003` |
| Inline HTML | The tag is dropped, and the text around it is kept | `PM0004` |
| Footnotes | The label is written in square brackets | `PM0005` |
| Other links (files, anchors, schemes) | The link text (or the target) is written without a link | `PM0006` |

# Page Layout

Pages are US Letter (8.5 by 11 inches) by default, or ISO A4 with the A4 page size. Every page has one-inch margins, a
running header with the document title, and a footer that reads "Page N of M". The text is set in Liberation Sans at
11 points, with Liberation Mono for code.

Pagination keeps each heading on the same page as the text after it, and never leaves a single line of a paragraph alone
at the top or the bottom of a page. A document with no content is compiled into one blank page, and a note says so.

# Accessibility

The PDF file records the structure of the document as tags: headings, paragraphs, lists with their markers, block
quotations, code, and links with their link annotations. Page decoration, such as the header, the footer, rules, quote
bars, and code backgrounds, is marked as artifacts that assistive technology skips. The file also records the title and
the language, and shows the title in the title bar of a PDF reader.

Heading levels in the tags never skip a level and always start at level 1, whatever the Markdown does: a document that
starts with `##`, or goes from `#` to `###`, still gets a valid heading structure, while the visual size of each heading
follows the level written in the source.

After writing a file, the compiler runs the PDF/UA checker of DemaConsulting.PdfKit over it and reports each finding as
a warning with the code `PM0011`. The checker is not a full PDF/UA validator, so a clean result means that the checks it
makes pass, and not that the file is certified as conforming to PDF/UA. All fonts are embedded, and the text colors keep
a contrast of at least 4.5:1 against the white paper.

# Reproducible Output

PrintMark never reads the clock, the machine name, the user name, or a random value, so the same sources and options
give the same bytes on the same .NET runtime. The PDF file records a creation date only when you set one:

```csharp
var options = new CompileOptions { CreationDate = DateTimeOffset.FromUnixTimeSeconds(1700000000) };
```

The tool sets the creation date from the `SOURCE_DATE_EPOCH` environment variable, which is the number of whole seconds
since 1970-01-01 UTC, so that a rebuild of a documentation set gives the same files:

```bash
SOURCE_DATE_EPOCH=1700000000 printmark guide.md --output guide.pdf
```

Two .NET runtimes can compress the streams of a file differently, so the output of .NET 10 and .NET 11 is equivalent
(the same text, structure, and pages once decoded) but not necessarily byte-identical. On one runtime, the same input
and options always give the same bytes.

# Diagnostics

Every diagnostic has a severity, a stable code, a message, and, where it applies, the source name and the line. Codes
are never reused or renumbered once released, so scripts can match on them.

| Code | Severity | Meaning |
| -------- | --------- | ------------------------------------------------------------ |
| `PM0001` | Warning | A table was found; each row was written as one line of text |
| `PM0002` | Warning | An image was found; its alternative text was written |
| `PM0003` | Warning | An HTML block was found; only its text content was written |
| `PM0004` | Warning | An inline HTML tag was found; the tag was dropped |
| `PM0005` | Warning | A footnote was found; its label was written in square brackets |
| `PM0006` | Warning | A link target is not an absolute `http`, `https`, or `mailto` address; written as text |
| `PM0007` | Warning | A construct that the parser does not know was found; its text was kept when it has any |
| `PM0008` | Warning | A character is not in the bundled fonts and became a question mark (once per character) |
| `PM0009` | Info | The sources contain no content, so the document is one blank page |
| `PM0010` | Warning | A link could not be written as a clickable area of the PDF file; the text was kept |
| `PM0011` | Warning | The accessibility check of the finished PDF file found a problem |
| `PM0035` | Info | A symbol that the fonts lack (check mark, cross, warning sign) was replaced by a similar one |

The library reports `Info` and `Warning` diagnostics today. The `Error` severity is part of the API, and a diagnostic
with it makes `CompileResult.Success` false. The tool reports its own problems, such as a missing input file, as lines
that start with `Error:` and exits with code 1.

# Fonts and Licenses

PrintMark bundles the Liberation Fonts 2.1.5 (Sans, Serif, and Mono, each in regular, bold, italic, and bold italic) and
embeds the characters it uses as subsets in every PDF file, so the output does not depend on the fonts installed on the
machine that compiles it. The fonts cover Latin, Greek, and Cyrillic text, the common punctuation, and many symbols. The
status symbols that tools write in reports (check marks, crosses, and the warning sign) are not in the fonts; PrintMark
draws a look-alike instead (the square root sign for a check mark, the multiplication sign for a cross, and `!` for the
warning sign), drops the invisible emoji selector, and reports each replaced symbol once with `PM0035`. Any other
character that the fonts do not cover, such as an emoji, is replaced by a question mark and reported with `PM0008`.

The Liberation Fonts are licensed under the SIL Open Font License, Version 1.1. Their license text, the author list,
and a note on their provenance are in the `licenses/thirdparty` folder of both NuGet packages. PrintMark itself is
licensed under the MIT License.

# References

- [REF-1] Continuous Compliance Methodology (<https://github.com/demaconsulting/ContinuousCompliance>)
- [REF-2] CommonMark Specification (<https://spec.commonmark.org>)
- [REF-3] Liberation Fonts (<https://github.com/liberationfonts/liberation-fonts>)
