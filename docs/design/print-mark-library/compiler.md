## Compiler

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The Compiler unit is the public entry point of the library: it takes Markdown sources and options, runs the stages of
the pipeline, and returns the PDF file together with the diagnostics. Its source files are `PrintMarkCompiler.cs` (the
entry point), `CompileOptions.cs` and `CompileResult.cs` (its options and result), and the public supporting types that
it accepts and returns: `MarkdownSource.cs` (the input), `PageSize.cs` (the paper sizes), `Diagnostic.cs`,
`DiagnosticSeverity.cs`, and `DiagnosticCodes.cs` (the report types and the stable codes of all stages).

### Purpose

The unit exists so that callers deal with one small, stable API while the stages behind it (parsing, theming, layout,
rendering) stay internal and free to change. It owns everything a caller touches: it validates the input and the options
where the mistake is made, chooses the title, runs the stages in order, collects the diagnostics of all stages in the
order of the stages, checks the finished file for accessibility problems, and delivers the bytes. It is also the only
place that decides how the options change the built-in theme, so no other stage knows about options.

### Data Model

All public types are immutable and safe to share between threads.

- `PrintMarkCompiler` (sealed class): the constructor (options or none) and three `Compile` overloads that deliver the
  file as bytes, to a stream, or (through a caller-supplied FileScope scope) to a file.
- `CompileOptions` (sealed class with `init` properties): `Title`, `Author`, `Subject`, `Keywords` (a read-only copy of
  the list that is set), `Language` (default `en-US`), `PageSize` (default Letter), `Justify`, `NumberHeadings`,
  `CreationDate` (default none), and `CompressStreams` (default on).
- `CompileResult` (record): `Diagnostics` (a read-only copy of the list given; the list and its entries must not be
  null), `PageCount` (at least 1), and `Success` (no diagnostic of severity error).
- `MarkdownSource` (record): `Name` (not null or empty, unique within one compilation) and `Text` (not null, may be
  empty); `FromFile(scope, path)` reads UTF-8 through the scope that the caller supplies and honors a byte order mark.
- `Diagnostic` (record): `Severity`, `Code`, `Message`, and the optional `Source` and `Line`.
- `DiagnosticSeverity` (enumeration): `Info`, `Warning`, `Error`, ordered by seriousness.
- `PageSize` (enumeration): `Letter` and `A4`.
- `DiagnosticCodes` (internal static class): the stable code constants `PM0001` to `PM0011`.

The compiler keeps a reference to its options, whose keyword list is already a copy; it has no other state, which is
what makes one compiler safe to use from several threads.

Diagnostic codes, by stage: parsing `PM0001` (table), `PM0002` (image), `PM0003` (HTML block), `PM0004` (inline HTML),
`PM0005` (footnote), `PM0006` (link target that is not an absolute web or mail address), `PM0007` (unknown construct or
nesting beyond the limit); layout `PM0008` (character that no bundled font can show); the compiler and renderer `PM0009`
(no content, a note), `PM0010` (a link address that could not be written, a warning), and `PM0011` (finding of the
accessibility check, a warning). Codes are never reused or renumbered.

### Key Methods

#### PrintMarkCompiler.Compile(sources, out result)

The core overload; the stream and file overloads call it and then write the bytes. Steps:

1. Validate the sources: the list is not null and not empty, no entry is null, and no two entries have the same name.
2. Parse with `MarkdownParser.Parse`; start the diagnostics with those of the parser; when the document has no blocks
   add the note `PM0009`.
3. Choose the title: the title option (trimmed); otherwise the plain text of the first top-level level-1 heading with
   white space folded; otherwise the name of the first source without folder and extension; otherwise `Untitled`.
4. Create the theme: the built-in theme for the paper size, with the body alignment set to justified when asked and the
   heading numbering switched on when asked (both by deriving a copy with `with`).
5. Lay out with `Paginator.Paginate` and the shared `FontLibrary.Default`; add the layout diagnostics.
6. Render with `PdfRenderer.Render` and the settings (title, author, subject, keywords, language, creation date,
   compression); add the renderer diagnostics.
7. Check the bytes with `CheckAccessibility` and add each finding as a warning `PM0011`.
8. Return the bytes and the `CompileResult` with the page count of the layout.

Preconditions are those of step 1. Postconditions: a valid PDF file is always produced for valid arguments, whatever the
Markdown says; the result lists the diagnostics in the order of the stages. The bytes depend only on the sources and the
options (no clock, machine, user, or random value is read), so one runtime gives identical bytes for identical input;
two runtimes can compress the streams differently and give equivalent but not byte-identical files.

#### PrintMarkCompiler.Compile(sources, stream) and Compile(sources, scope, path)

The stream overload requires a non-null, writable stream (`ArgumentNullException` and `ArgumentException` naming
`output`), compiles into memory first, and then writes all bytes in one call, so a failed compilation never leaves
partial output; the stream is not closed, and an exception of the stream itself reaches the caller unchanged.

The file overload requires a scope that is not null and a path that is not null, empty, or white space
(`ArgumentNullException` naming `scope` or `outputPath`, `ArgumentException` naming `outputPath`), compiles first, and
then hands the bytes to the scope with `Scope.WriteFile`. The library has no writer of its own: FileScope

1. resolves a relative path against the base folder of the scope (never the working directory) and applies the link
   mode and the roots of the caller (a path that the scope refuses is an `UnauthorizedAccessException`, a malformed
   path an `ArgumentException`);
2. creates the missing folders, and writes all bytes to a temporary file in the folder of the destination;
3. replaces the destination with that file in one operation, replacing a symbolic link or hard link at the path as a
   name instead of writing through it;
4. if any step fails, removes the temporary file and lets the exception propagate. The destination is touched only by
   step 3, so an existing file stays as it was after a failed compilation or a failed write (for example when the
   destination is an existing folder).

A file that was replaced is complete: a reader never sees a partial document.

#### MarkdownSource.FromFile(scope, path)

Requires a scope that is not null (`ArgumentNullException` naming `scope`) and a path that is not null or empty
(`ArgumentNullException` or `ArgumentException` naming `path`), and returns a source named after the path as supplied,
with the content of `Scope.ReadAllText` (UTF-8, a byte order mark honored). The scope decides everything about the file:
a relative path is resolved against its base folder, and its link mode and roots decide whether the file may be read at
all. A missing file is a `FileNotFoundException`, a refused path an `UnauthorizedAccessException`
(`PathAccessException`), and a malformed path an `ArgumentException` (`PathException`).

#### PrintMarkCompiler constructor

Validates the options and keeps a reference to them (the keyword list was copied when it was set, so a caller that
changes its own list later cannot change the compiler). The invalid conditions are exactly these: a title that is not
null but empty or white space; a language that is not a plausible tag (a language of two or three ASCII letters
followed by parts of one to eight ASCII letters or digits separated by hyphens, surrounding white space ignored); a
paper size that is not a defined value; a keyword that is null. A problem raises an `ArgumentException` (or
`ArgumentOutOfRangeException` for the paper size) that names the options parameter. The defaults are no title, author,
subject, or creation date, no keywords, language `en-US`, Letter, no justification, no heading numbers, and compressed
streams.

#### Source validation

`Compile` rejects, before it does anything else: a null list (`ArgumentNullException`), an empty list, a list with a
null entry, and a list in which two entries have the same `Name` (`ArgumentException`). Names are compared exactly, so
`A.md` and `a.md` are different sources. `MarkdownSource` itself rejects a null name (`ArgumentNullException`), an
empty name (`ArgumentException`), and a null text (`ArgumentNullException`); an empty text is valid.

#### PrintMarkCompiler.CheckAccessibility(pdf)

Internal. Opens the bytes with PdfKit, runs the accessibility checker, and returns one warning `PM0011` per issue, with
the message of the issue after the words "Accessibility check:". The checker looks for common problems and is not a
conformance validator, so the library says "no findings of the checker" and never "PDF/UA conformant".

### Error Handling

Misuse of the API raises argument exceptions as described above. Markdown never fails: unsupported constructs,
characters without a glyph, and links that cannot be written are diagnostics. Problems with a file or a stream (a
no permission, a path that the scope refuses, a failing stream) are the .NET exceptions of the operation and are not
converted. Nothing
is caught silently. The library itself does not produce diagnostics of severity error today; the severity exists so that
callers (the command-line tool) can report their own errors in the same form.

### Dependencies

- **MarkdownParser**: the document and the diagnostics of the sources.
- **BuiltInTheme** and **Theme** (Theming): the theme that the options adjust.
- **Paginator**, **FontLibrary** (Layout): the page layout and the shared fonts.
- **PdfRenderer** (Rendering): the PDF bytes and the diagnostics of rendering.
- **DocumentModel**: the document and `InlineText` (for the title).
- **PdfKit** (Shared Package): opening the finished file and the accessibility checker.
- **FileScope** (Shared Package): reads the Markdown files and writes the PDF file through the scope of the caller; see
  *FileScope Integration Design* (`docs/design/shared/file-scope.md`).

### Callers

Library users call the public methods; the command-line tool reads its files through its own scope, calls `Compile`
with the sources, and prints the diagnostics.
