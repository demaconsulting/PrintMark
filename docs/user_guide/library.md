# Library Usage

The `DemaConsulting.PrintMark` library does everything that the tool does, so an application can build documents without
starting a process. The tool is a thin command line over the same types.

## Compile a File

Create a `Scope` (a [FileScope](https://github.com/demaconsulting/FileScope) type, through which the library reads and
writes the files of this example; the content of a document can also come from a resolver that you provide, see
*Compile Text in Memory*), create a `PrintMarkCompiler` with the options you want, and call `Compile` with the Markdown
sources, the scope, and the PDF file to write:

```csharp
using System;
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

`MarkdownSource.FromFile` reads a file as UTF-8 text (a byte order mark is fine, a UTF-16 or UTF-32 file with one is
converted, and a file that is not clean text is reported as `PM0055` when it is compiled) and uses its path as the
source name. The output file is replaced,
and its missing folders are created. The scope writes the PDF file to a temporary file in that folder and moves it over
the destination only when the compilation and the write succeeded, so a failure leaves an existing file as it was and no
temporary file behind, and a symbolic link or hard link at the destination is replaced and never written through. The
pictures of the Markdown are read through the same scope, next to the Markdown file.

The overloads that write a file refuse to replace a file that the compilation read. A `FileReadLog` records the identity
of every file that a load and a compilation read (the project and the projects it imports, the Markdown files, the
metadata files, the theme files and the files they extend, the attachments, the files that fenced code blocks include,
the pictures and diagram data, the fonts), and `Compile(sources, scope, path)` and `Compile(project, scope, path)` throw
an `ArgumentException` that names the path, and write nothing, when the path is one of them, also through a link or a
hard link. Pass one log to `ProjectOverrides.ReadLog` and `CompileOptions.ReadLog` to ask the question yourself with
`log.Contains(scope, path)` before you write a file another way (a project that you load without a log keeps one of its
own for the overloads). The factories that read a file into a source (`MarkdownSource.FromFile` and `FromResource`,
`ThemeSource.FromFile` and `FromHostFile`) keep the identity of the file, so the log has it whichever scope writes the
output. A file that you read yourself (for example the text of a `MarkdownSource` or a theme from
`ThemeSource.FromStream` or from text) is yours to record with `log.Add(scope, path)`. The limits are the ones of the
tool (see *Paths and File Access*): the fonts installed on the machine, a resolver of your own that reports no real
path, a path that is replaced between the check and the write, and a file system that reports no file identity are not
covered.

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
var reads = new FileReadLog();
var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { ReadLog = reads });
byte[] pdf = new PrintMarkCompiler(new CompileOptions { ReadLog = reads }).Compile(project, out _);
if (!reads.Contains(scope, "out/book.pdf"))
{
    scope.WriteFile("out/book.pdf", pdf);
}
```

## Compile a Project

A project, which is a `printmark.yaml` or a Pandoc defaults file, is loaded first and compiled second. Loading reads
every file that the project names, through the scope, and collects the diagnostics of the contents of those files,
which are never thrown:

```csharp
using System;
using System.Collections.Generic;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();

var overrides = new ProjectOverrides
{
    Meta = new Dictionary<string, string> { ["version"] = "2.1" },
    Strict = true,
};
PrintMarkProject project = PrintMarkProject.Load(scope, "docs/user_guide/printmark.yaml", overrides);

if (project.HasErrors)
{
    foreach (Diagnostic diagnostic in project.Diagnostics)
    {
        Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code} {diagnostic.Source}:{diagnostic.Line}: {diagnostic.Message}");
    }

    return;
}

var compiler = new PrintMarkCompiler(new CompileOptions { CreationDate = DateTimeOffset.FromUnixTimeSeconds(1700000000) });

// Writes to the output of the project, or pass a path as the third argument
CompileResult result = compiler.Compile(project, scope);
```

`PrintMarkProject.LoadFiles` loads a list of Markdown files as one content part, so `ProjectOverrides` can apply theme
files and metadata to them. The `ProjectOverrides` class holds what the command line overrides: `Title`, `Author`, and
`Meta` (a dictionary of dotted paths), `Strict`, `SeverityOverrides` (codes to severities, see *Severity Overrides*),
`Output` (used literally), `OutputDirectory` (see below), `ThemeFiles`, `Themes` (themes given as text, see *Style a
Document from Text*), and `DefaultsFileBase` (`true` for the folder of a Pandoc defaults file, `false` for the working
folder, `null` to let the file decide; see *Importing Pandoc Defaults Files*). The project also offers `Metadata`,
`InputFiles`, `ResolvedOutputPath`, and `Diagnostics`. Compiling a project that has errors throws an
`InvalidOperationException`, so check `HasErrors` first. `Compile(project, stream)` and `Compile(project, out result)`
write to a stream and return bytes, like the overloads for sources.

`OutputDirectory` is the library counterpart of `--output-dir`: the `output` template of the project is expanded as
usual from the metadata (a field without a value is a `PM0012` error and `ResolvedOutputPath` is `null`) and the
result is joined to this folder instead of the folder of the project file. A project without `output` (a Pandoc defaults
file whose shared project sets none, or a list of Markdown files) has no file name for the folder to hold: the load has
a `PM0012` error, `ResolvedOutputPath` is `null`, and no name is invented from the title. The folder is chosen by the
host, so the loader does not confine it and it need not
exist, and the scope that writes the file (`Compile(project, scope)`) decides whether it may be written and creates the
missing folders. `Output` and `OutputDirectory` cannot both be set, and the folder must not be empty:
`Load` and `LoadFiles` throw an `ArgumentException` for either mistake.

```csharp
using var scope = Scope.Trusted();
var overrides = new ProjectOverrides
{
    OutputDirectory = "artifacts/documents",
    Meta = new Dictionary<string, string> { ["version"] = "1.2.3" },
};
PrintMarkProject project = PrintMarkProject.Load(scope, "docs/overview/definition.yaml", overrides);

// Below artifacts/documents, such as "artifacts/documents/10020001-1.2.3 Acme Widget Library Overview Rev A.pdf"
Console.WriteLine(project.ResolvedOutputPath);
if (!project.HasErrors)
{
    new PrintMarkCompiler().Compile(project, scope);
}
```

The diagnostics of loading are part of the `CompileResult` of a project, followed by those of the compilation. In a
strict project (`strict: true`, or `ProjectOverrides.Strict`) the warnings of loading are already errors, and so are an
unresolved link (`PM0006`) or anchor (`PM0028`) in its Markdown files and a picture or a layer image that is missing or
cannot be read (`PM0024`, `PM0025`, `PM0019`). Compiling Markdown sources without a project has
no strict switch: read the severity of each diagnostic and treat the warnings that you do not accept as errors, or set
`CompileOptions.SeverityOverrides` for the codes that you do not accept (see *Severity Overrides*).

### Signers and Revisions from Code

Signatory blocks and revision histories are parts of a project (`kind: signatories` and `kind: revisions`), and their
contents come from the metadata: the signers from the lists `author`, `reviewer`, and `approver`, and the revisions from
the list `revisions`. The part layout is in the help cards `signatures` and `revisions`. A host that generates the
document supplies the people through the metadata of the project, so either write them into the project file, or
change them when the project is loaded with `ProjectOverrides.Meta`, whose dotted paths address an item of a list that
the metadata holds (`approver.0.name` is the name of the first approver). An index equal to the length of the list adds
an item, and index 0 where the key holds no list creates a list with one item, so a project needs no placeholder
signer. A number on a map that already has that key is just the map key. Any other index cannot be applied: an index
past the end of a list, an index into a text, a number on a map that does not have that key, or an index
above 0 where nothing exists. The entry is ignored, an existing list or map is never replaced or changed, and the
warning `PM0037` names the path and the reason (an error in a strict project). The entries apply in the order of the
dictionary, so add an item before you set a later field of it:

```csharp
using System.Collections.Generic;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();

var overrides = new ProjectOverrides
{
    Meta = new Dictionary<string, string>
    {
        ["approver.0.name"] = "Sam Reed",
        ["approver.0.role"] = "Manager",
        // A project with three revisions gets a fourth: add the item first, then set its other fields
        ["revisions.3.version"] = "4.0",
        ["revisions.3.description"] = "Added by the build",
    },
};
PrintMarkProject project = PrintMarkProject.Load(scope, "release/printmark.yaml", overrides);
CompileResult result = new PrintMarkCompiler().Compile(project, scope);
```

`Title` and `Author` of the overrides replace the scalar `title` and `author` (an `author` list too), and they apply
after `Meta`.

## Choose What the Library May Touch

The library never reads or writes a file except through the `Scope` that you pass in, or the resolver that you give as
`CompileOptions.Resources` for the files that the content names (see *Compile Text in Memory*), and never uses the
working directory of the process. When a compilation has both, the resolver reads the content (the pictures, the files
that they name, and the fonts and images of themes) and the scope of the overload that writes a file is used only to
write the PDF destination. Drawing a diagram makes no temporary file or folder. The scope holds three choices, which
govern every file the library touches through it:

- the **base folder** that relative paths are resolved against (`Scope.Trusted()` takes the working directory once, and
  `Scope.Trusted(folder)` takes a folder that you name);
- the **link mode**: `LinkMode.Follow` (links are followed wherever they lead), `LinkMode.Within` (a link is followed
  only when its target is inside a root), or `LinkMode.Block` (every link is refused);
- the **roots**, the folders or single files that files must be in for `Within` and `Block`; each root must already
  exist as a regular file or a folder, otherwise creating the scope throws a `PathException`. A file root allows exactly
  that file, read-only. A root inside another is placed by file identity, and one that is reached through a link that
  the mode does not allow is refused when the scope is created (name the real path).

```csharp
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

// Read and write only below the "work" folder, and refuse every link
using var scope = Scope.Contained("/work", ["."], LinkMode.Block);

var compiler = new PrintMarkCompiler();
compiler.Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], scope, "build/guide.pdf");
```

A path that the scope refuses throws an `UnauthorizedAccessException` (a `PathAccessException`), and a malformed path an
`ArgumentException` (a `PathException`). You own the scope and dispose it when you are done. These are the same choices
as `--file-access` and `--allow-root` of the tool, see *Paths and File Access*.

A write through a contained scope follows the mode. A compilation that writes its PDF file to a name that is a symbolic
link replaces the link as a name with `Follow`, refuses it with `Block`, and with `Within` writes through to the file it
names when that file is under a folder root (the link stays). A file with more than one hard link is refused for a read
and for a write unless you set `ScopeOptions.AllowHardLinks`, a scope on a network share or a file system that is not
known to be local is refused unless you set `ScopeOptions.AcceptReducedGuarantees`, and a file name that is too long or
not valid is refused with every mode. The tool sets neither option.

## Compile Text in Memory

A `MarkdownSource` is a name and a text, so Markdown that you build or download needs no file. The `Compile` overload
with an `out` parameter returns the bytes of the PDF file, and a third overload writes to a stream:

```csharp
using System;
using System.IO;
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

The sources are compiled as one document in the order of the list, and each source needs a distinct name. The overloads
that take a stream or return bytes write no file. They read a file only through the resolver in
`CompileOptions.Resources` (the pictures that the Markdown names, the data file of a chart, the files that an SVG links
to or a diagram includes, the files that the Markdown links to, and the fonts and images that the `Themes` name), so
they need no scope for text and diagrams: with `Resources` left at its default of none they access no file at all, and a
figure whose picture is a file is replaced by text and reported (`PM0024`), while diagrams that are written in the
Markdown are still drawn. A diagram is written as vector graphics (paths and real text) with every resolver or with
none, in memory: no temporary folder and no file is made. An SVG file is a vector graphic too.

### The content resolver

The resolver is the whole file policy of the content. A `Scope` is a resolver (its roots and link mode decide), and
`MemoryResources` of DemaConsulting.FileScope is one that holds files in memory, so a document can be compiled with no
file on disk. The Markdown is given as `MarkdownSource` values
(`MarkdownSource.FromResource(resources, "docs/guide.md")` reads one through a resolver, and its `Name` is then the
location of the file, so the pictures that it names are looked for next to it), the pictures are in the resolver, and
the PDF is bytes or a stream:

```csharp
using System;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

// Everything the document names is held in memory; no file is read or written
var svg = """<svg xmlns="http://www.w3.org/2000/svg" width="40" height="20"><rect width="40" height="20" fill="#369"/></svg>""";
var resources = new MemoryResources()
    .Add("docs/guide.md", "# Guide\n\n![A blue bar](images/bar.svg){width=40%}\n")
    .Add("docs/images/bar.svg", svg);

var options = new CompileOptions { Resources = resources, ResourceLimits = new ResourceLimits(1024 * 1024) };
var source = MarkdownSource.FromResource(resources, "docs/guide.md");
byte[] pdf = new PrintMarkCompiler(options).Compile([source], out CompileResult result);
Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
```

To read the pictures beside your Markdown files, give a scope instead (a scope is a resolver):

```csharp
using System.IO;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
var compiler = new PrintMarkCompiler(new CompileOptions { Resources = scope });

// The picture of ![Pipeline](pic.png) in docs/guide.md is read from docs/pic.png through the scope
using var stream = new MemoryStream();
compiler.Compile([MarkdownSource.FromFile(scope, "docs/guide.md")], stream);
```

These rules apply to the resolver:

- **Priority.** `Resources` wins over the scope of the `Compile(sources, scope, path)` overload (that scope then only
  writes the PDF file), and that scope wins over `ImageScope`, which is superseded by `Resources` and still works
  (it is not obsolete). A project reads through its own scope, so these options apply to compilations without a
  project.
- **Overlay order.** To serve some files from memory and the rest from a scope, put the memory first:
  `memory.Overlay(scope)`. A `MemoryResources` layer on top passes an absolute path, or a path that leaves its folder
  with `..`, on to the scope below. `scope.Overlay(memory)` does not: the refusal of a scope is final, and the memory is
  never asked. PrintMark never builds an overlay for you.
- **Limits.** `ResourceLimits` bounds every resource that is read through the resolver: 16 MiB for each resource and no
  limit on the number by default. A resource over the limit is refused and reported with that reason, and a negative
  value throws an `ArgumentOutOfRangeException` when the compiler is created.
- **What a picture may read.** A reference that a picture makes starts at the folder of that picture (the folder of the
  Markdown file for a diagram in a fence): the data file of a Vega-Lite chart, the file that a PlantUML or OpenSCAD
  diagram includes, and the file that an SVG links to (`<image href>`, a nested SVG). They are read through the same
  resolver, so the resolver is the policy. A file inside the roots of a confined scope is read, and a file outside them,
  or behind a link that the mode refuses, is refused. A trusted scope has no roots and follows everything, so it reads
  any file that an SVG or a diagram names, as it reads `![](/absolute/file.png)`. A confined scope is how you keep a
  document from reading what it should not.
- **Refusals.** A refused picture, or a refused link of a picture or SVG, is `PM0024` with the reason of the resolver;
  a refused data file or include of a diagram is `PM0026` with the reason (an error in a strict project). The picture
  is drawn without a file that it links to. The search for a picture (next to the Markdown file, then the resource
  folders, then as written) goes on past a file that is missing, and stops at the first refusal.
- **Pixels.** An SVG that links to a picture is one vector drawing that holds the picture as an image when the file is
  read (nothing is reported); a link that is refused or missing is `PM0024`, and the SVG is then drawn as pixels
  (`PM0038`).
- **Projects.** `PrintMarkProject.Load` takes a `Scope` and has no resolver overload: a project reads every file through
  its own scope, so only the compilation of plain sources is fully in memory.

## Style a Document from Text

A theme is YAML, and a host that generates its documents often has it in memory. A `ThemeSource` is a theme file held
as a name and a text (the YAML of a theme file, which starts with `printmark-theme: 1`). The name is the `Source` of
every diagnostic of the theme. The text can come from a string, a stream, or a file:

```csharp
using System;
using System.IO;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
using Stream themeStream = File.OpenRead("brand.theme.yaml");

var brand = new ThemeSource("brand-theme", """
    printmark-theme: 1
    page-templates:
      default:
        size: a4
    """);
ThemeSource fromStream = ThemeSource.FromStream("stream-theme", themeStream);
ThemeSource fromFile = ThemeSource.FromFile(scope, "themes/brand.theme.yaml");

// Plain Markdown: the themes are layered in list order above the built-in theme
var compiler = new PrintMarkCompiler(new CompileOptions { Themes = [brand, fromStream, fromFile] });
byte[] pdf = compiler.Compile([new MarkdownSource("guide.md", "# Guide")], out CompileResult result);

// A project: the same themes, in the overrides that the project is loaded with
PrintMarkProject project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Themes = [brand] });
```

The two lists differ because the theme and the fonts of a project are loaded with the project. `CompileOptions.Themes`
is for a compilation of Markdown sources and is not used when a project is compiled; `ProjectOverrides.Themes` is for a
project. A theme source follows the rules of a theme file:

- **Order.** A later theme wins over an earlier one for the keys they share, and the keys that a theme does not mention
  survive. For plain Markdown the order is the built-in theme, then the themes in list order, then `PageSize`,
  `Justify`, and `NumberHeadings` of the options. For a project it is the built-in theme, the theme files of the
  project, the `ThemeFiles` and then the `Themes` of the overrides, the heading numbering, the `overrides` key of the
  project file, then the options. This order is fixed: a `ThemeSource` (also one made with `ThemeSource.FromFile`)
  always comes after the theme files of the project and the `ThemeFiles` of the overrides, so it cannot be placed
  between two of them. Among the `Themes` themselves, and for plain Markdown, the list order decides.
- **Resources.** The fonts and the images of the page templates that a theme names are looked for in its `BaseFolder`
  (`new ThemeSource(name, text) { BaseFolder = "assets" }`; the base folder of the scope by default, and the folder of
  the file for `FromFile`), then on the resource path of a project. Every read goes through the resolver of the
  compilation: `CompileOptions.Resources`, else the scope of the `Compile(sources, scope, path)` call, else
  `CompileOptions.ImageScope`, and for a project the scope that it was loaded with. A theme that brings its own assets
  (for example in a `MemoryResources`) sets `ThemeSource.Resources`; its `BaseFolder` is then a location in that
  resolver, and the font files and images are read from there, with the resolver of the compilation below it. A resolver
  that is not a `Scope` cannot list folders, so a template image with a field in its path (`{part.hero}`) is looked for
  in `BaseFolder` only. A file that the resolver refuses or that is not found is reported as `PM0018`
  (font) or `PM0019` (image), and the document is still produced. With no resolver at all a font or an image file cannot
  be read, which is reported the same way.
- **Problems.** A theme that is invalid YAML, lacks the header, is not a map, is empty, or extends anything but
  `default` is a `PM0012` error that names the theme; that theme is skipped and the others still apply. An unknown key
  is a warning with the line. In a project an error makes `HasErrors` true. To use a theme that extends another file,
  give that file in `ProjectOverrides.ThemeFiles`.
- **Attachments.** A project that sets `attachments.project-files` embeds its theme files by path, so a theme source
  that has no file (made from text or from a stream) is not embedded; one made with `ThemeSource.FromHostFile` is.

## Host Inputs: a Theme and a Project outside the Content Folders

The scope that you pass in decides what the content of a document may read. The theme and the project file are often
chosen by whoever runs the build, and a document cannot name them, so they need not lie in the folders that confine the
content. Give them a second, host scope. This is the one deliberate relaxation of confinement in the library, and it is
safe because a document cannot name a host input and a theme can read only the folder of its own file:

```csharp
using System;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var host = Scope.Trusted();
using var content = Scope.Contained(host.BaseDirectory, ["docs"]);

// The theme, with the fonts and images beside it, is read through the host scope; the project too
var overrides = new ProjectOverrides { Themes = [ThemeSource.FromHostFile(host, "themes/company.theme.yaml")] };
PrintMarkProject project = PrintMarkProject.Load(host, content, "build/printmark.yaml", overrides);
if (!project.HasErrors)
{
    new PrintMarkCompiler().Compile(project, out CompileResult result);
    Console.WriteLine($"{result.PageCount} pages");
}
```

- **Which scope reads what.** `PrintMarkProject.Load(host, content, path, overrides)` reads the project file through the
  host scope and everything that it names (the Markdown files, the metadata files, the `theme` list, the attachments,
  and the pictures) through the content scope, so a project file cannot widen what a build may read. Both scopes must
  have the same base folder (an `ArgumentException` otherwise). `Load(scope, path, overrides)` is
  `Load(scope, scope, ...)`.
- **A host theme.** `ThemeSource.FromHostFile(host, path)` reads the theme file through the host scope, and a file that
  cannot be read is a `PM0012` error when the theme is applied, not an exception. The theme may `extends` other theme
  files, read through the host scope too. The fonts, the images of the page layers, and the background images that it
  names are read from the folder of the theme file that names them, and from nowhere else: not the `resource-path`, and
  not through a `..` or a link that leaves the folder (`PM0018` for a font, `PM0019` for an image). The pictures of the
  document never use them, so a Markdown file that names a file in the theme folder is still refused by the content
  scope.
- **Lifetime.** Keep the host scope open for as long as the project or the compilation that uses the theme runs: the
  fonts and images of a theme are read while the pages are laid out.

A project given as text is not offered: the project is tied to its folder (the output name, the link root, and the files
that it names). A host that builds a project from generated YAML writes it into the folder of its scope.

## Attach Data from Memory

A host that produces a document and a machine-readable record together (a JSON file, a data set, the source of a chart)
often holds the record in memory. Give it as an `AttachmentSource` in `CompileOptions.Attachments`, and it travels
inside the PDF file as a PDF/A-3 associated file, with no temporary file:

```csharp
using System;
using System.Text;
using DemaConsulting.PrintMark;

var record = new AttachmentSource("record.json", Encoding.UTF8.GetBytes("{\"id\": 42}"))
{
    MediaType = "application/json",
    Description = "Machine-readable record",
    Relationship = AttachmentRelationship.Data
};

var options = new CompileOptions
{
    PdfA = PdfALevel.A3u,
    CreationDate = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero),
    Attachments = [record]
};
var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("report.md", "# Report")], out CompileResult result);
Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
```

- **Making a source.** `new AttachmentSource(name, bytes)` copies the bytes, so the array can be reused or changed
  afterwards and one source can be shared by any number of compilations and threads. `AttachmentSource.FromStream(name,
  stream)` reads the rest of a stream and leaves it open; `AttachmentSource.FromFile(scope, path, name)` reads a file
  through your scope (the scope decides, and a refusal throws) and names the attachment by the file name unless you give
  a name. The bytes are read when the source is made, so a compilation does no input or output for them. A source made
  from a file keeps the identity of the file, so a `ReadLog` makes a build refuse to overwrite it with the output.
- **Name, media type, description, relationship.** The name is a relative path of names inside the PDF file
  (`data/record.json`; a backslash is written as a slash). The media type is `type/subtype` without parameters (RFC 6838
  names: letters, digits, and `!#$&^_.+-`), written in lower case; without one it comes from the extension of the name
  (`application/octet-stream` for an unknown extension), as for a file of a project. The relationship is `Supplement`
  unless you set `Unspecified`, `Source`, `Data`, or `Alternative`. The attachments take no `ResourceLimits`: the bytes
  are in your memory already.
- **Order and duplicates.** The file gets the Markdown sources first (when `AttachSources` or the project asks for
  them), then the files of the project, then your list in list order. The first file that has a name keeps it. A later
  entry whose name is taken is left out and reported as `PM0058`, which says what holds the name.
  `AttachSources = false` does not suppress the list: a non-empty list is itself the request. The list works with plain
  Markdown and with a loaded project.
- **Problems are diagnostics.** A name that is rooted or has a drive, a `.` or `..` or empty part, a colon, or a control
  character, a media type that is not valid, or a used name leaves that entry out and reports `PM0058`, an error by
  default with the name as given as its `Source`. The PDF file and the other attachments are still produced. Because a
  PDF/A-3 file that lacks the record that was meant for it should not pass unnoticed, the code is an error; a host that
  accepts the loss sets it in `SeverityOverrides`. Only mistakes of the program throw: a name that is null, empty, or
  white space, and a relationship that is not defined.
- **Reproducible.** Every attachment gets the document date (`CreationDate`, else the `date` of the metadata, else
  1970-01-01 with the note `PM0033`), the order is the list order, and nothing reads the clock, so equal input gives
  equal bytes whichever array the bytes came from. With `PdfA` the finished file is checked for PDF/A-3 and PDF/UA like
  every other file; an attached PDF file is checked too, so one that does not conform can raise `PM0034`.

## Custom Properties from the Host

A host that knows a fact about the document (the digest of a data set, a build number, a document number that its
database assigned) gives it as a custom property. The facts are written to the XMP metadata of the PDF file, where a
program reads them by name, and a reader program uses the PDF library for that (`FindXmpProperty` and `GetXmpProperties`
of `DemaConsulting.PdfKit`):

```csharp
using System;
using System.Collections.Generic;
using DemaConsulting.PdfKit;
using DemaConsulting.PrintMark;

var options = new CompileOptions
{
    CustomProperties = new Dictionary<string, string>
    {
        ["DocNumber"] = "QR-2026-014",
        ["Digest"] = "sha256:9f2c5a"
    },
    CustomPropertiesInInfo = true
};
var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("report.md", "# Report")], out CompileResult result);

using var document = PdfDocument.Open(pdf);
Console.WriteLine(document.FindXmpProperty(CompileOptions.DefaultCustomPropertyNamespace, "Digest"));
Console.WriteLine($"success: {result.Success}");
```

- **The options.** `CustomProperties` is a dictionary from a name to a text. It is copied when it is set, so a change
  afterwards has no effect, and a null dictionary, name, or value is refused with an exception.
  `CustomPropertyNamespace` and `CustomPropertyPrefix` set the XMP namespace and prefix (the defaults are
  `CompileOptions.DefaultCustomPropertyNamespace` and `printmark`), and `CustomPropertiesInInfo` asks for the copy to
  the Info dictionary (or switches it off when the document's front matter asks for it). They work with plain Markdown
  and with a loaded project.
- **Literal values.** The value of the host is written exactly as given: braces are never expanded, so a digest or a
  text with braces is not reinterpreted (only a line break is written as a line feed). The values in the front matter
  are field templates instead, see *Custom Properties* in the chapter on metadata.
- **The host wins.** The front matter and the project metadata can give facts as well (the key `custom-properties`). A
  fact of the host replaces the fact of the content with the same name, and the namespace, the prefix, and the copy of
  the host win over the block. A name of the host that is not valid still keeps the content from supplying that name, so
  a document cannot replace a value that the build tried to control.
- **Problems are diagnostics.** A name that is not an XML name without a colon (or has more than 127 bytes in UTF-8), a
  value with a control character or more than 4,096 characters, a namespace or prefix that cannot be used, or more than
  256 facts leaves the fact out (for a namespace or prefix, all facts) and reports `PM0059`, an error by default, so a
  build that fails on errors does not publish a file without the fact; a host that accepts the loss sets the code in
  `SeverityOverrides`. A copy that cannot be written to the Info dictionary (a standard key, or a PDF/A-4 file) is the
  warning `PM0060`, and the fact stays in XMP. Only a mistake of the program throws.
- **Reproducible, and before any signature.** The facts are written in alphabetical order of the name (upper case before
  lower case), so the order of your dictionary never changes the bytes, and nothing reads the clock or the machine. They
  are written with the rest of the metadata, so a file that you sign afterwards keeps them; a fact that you add to a
  signed file would break the signature.

PDF/A-3 keeps its claim with custom properties (the extension schema that PDF/A requires for them is written with each
fact), also with the copy to the Info dictionary. PDF/A-4 allows only the modification date in that dictionary, so a
file of that part has its facts in XMP only. The library writes PDF/A-3 only (`PdfALevel`), so the rule for PDF/A-4 is
in place for a later release.

## Compile Options

`CompileOptions` holds the choices of a compilation. Every one is optional and has a default that gives a complete,
readable document:

| Property | Default | Meaning |
| ----------------- | ------------------------------------- | ----------------------------------------------------- |
| `Title` | front matter, else first heading, else first source name | Title for the metadata and the running header |
| `Author` | the front matter or the project, else none | Author for the metadata |
| `Subject` | the front matter or the project, else none | Subject for the metadata |
| `Keywords` | empty | Keywords for the metadata |
| `Language` | `en-US` | Language tag of the text, for screen readers |
| `PageSize` | the theme (US Letter) | `PageSize.Letter` or `PageSize.A4`; replaces the size of every theme |
| `Justify` | the theme (off) | `true` or `false` overrides every theme |
| `NumberHeadings` | the project and theme (off) | `true` or `false` overrides them |
| `CreationDate` | none | Creation date to record, to the whole second, with its offset; none leaves it undated |
| `ModificationDate` | the creation date | Modification date to record; needs no creation date |
| `DocumentId` | from the content | First part of the file identifier: 32 hexadecimal digits |
| `CompressStreams` | `true` | Compress the streams; `false` gives a larger file, the same on every .NET runtime |
| `Resources` | none | The resolver (a `Scope` or `MemoryResources`) for the files that the content names |
| `ResourceLimits` | 16 MiB for each resource | Limits for every resource read through `Resources` |
| `ImageScope` | none | Superseded by `Resources`: the scope for picture files |
| `Themes` | empty | Themes given as text, layered above the built-in theme; plain Markdown only |
| `LinkBaseUrl` | none | The base address for links to files outside the document; wins over the project |
| `PdfA` | the project (none) | `PdfALevel.A3a`, `A3b`, `A3u`, or `None`; overrides the project |
| `AttachSources` | the project (off) | `true` embeds the Markdown sources; overrides the project |
| `Attachments` | empty | Files held in memory, embedded as PDF/A-3 associated files; see *Attach Data from Memory* |
| `FallbackFonts` | empty | Fonts in memory for characters no bundled font has; see *Fallback Fonts from the Host* |
| `CustomProperties` | empty | Named facts written to the XMP metadata; see *Custom Properties from the Host* |
| `CustomPropertyNamespace` | the block, else the PrintMark one | XMP namespace of the custom properties |
| `CustomPropertyPrefix` | the block, else `printmark` | XMP prefix of the custom properties |
| `CustomPropertiesInInfo` | the block (off) | `true` also copies the facts to the Info dictionary |
| `UseSystemFonts` | `false` | `true` lets an installed font draw a character that no other font has; see below |
| `SeverityOverrides` | empty | Codes to severities, see *Severity Overrides* |

Without a title, the compiler uses the `title` of the front matter of the sources, then the text of the first level-1
heading, then the name of the first source without its
folder and extension (`docs/guide.md` gives `guide`), then `Untitled`. The options win over the metadata. The
metadata fills the title, author, subject, keywords, and language that the options leave unset: when a project is
compiled it is the metadata of the project (which includes the front matter), and when plain sources are compiled it is
their YAML front matter, read the same way (a broken block is a warning, and a language that is not a language tag is an
error). The options are set when
the object is created, and the keyword list is copied at that moment, so one instance can be shared and a list that you
change later has no effect. The PDF title is the `Title` option, else (and also in the `Title` of
`ProjectOverrides`, which wins too) the `pdf-title` template of the metadata, else the title above; see *Metadata and
Fields*. The `Author`, `Subject`, and `Keywords` options likewise win over the `pdf-author`, `pdf-subject`, and
`pdf-keywords` templates of the metadata, which win over the `author`, `subject`, and `keywords` keys.

### Reproducible Output

PrintMark reads no clock, machine, user, time zone, culture, working folder, or random value, and writes the file in a
fixed order, so one PrintMark version (with the package versions it was built with) gives the same bytes for the same
sources and options on every run, machine, and operating system, and on one .NET runtime. Across .NET runtimes the bytes
are the same only with `CompressStreams = false`, because runtimes can compress the same streams differently. Across
PrintMark versions, and with `UseSystemFonts`, the bytes are not promised to be the same. The files of `Attachments`
keep the promise: they get the document date and are embedded in list order. So do the fonts of `FallbackFonts`: they
are input, so the same fonts give the same bytes on every machine. `CreationDate`, `ModificationDate`, and
`DocumentId` fix the fields that a host that stores and seals documents wants to control; the tests pin the SHA-256
digest of such an uncompressed file on Windows, Linux, and macOS, on .NET 10 and .NET 11:

```csharp
using DemaConsulting.PrintMark;

var options = new CompileOptions
{
    CreationDate = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero),
    ModificationDate = new DateTimeOffset(2026, 3, 2, 8, 30, 0, TimeSpan.Zero),
    DocumentId = "0123456789ABCDEF0123456789ABCDEF",
    CompressStreams = false
};
var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("note.md", "# Note\n\nText.\n")], out _);
```

A date keeps its offset, so the same instant with another offset is another file. Without `DocumentId` both parts of the
file identifier come from the content; with it the first part is yours and the second still comes from the content.
`DocumentId` is checked when the compiler is created. A project file has no key for these values and `ProjectOverrides`
no counterpart: they belong to one build, and every compilation of a loaded project follows the options of its compiler.
See *Reproducible Output* in *PDF Output* for the full statement, and the help card `project/determinism`.

### Fallback Fonts from the Host

The bundled fonts have no CJK ideographs, kana, or Hangul. A theme that ships a font names it in
`typography.fallback-fonts`, and the font file is read through the content scope (`CompileOptions.Resources` or the
project scope). A program with no theme folder to put a font next to (a web server, for example) gives the bytes of a
font in `CompileOptions.FallbackFonts` instead. A `FontSource` is made from bytes (`new FontSource(name, bytes)`), from
a stream (`FontSource.FromStream(name, stream)`, read to the end, the stream stays open), or from a file that the
host reads through its own scope (`FontSource.FromFile(scope, path)`, which also records the file so that an output
cannot replace it). The bytes are copied when the source is made, so one source can be given to any number of
compilations and threads. The compiler loads the fonts once, on its first compilation, and the option applies to
compilations of Markdown sources and of a loaded project alike.

```csharp
using DemaConsulting.PrintMark;

using var stream = File.OpenRead("NotoSansJP-Regular.ttf");
var options = new CompileOptions { FallbackFonts = [FontSource.FromStream("NotoSansJP-Regular.ttf", stream)] };
var pdf = new PrintMarkCompiler(options).Compile(
    [new MarkdownSource("note.md", "Japanese \u65E5\u672C\u8A9E and Chinese \u4E2D\u6587.\n")],
    out var result);
Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
```

- **Order.** A character is drawn with the first font that has it: the face of its style, the bundled fonts, the
  `typography.fallback-fonts` of the theme (in the order of the theme), the fonts of `FallbackFonts` (in list order),
  the installed fonts (only with `UseSystemFonts`), and at last a question mark (`PM0035`). Text that the bundled and
  theme fonts cover is drawn as it is without the option (the same bytes), and the Latin text keeps the font of its
  style. A font that draws nothing is not embedded.
- **Not content.** The content scope never reads these fonts, so a font file that a document names cannot reach them,
  and a host font is not a family that a theme, a `font-family` of an SVG, or a style can select by name. It draws only
  what nothing before it has.
- **Families.** Fonts that declare the same family name (a regular, a bold, and an italic file) make one stage, in which
  the face that best matches the weight and slant of the text is used; list the files of a family together. The weight
  and slant come from the font file. Use a separate file for each face: a font collection is not supported.
- **Output.** The same fonts give the same bytes on every machine. A font is embedded as a subset with the text mapping
  (ToUnicode) of the characters drawn, so the text can be searched and copied, and the file stays valid PDF/UA and
  PDF/A-3 (levels a, b, and u). A font whose license forbids subsetting is embedded whole (an information note); one
  whose license forbids embedding cannot be used.
- **Problems.** A font that cannot be used (empty content, a collection, a damaged file, a feature that the PDF library
  does not support, a license that forbids embedding, or more than `ResourceLimits.MaxBytes`, 128 MiB when no limit is
  set) is reported as `PM0018` (an error) with the name of the `FontSource`, in every compilation of the compiler, and
  is left out; the PDF file is still produced. The characters that only that font had are then reported as `PM0035`. The
  message of `PM0035` names the fonts of the compilation and the option only when the host gave fonts.

The text of a picture that the diagram tool draws as pixels (`PM0038`) does not use these fonts yet; that waits for a
release of CanvasNet that accepts the fonts of the caller (deferred: issue #82). Vector pictures, diagrams, and SVG text
use them like the text of the page.

### Installed Fonts

`UseSystemFonts` is off by default: no installed font is consulted, and the output is the same on every machine. A
character that no bundled and no theme font has (a CJK ideograph, a Hangul syllable, a Thai letter) is then replaced by
a question mark and reported as `PM0035`, whose message suggests, first, naming a font in `typography.fallback-fonts` of
the theme (the font is read through `CompileOptions.Resources` or the project like any font of a theme, so the output
stays the same on every machine; see *Fallback Fonts* in *Themes*), or giving the bytes of a font in
`CompileOptions.FallbackFonts` (see *Fallback Fonts from the Host*), and then the option. With `UseSystemFonts = true`,
an installed font that may be embedded in a PDF file draws such a character, and only such a character: the bundled
fonts and the fonts of the theme (also its fallback fonts) still decide everything they have, so a document that they
cover gives the same bytes with and without the option. Each installed font that was used is reported once as
`DiagnosticCodes.SystemFontUsed` (`PM0046`, severity `Info`, never an error in a strict project), with the family, the
file name, and the characters, because the document now depends on the machine that builds it. A character that no
installed font has stays `PM0035`.

```csharp
using DemaConsulting.PrintMark;

var compiler = new PrintMarkCompiler(new CompileOptions { UseSystemFonts = true });
var pdf = compiler.Compile([new MarkdownSource("note.md", "Example: \u4E2D\u6587\n")], out var result);
foreach (var note in result.Diagnostics.Where(d => d.Code == DiagnosticCodes.SystemFontUsed))
{
    Console.WriteLine(note.Message);
}
```

The option is a choice of the compilation and not of a project, so `ProjectOverrides` has no counterpart: it applies to
a compiler that compiles Markdown sources and one that compiles a loaded project alike, because the machine that builds
the document is the business of whoever runs the build (as for `Strict` and the PDF/A level of a host). The font folders
of the operating system are read directly, not through the `Scope` or `Resources` of the compilation. Text is drawn
character by character without shaping or right-to-left reordering, so the option suits an occasional CJK, kana, or
Hangul character better than Arabic, Thai, or Indic text. The previous plan of a bundled CJK font package (the issue
demaconsulting/Fonts#5) is superseded by this opt-in route.

## The Result and Diagnostics

`Compile` returns a `CompileResult` with the `PageCount`, the `Diagnostics`, and `Success`, which is `false` when a
diagnostic has the severity `Error`. A `Diagnostic` has a `Severity` (`Info`, `Warning`, or `Error`), a stable `Code`
such as `PM0013`, a `Message`, and, where it applies, the `Source` name and the `Line` of the text that caused it. Match
on the `Code` rather than on the message text, see *Diagnostics*.

### Match on the Code Constants and Read the Catalog

`DiagnosticCodes` has one public constant for each code (`DiagnosticCodes.UnsupportedLinkTarget` is `"PM0006"`), so a
host compares a code without writing its text. The promise is that a code is never renumbered, never reused for another
kind of problem, and never removed; a retired code (`PM0008`, `DiagnosticCodes.UnencodableCharacter`) stays defined and
is marked `[Obsolete]`, and a new code is added at the end. `DiagnosticCatalog.All` lists every code as a
`DiagnosticInfo`, in ordinal order, with the `Name` of its constant, its `DefaultSeverity` (the severity that a
diagnostic of the code usually has), `EscalatesInStrict` (a warning of the code is an error in a strict project), a
one-line `Summary`, and `IsRetired`. `DiagnosticCatalog.Find(code)` returns the entry, or `null` for a code that
PrintMark does not define, and `Contains(code)` tells whether it exists. The catalog only describes; it changes no
behavior. What raises each code and how to fix it is the help card `errors/codes`.

```csharp
using System;
using System.Linq;
using DemaConsulting.PrintMark;

var compiler = new PrintMarkCompiler();
compiler.Compile([new MarkdownSource("doc.md", "See [other](other.md).\n")], out var result);

// Decide by the constant, and describe by the catalog
foreach (var diagnostic in result.Diagnostics)
{
    var info = DiagnosticCatalog.Find(diagnostic.Code);
    Console.WriteLine($"{diagnostic.Code} {info?.Name}: {info?.Summary}");
}

bool brokenLink = result.Diagnostics.Any(d => d.Code == DiagnosticCodes.UnsupportedLinkTarget);

// The codes that a strict build turns from warnings into errors
foreach (var info in DiagnosticCatalog.All.Where(i => i.EscalatesInStrict))
{
    Console.WriteLine($"{info.Code} {info.Name}");
}
```

A compilation never fails because of the content of the Markdown. Markdown has no syntax errors, and constructs that
PrintMark cannot render are replaced by readable text and reported as diagnostics. The file is still produced when
`Success` is `true`; when it is `false` the caller decides what to do with the bytes, and the tool writes nothing.

### Severity Overrides

An override sets the severity of every diagnostic of one code, so that a host decides what fails its build code by code
instead of all or nothing. `CompileOptions.SeverityOverrides` is a dictionary from code to `DiagnosticSeverity`, and so
is `ProjectOverrides.SeverityOverrides`, which a loaded project remembers for the load and for every compilation of it;
a project file can raise a code with its `severity` key, but cannot lower one (see below). The dictionary is copied when
it is set, and a code that is not in `DiagnosticCatalog` makes the compiler (or the load) throw `ArgumentException`, so
that a typo does not silently do nothing (`DiagnosticSeverity` has no level that hides a diagnostic: lower it to `Info`
and filter).

```csharp
using System;
using System.Collections.Generic;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

// A strict build that accepts a missing glyph as a warning and fails on a broken word
var overrides = new ProjectOverrides
{
    Strict = true,
    SeverityOverrides = new Dictionary<string, DiagnosticSeverity>
    {
        [DiagnosticCodes.MissingGlyph] = DiagnosticSeverity.Warning,
        [DiagnosticCodes.TableTooNarrow] = DiagnosticSeverity.Error
    }
};
using var scope = Scope.Trusted();
var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
if (!project.HasErrors)
{
    new PrintMarkCompiler().Compile(project, scope);
}
```

The rules are the same as for the command line:

- For one code the last layer that names it wins: the severity that the stage reports (with strict mode), the `severity`
  key of the project file, `ProjectOverrides.SeverityOverrides`, then `CompileOptions.SeverityOverrides`. The two
  dictionaries are the host's choice and may set any level. The `severity` key of the file is content, so it may only
  raise a code: it never takes one below the level that the stage gives it (strict mode included), with or without
  `ProjectOverrides.Strict` (the refused entry is reported once as the note `PM0057`,
  `DiagnosticCodes.SeverityOverrideRefused`, which names the code and the level that stays), and a compiler that
  compiles a project keeps that rule. The `strict: true` of the file still raises as before.
- An override beats strict mode in both directions, for the code it names only. With `Strict = true`, a `MissingGlyph`
  override of `Warning` keeps a missing glyph a warning, and a `TableTooNarrow` override of `Error` fails on a broken
  word that strict mode alone would leave a warning. A code without an override follows strict mode as before.
- The override is applied after every stage, to every diagnostic of the code, so `CompileResult.Success`,
  `PrintMarkProject.HasErrors`, and the `Diagnostic.Severity` that the host reads all follow the final level. It changes
  the level only: the fallback that was applied (the `?` of a missing glyph, the broken word) is still applied.
- An error that is found while a project is loaded is never lowered (by the host or by the file), because a project with
  an error is not compiled and
  the error may stand for a model that is missing; a warning or a note of loading that is raised to `Error` makes
  `HasErrors` true, so `Compile` throws `InvalidOperationException`. An error after the load can be lowered: the file is
  still produced.
- `CompileOptions.SeverityOverrides` is also applied to the diagnostics of loading that a compilation of a project
  carries, so it can raise one of them in the result (the project was already loaded and is still compiled).
- A project file may name a code that only a later release defines, so there it is a `PM0012` warning (an error in
  strict mode) and the entry is ignored.

## Error Handling

Misuse of the API is a programming error and throws before anything is written:

```csharp
using System;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
var compiler = new PrintMarkCompiler();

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
`UnauthorizedAccessException`. A project with errors throws an `InvalidOperationException` when it is compiled.

## Help Cards

The library embeds the same help cards that `printmark help` prints, so an editor, an agent, or your own tool can serve
them. Every key of a theme is documented in the `theme` cards, each with a working example (most compile; the ones that
need font or picture files, or that exclude each other, are checked by binding them as a theme). The static class
`PrintMarkHelp` (namespace `DemaConsulting.PrintMark.Help`) exposes them:

| Member | Meaning |
| ------------------------------- | ------------------------------------------------------------------------------ |
| `PrintMarkHelp.Source` | The `HelpSource` of the cards, named `printmark-library`, to add to your own catalog |
| `PrintMarkHelp.Catalog` | A ready `HelpCatalog` of the library cards alone; it is built once and shared |
| `PrintMarkHelp.Configure(builder)` | Adds the source and the closed vocabulary of tags to the builder you own |
| `PrintMarkHelp.RootIds` | The ids of the root topics, in the order a host lists them |
| `HelpTags` | The closed vocabulary of tags, described below |

The cards say nothing about a command line, so every host can serve them, and the numbers they state (the limits of the
YAML reader, the nesting depth, and the like) are read from the constants of the code. The tags of `HelpTags` are the
areas `markdown`, `project`, and `theme`, and the scopes `authoring`, `design`, `diagnostics`, `limits`, `hosting`, and
`file-access`. Every card has a scope tag, so a
host shows the cards that fit it by filtering on tags:

```csharp
using System;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.PrintMark.Help;

// The cards of the library alone
HelpCatalog catalog = PrintMarkHelp.Catalog;
Console.WriteLine(catalog.Render(catalog.Find("errors/codes")!));

// A view without the cards about what a host controls
HelpCatalog authoring = catalog.Filter([HelpTags.Authoring], [HelpTags.Hosting]);

// The cards of the library next to the cards of your own, which can link to a library card by its id
HelpSource mine = HelpSource.FromAssembly(typeof(Program).Assembly).Imports(PrintMarkHelp.Source);
HelpCatalog both = HelpCatalog.Create(builder => PrintMarkHelp.Configure(builder).AddSource(mine));
```

A card of yours may extend a library card with an overlay (`extends: project`), as the `printmark` tool does to add its
command line. The complete examples in the cards are compiled by the tests of the library, so what the cards show is
what the compiler accepts.

`HelpSource.FromAssembly` reads the cards that your own project embeds, which needs two things. Your project must
reference the `DemaConsulting.HelpCards` package directly: its MSBuild targets embed the `Help` folder of a project that
has the reference itself, and the reference that you reach through `DemaConsulting.PrintMark` embeds nothing, so your
assembly would hold no cards. The source also needs a name: put a `_source.md` file with a `name:` line
(`name: my-host`) in the `Help` folder, or call `.WithName("my-host")` on the source; a source without a name makes
`HelpCatalog.Create` fail. Cards that you hold in memory need neither: `HelpSource.FromFiles` takes a dictionary of file
names and texts (including `_source.md`).

The cards are the authoritative reference for the theme keys, the Markdown extensions, the project schema, the metadata
keys, and the diagnostic codes, so look a topic up there instead of guessing: `catalog.Find("project")`,
`catalog.Search(...)`, and `catalog.Render(card)` read them from code, and `printmark help`, `printmark help <topic>`
(for example `printmark help errors/codes`), and `printmark help --search <words>` print the same cards.

## Cancel a Compilation and Show Progress

A host that runs the library in its own process (an editor, a build service, a preview) can stop a load or a compilation
that nobody waits for any more, and can show where a long compilation is. Every signature of earlier versions is kept as
it was, so a program that was built against an earlier version keeps working without a rebuild; the cancellation and the
progress are new overloads. `PrintMarkProject.Load` and `LoadFiles` have an overload that ends with the
`ProjectOverrides` (pass `null` for none) and a `CancellationToken`, and every `PrintMarkCompiler.Compile` overload has
one that ends with an `IProgress<CompileProgress>` (pass `null` for no progress) and a `CancellationToken`. A call that
does not need them is written as before:

```csharp
using System;
using System.Threading;
using DemaConsulting.FileScope;
using DemaConsulting.PrintMark;

using var scope = Scope.Trusted();
using var cancel = new CancellationTokenSource();

var progress = new Progress<CompileProgress>(report =>
{
    Console.WriteLine(report.Phase switch
    {
        CompilePhase.Layout => $"Laying out part {report.Part} of {report.PartCount} ({report.PartId})",
        CompilePhase.Rendering => $"Drawing page {report.Page} of {report.PageCount}",
        _ => report.Phase.ToString()
    });
});

try
{
    var project = PrintMarkProject.Load(scope, "printmark.yaml", null, cancel.Token);
    if (!project.HasErrors)
    {
        var result = new PrintMarkCompiler().Compile(project, scope, null, progress, cancel.Token);
        Console.WriteLine($"{result.PageCount} pages");
    }
}
catch (OperationCanceledException)
{
    Console.WriteLine("Cancelled, and nothing was written.");
}
```

Call `cancel.Cancel()` from another thread (a Cancel button, a newer request) and the call ends with an
`OperationCanceledException`. It is never a diagnostic and never a `CompileResult`. The token is checked before any file
is read and at every boundary of a part, a page, a block, a file, and a picture, and it is handed to the drawing of
diagrams and equations, so a long Mermaid or Vega-Lite diagram stops inside the drawing. The call returns at the next of
these boundaries, not instantly: work that cannot be interrupted (reading one font file, saving the finished PDF
document in memory) runs to its end first. To pass only a token, give `null` for the progress or the overrides, as
`Compile(sources, stream, null, token)` and `Load(scope, path, null, token)` do.

### What Is Written When You Cancel

Nothing. The PDF file is built completely in memory, and the stream or the file is touched only after the last check:

- A **stream** receives no byte.
- A **file** is not created, no temporary file is left beside it, and a file that already exists at the path is exactly
  as it was, because the library writes through FileScope, which writes a temporary file and renames it over the
  destination in one step.
- The overload that returns the **bytes** returns nothing; it throws.

The last check comes with the `Writing` report, just before the stream or the file is written. Once the write has
started it has no token and runs to its end, so a cancel that arrives then has no effect and the file is complete.
`Load` writes nothing at all.

### The Progress Reports

The callback receives a `CompileProgress` with the `Phase`, the `PartId`, `Part`, and `PartCount` of the part, and the
`Page` and `PageCount` of the page. A field that does not apply to a phase is 0 (`PartId` is `null`), and a count that
is not known yet is 0. The reports of one compilation come in this order:

| Phase | When | Part and page |
| ------------ | ---------------------------------------------------------- | ---------------------------------- |
| `Parsing` | Once, before the Markdown is read | None |
| `Layout` | At the start of the layout of each part (pictures and diagrams are drawn here) | The part |
| `Pagination` | Once for each page that the layout places | The part and the page |
| `Rendering` | Once for each page that is drawn into the PDF file | The part and the page |
| `Checking` | Once, before the accessibility and PDF/A checks | The counts of the document |
| `Writing` | Once, just before the write; only the overloads that write a stream or a file | The page count |

`Layout` and `Pagination` start again, for every part and page, when the layout needs another run (a contents page, or a
reference to a page whose number moved), so a progress bar must not treat them as a measure that only moves forward:
`Rendering` is the phase that counts the pages of the file once, in order. `Load` has no progress callback, because it
has no part or page to report. A progress callback does not change the file, and a compilation with or without one gives
the same bytes.

The library calls `Report` synchronously on the thread that compiles, at the boundary that the report describes, and
starts no thread of its own. What a callback that cancels can rely on depends on the `IProgress<CompileProgress>` that
it is:

- A class that implements `IProgress<CompileProgress>` and does its work in `Report` (a **synchronous** sink) runs at
  that boundary. A cancel from it takes effect there: no further part, page, or picture is started after the report that
  cancelled, and a cancel at the `Writing` report stops the write.
- `Progress<T>` captures the `SynchronizationContext` that was current when it was created and **posts** its handler to
  it (to the thread pool where there is none, as in a console application), so the handler runs later and a report can
  arrive late or out of order. A host that cancels from the callback and needs the cancellation to take effect at that
  exact boundary must pass a synchronous `IProgress<CompileProgress>` implementation. With `Progress<T>` the
  cancellation still works, because it is cooperative through the token, but it is seen at a later boundary, and a
  cancel that arrives after the `Writing` report may be too late to stop the write.

A callback that throws ends the compilation with its exception, and nothing is written.

## Thread Safety

A `PrintMarkCompiler` and its options are immutable. One instance is safe to use from several threads at once, and every
compilation works on its own data. A loaded `PrintMarkProject` is immutable as well, and one project can be compiled by
several threads at once: every compilation reads and caches its pictures in its own set, so concurrent compilations give
the same bytes as one that runs alone, and a picture file that changed between two compilations is read again. The token
of a call belongs to that call: canceling one compilation of a project leaves the others that run at the same time
untouched.

## API Reference

The library package includes a Markdown API reference, generated by [ApiMark](https://github.com/demaconsulting/ApiMark)
from the XML documentation comments. It is in the `api/` folder of the package: start at `api/api.md`.
