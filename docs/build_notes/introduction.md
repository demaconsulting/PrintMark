# Introduction

This document contains the build notes for the PrintMark project.

## Purpose

This report serves as a comprehensive record of changes and bug fixes for this
release of PrintMark. It provides transparency about what has changed since the
previous version and helps users understand the improvements and fixes included
in this build.

## Scope

This build notes report covers:

- Version information and commit details
- Changes and new features implemented
- Bugs fixed in this release

## Changes in 0.3.0

- The diagnostic codes are now a public, stable part of the library (issue #121). `DiagnosticCodes` was an internal
  class, so a program had to write the text of a code. It is now a public static class with one constant for each code
  (`DiagnosticCodes.UnsupportedLinkTarget` is `"PM0006"`), under a promise that a code is never renumbered, never
  reused for another kind of problem, and never removed: a retired code (`PM0008`) stays defined and is marked
  `[Obsolete]`, and a new code is added at the end. The message of a diagnostic is not part of the promise.
- New public types describe the codes: `DiagnosticInfo` (the code, the name of its constant, its default severity,
  whether strict mode makes its warnings errors, a one-line summary, and whether it is retired) and `DiagnosticCatalog`
  (`All`, `Find(code)`, and `Contains(code)`), an immutable list of all 57 codes in ordinal order. The catalog only
  describes: it changes no behavior, and no diagnostic, severity, or exit code changes.
- The help card `errors/codes` says that codes are never renumbered or reused, and its row for `PM0017` now says
  "Warning, Error in strict", as the compiler does (a theme key of a later release is a warning, and an error in a
  strict project). Tests keep the card, the constants, and the catalog in agreement.
- No PDF changes: every document that was built with 0.2.0 is byte for byte the same.
- Severity overrides (issue #120): a host, a project file, or the command line can set the severity of single diagnostic
  codes. `CompileOptions.SeverityOverrides` and `ProjectOverrides.SeverityOverrides` are dictionaries from code to
  `DiagnosticSeverity`, a project file has a `severity` map (`severity: {PM0035: warning}`), and the tool has
  `--severity CODE=level` (repeatable; `info`, `warning`, or `error`, in any letter case). An override beats strict mode
  in both directions for the code it names (`--strict --severity PM0035=warning` keeps a missing glyph a warning, and
  `--severity PM0027=error` fails on a broken word) and every other code follows strict mode as before. The `severity`
  key of a project file is content, so it can only raise a code: it never lowers one below the level the code has, with
  or without `--strict` (and the project's own `strict: true`), so a project cannot turn a broken link (`PM0006`) from a
  warning into information, or from an error back into information. The refused entry is reported once as the new note
  `PM0057` (information, never escalated), which names the code and the level that stays; only the host can lower the
  code, with `--severity`, `ProjectOverrides`, or `CompileOptions`, which may set any code to any level (`--strict
  --severity PM0006=info` works, and so does `--severity PM0006=info`). For one code the last layer that names it wins,
  the project file only upwards: what the stage reports, the project file,
  `ProjectOverrides` (the command line), then `CompileOptions`. An error of loading a project is never lowered by any of
  them, because the project is not compiled; a load warning that is raised to an error makes the project have errors.
  There is no level that hides a diagnostic. The library and the command line refuse a code that is not in
  `DiagnosticCatalog`, and a project file only warns about one (`PM0012`). Without an override nothing changes: no
  diagnostic, severity, exit code, or PDF is different. The new help card `errors/severity` describes it.
- Determinism is documented and the fields that vary can be fixed (issue #122). `CompileOptions.ModificationDate`
  (default: the creation date, as before) and `CompileOptions.DocumentId` (exactly 32 hexadecimal digits; it sets the
  first part of the file identifier, and the second part stays derived from the content) join `CreationDate`, and the
  tool has `--creation-date`, `--modification-date`, and `--document-id` (a date is `2026-03-01T12:00:00Z`, with an
  offset, or `2026-03-01`; `--creation-date` beats `SOURCE_DATE_EPOCH`). A project file has no key for them. The
  guarantee is now stated exactly, in the new help card `project/determinism` and in the user guide: the same bytes on
  any machine and operating system for one PrintMark version (with the package versions it was built with) on one .NET
  runtime, and across .NET runtimes when the streams are not compressed (`CompressStreams = false`); not across
  PrintMark versions (the producer text carries the version), and not with `UseSystemFonts`. The tests pin the SHA-256
  digest of an uncompressed file. Without the new options nothing changes: every document that was built with the
  previous version is byte for byte the same.
- Migration polish from the 0.2.0 check (issue #115); none of it changes a PDF:
  - The user guide, the README, and the tool help card `project` now say that a shared project outside the
    working folder and the folders of the named files is refused with `--file-access within` and no `--allow-root`, and
    give the fix (`--allow-root docs`, or run from the repository root).
  - A `--log` that turns out to be a file that the run read is found only at the end of the run. The error now says that
    the PDF file was written and only the log was refused (`The PDF file '...' was written, but the log file '...' was
    not written because it is a file that the run read`); the exit code is still 1. The refused log is not kept in a
    temporary file, because the file access library does not say where its temporary file is; the entries are on the
    console.
  - New code `PM0054` (a warning that strict mode does not escalate), reported by the tool when the literal `--output`
    has field syntax such as `{docnumber}.pdf`. The file is still written as given; the message suggests the `output`
    of the project and `--output-dir`. `--severity PM0054=...` applies to it. It is the first code that the tool and
    not the library reports, and it is added at the end of `DiagnosticCatalog` (so the catalog then had 51 codes).
  - An `--output-dir` that is an existing file is now an error that says so (`must be a folder, but it is a file`),
    before anything is read or written.
  - A collection can add typed `files` of its own next to `project` in an `x-printmark` frame (for example a listing
    with `as: code`). They are added after the input files to the part of the shared project that lists
    `${input-files}`; their paths are relative to the defaults file. Any other key beside `project` is still an error.
- Text inputs that are not valid UTF-8 are reported (issue #126). Every input that PrintMark reads as text (a Markdown
  file and its front matter, a metadata file, a project file, a theme file, a code or text file that a project lists,
  and the file of a fenced `include=`) goes through one decoder. A file that is not valid UTF-8, has a NUL byte or
  another control character below U+0020 (tab, line feed, carriage return, and form feed are text), or mixes encodings
  (for example UTF-8 text followed by the UTF-16LE text that Windows PowerShell 5.1 appends with `>>`) is the new
  warning `PM0055`, an error with `--strict`, that names the file, the line, and the byte offset of the first offending
  byte, with a hint such as "the text looks like UTF-16LE (alternating NUL bytes)". A fenced `include=` is reported at
  the file and the line of the fence and names the included file. A file that starts with a UTF-16 or UTF-32 byte order
  mark and is clean text in that encoding is read correctly and reported as the new note `PM0056` (never an error); the
  mark decides the encoding, so a file that starts with a UTF-32LE mark and ends in the middle of a unit is `PM0055` for
  UTF-32LE (the incomplete unit, with its byte offset), not text in UTF-16LE. The PDF file is still made as before
  (U+FFFD for an invalid byte; a NUL or control character is kept as read), so a build that is not strict only sees a
  new warning. `--severity PM0055=...` and `PM0056=...` apply as to any code. Text that is valid UTF-8 but was decoded
  with the wrong code page earlier (`âœ“` for a check mark) cannot be told from correct text and is not reported. The
  two codes are added at the end of `DiagnosticCatalog`, which then had 53 codes. The library project and the tool
  project refuse a direct text read or decode at build time (`src/BannedSymbols.Text.txt`), so that no input can skip
  the check.
- Files held in memory can be attached as PDF/A-3 associated files (issue #117). `CompileOptions.Attachments` is a list
  of the new public `AttachmentSource` (a name, the bytes, and optionally a media type, a description, and an
  `AttachmentRelationship`, which is `Supplement` by default). `new AttachmentSource(name, bytes)` copies the bytes,
  `AttachmentSource.FromStream` reads a stream, and `AttachmentSource.FromFile(scope, path, name)` reads a file through
  your scope and keeps its identity, so an output cannot overwrite it. The files are embedded after the Markdown sources
  and the files of the project, in list order, each with the document date (no clock; `PM0033` when there is none), so
  the same input gives the same bytes. The first file with a name keeps it. An entry with a name that is not a relative
  path of names, a media type that is not `type/subtype`, or a name that is already used is left out and reported as
  the new code `PM0058`, an error by default (a host can set it with `SeverityOverrides`); the PDF file and the other
  attachments are still written. `AttachSources = false` does not switch the list off, and the list applies to the
  compilation of a project too. The code is added at the end of `DiagnosticCatalog`, which then has 55 codes. No
  existing PDF changes: without the option nothing is embedded that was not embedded before.
- A program can supply fonts for scripts that the bundled fonts lack (issue #120, the font half; the severity half is
  above). `CompileOptions.FallbackFonts` is a list of the new public `FontSource` (a name and the bytes of a font file;
  `new FontSource(name, bytes)` copies the bytes, `FontSource.FromStream` reads a stream, and
  `FontSource.FromFile(scope, path)` reads a file through your scope and keeps its identity, so an output cannot
  overwrite it). A character that no bundled font has is drawn with the first font of the chain that has it: the
  bundled fonts, the `typography.fallback-fonts` of the theme (which already existed and is read through the content
  scope), the fonts of `FallbackFonts`, the installed fonts (only with `UseSystemFonts`), and then a question mark with
  `PM0035`. The fonts are loaded once by the compiler, apply to compilations of sources and of a project, are never read
  through the content scope, and are not families that a theme or an SVG can select by name. They are embedded as
  subsets with the text mapping, keep the file PDF/UA and PDF/A-3 valid, and give the same bytes on every machine. A
  font that cannot be used is reported as `PM0018` with the name of the `FontSource`; the message of `PM0035` names the
  fonts of the compilation only when the host gave some. No new code is added. No existing PDF changes: a document that
  the bundled fonts cover is byte for byte the same with and without the option. Not included: the text of a picture
  that the diagram tool draws as pixels does not use these fonts (issue #82, which waits for CanvasNet issue #331 and
  also changes the default of installed fonts, is not part of this release).
- PrintMark 0.3.0 uses FileScope 0.4.1 (issue #71 of FileScope). On Windows a Markdown file or a project on another
  drive than the working folder of the tool, or than the base folder of your `Scope`, is now read with everything that
  it names next to itself: includes, pictures, and the data of charts. With FileScope 0.4.0 every one of those files was
  refused with a warning (`PM0053` or `PM0024`, `Path 'X:/docs/inc.txt' is not supported here`). The file access policy
  still decides, by the identity of the opened file: with `--file-access within`, name the folder on the other drive
  with `--allow-root`. A resource that a scope opens on another drive has an *anchored* location that names the drive
  (`X:/docs/build.log`); `ContentLocation.Parse` refuses that text as rooted, and PrintMark never parses the location of
  a resource back into a relative one. `MarkdownSource.FromResource` names the source after the anchored location, so a
  source read from another drive is named `X:/docs/a.md` (forward slashes, not the path as written). Nothing changes on
  Linux and macOS, where no location is anchored. No code, severity, or exit code changes.
- PrintMark 0.3.0 uses DemaConsulting.PdfKit 0.2.0 (Core and Signing). No existing PDF changes: the pinned digest of
  the determinism test is the same.
- Custom document properties (issue #125): named facts, such as a document number, a revision, or a digest, can be
  written to the PDF file for a program to read back by name. The metadata key `custom-properties` (front matter, a
  metadata file, the project `metadata`, or `--meta custom-properties.values.NAME=text`) has the facts under `values`
  and the optional keys `namespace` (an absolute URI; the default is
  `https://github.com/demaconsulting/PrintMark/ns/properties/1.0/`), `prefix` (default `printmark`), and `info` (`true`
  or `false`; default `false`). A value of the content is a field template, so `{docnumber}` and `{theme.name}` expand,
  and a field without a value, a page field, or bad syntax leaves the fact out. The library has
  `CompileOptions.CustomProperties` (literal facts that are never expanded), `CustomPropertyNamespace`,
  `CustomPropertyPrefix`, and `CustomPropertiesInInfo`, and the public constants `DefaultCustomPropertyNamespace` and
  `DefaultCustomPropertyPrefix`. The host wins over the content fact by fact, and a name of the host that is not valid
  still keeps the content from supplying it. The facts are always written to the XMP metadata (each one declared in the
  PDF/A extension schema, so PDF/A-3 stays valid at every level) and, only when asked, copied to the Info dictionary; a
  name must be an XML name without a colon of at most 127 UTF-8 bytes, a value has at most 4,096 characters, and at most
  256 facts are written, in alphabetical order of the name, so the same facts give the same bytes. They are written with
  the rest of the metadata and so before any signature field, and a file that is signed afterwards keeps them intact.
  Two new codes are added at the end of `DiagnosticCatalog`, which then has 57 codes: `PM0059`, an error for a fact or a
  setting of the block that is not valid (the fact is left out and the PDF file is still written; it names the file and
  line of the key), and `PM0060`, a warning that is an error in a strict project, for a copy that cannot go to the Info
  dictionary (a standard key of that dictionary, or PDF/A-4, which allows only `/ModDate` there), while the fact stays
  in XMP. The library still writes PDF/A-3 only, so the PDF/A-4 rule is in place for a later release. The tool has no
  option of its own: `--meta` sets the facts. A document without facts is byte for byte the same as before. The help
  card `metadata/properties` describes it, and the sample `formal-report` carries two facts so that the veraPDF step of
  the build validates them.

## Behavior Changes in 0.2.0

PrintMark now reads every YAML input with SharpYaml instead of YamlDotNet: project files (`printmark.yaml`), themes,
defaults files, Markdown front matter, imported Pandoc `definition.yaml` and defaults files, and metadata files. The
YAML is strict YAML 1.2 with the Core schema and nothing is relaxed: there are no YAML 1.1 booleans (`yes`, `no`, `on`,
`off`), no YAML 1.1 octal numbers (`0777`), and no merge keys, and the text of every scalar is kept as written. The
pages of every document, and everything that is drawn, are unchanged. None of the documents that the project builds
itself or that the DEMA Consulting repositories build is changed: all of their PDFs are byte for byte the same as with
0.1.11, and every YAML file and every front matter block of those repositories (6,623 inputs) is read into the same
tree, with the same lines and columns, as before. Diagnostics never reach the file; only the file, the line, and the
text of a message can change.

- Anchors and aliases are now accepted (YAML 1.2, chapter 7.1). With 0.1.11 an anchor, and an alias, was a `PM0012`
  error. Now `files: &list [a.md]` and a later `*list` give the same value. Every node that an alias repeats counts
  against the limit of 50,000 nodes of a file, so an alias bomb is stopped at the limit (`PM0012`), and an alias of an
  anchor that is not defined earlier, or of a node that contains the alias, is a `PM0012` error at the alias. A key that
  an alias repeats counts as a duplicate key. A value that is an alias reports the line and column of its anchor,
  because that is where the node is written.
- The text of the `PM0012` message for a file that is not valid YAML, and for nesting beyond 32 levels, is now the
  reason of SharpYaml (`The YAML is not valid: While parsing a flow sequence, did not find expected ',' or ']'.`,
  `The YAML is not valid: The maximum nesting depth of 32 has been exceeded.`), and the line is the line where its
  parser notices the problem. The same texts are errors as before; they are worded and placed by the other parser. A
  scalar that is nested one level beyond the limit is still reported by PrintMark
  (`The nesting is deeper than the limit of 32 levels.`). Do not match on the text of a message.
- Still refused with `PM0012`, as with 0.1.11: tags (`!!str`), the merge key `<<` (YAML 1.2 does not define it, and it
  is refused instead of being read as a key so that nobody expects a merge), null values and null keys, keys that are
  not text, duplicate keys, and a second document that has content. These are rules of PrintMark and not of the YAML
  library, which reads the first document only and accepts a repeated key, so PrintMark checks them itself.
- A setting that needs a boolean now takes every plain boolean of the YAML 1.2 Core schema: `true`, `True`, `TRUE`,
  `false`, `False`, and `FALSE` (0.1.11 took only `true` and `false`), and a setting that needs a whole number takes a
  Core decimal integer with an optional sign, so `+3` is read as 3. A YAML 1.1 boolean such as `yes`, `on`, or `y` was
  an error for a setting with 0.1.11 and still is; `yes` or `0777` as metadata text stays the text that is written,
  and is never a boolean or a number. The octal and hexadecimal forms of the Core schema (`0o14`, `0x1F`) are not
  numbers for a setting, and a quoted `"true"` or `"3"` is text and is refused, as before.

Documents can now be composed from typed files (#93). The pages of every document that lists only Markdown files (every
`.md`, `.markdown`, and `.txt` file, and every file with an extension that has no other meaning) are unchanged, and so
is every Pandoc project and every file named on the command line. Measured on the DEMA Consulting repositories before
the release: none of the 7,963 `files` entries of their 420 native projects lists a file whose extension changes
meaning, so no PDF of those repositories changes because of the types of files. The private corpus that the plan names
is not on the machine that built this release, so it was not measured; its documents are checked with `as: markdown`
below.

- Extensions that change meaning in the `files` of a native project: the code extensions `.cs .c .cpp .h .hpp .py .ps1
  .sh .vhd .vhdl .js .ts .sql`, the data files `.json .yaml .xml` (shown as code), the preformatted text extensions
  `.log .out`, and the extensions of the pictures that PrintMark draws (`.png .jpg .jpeg .gif .bmp .tif .tiff .jp2 .svg
  .pdf .pptx .vsdx .vsdm .scad .mmd .puml .vl.json .mml`). With 0.1.11 every listed file was Markdown, whatever its
  extension, and a code file was printed as Markdown text. Now a code or text file is a listing (highlighted for code)
  and a picture is a figure. A document that listed such a file and expected Markdown writes `{path: notes.cs, as:
  markdown}`. A listing makes no heading, so the contents, the numbering, and the bookmarks do not change.
- Unchanged: `.md`, `.markdown`, `.txt` (a Pandoc project uses `title.txt` and `intro.txt` as Markdown), every unknown
  extension, the input files of an imported Pandoc `definition.yaml` or defaults file (always Markdown), the files
  that you give on the command line, and the files of `PrintMarkProject.LoadFiles`.
- An entry of `files` can be a map (`path`, `as`, `language`, `lines`, `caption`, `label`, `line-numbers`, `start`,
  `highlight`, `width`, `alt`, `dpi`). A problem in an entry is `PM0012`, at the file and line of the entry (a missing
  or refused code, text, or picture file is an error, a bad range or an option that is not used is a warning), and an
  unknown key is `PM0013`. A missing Markdown file is still reported against the file itself, as before.
- A fenced code block with `include="path"` shows a file as a listing, from the folder of the Markdown file and through
  the same file scope (`--file-access`, `--allow-root`), with the options of a fence and `lines="10-40,55"`; it is never
  parsed as Markdown and never recursive. Its problems are the new code `PM0053` (a warning, an error in a strict
  project). Before 0.2.0 an `include` attribute on a fence was ignored and the body of the fence was the listing; a
  document that has one now shows the file, and a body that it still has is ignored and reported.
- C, C++, and VHDL are highlighted. A fence whose language is `c`, `h`, `cpp`, `c++`, `cc`, `cxx`, `hpp`, `hh`, `hxx`,
  `cplusplus`, `vhdl`, or `vhd` was shown as plain text and is now colored, so a document that has one changes in color
  only. Of the documents of the DEMA Consulting repositories, two (the C++ and the VHDL chapters of the ApiMark user
  guide, 18 fences) change for this reason; no other does.

The caller can now choose the folder of the PDF file while the project names the file (#108): the new option
`--output-dir <folder>` (`ProjectOverrides.OutputDirectory` in the library). `--output-dir` changes nothing for a build
that does not use it: relative to the previous change in this release (#93), every command line and every PDF file are
the same.

- The `output` template of the project is expanded as before, from the metadata (front matter, metadata files, the
  `metadata` of the project, and `--meta`), and the expanded path is joined to the folder instead of to the folder of
  the project file. A field without a value is still a `PM0012` error with nothing written, `{field|default}` still
  works, and the template must still be relative and free of `..`, so it cannot leave the folder. It works with a Pandoc
  `definition.yaml` that imports a shared native project in another folder with
  `x-printmark: {project: ../theme/shared.yaml, base: defaults-file}`, which is the case that `--output` could not name
  from fields.
- `--output-dir` needs a project that sets `output`. A project that has no `output` (a defaults file whose shared
  project sets none) is a `PM0012` error with the folder and the missing `output` named, exit code 1 and nothing
  written, because no file name is invented. Markdown files on the command line have no project, so they cannot be
  combined with `--output-dir`: it is a usage error that points to `--output <file.pdf>` and to a project file, and
  nothing is read or written. In the library, `OutputDirectory` with a project that has no `output` (or with
  `PrintMarkProject.LoadFiles`) is the same `PM0012` error with no `ResolvedOutputPath`.
- The folder is a path that you chose, like `--output`: `--file-access` and `--allow-root` do not confine it, it may lie
  outside the repository, and it is created (with the folders above it) when it does not exist. The file is never
  written over a file that the run read (see the last item of this list).
- `--output` together with `--output-dir` is an error (`--output and --output-dir cannot be used together`, exit code 1,
  nothing written), and so is an empty folder. In the library, `ProjectOverrides` with both `Output` and
  `OutputDirectory`, or with an empty `OutputDirectory`, makes `Load` and `LoadFiles` throw `ArgumentException`.
- A run never replaces or truncates a file that it read. The tool keeps the identity of every file that the run reads
  (the Markdown files, the project and the project that a Pandoc defaults file imports, the theme files and the files
  they extend, the metadata files, the attachments, the includes, the pictures, the data of the diagrams, and the
  fonts), and the PDF file, the `--log` file, and the `--results` file are each written to a temporary file next to
  their path and replace it at the end of the run only when it is not one of those files, also through a link or a hard
  link; otherwise the file is left as it was, the tool reports an `Error:` and exits with code 1. A path that the
  command line names is refused before anything is read or created. The earlier checks, which compared an output with
  the inputs, the project and the theme files only, are replaced by this one, so an output or a log named like an
  include, a picture, a data file, or a font is refused too. The log is written to a temporary file while the run goes
  on and appears at its path when the run ends: `tail -f` on the log no longer follows a run (the console is unchanged),
  a run that is killed leaves the previous log and a file named `.fs-` followed by twelve hexadecimal digits and `.tmp`
  beside the log path, and a project or theme run that ends before the project is loaded does not replace an existing
  file with its log. In the library, `ProjectOverrides.ReadLog` and `CompileOptions.ReadLog` take a `FileReadLog`, and
  the overloads that write a file throw `ArgumentException` for a path that the log holds. The limits are the fonts
  installed on the machine, a resolver of your own that reports no real path, a path that another process replaces
  between the check and the replacement, and a file system that reports no file identity.

A compilation and a load can now be cancelled, and a compilation can report its progress (#105). Both are for a host
that runs the library in its own process (an editor, a service, a preview); the pages of every document, the bytes of
every file, and the diagnostics are unchanged, and the command-line tool is unchanged (it passes no token and no
callback, and has no Ctrl+C handling of its own).

- Every existing signature is kept exactly as it was in 0.1.x (the same names, parameter types, names, defaults, and
  return types), so an assembly that was built against 0.1.x keeps working with 0.2.0 without a rebuild, and every call
  that compiles today compiles unchanged and still binds to the same overload. New overloads add the token and the
  progress callback: the three `PrintMarkProject.Load` and `LoadFiles` overloads have a twin that ends with
  `ProjectOverrides? overrides, CancellationToken cancellationToken` (both required, so that no call without a token can
  bind to it), and the six `PrintMarkCompiler.Compile` overloads have a twin that ends with
  `IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default` (the progress is required, and
  may be `null`). To cancel without progress, pass `null` for the progress: `Compile(sources, stream, null, token)`,
  `Load(scope, path, null, token)`. The new types are `CompilePhase` and `CompileProgress`. The overloads without a
  token do the same work as the new ones with no progress and no cancellation. There is no `PublicAPI` baseline and no
  `CHANGELOG` in the repository; these notes are the record.
- A token that is cancelled before the call or while it runs ends the call with an `OperationCanceledException`. It is
  never a diagnostic. It is checked before any file is read and at every boundary of a part, a page, a block, a file,
  and a picture, and it is passed to CanvasNet, so a long diagram stops inside the drawing.
- A cancelled compilation writes nothing: no byte to a stream, no file and no temporary file at a path, and a file that
  exists at the path is exactly as it was. The last check comes with the `Writing` report, just before the stream or
  the file is written; a write that has started is not interrupted, so a file that is written is complete.
- The progress callback is called synchronously on the compiling thread, at the boundary that the report describes, with
  the phase (`Parsing`, `Layout`, `Pagination`, `Rendering`, `Checking`, `Writing`), the part, and the page. `Layout`
  and `Pagination` repeat when the layout runs again (for a contents page or a reference to a later page); `Writing` is
  reported only by the overloads that write. A callback that cancels the token takes effect at that boundary when the
  callback is a synchronous `IProgress<T>` implementation; a `Progress<T>` posts its handler to the context that it
  captured, so the cancellation is cooperative, seen at a later boundary, and one that arrives after the `Writing`
  report may be too late to stop the write. A callback that throws ends the compilation with its exception and writes
  nothing. See *Cancel a Compilation and Show Progress* in the user guide.

PrintMark 0.2.0 uses FileScope 0.4.0, which changes some rules of a contained file scope (`--file-access within` or
`block`, or `--allow-root`, and a library `Scope` made with `Scope.Create` or `Scope.Contained`). The default
`--file-access follow` is unchanged: every path, link, and output behaves as in 0.1.x, except the file name rule in the
last item of this list.

- A root may be a single file (the library `Scope`; in the tool, see `--allow-root` below). A nested root (a root
  inside another root) is placed by the identity of the folder it names, in either order. A nested root that is reached
  through a link that the link mode does not allow (`--allow-root docs --allow-root docs/shared` where `docs/shared` is
  a link) is refused when the scope is created: name the real path of the folder.
- A write at a link, in a contained scope. `block` refuses a link at the name of the file to write, and `within` writes
  through a symbolic link to the file it names when that file is under a folder root (the link stays, and the temporary
  file is made in the folder of that file, so the account needs to write there); a target that is outside the roots is
  refused. Before, a contained scope replaced the link as a name. A file with more than one hard link is refused for a
  write as it already was for a read, and there is no switch for it in the tool (the library has
  `ScopeOptions.AllowHardLinks`). The file of a file root is never replaced. In the tool this applies only to the
  `output` that a project names; `--output`, `--output-dir`, `--log`, and `--results` are written through the trusted
  host scope and are unchanged.
- A contained scope on a network share, or on a file system that FileScope does not know to be local, is refused with
  the message of FileScope; there is no switch in the tool (use local files, or `--file-access follow`). A library
  caller can accept the reduced guarantees with `ScopeOptions.AcceptReducedGuarantees`.
- A file name component of more than 255 characters (UTF-16 units on Windows, UTF-8 bytes on Linux and macOS), or a name
  that is not valid (empty, `.` or `..`, a NUL, a separator, or on Windows one of `: * ? " < > |`, or a name that ends
  in a dot or a space), is refused in every scope, also with `follow`, with one message that names the reason. Before,
  the operating system reported it (a very long `title` in the name template of `output` ended in an operating-system
  error that differed by platform).

The tool now reads `--file-access` and `--allow-root` with the command-line helper of FileScope (#110), and
`--allow-root` accepts a single file (#75). The help text and every message of the two options are FileScope's, the
same as in the other tools of the program; the error envelope (`Error: ...`, exit code 1) is unchanged. The default
`--file-access follow` and every run without these options behave as in 0.1.x.

- `--allow-root <folder or file>`: a file root allows exactly that file, read-only (its folder, its siblings, and a
  file that replaced it are refused; a wildcard pattern needs a folder root; a picture that the file names needs its own
  folder as a root; an `output` that names it is refused). Before, only a folder was accepted
  (`Path 'README.md' does not exist; pass an existing folder as a root.`). Example for a document set that includes
  the README of the repository: `--allow-root docs --allow-root README.md`.
- The default roots of `within` and `block` without `--allow-root` are now the working folder plus the folder of the
  project file or Pandoc defaults file and of each Markdown input that the command line names (before: the working
  folder only). A build that relied on a file outside the working folder being refused, because its project lived in
  another folder, now reads beside the project; name the roots with `--allow-root` (an explicit root replaces the
  defaults) to keep it closed. The folders of the `--theme` files, the outputs, the log, and the results file are
  not roots. An input in a folder that does not exist is refused up front, with a message that names the input.
- Messages: the values `any`, `roots`, `no-symlinks`, and both spellings of the combination, `roots,no-symlinks` and
  `no-symlinks,roots`, of earlier tools are refused with the value to write instead (`follow`, `within`, or `block`;
  `block` for both comma forms), a missing value is
  `Option value '--file-access' is not valid; it needs a mode: follow, within, or block.` (and
  `... '--allow-root' is not valid; it needs a folder or file.`), and a root that does not exist is
  `Path '...' does not exist; pass an existing regular file or folder as a root.`. The next argument is always the value
  of the option: `--file-access --silent` now reports `--silent` as an invalid mode (before, the tool said the mode was
  missing), and `--allow-root --silent` reports the root `--silent` as missing. `--log --file-access` is still a missing
  `--log` value.
- The usage text prints the two lines of FileScope, so the option column is wider (30 characters) and the lines of
  the table moved accordingly.

The license conclusions of the SBOM no longer name package versions. Each conclusion of the packed SBOMs covers every
resolved version of its package and applies only while the package still declares the license that was reviewed
(`Declared`); a package that declares another license is reported (`SBM3049`) and needs a new review. The concluded
licenses in the SBOMs are unchanged, and a dependency update no longer leaves a component without a conclusion.

## Behavior Changes in 0.1.11

Two fixes change the text and the place of a report for existing input (#103, #104). The pages of every document, and
everything that is drawn, are unchanged. None of the themes and documents that the project builds itself (the default
and bundled themes, `samples/`, and the documentation collections) is changed by them: all of their PDFs are byte for
byte the same as with 0.1.10. Diagnostics never reach the file; only the file, the line, and the text of a message
change.

- `PM0015` for a key that is set in no file now names the metadata of the document itself (issue #103). With 0.1.10 the
  location was the `metadata` key of the project file, and the message said to give the value "in the metadata (the
  location of this message)": advice that is harmful for a value that belongs to one document, because a value set in a
  project that other documents share is the value of every document and hides the failure for all of them. And when the
  project had no `metadata` key the report was at the front matter instead, so the place depended on an unrelated detail
  of the project file. Now the report is at the front matter of the first input (the line of its first
  key; a later input is not used), else at `--meta` (with no line), else at the project or Pandoc defaults file at
  line 1, whether or not the
  project has a `metadata` key or `metadata-files`, and the message says
  `give it a value in the metadata of this document (the location of this message)`. A key that exists keeps its place
  and its message: `{approver.0.name}` with `approver: []` is still at the line of `approver`, and `{author.0.email}` is
  at the line of `author.0` in the file that wrote it. A tool that attached the report to the `metadata` line of the
  project now finds it at the front matter of the document (or at line 1 of the project file when the first input has
  no front matter). Do not match on the text of a message.
- A picture that is nowhere is now reported as not found, with the same words under `--file-access within` or `block` as
  without (issue #104):
  `The image 'nope.png' was not found (looked next to the Markdown file, in the resource path, and as written).` With
  0.1.10 the last place that is tried, the path as written against the base folder, lies outside the roots when the
  Markdown file is in a root below it, and the refusal of that place (`outside the allowed roots`) was the reason, which
  sent the author to the roots instead of to the missing picture. A place that lies outside the roots, after the first,
  is refused from its path alone, before any file is looked for, so it counts as a place that was not looked at. The
  reason `outside the allowed roots` is given for the path that you wrote when it leaves the roots (`../secret.png`),
  and for any other refusal of a file that is there (a link that is not followed, too large). The sentence that suggests
  the fix was printed twice
  (`...add a folder that contains it to the allowed roots. add a folder that contains it to the allowed roots`) because
  the message of the decision of the file scope already ends with it and PrintMark added the hint again; it is now said
  once, and the decisions that PrintMark makes itself (no file scope, a theme that reads outside its folder) have their
  hint in the message in the same way. The other lookups of a file (the inputs, metadata files, defaults files, themes,
  fonts, and attachments) try one path, not several places, so they have no such pattern; the images of a page layer use
  the same search as a figure and are fixed with it.

## Behavior Changes in 0.1.10

Two fixes change the severity and the text of a report for existing input (#96, #97), the new optional keys change
nothing until a document writes them (#99), and one fix changes the pages of a document whose stacked signatory row has
a value with a line break (#100). A field without a value in the `output` file name is now an error, whatever the strict
mode (see below). The pages of every other document, and everything else that is drawn, are unchanged. None of the
themes and documents that the project builds itself (the default and bundled themes, `samples/`, and the documentation
collections) is changed by them: all of their PDFs are byte for byte the same as with 0.1.9. Diagnostics never reach the
file; only the text of a message (#96, #97), the severity of `PM0015`, the exit code of a strict build, and the refusal
of an `output` with a missing field change.

- `PM0015` (a field has no value) is now one rule everywhere (issue #96): information, a warning with `--strict`, and
  never an error, with one exception, the `output` file name (see the next item). With 0.1.9 three places broke the
  rule: a field in a signatory row that nothing defines, a field that only a signer has in `empty-rows` (and `{empty}`
  in `rows`, `{index}` and `{n}` in `empty-rows`) were a warning and an error with `--strict`; and in a strict project a
  missing field of the `pdf-title` template was an error, because strict mode turned every warning of the load into an
  error. A strict build that failed on such a field now succeeds, with a warning that names the field, and the file is
  written. The help card `theme signatories-empty` and the table of `help errors codes` now say what the tool does.
  `PM0032` (a signature or date line in `empty-rows`) is not changed. Making a missing field an error, for a field that
  a theme makes mandatory (a request of issue #96), is not part of this release: issue #98 will add a way to ask for it.
  Until then, a build that must refuse a missing field has to check the metadata itself, and a strict build no longer
  catches a misspelled field of a signatory row.
- A field of the `output` file name that has no value is an error, with or without `--strict`. This is the one field
  without a value that is not `PM0015`: the output path decides where the file is written, and a gap in it would leave a
  name such as `.pdf` (a hidden file that replaces one that is there) or a name that is only the project folder. The
  load now reports a `PM0012` error that names the field, the output, and the line of `output` in the project file
  (`The output file name '{title}-{rev}.pdf' needs the field '{rev}', which has no value ...`), resolves no output path,
  and the tool exits 1 and writes nothing, so an existing file is left as it is. An undefined theme constant in the
  output is the same error, and so is a name that expands to no file name (`out/{x|}`). A default (`{rev|draft}`, or
  `{rev|}` for an empty part) is a value and works as before, and a conditional group (`{title}{?-r{rev}}`) is left out
  as before. With 0.1.9 a missing field there was a note, and the file was written under the name with the gap; a build
  that relied on that must write a default. The `output` of the command line (`-o`) is used as written.
- `PM0015` now names a place (issue #97). Every report starts with the file and the line where the metadata really is,
  in the form that tools parse (`Warning: printmark.yaml:12: PM0015: ...`). Every key keeps the file and line it was
  written at when the levels (front matter, `metadata-files`, the `metadata` of the project or of a Pandoc defaults file
  and its frame, the command line) are layered, so the report names the key that the field sits below
  (`{author.0.email}` names `author.0` in the file that wrote it), and otherwise the `metadata` key of the project or
  defaults file (the defaults file, and not the frame, for a framed defaults file that has the metadata), else the last
  metadata file, else the front matter of the first file that has some, else the command-line option `--meta` (shown as
  `Info: --meta: PM0015: ...`, with no file and no line, like `--title` and `--author`), else the project file. Before,
  the report of a header, a layer, or a signatory block named no file (`Warning: signatories: PM0015: ...`) and the
  report of the `pdf-title` named the project file without a line. Where the theme file is known, the
  message also says where the template is (`the template is at brand.theme.yaml:12`), which is where a default
  `{name|default}` is written; an undefined theme constant (`{theme.company}`) is reported at that template instead.
  The code is the same, the text of the message is longer, and the other diagnostics of a header, a layer, or a
  signatory template (for example `PM0016`) now carry the theme file and line of the template too. Do not match on the
  text of a message.
- New metadata keys `pdf-author`, `pdf-subject`, and `pdf-keywords` (issue #99) set the author, the subject, and the
  keywords of the PDF information and of the XMP metadata (`/Author` and `dc:creator`, `/Subject` and `dc:description`,
  `/Keywords` and `pdf:Keywords`). Each is a field template like `pdf-title`, expanded against the metadata and the
  theme constants, with the same reports (`PM0015` for a missing field and for a result that is empty, `PM0016` for a
  late field). The default `authors` signers read `author`, so a name given there was always printed as a signer:
  `pdf-author: "Example Co"` sets an author who does not sign, and with an `author` list the signers stay as they are. A
  template that is absent, `none`, or expands to nothing leaves the information as before, so a document that does not
  use the keys gives the same file as with 0.1.9. The order of precedence is the option of the compiler
  (`CompileOptions.Author`, `Subject`, `Keywords`), then the template, then the key of the metadata. There is no
  `--pdf-author` option and `--author` is unchanged: it sets the key `author` (so the person signs), and in a project a
  `pdf-author` of the metadata wins over it for the PDF; set a template on the command line with
  `--meta pdf-author=Example Co`. Write `{author.*.name}` for the names of a list of maps (`{author}` also has the
  roles). The text of `pdf-keywords` is split at the commas.
- A line break in a value (`<br>`, or a line ending of a quoted or block scalar) is now honored in a stacked signatory
  row that is laid out in columns (issue #100). With 0.1.9 a row with a gap, a field with a width, or a line printed the
  value on one line (`Job Title  Program Role` for a `<br>`, and `Job TitleProgram Role`, with no space, for a block
  scalar), and the lines of a row without a gap started at the left edge of the block. Now the last text of the row
  breaks at the line break, in the room that is left, and the next line starts under the first, after the gap or the
  fields before it. A line break that cannot be honored (a text that a line or a field with a width follows, or a text
  with no room left) is printed as one space and never joins two words. A field with a width breaks inside its width as
  before. Several line breaks, an empty line between two of them, a line ending of Windows, and a value that is also too
  long for the room that is left behave the same way, each line at the same x. Only a document that has a value with a
  line break in such a row changes: none of the PDFs that the project builds does.

## Behavior Changes in 0.1.9

Two fixes change the pages that carry the rest of a `signatories` layer for existing input, and one new optional key
changes nothing until a theme writes it. The pages of every other document, and everything else that is drawn, are
unchanged. None of the themes and documents that the project builds itself (the default and bundled themes, `samples/`,
and the documentation collections) is changed by them: all of their PDFs are byte for byte the same as with 0.1.8.

- The space between the repeated title of a `signatories` layer and what stands under it (issue #92) is now the same on
  every continuation page: the `space-after` of the style of the title, measured from the bottom of the title to the top
  of the box (with `continuation-title-position: above`) or to the top of the first row under the title (inside the
  box), whether that row is a signer or a group heading. Before, the third and later continuation pages left the larger
  of the `space-after` and the `signer-gap`, so with a `space-after` of 6 and a `signer-gap` of 14 the box or the first
  signer stood 8 points lower on the third page than on the second. And with the group headings shown, the second
  continuation page left the larger of the `space-after` and the `space-before` of the group heading style (16 points
  for the default heading style) between the title and the heading, where the pages after it left the `space-after`;
  it now leaves the `space-after` for the title above the box and for the title inside the box alike (so a continuation
  page whose gap got smaller can take one more row, and the breaks between the pages after it can move). A theme changes
  on the continuation pages when its `space-after` for the title is less than its `signer-gap` (on the third page and
  later), or, with the group headings shown, less than the `space-before` of the group heading style (on the second
  page). The page of the layer itself, a layer without a repeated title, and a layer whose `space-after` is at least the
  `signer-gap` and (with the group headings shown) the `space-before` of the heading give the same file. There is no
  switch for the old spacing, which was the defect.
- A group that has no signers and shows nothing at all (its `empty` text is blank and its heading is hidden, so it has
  no row) no longer makes a page of its own that holds only the repeated title of a `signatories` layer. Before, a
  theme without `empty-rows` got such a page ("Approvals (continued)" with nothing under it) when every signer fit the
  box and the last group was that group. This is the only difference to 0.1.8 for a theme without `empty-rows`: a group
  without a row that stands among groups with rows keeps its place, so the spacing of the pages that continue a layer
  does not change.
- The new key `empty-rows` of the `signatories` of a theme and of a `signatories` layer (issue #94) lists one to eight
  row templates for a group that has no signers in the stacked layout. They have the fields of `rows` and the field
  `{empty}`, the `empty` text of the group, so `["{group:99pt:right}{gap:20pt}{empty}"]` prints the label in the label
  column of the signers and the text where their signing lines start. A theme without the key gives the same file as
  before (the empty text is one paragraph at the left edge), except for the page that held only the title (see above),
  and the table layout ignores the key. An empty group never
  gets a signature line, a DocuSign anchor, or a signature field. `{empty}` in `rows`, and a field that only a signer
  has in `empty-rows`, are `PM0015` (an error with `--strict`), and a signature or date line in `empty-rows` is `PM0032`
  and is left out. The `columns` of `empty-text` are a setting of the table layout only (the stacked layout never read
  it); that is now written down.
- The name `{empty}` is reserved to `empty-rows`, and so are `{index}` and `{n}` to the rows of a signer, whatever the
  metadata has: `{empty}` in the `rows` of a signer is always `PM0015` and shows nothing, also when the metadata (or the
  signer) has a key `empty`, and `{index}` and `{n}` in `empty-rows` are always `PM0015` and show nothing for the empty
  group, also when the metadata has a key of that name. With 0.1.8 a key `empty` of the metadata was written into a row
  of a signer without a report; a document that did that now gets the report (an error with `--strict`) and a blank
  there, and a default (`{empty|text}`) is used. Rename such a metadata key, or write the field with a default.

## Behavior Changes in 0.1.8

Three fixes change the structure of the PDF file, the text of a message, or the pages that carry the rest of a
signatories layer for existing input. The pages of every other document, and everything else that is drawn, are
unchanged.

- A table row that a page break cuts (issue #77) is tagged with one cell for each column. Before, such a row got an
  extra cell element for the text that continued on the next page, and `PM0011` ("A table row spans 3 column(s) but an
  earlier row spans 2") was reported on a well-formed table; it showed when a table had no break between rows that was
  allowed (a table of three tall rows) and the cells were middle or bottom aligned or a cell other than the last
  continued. The page layout is not changed (the rule that keeps the first and last rows of a table with their neighbors
  is not relaxed, so no page count changes), only the structure tree: the cells of a row are now one element each, in
  the order of the columns, also when the cells are aligned to the middle or the bottom (a short cell used to come after
  the long cell). The warning now also names the file and the line where the table starts (`doc.md:14: PM0011: ...`)
  when the table is the one that has the problem; a finding about the document as a whole has no place, as before. With
  the cause fixed, the warning should appear only for a table that is really wrong.
- The message for a Pandoc input file under `--file-access within` (issue #78) changes the text of one existing error. A
  document that builds, and an error of any other kind, are unchanged. A Pandoc defaults file with bare input names
  (`title.txt`) that is run from a folder above it with
  `--file-access within` (or `--allow-root`) reported `PM0012 Input file 'title.txt' cannot be read: Path 'title.txt'
  is outside the allowed roots`, because the working folder puts the name outside the roots. When the file exists
  beside the defaults file, inside the roots, the message is now the one that the same run without confinement gives:
  `Input file 'title.txt' was not found. It was found beside the defaults file as 'docs/x/title.txt'`, with the two ways
  to resolve paths against the defaults file (`x-printmark: {base: defaults-file}` and `--pandoc-base defaults-file`).
  An input that is really outside the allowed roots, also one whose twin beside the defaults file is outside them, is
  still reported as `outside the allowed roots`.
- The pages that carry the signers that do not fit the box of a `signatories` layer (issue #90) now stand in the box of
  the layer. Before, the continued rows were placed as plain rows at the left edge of the content frame and at its
  full width: the `padding` of the layer was not applied (the fields were shifted left by the padding, and the columns
  of a `table` layout got other widths), the `border` was not drawn, and the vertical padding was not taken out of the
  room of the page. Now the rows are laid out at the width of the box less its padding and start at the left edge of the
  box plus the left padding (on a verso page too, with its own frame), the top and bottom padding come out of the room
  of each page, and the `border` of the layer is drawn around the rows that each continuation page carries. Two new
  optional keys of a `signatories` layer control it: `continuation-border` (left out, the `border` of the layer;
  `none`, no border on the continuation pages; `{color, width}`, its own) and `continuation-title-position` (`inside`,
  the default and the place of the repeated title until now, or `above` the box). A theme that has a `padding` or a
  `border` on an overflowing `signatories` layer, or whose box is not the content frame in x or width (a layer without a
  `box` is as wide as the page), changes on those continuation pages; this is the fix. A layer whose box is the content
  frame and that has no padding and no border gives the same file. To keep the continuation pages without a frame, write
  `continuation-border: none`; there is no switch for the old placement of the rows, which was the defect. When the box
  leaves no room for a signer on the page template of the continuation pages (that template has other margins), the
  rows continue at the width of the content frame without padding and border, and `PM0032` is reported. Of the samples,
  `maintenance-procedure` (a padded and bordered approvals box on its cover that continues on the next page) changes
  on that page; the others give the same file.

## Behavior Changes in 0.1.7

The alignment of a field in a stacked signatory row (issue #84) changes the output of one existing input. A document
that does not do this is unchanged.

- A field of a stacked signatory row that has two colons, such as `{a:b:c}`, was read as the field `a:b` with the width
  `c`. It is now the field `a` with the width `b` and the alignment `c`: the name ends at the first colon. Field names
  with a colon are not defined, so such a row was reported as a field that nothing defines (`PM0015`) before; it is now
  checked as the field `a` with that width and alignment (`PM0015` for an unknown `a`, `PM0016` for a bad width or
  word).

The styles of the titles of the generated parts (issue #85) change no output: a theme that does not set
`revisions-title`, `signatories-title`, `list-title`, `list-of-figures-title`, or `list-of-tables-title` gives the same
file as before, byte for byte. A theme that sets one of these names (it was a custom style that no part used before) now
styles the title it names. The titles of the lists fall back to `list-title`, then to `toc-title` (not to `h1`), because
the lists have always been drawn with the style of the contents title.

Alignment of the cells of a table (issue #86) changes no output: `header-align` and `align` of the `table` style are
new, and a theme that sets neither gives the same file as before. A table style that had them before was reported as an
unknown key (`PM0013`); they are now read. The `align` of a column of the revision history or of the signatories no
longer means `left` when it is missing: the column then follows the `align` of the `table` style, which is `left` unless
the theme sets it, so the layout is the same.

The suffix of the heading numbers (issue #87) changes no output: `suffix` of `heading-numbers` is new, and a theme that
does not set it gives the same file as before, byte for byte. A theme that had the key was told that it is an unknown
key (`PM0013`); it is now read as a list with one text for each level, printed after the number of that level in the
heading, the contents entry, and the bookmark, not in a reference such as "Section 1".

## Behavior Changes in 0.1.6

Font weights (issue #80) change the output of three existing inputs. A document that does none of these is unchanged.

- A custom `fonts:` family that lacks some of its four faces now resolves a missing face by CSS Fonts Level 4 (the same
  slant first, then the nearest weight) instead of the earlier fixed order. For example, a family with Regular, Bold,
  and Italic draws its Italic face for bold italic text, where it drew Bold.
- A numeric SVG `font-weight` from 501 to 599 draws the bold face of a family that has a regular and a bold face. It
  drew the regular face before.
- A list marker follows the weight of the body text. This is visible only for a body with `bold: true`, where the
  marker was regular.

A weight or slant that a theme style asks for and that the family has no face of is also reported now (`PM0052`, an
error in a strict build), with the theme file, style, and key that asked. The text of pictures is never reported.

## Generation Source

This report is automatically generated by the BuildMark tool, analyzing the
Git repository history and issue tracking information. It serves as evidence of
changes and improvements included in this release.

## Audience

This document is intended for:

- Software developers working on PrintMark
- Users evaluating what has changed in this release
- Project stakeholders tracking progress
- Contributors understanding recent changes
