## Compiler

![PrintMarkLibrary Structure](PrintMarkLibraryView.svg)

The Compiler unit is the public entry point of the library: it takes Markdown sources (or a loaded project) and options,
runs the stages of the pipeline, and returns the PDF file together with the diagnostics. Its source files are
`PrintMarkCompiler.cs` (the entry point), `CompileOptions.cs` and `CompileResult.cs` (its options and result),
`PrintMarkProject.cs` and `ProjectOverrides.cs` (the public face of a loaded project), `FileReadLog.cs` (the set of the
files that a load and a compilation read), `GeneratedParts.cs` (the parts that the project generates from its metadata),
`PdfALevel.cs`, `CompilePhase.cs`, `CompileProgress.cs`, and `CompileControl.cs` (the progress and cancellation types),
and the public supporting types that it accepts and returns: `MarkdownSource.cs` (the input), `ThemeSource.cs` (a theme
given as text), `AttachmentSource.cs` and `AttachmentRelationship.cs` (a file held in memory that is embedded as an
associated file, and how it relates to the document), `FontSource.cs` (a font held in memory that is offered as a
fallback font), `PageSize.cs` (the paper sizes), `Diagnostic.cs` and
`DiagnosticSeverity.cs` (the report types),
`DiagnosticCodes.cs` (the stable codes of all stages), and `DiagnosticInfo.cs` and `DiagnosticCatalog.cs` (the
description of each code), `SeverityPolicy.cs` (the final pass that applies the per-code severity overrides), and
`TextDecoder.cs` (the one decoder of the bytes of every text input).

### Purpose

The unit exists so that callers deal with one small, stable API while the stages behind it (project loading, parsing,
theming, layout, rendering) stay internal and free to change. It owns everything a caller touches: it validates the
input and the options where the mistake is made, chooses the title, runs the stages in order, collects the diagnostics
of all stages in the order of the stages, identifies the file as PDF/A and embeds attachments when asked, checks the
finished file for accessibility and PDF/A problems, and delivers the bytes. It is also the only place that decides how
the options and the settings of a project combine, so no other stage knows about options.

### Data Model

All public types are immutable and safe to share between threads.

- `PrintMarkCompiler` (sealed class): the constructor (options or none) and the `Compile` overloads that deliver the
  file as bytes, to a stream, or (through a caller-supplied FileScope scope) to a file; each exists for a list of
  sources and for a loaded project. Each `Compile` overload has a twin that ends with `progress`
  (`IProgress<CompileProgress>?`, required, may be null) and `cancellationToken` (optional, last), see *Cancellation
  and progress*; the overload without them is kept exactly as it was in 0.1.x and forwards to its twin (see *Binary
  compatibility*).
- `CompilePhase` (public enum): `Parsing`, `Layout`, `Pagination`, `Rendering`, `Checking`, and `Writing`, in the order
  in which a compilation reports them.
- `CompileProgress` (public readonly record struct): `Phase`, `PartId` (the identifier of the part, null when none),
  `Part` (1-based, 0 when it does not apply), `PartCount` (0 until it is known), `Page` (1-based, 0 when it does not
  apply), and `PageCount` (0 until it is known). A field that does not apply to a phase is 0 (null for `PartId`), so a
  report never needs a nullable number.
- `CompileControl` (internal sealed record): the token and the progress sink of one compilation, made by each `Compile`
  overload and given to the stages. It has no other state, so compilations that run at the same time (also of one loaded
  project) share nothing, and `CompileControl.None` is the inert control that a stage uses when it is run on its own.
- `CompileOptions` (sealed class with `init` properties): `Title`, `Author`, `Subject`, `Keywords` (a read-only copy of
  the list that is set), `Language` (default `en-US`), `PageSize`, `Justify`, `NumberHeadings`, `PdfA`, and
  `AttachSources` (all four `null` by default, so that the theme or the project decides), `CreationDate` (default none),
  `ModificationDate` (default none: the effective creation date is written as the modification date, and a value is
  written alone without a creation date), `DocumentId` (default none: the PDF library derives the file identifier from
  the content; a value is the first part of it), `CompressStreams` (default on), `Resources` (the content resolver
  through which pictures, the files that pictures name, and the fonts and images of themes are read, default none),
  `ResourceLimits` (the limits that apply to every resource read through it, default 16 MiB for each resource and no
  limit on the number; a negative limit makes the constructor of the compiler throw `ArgumentOutOfRangeException`),
  `ImageScope` (superseded by `Resources`: the scope through which pictures are read, default none, used only when
  `Resources` is not set), and `LinkBaseUrl` (default none), and `Themes` (the themes given as text for a compilation of
  Markdown sources, a read-only copy, default empty, null entries rejected), and `Attachments` (the files held in
  memory that are embedded as associated files, a read-only copy, default empty, null entries rejected; applies to
  sources and to a project, see *PDF/A and attachments*), `FallbackFonts` (the fonts held in memory that draw the
  characters no bundled and no theme font has, a read-only copy, default empty, null entries rejected; applies to
  sources and to a project, copied by `MergeInfo`, see *Host fallback fonts*), `CustomProperties`,
  `CustomPropertyNamespace`, `CustomPropertyPrefix`, and `CustomPropertiesInInfo` (the named facts of the host and their
  settings, see *Custom properties*; read from the options of the compiler, not from the merged options, so they apply
  to a project and to sources alike; `CustomProperties` is a read-only copy with ordinal keys, default empty, and a null
  dictionary, name, or value is rejected when it is set), and `UseSystemFonts` (default off:
  installed fonts are the last resort for a character that no bundled and no theme font has; read from the options of
  the compiler, not from the merged options, because the project file has no key for it and the project merge does not
  copy it, so it applies to a project and to sources alike; the internal `SystemFaceSource` replaces the catalog of the
  machine in tests), and `ReadLog` (a `FileReadLog` that receives every file that the compilation reads, default none; a
  loaded project records into the log of its own overrides; the merged options do not copy it, the compiler reads it
  from its own options). The options remember whether `Language` and `Keywords` were set (the internal `LanguageSet` and
  `KeywordsSet`): a value that is set, also `en-US` or an empty list, counts as given and takes the place of the
  project's value, while an option that is not set leaves the project's value alone.
- `CompileResult` (record): `Diagnostics` (a read-only copy of the list given; the list and its entries must not be
  null), `PageCount` (at least 1), and `Success` (no diagnostic of severity error).
- `MarkdownSource` (record): `Name` (not null, empty, or white space, unique within one compilation) and `Text` (not
  null, may be empty); `Location` (the name as a logical location: a rooted name has the root as its folder and its file
  name); `FromFile(scope, path)` reads the bytes through the scope that the caller supplies and decodes them with
  `TextDecoder` (UTF-8, a byte order mark honored, UTF-16 and UTF-32 with a mark converted, see *Text inputs*);
  `FromResource(resolver, reference, referrer)` reads at most 16 MiB through a resolver, decodes the bytes the same way,
  and names the source by the location where the resource was found, so the pictures of that Markdown are looked for
  next to it. An internal `ReadFindings` list holds the diagnostic that the decoding produced (PM0055 or PM0056), which
  `CompileCore` reports in front of the diagnostics of the parse.
- `ThemeSource` (record): `Name` (not null, empty, or white space; the `Source` of every diagnostic of the theme),
  `Text` (not null; the YAML of a theme file, may be empty, which is reported when the theme is applied), `BaseFolder`
  (an `init` property, not null, empty by default; the folder, a location in the resolver, that the fonts and images of
  the theme are looked for in), and `Resources` (an `init` property, null by default: the resolver that this theme's
  fonts, images, and templates are read through, when the theme brings its own, for example in memory).
  `FromStream(name, stream)` decodes the rest of the stream with `TextDecoder` and leaves the stream open;
  `FromFile(scope, path)` reads the bytes through the scope and decodes them the same way, sets `BaseFolder` to the
  folder of the path, and sets `Resources` to the scope. An internal `ReadFindings` list holds the diagnostic of the
  decoding (PM0055 or PM0056), which `ThemeLayers.FromSource` reports when the theme is applied.
  `FromHostFile(hostScope, path)` refers to a theme file that the invoker chose (a host input): it reads the file now
  through the host scope, sets `Name` to the path and `BaseFolder` to its folder, and does not throw for a file that is
  missing or refused (the problem is kept, internally, and reported as PM0012 when the theme is applied); it also keeps
  the host scope (internal), so that the theme and the themes it extends are read through it and the fonts and layer
  images of each file are read from the folder of that file only (see *Host themes* below).
- `AttachmentRelationship` (public enum): `Unspecified`, `Source`, `Data`, `Alternative`, and `Supplement`, the
  `AFRelationship` values of a PDF/A-3 associated file that a host has a use for; it is the library's own enumeration so
  that the public API does not expose the type of the PDF library, and `AttachmentFile.ToPdf` maps it.
- `AttachmentSource` (sealed class, immutable): `Name` (not null, empty, or white space; as given, it is the `Source` of
  the diagnostics about it), `Content` (read-only memory over the private copy that the constructor made of the bytes it
  was given, so a later change of the host's array cannot reach a compilation and one source can be shared by any number
  of threads), `MediaType` (an `init` property, `null` by default: taken from the extension of the name), `Description`
  (`init`, `null` by default), and `Relationship` (`init`, `Supplement` by default, as for the extra files of a project;
  a value that is not defined throws `ArgumentOutOfRangeException`). `FromStream(name, stream)` reads the rest of the
  stream and leaves it open; `FromFile(scope, path, name)` reads the bytes through the scope, names the source by the
  file name of the path unless a name is given, and keeps the identity of the file (internal `Origin`, taken with
  `FileReadLog.Capture`), which `CompileCore` notes in the read log so that an output cannot replace it. The bytes are
  read when the source is made and not when a compilation runs, as for the other sources: a compilation does no input or
  output for an attachment and gives the same bytes for the same input. The internal `ToAttachmentFile` checks the name
  (`AttachmentFile.IsValidName` after a backslash is written as a slash) and the media type
  (`AttachmentFile.IsValidMediaType`, written in lower case by `NormalizeMediaType`) and makes the `AttachmentFile` that
  the renderer takes, with its own copy of the bytes; it returns what is wrong instead of throwing, because bad data is
  a diagnostic of the compilation and only a mistake of the program throws. The name is text inside the PDF file and is
  never opened, so checking it is not a decision about a file. No `ResourceLimits` apply to the bytes: they are already
  in the host's memory, and the limits govern what is read through a resolver.
- `FontSource` (sealed class, immutable): `Name` (not null, empty, or white space; the `Source` of the diagnostics about
  the font) and `Content` (read-only memory over the private copy that the constructor made of the bytes, which may be
  empty: the compilation reports that). `FromStream(name, stream)` reads the rest of the stream and leaves it open;
  `FromFile(scope, path)` reads the bytes through the scope of the host, names the source by the path, and keeps the
  identity of the file (internal `Origin`), which `CompileCore` notes in the read log so that an output cannot replace
  it. As for `AttachmentSource` the bytes are read when the source is made, so a compilation does no input or output for
  a font. Only mistakes of the program throw; a font that cannot be used is the diagnostic `PM0018`, see *Host
  fallback fonts*.
- `PrintMarkProject` (sealed class): the result of loading; its public members are `Diagnostics`, `HasErrors`,
  `Metadata`, `ResolvedOutputPath`, and `InputFiles`, and its static `Load` and `LoadFiles`. Internally it also holds
  the document specification, the sources that were read, the PDF information, the layered theme tree, the loaded fonts,
  the images of the page layers, the attachments, and the scope for links. The unit that reads the files is
  *ProjectLoader Design*.
- `ProjectOverrides` (sealed class): the command-line settings `Title`, `Author`, `Meta` (a copy; dotted paths that
  apply in order, a list index setting an item, appending, or creating a list, a numeric key of an existing map being
  that key, and any other index ignored with PM0037), `Strict`, `SeverityOverrides` (a copy of the map from code to
  `DiagnosticSeverity`; checked by `Validated` like the output settings), `Output` (the exact output path),
  `OutputDirectory` (the folder of the file that the project names; it cannot be combined with `Output` and must not be
  empty: `Validated`, called by the public `Load` and `LoadFiles` before any file is read, throws `ArgumentException`),
  `ThemeFiles` (a copy), and `Themes` (the themes given as text or as host files for a project, a copy, null entries
  rejected).
- `Diagnostic` (record): `Severity`, `Code`, `Message`, and the optional `Source` and `Line`. It enforces its
  invariants when it is created and when a property is changed with a `with` expression: the code is `PM` followed by
  four digits (`ArgumentException`), the source is null or not empty and not white space (`ArgumentException`), and the
  line is null or at least 1 (`ArgumentOutOfRangeException`).
- `DiagnosticSeverity` (enumeration): `Info`, `Warning`, `Error`, ordered by seriousness.
- `PageSize` (enumeration): `Letter` and `A4`. `PdfALevel` (enumeration): `None`, `A3a`, `A3b`, `A3u`.
- `DiagnosticCodes` (public static class): the stable code constants `PM0001` to `PM0046` and `PM0050` to `PM0060`
  (`PM0054`, `OutputLooksLikeTemplate`, added in 0.3.0, is reported by the command-line tool, not by this unit;
  `PM0055`, `TextNotUtf8`, a warning that strict mode escalates, and `PM0056`, `TextConverted`, a note, added in 0.3.0,
  are reported for text inputs).
  The promise for every release is that a code is never renumbered, never reused for another kind of problem, and never
  removed; a retired code (`PM0008`, `UnencodableCharacter`) stays defined and is marked `[Obsolete]`, a new code is
  added at the end, and the message of a diagnostic, unlike its code, may be reworded. Every producing unit names a code
  through a constant (no unit writes the text of a code), and a program that matches on a code does the same.
- `DiagnosticInfo` (public sealed record): the description of one code: `Code`, `Name` (the name of the constant),
  `DefaultSeverity` (the severity that a diagnostic of the code usually has), `EscalatesInStrict` (a warning of the
  code is an error in strict mode), `Summary` (one line of at most 100 characters), and `IsRetired`.
- `DiagnosticCatalog` (public static class): `All` (an immutable list with one `DiagnosticInfo` for each constant of
  `DiagnosticCodes`, retired codes included, in ordinal order of the code), `Find(code)` (the entry, or null for an
  unknown code or null; ordinal comparison, never throws), and `Contains(code)`. The table is written out explicitly,
  each row naming its constant (so the text of a code stays in `DiagnosticCodes.cs`, and the table needs no reflection
  and is safe for trimming and ahead-of-time compilation); tests prove that the table equals the constants, that the
  released codes, names, and default severities are unchanged, that the flag of strict mode agrees with the strict step
  of the layout stage, and that the card `errors/codes` agrees with it. The catalog only describes: no stage reads it,
  and it changes no behavior (the three places that apply strict mode keep their own rules, which the tests check it
  against).
- `SeverityPolicy` (internal static class, a pure function of its arguments): `Apply(diagnostics, overrides, loadStage)`
  gives each diagnostic whose code is in the map the asked severity and returns every other diagnostic unchanged, in the
  same order; with `loadStage` an `Error` keeps its severity.
  `Settle(diagnostics, strictLevel, strict, content, host, loadStage, source)` is the same with the two kinds of
  overrides and the floor: a code of the host map (`host`) gets the host's level; a code of the content map (`content`,
  the `severity` key of the project file) gets its level only when that is higher than the level the diagnostic has
  after strict mode (the `strict` flag applies `strictLevel`; an error of loading is already an `Error`), so the content
  map only raises and never lowers, with or without the strict mode of the host or of the file; each code whose lowering
  was refused adds one `PM0057` note (`SeverityOverrideRefused`, Info, at the end, at the project file, naming the code,
  the level asked for, and the level that stays, and the host map decides its level). `Validated(map, paramName)` copies
  a map and refuses a code that `DiagnosticCatalog` does not define or an undefined severity (`ArgumentException`),
  `Layered` lays an upper map over a lower one, and `IsWellFormedCode` and `TryParseLevel` are the checks that the
  project file reads with. `CompileOptions.SeverityOverrides` and `ProjectOverrides.SeverityOverrides` (both copies,
  empty by default) carry the overrides of the host; `PrintMarkProject` keeps, internally, `ContentSeverityOverrides`
  (the `severity` key of the file) and `HostSeverityOverrides` (the overrides it was loaded with) for the compilation;
  the compiler constructor and `ProjectOverrides.Validated` check them.
- `GeneratedParts` (internal static class): builds the document of a revision history part and of a signatories part.

The compiler keeps a reference to its options, whose keyword list is already a copy; it has no other state, which is
what makes one compiler safe to use from several threads. A loaded project is shared in the same way: it holds the
immutable results of loading (sources, theme tree, fonts, the metadata) and one `ImageLibrary` that is written only
while the project is loaded, and every compilation of the project lays out with its own copy of that library
(`ImageLibrary.ForCompilation`, see *ImageLibrary Design*), so that the caches of pictures, which are plain
dictionaries, are never shared between compilations that run at the same time (a loaded project that was compiled by
several threads at once raced on them before this).

Diagnostic codes, by stage: parsing `PM0001` (table content simplified, Info: a row span is ignored so that the cell
stays in its own row, or block content in a cell is written as plain text), `PM0002` (image replaced by its alternative
text, Warning, Error in a strict project: in a table cell, a heading, a caption, a line block or a link, or with an
empty or remote address, which is never fetched), `PM0003` (HTML block), `PM0004` (inline HTML, a warning: the tag of a
known element is dropped and its text kept, with a line break and bold, italic, strikethrough, and code applied; any
other tag is written as literal text; `<wbr>` is the exception, it is a break hint and is not reported), `PM0005` (a
footnote that cannot be placed: a note in a note, an unused definition, or a block that a note cannot hold; a warning),
`PM0006` (link target that cannot be linked; a warning, an error in strict mode), `PM0007` (unknown construct or nesting
beyond the limit), `PM0028` (link to a heading or file that is not found; an error in strict mode), `PM0050` (text that
looks like a Pandoc table and is none; a warning, an error in strict mode), `PM0051` (a Pandoc attribute of a heading or
a span that is dropped; information); project and theme loading `PM0012` (a problem of a file), `PM0013` (unknown key),
`PM0014` (Pandoc key ignored), `PM0017` (later feature), `PM0020` (theme cycle), `PM0021` (the first-page template of a
part has another content width than the template of the part, Error), `PM0023` (unknown template), `PM0037` (a metadata
override of the command line with a list index that cannot be applied, a warning, ignored); layout `PM0015` (a missing
field: Info, Warning in strict mode, never an Error) and `PM0016` (fields), `PM0018` (fonts), `PM0019` (an image of a
page layer, such as a cover logo, that is missing, cannot be read, or cannot be decoded or embedded; the layer is left
out; a warning, an error in strict mode) and `PM0022` (text of a page layer that does not fit its box, or a signatory
block that is taller than a page; a warning, an error in strict mode), `PM0024` and `PM0025` (the picture of a figure
that is not found, cannot be read, or is damaged; the line `[Image: ...]` takes its place; a warning, an error in strict
mode), `PM0026` and `PM0027` (diagrams and table width; `PM0026`, a diagram or chart that cannot be drawn, is a warning,
an error in strict mode), `PM0044` (an option of a picture that does nothing: an attribute that nothing reads, from the
parser, or an option or fragment parameter that the kind of picture does not use, from the block layouter; a warning, an
error in strict mode), `PM0038` (a diagram or an SVG picture drawn as pixels instead of as vector graphics, with the
reason; a warning, an error in strict mode), `PM0029` and `PM0030` (table of contents), `PM0031` (code too wide),
`PM0032` (signatories, revisions, and attachments), `PM0035` (a character that no font face can show, replaced by a
question mark; a warning, an error in strict mode; the message for a character of a script that fonts commonly cover
suggests first a font of the theme in `typography.fallback-fonts`, and then, with installed fonts off, the option),
`PM0046` (an installed font drew characters, a note that never fails a strict build; from the font library, added by the
compiler after rendering), `PM0052` (a weight or slant that a style of the theme asks for and that a family has no face
of, so that the nearest face is drawn; once for each family, weight, and slant, naming the theme file, style, and key
that asked; never for the text of a picture; from the font library, added by the compiler after rendering; a warning, an
error in strict mode), `PM0036` (a span class that the theme does not define, a warning), `PM0042` (an appendix marker
that has no effect, a warning that stays a warning in strict mode; it comes from the parser and the block layouter),
`PM0039`, `PM0040`, and `PM0041` (a numbered cross-reference to a label that does not exist, a label that two targets
have, and a target that has no number; found by the block layouter, warnings that are errors in strict mode), `PM0045`
(TeX math that is shown as its TeX source: a syntax error, a command or environment that CanvasNet does not support, a
character that no font has, or an equation that is too large, in any place where math is laid out; found by the block
layouter, a warning that is an error in strict mode; math in a place that cannot carry a picture, such as the bookmarks
or the title of the document, is plain text and is not reported); the compiler and renderer `PM0009` (no content, a
note), `PM0010` (a link address that could not be written, a warning), `PM0011` (finding of the accessibility check, a
warning), `PM0033` (no document date for PDF/A or attachments, a note), `PM0034` (finding of the PDF/A check), and
`PM0058` (an entry of `CompileOptions.Attachments` that has a bad name or media type, or a name that an earlier
attachment has, left out; an error by default, added in 0.3.0; see *PDF/A and attachments*), `PM0059` (a custom
property, or a setting of the `custom-properties` block, that is not valid, so the fact is left out; an error by
default, added in 0.3.0), and `PM0060` (a custom property that cannot be copied to the information dictionary; a
warning, an error in a strict project, added in 0.3.0; see *Custom properties*). Codes
are never reused or renumbered; `PM0008` (a character replaced by a question mark) is retired and no longer reported,
because `PM0035` now reports that case.

### Key Methods

#### PrintMarkCompiler.CompileCore (the pipeline)

The private core that every `Compile` overload calls, for sources with or without a project. Steps:

1. Validate the sources (see *Source validation*).
2. Combine the options with the metadata: with a project, `MergeProject` gives the options whose unset title, author,
   subject, keywords, and language come from the metadata of the project (a value in the options wins; a language or a
   keyword list that was set, also `en-US` or an empty list, counts as given, see `LanguageSet` and `KeywordsSet`); page
   size, justification, and heading numbers stay as given because they are the highest level of the theme precedence.
   Without a project the same merge (`MergeInfo`) is done after the parse (step 3) with the metadata of the front matter
   of the sources (see *Plain sources and front matter*).
3. Build the link targets (`LinkTargets`) from the names of the sources, or from the content resolver when there is one
   (see *The content resolver*), with the base address (options before project) and the strict flag of the project;
   parse with `MarkdownParser.Parse(sources, links)` (TeX math is read; when the document has math and its metadata
   switches it off the sources are parsed again with the dollar signs as plain text, see *TeX math switch*); start the
   diagnostics with those of the parser; without a project read the front matter (step 2); when the document has no
   blocks add the note `PM0009`.
4. Choose the title (see *Title*), then the theme. With a project the layers of the project (or the built-in theme) and
   the command-line scalar options are merged by `ThemeLayers.Layer`; without a project the layers are the built-in
   theme, the theme sources of the options in list order (`ThemeLayers.FromSources`, see *Theme sources*), and the
   scalar options, in one `Layer` call, so that no theme sources gives the two layers that there always were.
   `ThemeBinder.Bind` types the result, and is given a `FaceOrigins` that it fills with the faces that the styles of the
   theme ask for and the file, line, and key of each (one is made for every compilation, also for a project, whose theme
   is bound again here so that the places are known); the problems of a theme that belongs to a project were reported
   when the project loaded, so they are added only without a project, where the problems of the theme sources come
   first.
5. Create the fonts (`FontLibrary`, with the custom fonts of the project and the `FaceOrigins` of step 4; without a
   project the custom fonts of the
   theme are loaded here with `CustomFonts.Load` only when the theme defines any, through the content resolver and the
   resolvers of the theme sources, with the size limit of the resource limits; and, only when
   `CompileOptions.UseSystemFonts` is on, the installed fonts: `SystemFonts.Installed`, or the face source of the test
   seam; the names of the fallback fonts of the theme, `theme.Typography.FallbackFonts`, which extend the fallback
   chain of the library after the bundled fonts and before the installed fonts; and, when `CompileOptions.FallbackFonts`
   is not empty, the fonts of the host, combined with the custom fonts by `CustomFonts.WithHostFallback` and placed in
   the chain after the fonts of the theme, see *Host fallback fonts* and *FontLibrary Design*), the metadata
   (the project metadata, or without a project the metadata of the front matter, with the title added), and the images
   (`ImageLibrary` of the content resolver and the limits, or none); split the document into the parts the paginator
   lays out (`CreateParts`: one part without a project, else one per part of the project with the blocks of its sources,
   the fields of its front matter, the generated documents, and the flag of the part that says whether its headings are
   in the contents (`InToc`, from `toc` of the part)); lay out with `Paginator.Paginate`; add the layout diagnostics
   through `ApplyStrictToLayout`: in a strict project (`Spec.Strict`) a warning with the code `PM0019`, `PM0022`,
   `PM0024`, `PM0025`, `PM0026`, `PM0035`, `PM0038`, `PM0039`, `PM0040`, `PM0041`, `PM0044`, `PM0045`, or `PM0052`
   becomes an error, so a missing figure or logo, a diagram or chart that cannot be drawn, a character that no font has,
   a picture that lost its vector drawing, a picture option that did nothing (the theme of a PDF page, a chart parameter
   that the chart does not declare), an equation that is shown as its TeX source, a face that a family does not have, or
   a cross-reference to a label that does not exist (a duplicate label, a target without a number) cannot pass a strict
   build, while the placeholder text, the pixels, the TeX source, the nearest face, or the question mark is still laid
   out; every other layout warning, and every diagnostic without a project, is added as it is.
6. Work out PDF/A and attachments: the level (options, else project, else none), the files to embed
   (`CollectAttachments`), the date (`DocumentDate`), and the custom properties (`DocumentProperties.Resolve`, see
   *Custom properties*; its diagnostics go to the list before the renderer runs); render with `PdfRenderer.Render` and
   the settings; add the
   renderer diagnostics, then the notes of the installed fonts that were used (`FontLibrary.SystemFontReport`, one
   `PM0046` Info for each; none without `UseSystemFonts`), which are not part of `ApplyStrictToLayout`, so that a strict
   project keeps them as information, and then the faces that a family lacks (`FontLibrary.FaceFallbackReport`, one
   `PM0052` Warning for each family, weight, and slant), which go through `ApplyStrictToLayout` so that a strict project
   makes them errors. The report is asked for after the render, next to the installed fonts, when every face has been
   asked for; the library of the compilation is created once (stage 5), so a request that many pages and runs make is
   still one finding, and names the theme file, style, and key that asked (the file and the line of the key are the
   source and line of the diagnostic). The text of pictures (SVG, diagrams, charts, math) is never in the report: the
   library does not record the requests of `ResolveList`. `PM0052` is an error in strict mode for the reason that
   decides `PM0035` and `PM0044`: the document is complete but differs from what the author asked for (a Light subtitle
   that is drawn in Regular), which a build that publishes controlled documents must not accept without notice; the
   nearest face is drawn in both cases, and an author who is still writing sees a warning.
7. Check the bytes with `CheckAccessibility` and, for PDF/A, `CheckPdfA` (strict projects make a finding an error).
8. Apply the severity overrides: `SeverityPolicy.Settle` gives the diagnostics of all stages the overrides of the host
   (`ProjectOverrides` of the load, already remembered by the project, then `CompileOptions`, which win) and those of
   the project file (its `severity` key, content, which ranks below the host and can only raise), with `loadStage`
   false, so that a code that the host names has the asked severity whatever the strict steps of the stages made of it,
   in both directions, and `CompileResult.Success` follows the result. The severity that a stage reported (strict mode
   of the project or of the host applied) is the level below which the project file cannot take a code, with or without
   `ProjectOverrides.Strict`, so a file that lowers `PM0006` keeps the warning (or the error under strict mode) and gets
   one `PM0057` note (the note of the load is not repeated). The fallbacks that were applied (the `?`,
   the broken word) are not undone: an override changes the severity only. Every strict rule stays where it is and
   knows nothing of overrides; that is why the override is one pass after all of them.
9. Return the bytes and the `CompileResult` with the page count of the layout.

Postconditions: a valid PDF file is always produced for valid arguments, whatever the Markdown says; the result lists
the diagnostics in the order of the stages. The bytes depend only on the sources, the files read, and the options (no
clock, user, or random value is read, and the machine is read only for `UseSystemFonts`, which is off by default; the
fonts of `FallbackFonts` are input), so
one library version (with the package versions it was built with) gives identical bytes for identical input on every
machine and operating system and on one runtime (the version is written to the file as the producer); two runtimes can
compress the streams differently, so across runtimes the files are byte-identical only with `CompressStreams` off, and
otherwise equivalent. A
creation date is recorded only when the options give one, with the single exception of PDF/A and attachments (see *PDF/A
and attachments*), which need a date and take a fixed one instead of the clock. The modification date is
`ModificationDate`, else the effective creation date; `DocumentId` is checked when the compiler is created (see
*Constructor*). The internal
`CompileOptions.ProducerOverride` (not public API; the project merge carries it) replaces the producer text, so that a
test which stores the hash of a file does not depend on the version of the build.

#### The content resolver

Every file that the content of a document needs (the pictures, the files that pictures name, the fonts and images of
themes, and the files that links point at) is read through one `IResourceResolver` of FileScope, chosen once per
compilation in `CompileCore`:

1. the scope of the project (`LinkScope`), when a project is compiled (a project reads through its own scope; there is
   no project loader for a resolver, because a resolver has no way to list files for the globs of a project);
2. else `CompileOptions.Resources`;
3. else the scope given to the file overload (`Compile(sources, scope, path)`), which then reads content and writes the
   PDF file; when `Resources` is also set it reads the content and that scope only writes the PDF file;
4. else `CompileOptions.ImageScope`, which is superseded by `Resources` and behaves like it set to the scope.

The compiler never builds an overlay itself. A host that wants some files from memory and the rest from a folder passes
`memory.Overlay(scope)` as `Resources`, and the order matters: only a layer of files held in memory above a scope lets a
path that memory cannot hold (an absolute path, a path through the parent folder) fall through to the scope, which then
judges it by its roots and links, while a scope above memory is final (its refusal stands and memory is never asked).
The limits of the options (`ResourceLimits`, default 16 MiB for each resource and no limit on the number) are applied to
the resolver once (`WithLimits`) by the image library and by the custom fonts, so a limit on the number counts the
distinct resources of one compilation; the constructor of the compiler rejects a negative limit.

A file on another volume than the base folder of the scope (on Windows, another drive; FileScope 0.4.1) is read the same
way: the resource that the scope returns has an *anchored* location, `X:/docs/a.md`, which `ContentLocation.Parse`
refuses as rooted. The compiler therefore never parses the location of a resource it was given back into a relative
location. The only place that turns one into text is `MarkdownSource.FromResource`, which uses the location path as the
name of the source; the folder of that name is taken as text (`ProjectPaths.FolderOf`) and a reference that the document
makes is joined to it and handed to the same resolver, which decides by the identity of the opened file and never by the
text of the path. An inline diagram in such a source is given the rooted folder through `AnchoredResources`, because no
relative location can express it. Every `ContentLocation.Parse` call of the library is on a literal that the library
wrote (`"picture" + extension`), never on text that a resolver or a document gave, and `MarkdownSource.Location` does
not throw for an anchored name: it has the root as its folder and the file name only, as for any rooted name.

The theme sources are read through the resolver of the theme when it has one (`ThemeSource.Resources`); for a
compilation without a project those resolvers are layered below the content resolver for the custom fonts and the layer
images, so a theme that ships its own assets in memory needs no folder. A resolver that is not a scope has no folder
listing, so a template image whose path has a field in it (such as `{part.hero}`) is looked for in the base folder only.

A compilation whose Markdown is given as `MarkdownSource` text, whose resources are in memory, and whose PDF is a stream
or bytes needs no file: the library has no file access of its own, the same input gives the same bytes from memory, from
a trusted scope, and from memory over a scope, and the PDF/A and accessibility checks pass for it.

#### Typed sources and included files

`MarkdownSource` has an internal `Content` (`ISourceContent`, `SourceContent.cs`): `ListingContent` (the lines, the
language, the first line, the `CodeOptions`) or `FigureContent` (the `PictureRef`, the alternative text, the caption,
the label). `ProjectLoader` sets it for a code, text, or picture file of a project (see *ProjectLoader Design*); a
source with `Content` is not Markdown and `MarkdownParser` makes its one block without parsing the text, so a code file
has no front matter and no heading and a picture source has no text. The public constructor and `FromFile` make Markdown
sources, as before, so no public API changed.

`CompileCore` makes one `IncludeReader` from the content resolver and the resource limits of the options and gives it to
`MarkdownParser.Parse` (for the second parse with math off too), so the file of a fenced `include=` is read through the
same resolver as the pictures and the roots and the link mode of the caller decide whether it may be read (see
*MarkdownParser Design*). The limit on the number of resources counts the files of the includes separately from those of
the image library, which has its own wrapper of the resolver. A compilation with no resolver gives the reader none, and
every include is reported as a file that cannot be read.

With `attachments: sources` (`AttachSources`) `CollectAttachments` embeds the original text of every source with
`Content` of a listing (described as "Listing source", the media type from the name) as it embeds Markdown ("Markdown
source"), and nothing for a figure, whose source has no text; the picture file is not an attachment.

#### Text inputs (`TextDecoder`)

Every text input is turned into a string by `TextDecoder.Decode(bytes)` (or `Decode(stream)`), and by nothing else: a
banned-API list (`src/BannedSymbols.Text.txt`, enforced by the banned-API analyzer of both projects) makes a direct
`StreamReader`, `Scope.ReadAllText`, `Scope.TryReadAllText`, or `Encoding.GetString` call a build error, and only
`TextDecoder.cs` suppresses it. The sites are `MarkdownSource.FromFile` and `FromResource`, `ThemeSource.FromFile`,
`FromStream`, and `FromHostFile` (through `ThemeLayers.TryRead`), `IncludeReader.TryRead`, `ProjectLoader.ReadText` (the
project file, a defaults file and the project file of its frame, a metadata file, a Markdown file, and a code or text
file of a part), and `ThemeLayers.TryRead` (a theme file and its `extends` chain). The decision never looks at a path.

The decoder returns a `TextDecoding`: the `Text`, the `Encoding` that was read (`UTF-8`, `UTF-16LE`, `UTF-16BE`,
`UTF-32LE`, `UTF-32BE`), and the first `TextFault` (line, byte offset, reason, hint) or null.

1. A UTF-32 byte order mark (`FF FE 00 00`, `00 00 FE FF`) or a UTF-16 one (`FF FE`, `FE FF`) selects that encoding;
   the mark decides, whatever the length after it (`FF FE 00 00` is UTF-32LE even when a unit is cut off at the end, and
   the fault names the incomplete unit). The text is decoded without the mark
   by the encoding with the replacement fallback, and the units are checked: a NUL or other C0 control character (below
   U+0020 except tab, line feed, form feed, and carriage return), an unpaired surrogate, a UTF-32 value that is not a
   Unicode character, or bytes that end inside a unit are the fault.
2. Any other file is UTF-8 after an optional `EF BB BF` (skipped, not part of the text). The text is decoded with the
   replacement fallback (each invalid sequence is U+FFFD, as the readers before 0.3.0 did). The fault is the first byte
   that is a forbidden C0 control character (bytes below 0x80 are whole characters) or where `Rune.DecodeFromUtf8`
   reports invalid data or (at the end) a cut-off character. NUL and control characters stay in the text as read.
3. The line of the fault counts a line feed, a carriage return not followed by a line feed, and a pair once each, before
   the offending byte; the byte offset is from the start of the file, the byte order mark counted.
4. The hint is chosen from the bytes of a UTF-8 fault: with NUL bytes and at least 20 percent of the bytes from the
   first NUL on being NUL, 90 percent of them at the same parity, the text "looks like UTF-16LE" (the last NUL at the
   end of the text), "UTF-16BE" (the last NUL before the last character), or "UTF-16" (alternating NUL bytes); with
   other NUL bytes the file "may be binary, or UTF-16 or UTF-32 text without a byte order mark"; with no NUL byte and an
   invalid byte it "may be text in a code page such as Windows-1252"; a control character other than NUL has no hint.
   The parity is taken from the first NUL, never from the start of the file, because UTF-8 text may come first.

`TextDecoding.ToDiagnostic(subject, source, at)` makes the diagnostic: a Warning `PM0055` for a fault (message
`<subject> is not valid <encoding> text: it has <reason> at line L, byte offset N[; <hint>]. Save the file as UTF-8.`),
or an Info `PM0056` for a clean converted file, or none. It is reported in the file at the line of the fault, or at `at`
(the fence of an include, the entry of a code or text file in the project file) with the file named in the subject. A
factory (`FromFile`, `FromResource`, `FromStream`, `FromHostFile`) keeps the diagnostic in the internal `ReadFindings`
of the source, which `CompileCore` (Markdown sources, in front of the diagnostics of the parse) and
`ThemeLayers.FromSource` (theme sources) report; the loader and the parser add theirs to their own lists, where strict
mode and the severity overrides then apply (the parser makes the warning of an include an error when its links are
strict).

#### Compile overloads

`Compile(sources, out result)` is the byte overload. The stream overload requires a non-null, writable stream
(`ArgumentNullException` and `ArgumentException` naming `output`), compiles into memory first, and then writes all bytes
in one call, so a failed compilation never leaves partial output; the stream is not closed, and an exception of the
stream itself reaches the caller unchanged. Neither the byte nor the stream overload writes a file, but both read
resources through the content resolver when the options give one (`Resources`, or the older `ImageScope`): the pictures
of the Markdown, the files that the pictures name, and the fonts and images of the theme sources; with neither they
access no file, and a missing resource is a diagnostic. The library makes no file access of its own: a diagram is drawn
in memory (CanvasNet gives its SVG text, see *SvgTranslator Design*), so a compile with no resolver, with a contained
scope, with a trusted scope, or with files in memory draws the diagram as vector graphics, and the resolver is not
consulted for a diagram that names no file. An SVG file is read through the resolver and is a vector drawing whatever
the resolver is. The files that a picture names (the image or nested SVG of an SVG picture, the data file of a Vega-Lite
chart, the file that a PlantUML diagram includes) are read through the same resolver, relative to the folder of the
picture (the Markdown file for a fence), and are judged by it alone: the roots, the link mode, and the links of a scope,
or whatever a resolver of the caller refuses, apply (see *File access of the pictures* in *ImageLibrary Design*). A file
that the resolver refuses leaves an SVG drawn without it (reported as the warning `PM0024`) and a diagram that needs it
reported as `PM0026` with a message that names the confinement; `PM0026` is an error in a strict project. Under a
trusted scope an SVG link or an include to any readable file is read, which is what a trusted scope means.

The file overload requires a scope that is not null and a path that is not null, empty, or white space
(`ArgumentNullException` naming `scope` or `outputPath`, `ArgumentException` naming `outputPath`), puts the files that
its sources name into the read log (`FileReadLog.Add`; a source made from text names no file), compiles (the compilation
records every include, picture, diagram data file, and font that it reads into the same log, and the file that each
Markdown source and each theme source was read from, see *Read log*), then refuses a path that
is a file in the log (`FileReadLog.Contains`, by file identity; an `ArgumentException` that names the path, nothing
written), and only then hands the bytes to the scope with `Scope.WriteFile`. The log is `CompileOptions.ReadLog` when
the caller gave one, else a log of the call. The library has no writer of its own: FileScope

1. resolves a relative path against the base folder of the scope (never the working directory) and applies the link
   mode and the roots of the caller (a path that the scope refuses is an `UnauthorizedAccessException`, a malformed
   path an `ArgumentException`);
2. creates the missing folders, and writes all bytes to a temporary file in the folder of the destination;
3. replaces the destination with that file in one operation, replacing a symbolic link or hard link at the path as a
   name instead of writing through it;
4. if any step fails, removes the temporary file and lets the exception propagate. The destination is touched only by
   step 3, so an existing file stays as it was after a failed compilation or a failed write.

#### Compile(project, ...)

The project overloads require a project that is not null (and a stream or scope that is not null), refuse a project with
errors with an `InvalidOperationException`, and compile the sources that the project read (`project.Sources`) through
`CompileCore`. The returned diagnostics are those of loading followed by those of compiling; the options of the compiler
(`CompileOptions.SeverityOverrides`, the top severity layer) are applied to the diagnostics of loading too
(`SeverityPolicy.Apply` with `loadStage` true, so an error of loading keeps its severity; a project with an error cannot
reach this point), after the overrides of the host and the file of the project were settled when it was loaded, where
the file of the project only raised. A `PM0057` note that the compilation makes and the load already made (the same
message) is reported once. The scope overload uses the path argument, else `ResolvedOutputPath` of the project, and
throws an `ArgumentException` when neither exists; after compiling it refuses, with an `ArgumentException`, a path that
is a file in the read log of the project (or of the options), and writes nothing.

#### Read log (`FileReadLog`)

`FileReadLog` (`CompileOptions.ReadLog`, `ProjectOverrides.ReadLog`, and a private log that every loaded project keeps)
holds the identity of every file that a load and a compilation read, so that a host can refuse to replace one of them.
It is thread-safe. The files are recorded at the primitives that read, not on lists of paths: the project loader notes a
file when it reads a text file, an attachment, or a theme file (`FileReadLog.Add(scope, path)`: the identity comes from
the scope, `TryGetInfo`, or from the real path when a contained scope refuses a hard-linked file), and the compiler
wraps the resolvers that read includes, pictures (and so the data files and images that diagram and SVG pictures name),
and fonts with `FileReadLog.Watch`, which is the stock recording decorator of FileScope; the identities of the files
that a watched resolver opened (`Resource.Identity`, the real path) are turned into file identities when the log is
first asked. The factories that read a file into a source (`MarkdownSource.FromFile`, `MarkdownSource.FromResource`,
`ThemeSource.FromFile`, `ThemeSource.FromHostFile`) take the identity of the file when they read it, from the scope or
resolver that read it (`FileReadLog.Capture`: `TryGetInfo` and the real path, or `Resource.Identity`), and keep it in an
internal `Origin` of the source, because the source holds only text and a name and another scope would resolve that name
elsewhere. The compilation notes the `Origin` of every Markdown source in `CompileCore`, of every attachment of
`CompileOptions.Attachments` (`AttachmentSource.FromFile`), and of every theme source in `ThemeLayers.FromSource` (so
the themes of `CompileOptions.Themes` and of `ProjectOverrides.Themes` are covered, with or without a file output).
`ThemeSource.FromStream`, `AttachmentSource.FromStream`, and `new MarkdownSource(name, text)` know of no file, so the
host records the file that it read with `FileReadLog.Add`. `Contains(scope, path)` is true when a file exists at the
path and its identity (or, where the file system reports none, its real path) is in the log; it is false for a path that
does not exist or that the scope refuses, and it throws `IOException` when a file exists and no identity can be found (a
host treats that as a refusal). The resolvers that the compiler keeps as the content of the document are not wrapped (a
scope is recognized by its type for links), only the consumers. Limits: the fonts installed on the machine
(`UseSystemFonts`) are read outside any resolver, a caller's own resolver is recorded only when it reports a real path
in `Resource.Identity`, and a path replaced between the check and the write is not covered.

#### PrintMarkProject.Load(scope, path, overrides) and LoadFiles(scope, files, overrides)

Require a scope that is not null and a path or list that is not null, empty, or white space, validate the overrides
(`ProjectOverrides.Validated`: an `OutputDirectory` that is empty or white space, or that is set together with `Output`,
is an `ArgumentException` that names `overrides`), and delegate to
`ProjectLoader`; everything that is wrong in a file is a diagnostic of the returned project (see *ProjectLoader
Design*). Each of the three has a twin that ends with `ProjectOverrides? overrides, CancellationToken cancellationToken`
(both required), which is given to the loader: a cancelled token ends the load with an `OperationCanceledException` (see
*Cancellation and progress*). `Load` has no progress callback, because a load has no part or page to report. The
overloads without the token are the signatures of 0.1.x and forward to the twin (see *Binary compatibility*).

#### Binary compatibility

A program that was built against 0.1.x names the methods it calls by their exact signatures in its metadata, so a
parameter that is added to a public method, even an optional one, makes the runtime throw `MissingMethodException`
for that program. The unit therefore keeps every public signature of 0.1.x exactly as it was (the nine of
`PrintMarkCompiler.Compile` and `PrintMarkProject.Load`/`LoadFiles` that the cancellation changed): the same name,
parameter types, parameter names, order, default values (`overrides = null`, `outputPath = null`), `out` modifiers, and
return types. Each is a thin overload that forwards to its twin with `CancellationToken.None` and no progress callback,
so there is one implementation, and the pages, the bytes, and the diagnostics of an overload and of its twin are the
same. The twins carry the new parameters:

- `Compile(…, IProgress<CompileProgress>? progress, CancellationToken cancellationToken = default)`: the progress has no
  default, so that a call written for 0.1.x, which has no such argument, cannot bind to the twin and stays on the
  overload that it was written against; the token is optional and last (the analyzers expect that).
- `Load(…, ProjectOverrides? overrides, CancellationToken cancellationToken)`: both are required, for the same reason (a
  call `Load(scope, path)` or `Load(scope, path, null)` binds to the 0.1.x overload, never to the twin).

A host that wants only cancellation passes `null` for the progress, `Compile(sources, stream, null, token)`, or for the
overrides, `Load(scope, path, null, token)`. The tests prove the existence and the exact shape of the nine signatures by
reflection, that calling them gives the bytes and the diagnostics of the twins, and, by compiling a program of 0.1.x
call shapes with Roslyn, that no such call is ambiguous or taken over by a twin (see *Compiler Verification*).

#### Cancellation and progress

Every `Compile` overload has a twin that ends with `IProgress<CompileProgress>? progress, CancellationToken
cancellationToken = default` (the token last, as the analyzers expect), and every `Load` overload a twin with the token
(see *Binary compatibility*). The token is per call and
is not an option: a compiler and its options are immutable and shared between threads, while a token belongs to one
operation. Each overload makes one `CompileControl(token, progress)` for the call and gives it to `CompileCore` (the
project overloads go through a private `CompileProject`, which refuses a project with errors and merges the diagnostics
of loading and compiling), and `CompileCore` hands the control to the stages: the parser gets the token, the layout
gets the control in `LayoutOptions.Control`, the image library of the compilation gets the token
(`ImageLibrary.Cancellation`, which `ForCompilation` copies from the library of the project), and the renderer gets the
control.

**Check discipline.** `CompileControl.Check` throws `OperationCanceledException` when the token is cancelled.
`CompileControl.Advance(report)` is check, report, check: the first check keeps a cancelled compilation from reporting
work that it will not do, and the second makes a callback that cancels from inside its report take effect at once, so
that no further unit of work starts after the report that cancelled. `CompileCore` checks, after the arguments are
validated (a programming error keeps its own exception type, so only then is a token that is cancelled already
noticed), before any file is read; reports `Parsing` before the parse; checks after the parse, after the font files are
read (reading them cannot be interrupted), and before the rendering; reports `Checking` before the accessibility and
PDF/A checks; and checks once more after them, so that a compilation that is cancelled while the checkers run returns
nothing. Cancellation is the `OperationCanceledException` that the token raises and is never turned into a diagnostic:
every `catch` of the library names the exceptions it handles, and none of them is a cancellation.

**Events and their order.** For one compilation the reports come in this order, on the compiling thread and
synchronously: `CompileControl.Advance` calls `IProgress<T>.Report` itself, at the boundary that the report describes
and before the work of that boundary, and starts no thread. (A `Progress<T>` captures the `SynchronizationContext` and
posts its handler, so its handler runs later; see *The progress contract* below.)

1. `Parsing`, once, before the first source is parsed (no part or page: `PartCount` and `PageCount` are 0).
2. `Layout`, once for each part at the start of the part's layout (`PartId`, `Part`, `PartCount`; `Page` and
   `PageCount` are 0), which is where the pictures and diagrams of the part are drawn.
3. `Pagination`, once for each page of the second pass of the layout (`Page`, the page count of the run in progress, and
   the part of the page).
4. `Rendering`, once for each page that is drawn (`Page`, `PageCount`, and the part of the page).
5. `Checking`, once, with the part and page counts of the document.
6. `Writing`, once, only by the overloads that write the stream or the file, with the page count, after the last
   cancellation check and immediately before the write. The overloads that return the bytes have no `Writing`.

`Layout` and `Pagination` repeat in full when the layout needs another run (a contents page, or a cross-reference to a
later page whose number moved, up to the limit of the passes of `Paginator`); `Parsing`, `Rendering`, `Checking`, and
`Writing` never repeat, so the pages are drawn once, in order. A blank page reports the part of the page before it, and
a page without an identity reports no part (`PartId` null, `Part` 0). A report is a small value, so reporting allocates
nothing; a callback that throws ends the compilation with its exception, and nothing is written.

**What is written on a cancellation.** Nothing: the PDF file is built completely in memory, and the stream or the file
is touched only after the last check. The stream overloads write the finished buffer with one `Write` call after the
check, so a cancelled compilation leaves the stream empty. The file overloads call `Scope.WriteFile` after the check,
which creates the temporary file, flushes it, and renames it over the destination (see *Compile overloads*); a cancelled
compilation therefore creates neither the destination nor a temporary file, and an existing destination is byte for byte
as it was. The refusal of an output path that is a file the compilation read (the read set that records every file by
identity) comes before the `Writing` report and before the write, so a `Writing` report always announces a write that is
about to happen, and a cancellation wins over the refusal when both apply. The recording of the read set is a
side-effect-free identity lookup on the files that the compilation reads, so a cancelled compilation leaves at most a
partial record in a log that the host passed, which only protects more files. The check comes with the `Writing`
report, which is the last cancellation point: once `Scope.WriteFile` has
started it has no token and runs to completion, so a cancel that arrives then has no effect and the file is complete.
`PdfDocument.ToArray` is one call that cannot be interrupted either, and the renderer checks before it (see *PdfRenderer
Design*). The command-line tool passes no token and no callback and calls the overloads that return the bytes; it writes
the PDF file, the log, and the results through its own staged output (a temporary file beside the target, committed at
the end of the run against the read set), which no cancellation reaches, so it is not changed.

**The progress contract.** The public parameter is an `IProgress<CompileProgress>`, which the host can implement or
create with `Progress<T>`, and the contract is stated for both: (a) `Report` is called synchronously on the compiling
thread, at the boundary that the report describes, so a class that does its work in `Report` runs between two units of
work of the compilation; (b) a `Progress<T>` captures the `SynchronizationContext` and posts its handler, so that the
handler runs later, and a host that cancels from the callback and needs the cancellation to take effect at that exact
boundary passes its own synchronous `IProgress<T>` implementation; with a `Progress<T>` the cancellation still works but
is cooperative, seen at a later boundary, and a cancel that arrives after the `Writing` report may be too late to stop
the write; (c) cancellation is cooperative through the token in every case: nothing interrupts work in progress except
what receives the token (the drawing of a diagram, the equation). The XML documentation of `CompileProgress`,
`CompilePhase`, and the six overloads, the user guide, and the help card state the same.

**Test seam (checkpoints).** Five checks have no report before or after them that could stand in for them: the check at
the entry of `CompileCore` (the first `Advance` repeats it), the check of the parser before each source is parsed (the
loops that follow repeat it), the checks of the loader before each part and before each file, and the check of the
renderer before `ToArray` (after the last page). To let a test cancel at exactly one of them, `CompileControl` has an
internal `Action<string>? Checkpoint { get; init; }`, which is `null` in every real compilation, and the five checks
call it with their name (`CompileControl.Checkpoints.Entry`, `ParseSource`, `LoadPart`, `LoadFile`, `RenderSave`)
immediately before they look at the token: `Check(string)` for the control, and the static
`CompileControl.CheckAt(token, checkpoint, name)` for the parser and the loader, which take the token and an optional
`Action<string>? checkpoint` parameter of their own (internal API, `null` in every real call; `CompileCore` is
internal so that a test can pass a control with the seam). The seam holds no state, is not public, and costs one null
check at each of the five checks, which are boundaries between units of work.

#### MarkdownSource.FromFile(scope, path)

Requires a scope that is not null (`ArgumentNullException` naming `scope`) and a path that is not null or empty
(`ArgumentNullException` or `ArgumentException` naming `path`), and returns a source named after the path as supplied,
with the content of `Scope.ReadAllBytes` decoded by `TextDecoder` (UTF-8, a byte order mark honored; see *Text
inputs*). The scope decides everything about the file:
a relative path is resolved against its base folder, and its link mode and roots decide whether the file may be read at
all. A missing file is a `FileNotFoundException`, a refused path an `UnauthorizedAccessException`
(`PathAccessException`), and a malformed path an `ArgumentException` (`PathException`).

#### PrintMarkCompiler constructor

Validates the options and keeps a reference to them (the keyword list was copied when it was set, so a caller that
changes its own list later cannot change the compiler). The invalid conditions are exactly these: a title that is not
null but empty or white space; a language that is not a plausible tag (a language of two or three ASCII letters followed
by parts of one to eight ASCII letters or digits separated by hyphens, surrounding white space ignored); a paper size
that is not a defined value; a PDF/A level that is not a defined value; a link base address that is not an absolute
`http` or `https` address (checked with `LinkTargets.IsValidBaseUrl`, so that a base such as a script or file address
can never make a link to another file an active link to an unintended target); a keyword that is null; a severity
override of a code that `DiagnosticCatalog` does not define or of a severity that is not a defined value (checked with
`SeverityPolicy.Validated`); a document identifier that is not exactly 32 ASCII hexadecimal digits (checked with
`IsDocumentId`). A problem raises an `ArgumentException` (or `ArgumentOutOfRangeException` for the paper
size and the PDF/A level) that names the options parameter.

#### Title

The title option (trimmed); otherwise the `title` of the metadata (of the project, or the front matter of plain
sources); otherwise the plain text of the first top-level level-1 heading with white space folded;
otherwise the name of the first source without folder and extension; otherwise `Untitled`.

The title of the PDF information (the Info `/Title` and the XMP `dc:title`, which `PdfRenderer` writes from one
`RenderSettings.Title`, so that they agree as PDF/A requires) is, in this order: the title option; the `pdf-title`
template of the metadata, expanded by `DocumentMetadata.ExpandPdfTitle` (a project expanded it when it was loaded;
plain sources are expanded in stage 2 after the theme is bound, because the template may read theme constants), unless
`ProjectOverrides.Title` was given; otherwise the title above. The title above, not the template, is still what the
fields of headers and footers read as `{title}`.

The author, the subject, and the keywords of the PDF information (Info `/Author`, `/Subject`, `/Keywords`; XMP
`dc:creator`, `dc:description`, `pdf:Keywords`) have the same shape, with one more step: the option of the compiler
(`CompileOptions.Author`, `Subject`, `Keywords`, as `MergeInfo` reads them: `_options.Author ?? info.Author`), else the
`pdf-author`, `pdf-subject`, or `pdf-keywords` template of the metadata, expanded by
`DocumentMetadata.ExpandPdfInformation` (a project expanded them when it was loaded into `PdfInfo.PdfAuthor`,
`PdfSubject`, and `PdfKeywords`; plain sources are expanded in stage 2 after the theme is bound, each skipped when its
option is set, so that a template that the option replaces reports nothing), else the key of the metadata (`author`,
`subject` else `description`, `keywords`), which `MergeInfo` had put in the options. `PdfRenderer` writes the one value
to the Info dictionary and to the XMP packet, so the two agree. A template that is absent, `none`, or empty leaves the
value of the metadata, so the file is byte for byte the file of a document without the key. The template changes no
signer: the signatory groups read `author` and not `pdf-author`.

#### Where a missing field is reported

A field with no value (PM0015) is located where the metadata really is: at the nearest key that exists, with the file
and line it was written at, else (a key that is set in no file) at the metadata place of the document itself, never at
the `metadata` key of a project that other documents may share (#103). `CreateLayoutOptions` gives the layout the
`MetadataPlace` of the project (`PrintMarkProject.MetadataPlace`: the first front matter block, else the command-line
option, else the project file), and a plain compilation chooses it with
`DocumentMetadata.PlaceOfMetadata` from the first front matter block (also for the expansion of `pdf-title`). The layout
adds the theme file and line of the template to the message (see *FieldTemplate Design* and *Theme Design*). The
severity is the same everywhere (Info, Warning in strict mode, never Error); the one field without a value that is an
error is a field of the output file name (see *ProjectLoader Design*).

#### Plain sources and front matter

Without a project the compiler reads the front matter of the sources itself, so that a Markdown file gives the same
document properties alone as in a project and whatever options the caller adds: after the parse it reads the blocks
that the parser surfaced with `DocumentMetadata.FrontMatterLevels` (the same reading that `ProjectLoader.LayerMetadata`
uses for its lowest level; a broken block is a warning at its line in its file, and the later source wins), layers them
with `DocumentMetadata.Layer`, maps the result with `DocumentMetadata.ToPdfInfo`, and merges the information into the
options with `MergeInfo` (the options win). A language that is not a language tag is the error `PM0012`, as in a
project, and is not used. The layered metadata is also the metadata that the header and footer fields and the date of
PDF/A and attachments read, so `{author}` and `date` of the front matter work without a project. The compiler is the
place for this, rather than the command-line tool, because the library entry `Compile(sources, ...)` must behave the
same for every caller and the tool's `CompileFunction` seam then needs no change.

#### TeX math switch

TeX math is read by default. The metadata key `canvasnet-math` (the key of the Pandoc filter of CanvasNet) turns it off
when its value is `false`, `no`, or `off` in any case: it is read from the final metadata (the metadata of a project
with its overrides, which include `--meta canvasnet-math=false`, or, without a project, the front matter of the
sources). The metadata is only known after the front matter is read, so the compiler parses once with math on, and when
`ParseResult.HasMath` says that the sources hold math and `IsMathEnabled` finds the switch off, it parses again with
`MarkdownParser.Parse(sources, links, math: false)`, which leaves every dollar sign as plain text; a document without
math is never parsed twice. Nothing is reported for a document with math off, and since no equation is numbered an
`@eq:` reference has no target (`PM0039`). The unit also lists `PM0045` in `ApplyStrictToLayout`, as described under
*The pipeline*.

*Plain-text places.* The title of the document that is taken from the first heading (`PrintMarkCompiler` and
`ProjectLoader` read `InlineText.ToPlainText(heading.Content)`) and a title from the metadata are strings, so math in a
heading is the TeX source as typed, with its dollar signs, in the `Info.Title` and the XMP title of the file, and it
is the same string that the running header shows when it reads the title; the outline (the bookmarks) is the plain text
of the headings that the layout hands over, which has the same property. None of them is reported, because a string is
not a place that can hold a picture, and none of them makes a strict build fail; only an equation with a problem is
`PM0045`, where the heading or the table cell or any other text is laid out.

#### Source validation

`Compile` rejects, before it does anything else: a null list (`ArgumentNullException`), an empty list, a list with a
null entry, and a list in which two entries have the same `Name` (`ArgumentException`). Names are compared exactly, so
`A.md` and `a.md` are different sources. `MarkdownSource` itself rejects a null name (`ArgumentNullException`), an
empty name (`ArgumentException`), and a null text (`ArgumentNullException`); an empty text is valid.

#### Theme sources

A `ThemeSource` is a theme file that the caller holds as text. It is applied as one more theme layer, by the same rules
as a theme file, and it is read by `ThemeLayers.FromSource` (see *ThemeLayers Design*).

- **Where the list is.** A compilation of Markdown sources has no project, so it has no other way to take a theme file:
  the list is `CompileOptions.Themes`, copied by `MergeInfo` like the other options (a field that is not copied would be
  dropped silently by every compilation). The theme and the fonts of a project are typed and loaded when the project is
  loaded, through its scope, so a project takes its list in `ProjectOverrides.Themes`, the sibling of `ThemeFiles`,
  where `ProjectLoader.BuildTheme` layers it. `CompileOptions.Themes` is therefore not used when a project is compiled
  (the same split that `Resources` has); it is ignored, not rejected, so one options object serves both.
- **Order.** Without a project: built-in theme, the sources in list order, the scalar options (`PageSize`, `Justify`,
  `NumberHeadings`). With a project: built-in theme, theme files of the project, the theme files and then the sources of
  the overrides, the heading numbering, the `overrides` key of the project file, the scalar options.
- **Resources.** A source behaves as a theme file in its `BaseFolder`: fonts and layer images are looked for there first
  and, for a project, then in the resource path of the project, always through the resolver of the theme source when it
  has one, else through the content resolver of the compilation (the project scope; for a plain compilation
  `Resources`, else the scope of the call, else `ImageScope`). A path that the resolver refuses or that does
  not exist is PM0018 (font) or PM0019 (layer image), never an exception. With no resolver at all a font file cannot be
  read: `CustomFonts.Load` takes a null resolver, reports PM0018 for each face, and marks the family unusable, so the
  bundled sans-serif face is used; the layer image is reported by the empty `ImageLibrary`. `BaseFolder` that does not
  exist is not an error by itself.
- **Host themes.** A source made by `ThemeSource.FromHostFile` is the one deliberate relaxation of confinement: the
  person or program that runs the compilation chose the theme file, so it is not content and is read through the host
  scope, not the scope that confines the content. The compiler creates a `ThemeAssets` for the compilation (see
  *ThemeLayers Design*), has `ThemeLayers.FromSources` register the references that the files of the chain name, and
  reads the custom fonts and the layer images through `ThemeAssets.In(content resolver)`: a registered reference is
  opened from the folder of the theme file that named it, and every other reference is the content resolver's. The
  `ImageLibrary` is given that resolver for the images of the layers only, never for the pictures of the document (see
  *ImageLibrary Design*). A path that leaves the folder of the theme (a `..`, a link) is refused with the reason, as
  PM0018 or PM0019, whatever the content scope is, and the output is the same as for the theme read as a content theme
  from a trusted scope. The host scope belongs to the caller, who keeps it open until the compilation (or, for a
  project, every compilation of the loaded project) is finished.
- **Problems** (no new codes). Invalid YAML, a missing or other header, a root that is not a map, `extends` other than
  `default`, and text that holds nothing are PM0012 errors with the name of the theme as `Source`; the layer is skipped
  and the others still apply. Unknown keys and bad values are PM0013 and the other codes of the theme binder, with the
  name of the theme and the line. In a project any error makes `HasErrors` true. The null arguments of the constructor,
  the factories, and the list properties are programming errors and throw.
- **Not attached.** A project that sets `attachments.project-files` embeds its theme files by their paths; a source has
  none, so it is left out.
- **Out of scope.** A project given as text is not offered: the project model is built around the path of the file (its
  folder, output name, link root, and the files it names, which are read through the scope anyway), so a host that wants
  a generated project writes the file into the folder of its scope; for in-memory Markdown it uses
  `Compile(sources, ...)` with `Themes`.

#### API documentation and examples

The XML documentation of the public types is the API reference that ApiMark generates and that ships in the package, and
it is the reference that a program, a developer, or an AI tool reads first. It follows three rules, so the reference
can be used without reading the code:

- **Defaults and precedence at the member.** Every property of `CompileOptions` and `ProjectOverrides` states its
  default (unset or `null` means "follow the project and the theme", or "no override") and where it ranks: the metadata
  options win over the metadata of the front matter and the project, the layout options are the highest theme level, and
  the overrides are the highest level of the metadata and sit below the options of the compiler. The text is in the
  `<remarks>` of the property, not in `<value>`, because ApiMark renders the summary and the remarks of a member page
  and leaves `<value>` out.
- **Examples at the entry points.** The compiler overloads, `PrintMarkProject.Load` and `LoadFiles`, the options,
  `ThemeSource`, `CompileResult`, `Diagnostic`, and the help types have a `<code language="csharp">` example, and the
  `NamespaceDoc` class of each public namespace (`DemaConsulting.PrintMark` and `DemaConsulting.PrintMark.Help`) holds
  the guide: the quick start, memory, themes, projects, metadata, options, diagnostics, PDF/A, signatories and
  revisions, determinism, file access, and thread safety for the library, and how a host serves, merges, searches, and
  renders the help cards for the help namespace. The namespace documents the code side only; theme keys, Markdown
  extensions, the project schema, the metadata keys, and the diagnostic codes stay in the help cards, which the
  documentation names as the authoritative reference.
- **Examples compile.** `ApiExampleTests` reads the XML documentation file that the build copies next to the tests and
  the library description of the project file of the library (a `Content` link copies the project file), and compiles
  every C# block as a program of top-level statements with Roslyn (`Microsoft.CodeAnalysis.CSharp`, referenced by the
  test project only) against the assemblies of the test host. Only the namespaces that the example itself imports are
  available, so a reader can copy it. The statements that the documentation makes about behavior (the operations of the
  help catalog, the signers from the overrides, the theme resources, strict mode, and the precedence) are pinned by
  executed tests, not by the compile check.

The `ApiMarkLibraryDescription` property of the project file is XML text, so it contains no angle bracket or ampersand;
generic types are avoided in its prose.

#### PDF/A and attachments

The level is `options.PdfA ?? project.pdfa ?? None`; with a level, the renderer records the identification and, because
PDF/A needs dates, the date comes from `CreationDate`, else the `date` of the metadata, else the fixed date 1970-01-01
with the note `PM0033`. This fixed date is the one deliberate exception to "a creation date is recorded only when the
caller supplies one": PDF/A and embedded files cannot do without a date, so a constant stands in for the author's date,
and it is reported, but the clock is never read, so the output stays reproducible. Attachments are the Markdown sources
(when `AttachSources ?? project attachments.sources`), named relative to the folder of the project file or, without a
project file, relative to the common parent folder of the inputs (`AttachmentFile.NameIn` with
`AttachmentFile.CommonFolder`). The naming rule is the same everywhere: the folder and the file are compared as **full
paths** (`AttachmentFile.FullPath`, which resolves a path against the base folder of the scope lexically, so no file
system is read and the full path never reaches the PDF file); a file below the folder gets its path below the folder
with forward slashes, and any other file (above the folder, beside it, or on another drive) gets only its file name. A
path that goes up with `..` and comes back into the folder is therefore below it from every working folder, and the
working folder itself is never used, so the bytes of the PDF file do not depend on where the build runs. Without a scope
(sources compiled from memory) the paths are used as written, cleaned lexically (`.` dropped, `a/..` collapsed), and a
path that still has a `..` after the folder is outside it. Sources are embedded once per name as UTF-8 text without a
byte order mark with the relationship of the project (default `Source`), then the files that the project loaded; a name
that is already used is left out with the warning `PM0032`. The attachments of the host come last: the entries of
`CompileOptions.Attachments` in list order, which `MergeInfo` copies like the other options (a field that is not copied
is dropped silently by every compilation of a project or of plain sources, so a test compiles a project with the list).
The order is the contract, in one place (`CollectAttachments`): the sources (when attached), the files of the project,
then the list; the first file with a name keeps it (names compare as exact text, after a backslash is written as a
slash), and a later entry of the list with a used name is left out with `PM0058`, whose message says whether a source, a
file of the project, or an earlier entry holds the name. An entry that has a bad name or media type is left out with
`PM0058` too, and the PDF file and the other attachments are still produced. `PM0058` is an error by default (it is in
the catalog as the last code, not escalated because it already is one): a PDF/A-3 file that lacks the record that was
meant for it must not pass a build that fails on errors, and a code of its own (not the shared `PM0032` warning) lets a
host decide exactly this case with `CompileOptions.SeverityOverrides`. The duplicates among the sources and the files of
the project keep `PM0032`. A non-empty list is itself the request to attach, so `AttachSources = false` does not
suppress it. The attachments are determinate: the list order is the embedded order (nothing is sorted), the bytes are
those of the sources, and every file gets the document date (`AttachmentDate`: `CreationDate`, else the `date` metadata,
else 1970-01-01 with `PM0033`; only set when there is at least one attachment, so an entry that was left out costs
nothing), so no clock, no per-attachment date, and no random value reach the file, whichever array instance or moment
the bytes came from. An attached PDF file is itself read by the PDF/A checker, so a host that attaches a PDF that does
not conform can get `PM0034`. `CheckPdfA` opens the finished file with PdfKit, runs the PDF/A checker, and returns one
diagnostic `PM0034` per finding (a warning, an error when the project is strict). The compiler does not run the PDF/A
checker on a file that the renderer refused to identify as PDF/A (a PDF/A level together with empty signature fields,
`PdfRenderer.RefusesPdfA`): such a file makes no claim, so the findings (no identification, no output intent, no schema)
would only repeat the `PM0032` error.

#### Custom properties

`DocumentProperties.Resolve` (unit DocumentMetadata) is called once in stage 3, after the theme is bound and the PDF/A
level is known and before the `RenderSettings` are made. Its inputs are the layered metadata of the compilation
(`metadata`: the project metadata with the command-line overrides, or the front matter of the sources, with the title
added), the constants of the bound theme (so `{theme.name}` works in a value), the four options of the host read
directly from the options of the compiler (`_options`, so `MergeInfo` needs no change and a project gets them too),
whether the information dictionary may hold custom entries (`PdfRenderer.AllowsCustomInfo` of the PDF/A level: false
for PDF/A-4), whether the project is strict, and the place of the metadata (the project metadata or the first front
matter) for a report that has no better place. The result (`ResolvedProperties`) goes to the renderer in
`RenderSettings.CustomProperties`.

The rules are those of `DocumentProperties.Resolve`: the block and its keys, the host winning fact by fact (a name of
the host that is not valid still reserves the name), the values of the content expanded as static field templates and
the values of the host literal, the name, value, namespace, prefix, and count limits, the copy to the information
dictionary only when asked, and the ordinal order. The diagnostics are `PM0059` (an error that strict mode has nothing
to raise; the PDF file is still produced without the fact, so that the error is the whole difference) and `PM0060` (a
warning, an error in a strict project); both are in the catalog at the end and take severity overrides like every
code, because the overrides are applied to the finished list. A compilation without the block and without host values
has no property and the output is byte for byte as before. `PdfALevel` writes only PDF/A-3, so the PDF/A-4 branch of
`AllowsCustomInfo` is reachable today only through that function and the resolver, and is tested there; it is kept so
that a later PDF/A-4 level needs no redesign.

#### Host fallback fonts

`CompileOptions.FallbackFonts` is the host route of the fallback chain. The theme route (`typography.fallback-fonts`
names families that the theme defines under `fonts`, read through the content resolver, in `CustomFonts.Load`) shipped
in 0.1.5; this route is for a program that holds font bytes and has no theme folder.

- **Loading.** The compiler holds a `Lazy<(CustomFonts, IReadOnlyList<Diagnostic>)>` built from `_options.FallbackFonts`
  by `CustomFonts.LoadHost` on the first compilation that has the option, once for the compiler and safe for concurrent
  compilations (`ExecutionAndPublication`); a compiler without the option never creates it. The loaded `CustomFonts` is
  immutable and is shared by concurrent compilations exactly as the fonts of a loaded project are. The load diagnostics
  are added to the diagnostics of every compilation (after the diagnostics of the fonts of the theme), so each result is
  self-contained: the same `PM0018` is reported in the second compilation as in the first.
- **Combining.** `CompileCore` takes the custom fonts of the compilation (`project.CustomFonts`, or the fonts of the
  theme sources loaded here) and calls `WithHostFallback`, which returns a new set (or the same instance when the host
  gave no usable font); the set that a project shares between compilations is never changed. The fonts never pass
  through the content resolver or the scope, so no document can name one and a theme font that the scope refuses still
  fails as `PM0018` while the host font draws.
- **`MergeInfo`.** The option is copied in `MergeInfo` with the others (a field that is not copied is dropped silently
  by every compilation of a project or of plain sources); the compilation itself reads the list from the options of the
  compiler, and a test compiles a project and plain sources with it.
- **Chain and names.** The `FontLibrary` places the host faces after the bundled fonts and the fonts of the theme, one
  stage for each declared family, relabeled `host-fallback: <family>`, and does not offer them to the font resolver, see
  *FontLibrary Design*.
- **Problems.** No new code: a font that is empty, over `ResourceLimits.MaxBytes` (128 MiB when no limit is set, as for
  the fonts of a theme), a collection, damaged, using an unsupported feature, or with a license that forbids embedding
  is `PM0018` (Error) with `Source` the name of the `FontSource`; a font whose license forbids subsetting is embedded
  whole with the existing Info note. The characters that only a skipped font had are `PM0035`, whose message names the
  fonts of the compilation only when the host gave some (see the BlockLayouter design).
- **Determinism.** The bytes of the fonts are input, so the output is identical on every machine; a document whose
  characters the bundled and theme fonts cover is byte for byte what it is without the option, because a font that draws
  nothing is not embedded. The fonts come before the installed fonts, so `UseSystemFonts` only draws what they lack too.
- **Read log.** The `Origin` of a `FontSource.FromFile` is noted in the log like that of a source, so an output cannot
  replace the font file.

#### Generated parts

`GeneratedParts.Signatories(part, theme)` gives a document with the heading of the part (its title, else the title of
the theme); the paginator adds the signatory blocks. The heading is a level-1 heading that names its style
(`Heading.TitleStyle` is `signatories-title`; the heading of a revisions part names `revisions-title`), so that layout
can draw it with the style of the theme while its level, `part:<id>` source and destination, and so its structure tag,
bookmark, and contents entry stay those of a level-1 heading. The title is split with `FieldTemplate.SplitSpans`: each
`[text]{.class}` becomes a `Span` inline of that class holding a text run, text outside a marker is a plain text run,
and a title without a marker (or one that gives no piece) is a single text run, as before. The theme has not been
consulted at this point: the heading is generated, so no line of a file stands for it, and layout reports a class that
the theme does not define as one warning `PM0036` that names the part (`part:<id>`) and has no line, and draws the text
plain (see the Layout subsystem). `GeneratedParts.Revisions(part, theme, metadata)` reads the list at the metadata path
of the revision style (default `revisions`; each entry a map or a text), reverses it when the style says newest first,
and gives the heading and a table with the columns of the style (weights become relative widths; the alignment of a
column is converted by `ToAlign`: a stated word is the matching `ColumnAlign`, and a column that states none is
`ColumnAlign.Default`, so that the `align` of the table style applies to it and an explicit one wins like a Markdown
marker), or a paragraph with the empty text when there is no revision. `GeneratedParts.HasRevisions(theme, metadata)`
tells whether the same list has at least one entry (a missing key and an empty list have none; a single value is one
entry). `CreateParts` uses it for a revisions part whose `PartSpec.ShowEmpty` is `false`: when there is no revision the
part is skipped before a `PartInput` is made, so the paginator never sees it. It has no page, heading, contents entry,
bookmark, or `part:` destination, and the page count, `{pages}`, page runs, page labels, the contents, and the PDF/A
page count follow the pages that remain; the part index (`{part.index}`) of the later parts closes the gap, and a
`restart` or `run` of the omitted part is omitted with it. With `ShowEmpty` true (the default), or with at least one
revision, nothing changes. The metadata that the check reads is the metadata of the document after the host's overrides
(`--meta` and `ProjectOverrides.Meta`), the same that the table is built from.

#### PrintMarkCompiler.CheckAccessibility(pdf, tables)

Internal. Opens the bytes with PdfKit, runs the accessibility checker, and returns one warning `PM0011` per issue, with
the message of the issue after the words "Accessibility check:". The checker looks for common problems and is not a
conformance validator, so the library says "no findings of the checker" and never "PDF/UA conformant".

The place of a finding about a table is found by order. This is the mechanism behind the requirement
`PrintMark-Compiler-AccessibilityTableLocation`, which states only the observable result (the source file and line of
the table when the finding can be assigned to it unambiguously, otherwise no place). The checker gives a finding about a
table (`PdfUaIssueKind.TableStructure`, rows that span different numbers of columns) no page and no object. `tables` is
the list that the renderer returned (the tables whose rows differ in the file, in file order, each with the source file
name and line of the Markdown table). When the number of table findings equals the number of listed tables, the n-th
table finding takes the n-th place; when exactly one table is listed, every table finding takes its place; otherwise the
findings stay without a place rather than name a table that may be the wrong one. A place without a file name or without
a line (a generated table) is not used, and the findings about the document as a whole (language, title, fonts,
headings) never get one. The message is unchanged; the `Diagnostic` carries `Source` and `Line`, so the command-line
tool prints `file:line: PM0011: ...`. The tables list is optional (null or empty gives the findings as the checker
reports them). With the cause fixed in the `StructureTagger` (a row that a page break cuts keeps one cell for each
column) the list is normally empty; it is the guard and the locator for a table that is really wrong.

### Error Handling

Misuse of the API raises argument exceptions as described above, and a project with errors raises
`InvalidOperationException`. Markdown never fails: unsupported constructs, characters without a glyph, pictures that
cannot be read, and links that cannot be written are diagnostics. Mistakes in project, metadata, and theme files are
diagnostics of the project. Problems with a file or a stream (no permission, a path that the scope refuses, a failing
stream) are the .NET exceptions of the operation and are not converted. Nothing is caught silently. The compiler itself
produces diagnostics of severity error only for strict-mode link problems (a link target that cannot be linked,
`PM0006`, and a link target that is not found, `PM0028` (and an anchor that several files have, `PM0043`); all are
errors in strict mode), strict-mode problems of the layout stage (`PM0019`, `PM0022`, `PM0024`, `PM0025`, `PM0026`,
`PM0035`, `PM0038`, `PM0039`, `PM0040`, `PM0041`, `PM0044`, and `PM0045`, made errors by `ApplyStrictToLayout`; `PM0044`
of an attribute that nothing reads is made an error by the parser when the targets are strict) and PDF/A findings of a
strict project; the severity exists so that callers (the command-line tool) can report their own errors in the same
form.

The image problems, the missing glyph, the equation that is shown as its source, and the text overflow are the only
warnings of the layout stage that strict mode
escalates. They are escalated in the compiler, not in the layout, because they are findings that the author can fix and
that a controlled document must not publish (the placeholder looks like content in the PDF file, and a question mark
stands where the author wrote a character that no font has), and the text that does not fit a layer or the signer block
that is taller than a page (`PM0022`, which the compiler makes an error in strict mode with `ApplyStrictToLayout` like
those codes), while the other layout warnings (`PM0026` and `PM0027`, `PM0029`, `PM0031`, `PM0036`) are decided by the
content, and may be chosen knowingly. `PM0002` (an image that is not drawn and is written as its alternative text) is a
parser diagnostic, so the parser makes it an error in a strict project (its picture is lost); the layout stage has
nothing to escalate for it. `PM0004` and `PM0003` (raw HTML) stay warnings that strict mode does not escalate: the text
of the author is kept (the tag of a known element is dropped with its text kept, and the tag of any other name is
written as literal text), so nothing is lost and a strict build across many documents does not fail on HTML that a
reader can still read.

### Dependencies

- **MarkdownParser**: the document, the front matter, and the diagnostics of the sources.
- **ProjectSubsystem** (**ProjectLoader**, **DocumentMetadata**, **YamlReader**): loading a project, the metadata and
  PDF information, and the front matter of the parts.
- **ThemingSubsystem** (**ThemeLayers**, **ThemeBinder**, **Theme**): the theme that the options adjust.
- **NavigationSubsystem** (**LinkTargets**): the targets of links between files.
- **LayoutSubsystem** (**Paginator**, **FontLibrary**, **ImageLibrary**): the page layout, the shared fonts, and the
  pictures.
- **RenderingSubsystem** (**PdfRenderer**): the PDF bytes and the diagnostics of rendering.
- **DocumentModel**: the document, `Heading`, and `InlineText` (for the title and the generated parts).
- **PdfKit** (Shared Package): opening the finished file, the accessibility and PDF/A checkers, and the associated-file
  relationship.
- **FileScope** (Shared Package): reads the Markdown files and writes the PDF file through the scope of the caller, and
  reads the content of the document through the content resolver of the caller (a scope, files held in memory, an
  overlay, or a resolver of the caller's own) with the limits of the options; see *FileScope Integration Design*.

### Callers

Library users call the public methods; the command-line tool loads a project (or a list of files) through its own scope,
calls `Compile` with the project, and prints the diagnostics.
