namespace DemaConsulting.PrintMark;

/// <summary>
///     PrintMark compiles Markdown files into print-ready, tagged PDF documents in pure C#, without Pandoc, a headless
///     browser, or any other external program.
/// </summary>
/// <remarks>
///     <para>
///         Quick start. Create a <c>PrintMarkCompiler</c> with <c>CompileOptions</c>, hand it <c>MarkdownSource</c>
///         values (named Markdown text, from memory or read from a file), and get a PDF file as a file, a stream, or an
///         array of bytes. The <c>CompileResult</c> reports the page count and the <c>Diagnostic</c> values found.
///         PrintMark never fails on the content of the Markdown: a construct it cannot render is replaced by readable
///         text and reported with a stable code. This page is the map of the whole API; the types and members have the
///         details, and the help cards (namespace <c>DemaConsulting.PrintMark.Help</c>) are the reference for everything
///         an author writes: theme keys, Markdown extensions, the project file, the metadata, and every diagnostic code.
///     </para>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// using var scope = Scope.Trusted();
/// var compiler = new PrintMarkCompiler(new CompileOptions { Title = "User Guide", PageSize = PageSize.A4 });
/// var result = compiler.Compile([MarkdownSource.FromFile(scope, "guide.md")], scope, "guide.pdf");
/// Console.WriteLine($"{result.PageCount} pages");
/// foreach (var diagnostic in result.Diagnostics)
/// {
///     Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code} {diagnostic.Source}:{diagnostic.Line}: {diagnostic.Message}");
/// }
/// </code>
///     <para>
///         Markdown in memory. A source needs no file: <c>new MarkdownSource(name, text)</c> takes any text, and the
///         name is what diagnostics, the default title, and links between sources use. The overload that takes an
///         <c>out CompileResult</c> returns the bytes of the PDF file, and the overload that takes a stream writes the
///         finished file to it in one piece (nothing is written when the compilation throws). Neither writes a file,
///         but both can read the files that the Markdown names through the <c>CompileOptions.Resources</c> option
///         (below), and they access no file when it is null.
///         Several sources are compiled as one document in the order given, and their names must be different. Files
///         named in the Markdown (pictures, the data file of a chart, a file that an SVG or a diagram includes) can only be
///         read when the compilation has a resolver (the <c>CompileOptions.Resources</c> option); without one, a figure
///         whose picture is a file is replaced by text and reported (<c>PM0024</c>), while diagrams written in the
///         Markdown are still drawn. Diagrams and SVG pictures are written as vector graphics with real text under every
///         resolver, no file is made on the way; an element with a filter (a drop shadow) is drawn as pixels for that element
///         alone and the rest of the picture stays vector (an information note), and the pictures that cannot be vectors
///         are drawn as pixels, with a warning (<c>PM0038</c>, an error in a strict project) that says why.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.IO;
/// using DemaConsulting.PrintMark;
///
/// var sources = new[]
/// {
///     new MarkdownSource("intro.md", "# Report\n\nGenerated in memory.\n"),
///     new MarkdownSource("details.md", "## Details\n\n- first\n- second\n")
/// };
/// var compiler = new PrintMarkCompiler(new CompileOptions { Title = "Report" });
///
/// // The bytes of the file
/// byte[] pdf = compiler.Compile(sources, out var result);
/// Console.WriteLine($"{pdf.Length} bytes, {result.PageCount} page(s)");
///
/// // Or a stream, for example the body of an HTTP response
/// using var output = new MemoryStream();
/// var streamResult = compiler.Compile(sources, output);
/// Console.WriteLine($"{output.Length} bytes, success: {streamResult.Success}");
/// </code>
///     <para>
///         Resources from memory or from a scope. <c>CompileOptions.Resources</c> is the resolver through which every file
///         that the content names is read: the pictures, the data file of a chart, a file that an SVG or a diagram
///         includes, the files that Markdown links to, and the fonts and images of a theme. A <c>Scope</c> is a resolver
///         (the roots and the link mode of the scope are then the policy of the content), and <c>MemoryResources</c> holds
///         files in memory, so a document can be compiled with no file on disk: the Markdown as <c>MarkdownSource</c>
///         values (<c>MarkdownSource.FromResource</c> reads one through a resolver), the pictures in the resolver, and the
///         PDF file as bytes or a stream. A file that a source names is looked for from the folder of the source name. To
///         serve some files from memory and the rest from a scope, put the memory first: <c>memory.Overlay(scope)</c>
///         (a <c>MemoryResources</c> layer on top passes an absolute path or a path that leaves its folder on to the
///         scope below; <c>scope.Overlay(memory)</c> does not, because the refusal of a scope is final).
///         <c>CompileOptions.ResourceLimits</c> bounds every resource (16 MiB each by default); a resolver that refuses
///         a file, or a file over the limit, is reported with the reason (<c>PM0024</c> for a picture or a link,
///         <c>PM0026</c> for a file that a diagram names). <c>CompileOptions.ImageScope</c> is superseded by
///         <c>Resources</c>, and still works.
///     </para>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// // The picture and the Markdown that names it, both held in memory; no file is read or written
/// var svg = "&lt;svg xmlns=\"http://www.w3.org/2000/svg\" width=\"40\" height=\"20\"&gt;&lt;rect width=\"40\" height=\"20\" fill=\"#369\"/&gt;&lt;/svg&gt;";
/// var resources = new MemoryResources()
///     .Add("docs/guide.md", "# Guide\n\n![A blue bar](images/bar.svg){width=40%}\n")
///     .Add("docs/images/bar.svg", svg);
///
/// // The picture is looked for next to "docs/guide.md"; each resource may be at most 1 MiB here
/// var options = new CompileOptions { Resources = resources, ResourceLimits = new ResourceLimits(1024 * 1024) };
/// var source = MarkdownSource.FromResource(resources, "docs/guide.md");
/// byte[] pdf = new PrintMarkCompiler(options).Compile([source], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
///
/// // Memory first, then a scope for the rest: a file that memory lacks is read through the scope
/// using var scope = Scope.Trusted();
/// var layered = new CompileOptions { Resources = resources.Overlay(scope) };
/// </code>
///     <para>
///         Themes from memory. A theme is YAML text that styles the pages; the theme keys are described by the help card
///         <c>theme</c>. A host that holds a theme as text, or generates one, wraps it in a <c>ThemeSource</c> (a name
///         for diagnostics, the text, and optionally a <c>BaseFolder</c>) and supplies it without writing a file:
///         <c>CompileOptions.Themes</c> for a compilation of Markdown sources, and <c>ProjectOverrides.Themes</c> for a
///         project. <c>ThemeSource.FromStream</c> reads the text from a stream (UTF-8), <c>ThemeSource.FromFile</c>
///         from a file through a scope, and <c>ThemeSource.FromHostFile</c> refers to a theme file that the invoker chose,
///         read through a host scope that need not be the scope that confines the content (see Host inputs below). The themes are layers above the built-in theme, applied in list order (a later
///         one wins for the keys they share, and keys that a theme does not mention keep the value of the layer below).
///         The three layout options of <c>CompileOptions</c> (<c>PageSize</c>, <c>Justify</c>, <c>NumberHeadings</c>) still
///         win over every theme. A theme source behaves like a theme file that lies in its <c>BaseFolder</c>: the font
///         files and the images that it names are looked for there first and, for a project, then in the
///         <c>resource-path</c> of the project, always through the resolver of the compilation (<c>CompileOptions.Resources</c>,
///         else the scope of the overload that writes a file, else <c>CompileOptions.ImageScope</c>, else the scope that
///         loaded the project), or through <c>ThemeSource.Resources</c> when the theme brings its own (a theme in memory
///         can carry its fonts and images in a <c>MemoryResources</c>).
///         Without a resolver such a file cannot be read and is reported (PM0018 for a font, PM0019 for an image). A theme
///         that is text can extend only <c>default</c>. Host inputs. The files that the invoker of a build chose, the
///         theme and the root project file, are not content, so a host may read them through a second, host scope: the
///         one deliberate relaxation of confinement. <c>ThemeSource.FromHostFile(hostScope, path)</c> reads the theme
///         file (and the themes it extends) through the host scope, with the fonts and images of each file read only from
///         the folder of that file (a <c>..</c> or a link that leaves it is refused, PM0018 or PM0019), and
///         <c>PrintMarkProject.Load(hostScope, contentScope, path, overrides)</c> reads the project file through the host
///         scope and everything it names through the content scope (both scopes share the base folder). A document cannot
///         name a host input, so it cannot reach one, and what the document names stays confined exactly as before. A
///         project file itself cannot be given as text: a project is
///         built around the path of its file, so a host writes a generated project file into the folder of its scope, or
///         compiles sources with <c>CompileOptions</c> and <c>Themes</c>.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.IO;
/// using System.Text;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// // A theme from text, from a stream, and from a file that is read through a scope
/// var fromText = new ThemeSource("brand", "printmark-theme: 1\ntypography:\n  justify: true\n");
/// using var stream = new MemoryStream(Encoding.UTF8.GetBytes("printmark-theme: 1\ntypography:\n  widows: 3\n"));
/// var fromStream = ThemeSource.FromStream("widows", stream);
/// using var scope = Scope.Trusted();
/// var fromFile = ThemeSource.FromFile(scope, "themes/company.yaml");
///
/// // Layered in list order above the built-in theme; the file theme looks for its fonts and images in "themes"
/// var options = new CompileOptions { Themes = [fromText, fromStream, fromFile], Resources = scope };
/// var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("guide.md", "# Guide")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
///
/// // The same text styles a project when it is loaded (CompileOptions.Themes is not used for projects)
/// var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { Themes = [fromText] });
/// Console.WriteLine($"project errors: {project.HasErrors}");
/// </code>
///     <para>
///         Projects. A project is a document made of several files, with parts, metadata, themes, and output settings.
///         <c>PrintMarkProject.Load(scope, path, overrides)</c> reads a project file and everything it names (the
///         metadata files, the themes, and every input file) through the scope. A file that has the top-level key
///         <c>printmark</c> is a native project; any other YAML file is read as a Pandoc defaults file, whose paths start
///         at the base folder of the scope (or at the folder of the defaults file when <c>ProjectOverrides.DefaultsFileBase</c>
///         or its <c>x-printmark: {base: defaults-file}</c> key says so, and its <c>x-printmark</c> key can hold the settings of a
///         native project). <c>PrintMarkProject.LoadFiles(scope, files, overrides)</c> loads plain
///         Markdown files as one part without a project file. Problems with the contents of files are diagnostics of the
///         project (<c>Diagnostics</c>), never exceptions: even a project file that is missing or refused by the scope is
///         a diagnostic. Check <c>HasErrors</c> before compiling, because compiling a
///         project that has errors throws <c>InvalidOperationException</c>. The loaded project is immutable and has read
///         everything, so it can be compiled any number of times, by compilers with different options, and its
///         <c>Metadata</c>, <c>InputFiles</c>, <c>ConfigurationFiles</c> (the project and theme files that were read, for information; to keep an output from replacing any file that a run read, pass one <c>FileReadLog</c> to <c>ProjectOverrides.ReadLog</c> and <c>CompileOptions.ReadLog</c> and ask it <c>Contains</c>), and <c>ResolvedOutputPath</c> can be read before compiling. The help card
///         <c>project</c> and its children describe the project file; <c>project/api</c> is the short form of this page.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// using var scope = Scope.Trusted();
///
/// // A project file, with settings of the host above it
/// var overrides = new ProjectOverrides { Title = "Release 2.1", Output = "out/release.pdf", Strict = true };
/// var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
/// foreach (var diagnostic in project.Diagnostics)
/// {
///     Console.WriteLine($"{diagnostic.Severity} {diagnostic.Code}: {diagnostic.Message}");
/// }
///
/// if (!project.HasErrors)
/// {
///     // Writes to the resolved output path of the project, here out/release.pdf
///     var result = new PrintMarkCompiler().Compile(project, scope);
///     Console.WriteLine($"{project.InputFiles.Count} files, {result.PageCount} pages, success: {result.Success}");
/// }
///
/// // Plain Markdown files, no project file
/// var files = new List&lt;string&gt; { "intro.md", "chapter-1.md" };
/// var plain = PrintMarkProject.LoadFiles(scope, files, new ProjectOverrides { Title = "Handbook" });
/// Console.WriteLine($"plain project errors: {plain.HasErrors}");
/// </code>
///     <para>
///         Metadata. The title, author, subject, keywords, and language are written to the PDF file, and the project
///         metadata also feeds the fields of headers, footers, covers, and the signatory and revision parts (see the help
///         card <c>metadata</c> for the keys). For a project the levels, lowest first, are the front matter of the input
///         files, the metadata files, the inline <c>metadata</c> of the project file, and then the
///         <c>ProjectOverrides</c> (<c>Meta</c>, then <c>Title</c> and <c>Author</c>). <c>Meta</c> keys are dotted paths
///         into the metadata tree (<c>author.0.name</c>) with text values; a path with a list index sets an item,
///         appends one, or creates a list, and an index that cannot be applied is ignored with a <c>PM0037</c> warning
///         (see the signatories and revisions paragraph below). A compilation of Markdown sources has no
///         project, so its metadata is the front matter of the sources. On top of all of this the metadata options of
///         <c>CompileOptions</c> (<c>Title</c>, <c>Author</c>, <c>Subject</c>, <c>Keywords</c>, <c>Language</c>) win
///         when they are set; the document title then falls back to the metadata, the first level-1 heading, the name of
///         the first source, and the text <c>Untitled</c>.
///     </para>
///     <para>
///         Defaults and precedence of the options. Every <c>CompileOptions</c> value is optional. The language is
///         <c>en-US</c> and the streams are compressed unless set otherwise. <c>Title</c>, <c>Author</c>, <c>Subject</c>,
///         <c>Keywords</c>, and <c>Language</c> that are left unset follow the metadata of the project (or the front
///         matter), and a value that is set, also an empty keyword list or <c>en-US</c>, wins over it. <c>PageSize</c>,
///         <c>Justify</c>, and <c>NumberHeadings</c> are <c>null</c> by default, which follows the project and the theme
///         (US Letter, ragged right, and no heading numbers in the built-in theme); a value that is set is the highest
///         level of the theme precedence and wins over every theme file and in-memory theme. <c>PdfA</c>,
///         <c>AttachSources</c>, and <c>LinkBaseUrl</c> that are set win over what the project says, and unset they follow
///         the project (none, off, and no base address when the project says nothing). <c>CreationDate</c> is
///         <c>null</c>, which records no date. <c>Resources</c> (and <c>ImageScope</c>, which it supersedes) and
///         <c>Themes</c> apply to compilations without a
///         project. Invalid options (a blank title, a language that is not a tag, an undefined enum value, a link base
///         address that is not an absolute http or https address) throw when the compiler is created. The details and
///         defaults of every option are on its property in <c>CompileOptions</c>, and those of the project settings are on
///         <c>ProjectOverrides</c>.
///     </para>
///     <para>
///         Diagnostics. Compiling never throws for what the author wrote. <c>CompileResult.Diagnostics</c> lists every
///         <c>Diagnostic</c> found, each with a <c>Severity</c> (<c>Info</c>, <c>Warning</c>, or <c>Error</c>), a stable
///         <c>Code</c> such as <c>PM0006</c>, a <c>Message</c> that says what is wrong and how to fix it, and the
///         <c>Source</c> and <c>Line</c> when they are known. <c>CompileResult.Success</c> is true when there is no
///         <c>Error</c>; a compilation of sources still returns the file when it reports an error, so a host that must
///         not publish such a file checks <c>Success</c> first. Match on the <c>Code</c>, not on the message, which can
///         change between releases. Strict mode turns the warnings of loading a project, unresolved links, pictures and
///         page-layer images that are missing or cannot be read (<c>PM0024</c>, <c>PM0025</c>, <c>PM0019</c>), and PDF/A
///         findings into errors: set <c>ProjectOverrides.Strict</c> to <c>true</c> (a project that says
///         <c>strict: true</c> stays strict; <c>false</c> does not switch it off). Strict mode is a property of a
///         project, so a compilation of plain sources has none; a host that must fail on warnings checks the result.
///         Severity overrides change the severity of named codes: <c>CompileOptions.SeverityOverrides</c>,
///         <c>ProjectOverrides.SeverityOverrides</c>, and the <c>severity</c> key of a project file map a code to
///         <c>Info</c>, <c>Warning</c>, or <c>Error</c>. They beat strict mode in both directions for the codes they name
///         (the other codes follow strict mode), the later layer wins (file, then project overrides, then compile options),
///         and an error of loading a project is never lowered. The overrides of the host may set any level; the
///         <c>severity</c> key of a project file is content and may only raise a code, never lower it below the level the
///         stage gives it, with or without strict mode (<c>PM0057</c> reports the refusal).
///         Programming mistakes (a null argument, an empty list of sources, two sources with one name, invalid options)
///         are exceptions. The codes are the constants of <c>DiagnosticCodes</c>, which are never renumbered or reused,
///         and <c>DiagnosticCatalog</c> lists each with its usual severity and a one-line meaning; what each code
///         means in full and how to fix it is the help card <c>errors/codes</c>, served by <c>PrintMarkHelp</c> and by
///         <c>printmark help errors/codes</c>.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.Linq;
/// using DemaConsulting.PrintMark;
///
/// var sources = new[] { new MarkdownSource("notes.md", "# Notes\n\nSee [the missing page](missing.md).\n") };
/// var pdf = new PrintMarkCompiler().Compile(sources, out var result);
///
/// // Warnings and errors only, by severity
/// foreach (var problem in result.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning))
/// {
///     Console.WriteLine($"{problem.Severity} {problem.Code} {problem.Source}:{problem.Line}: {problem.Message}");
/// }
///
/// // Decide by code, and by Success whether the file may be published
/// bool brokenLink = result.Diagnostics.Any(d => d.Code == DiagnosticCodes.UnsupportedLinkTarget);
/// Console.WriteLine($"broken link: {brokenLink}, publishable: {result.Success}, {pdf.Length} bytes");
/// </code>
///     <para>
///         PDF/A and attachments. <c>CompileOptions.PdfA</c> identifies the file as PDF/A-3 at a level of
///         <c>PdfALevel</c> (the help card <c>pdfa</c> says what the identification promises and what it does not), and
///         <c>CompileOptions.AttachSources</c> embeds the Markdown sources as associated files (the card
///         <c>attachments</c> covers the files that a project embeds). Both need a document date and PrintMark never reads
///         the clock, so the date comes from <c>CreationDate</c>, else from the <c>date</c> metadata of the project, else
///         the fixed date 1970-01-01, which is reported as <c>PM0033</c>. The finished PDF/A file is checked, and the
///         findings are reported as <c>PM0034</c>. A host that holds a machine-readable record of its own (a JSON or XML
///         file, a data set) gives it as an <c>AttachmentSource</c> in <c>CompileOptions.Attachments</c>: the bytes are
///         embedded as an associated file after the sources and the files of the project, in list order, with the
///         document date, so the same input gives the same file. An entry that cannot be embedded (a name that is not a
///         relative path of names, a media type that is not <c>type/subtype</c>, or a name that is already used) is left out
///         and reported as <c>PM0058</c>, an error by default.
///     </para>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var options = new CompileOptions
/// {
///     PdfA = PdfALevel.A3b,
///     AttachSources = true,
///     CreationDate = new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero)
/// };
/// var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("spec.md", "# Specification")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, findings: {result.Diagnostics.Count}");
/// </code>
///     <para>
///         Custom properties. Named facts such as a document number or a digest are written to the XMP packet of the file
///         (and, when asked, to the information dictionary) so that a program reads them back without parsing the text.
///         Write them in the front matter (<c>custom-properties:</c> with the facts under <c>values</c>, whose values
///         expand static fields such as <c>{docnumber}</c>), or give literal facts with
///         <c>CompileOptions.CustomProperties</c>; the host wins fact by fact. A name is an XML name without a colon, the
///         default namespace is <c>CompileOptions.DefaultCustomPropertyNamespace</c>, and a fact that is not valid is left
///         out and reported as <c>PM0059</c>, an error by default. A copy that cannot be written to the information
///         dictionary is reported as <c>PM0060</c>; the help card <c>metadata/properties</c> has the rules.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using DemaConsulting.PrintMark;
///
/// var options = new CompileOptions
/// {
///     CustomProperties = new Dictionary&lt;string, string&gt; { ["Digest"] = "sha256:9f2c" },
///     CustomPropertiesInInfo = true
/// };
/// var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", "# Report")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
/// </code>
///     <para>
///         Fonts for other scripts. The bundled fonts cover Latin, Greek, Cyrillic, symbols, mathematics, and emoji, not the
///         ideographs of Chinese and Japanese, Hangul, or the scripts that need shaping; a character that no font has is
///         replaced by a question mark and reported (<c>PM0035</c>). A theme that ships a font names it in
///         <c>typography.fallback-fonts</c>. A host with no theme folder (a web server, for example) gives the bytes of a
///         font as a <c>FontSource</c> in <c>CompileOptions.FallbackFonts</c>: the compiler loads it once, the content
///         scope never reads it, and no name selects it. The order is the bundled fonts, the fonts of the theme, the fonts
///         of the host, the installed fonts (only with <c>CompileOptions.UseSystemFonts</c>), and then the question mark, so
///         the output is the same on every machine and text that the bundled fonts cover is drawn as before. A font that
///         cannot be used (a collection, a damaged file, a license that forbids embedding) is reported as <c>PM0018</c>.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.IO;
/// using DemaConsulting.PrintMark;
///
/// using var stream = File.OpenRead("NotoSansJP-Regular.ttf");
/// var options = new CompileOptions { FallbackFonts = [FontSource.FromStream("NotoSansJP-Regular.ttf", stream)] };
/// var pdf = new PrintMarkCompiler(options).Compile([new MarkdownSource("a.md", "Japanese \u65E5\u672C\u8A9E")], out var result);
/// Console.WriteLine($"{pdf.Length} bytes, success: {result.Success}");
/// </code>
///     <para>
///         Signatories and revisions. They are parts of a project (<c>kind: signatories</c> and <c>kind: revisions</c>,
///         described by the help cards <c>signatures</c> and <c>revisions</c>), and what they show is metadata: the
///         signers are the <c>author</c>, <c>reviewer</c>, and <c>approver</c> lists, and the entries of the history are
///         the <c>revisions</c> list. The layout, the groups, and the columns belong to the project file and its theme, so
///         a host does not draw them; it supplies the values. <c>ProjectOverrides.Meta</c> sets a value by a dotted path
///         in that metadata. A path with an index (<c>approver.0.name</c>) changes an item of a list that the project
///         metadata already holds; the index equal to the length of the list (<c>approver.1.name</c> for one signer)
///         adds an item; and index <c>0</c> where the key holds no list creates a list with one item, so a project
///         needs no placeholder signer. A number on a map that already has that key is just the map key. Every other
///         index (past the end of a list, into a text, a numeric key that a map does not have, or above 0 where nothing
///         exists) cannot be applied: the entry is ignored, an existing list or map is never replaced, no map key is
///         created from an index, and a <c>PM0037</c> warning (an error in strict mode) names the path and the reason. The entries apply in
///         the order of the dictionary, so add an item before you set a later field of it. A revision entry has the
///         fields <c>version</c>, <c>date</c>, <c>description</c>, and <c>author</c>, so a host sets the second entry of the
///         history with paths such as <c>revisions.1.version</c> and <c>revisions.1.description</c>, and adds a fourth to
///         a history of three with <c>revisions.3.version</c>; the signer fields
///         (<c>name</c>, <c>role</c>, <c>company</c>), the groups, the extra keys of an entry, and the columns are in the
///         help cards <c>signatures</c> and <c>revisions</c>, which are the full reference (see
///         <c>DemaConsulting.PrintMark.Help</c>). <c>Title</c> and <c>Author</c> replace the scalar values. The project
///         file is never changed.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using System.IO;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// // A project that names one placeholder approver, written into the folder of the scope
/// using var scope = Scope.Trusted(Path.Combine(Path.GetTempPath(), "printmark-release"));
/// scope.WriteAllText("release.md", "# Release\n\nApproved for production.\n");
/// scope.WriteAllText("printmark.yaml", """
///     printmark: 1
///     metadata:
///       title: Release
///       approver:
///         - {name: Placeholder, role: Placeholder}
///     parts:
///       - {id: body, files: [release.md]}
///       - {id: sign, kind: signatories, groups: [approvers], start: next}
///     """);
///
/// // The host replaces the placeholder and adds a second signer
/// var overrides = new ProjectOverrides
/// {
///     Meta = new Dictionary&lt;string, string&gt;
///     {
///         ["approver.0.name"] = "Sam Reed",
///         ["approver.0.role"] = "Manager",
///         ["approver.1.name"] = "Kim Lee"
///     }
/// };
/// var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
/// var pdf = new PrintMarkCompiler().Compile(project, out var result);
/// Console.WriteLine($"{pdf.Length} bytes, {result.PageCount} pages, success: {result.Success}");
/// </code>
///     <para>
///         Reproducible output. PrintMark never reads the clock, the machine, the user, the time zone, the culture, or a
///         random value: the same sources, themes, and options give the same bytes for one PrintMark version on any
///         machine and operating system, on the same .NET runtime. A creation date is recorded only
///         when <c>CompileOptions.CreationDate</c> (or, for PDF/A and attachments, the <c>date</c> metadata) supplies one;
///         a host that wants the date of the source, as reproducible builds do, reads <c>SOURCE_DATE_EPOCH</c> itself.
///         <c>ModificationDate</c> and <c>DocumentId</c> fix the modification date and the file identifier.
///         Two .NET runtimes can compress the streams of the file differently: for a file that is identical on every
///         runtime set <c>CompressStreams</c> to <c>false</c> (a larger file).
///     </para>
///     <code language="csharp">
/// using System;
/// using DemaConsulting.PrintMark;
///
/// var epoch = Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH");
/// DateTimeOffset? date = long.TryParse(epoch, out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;
/// var options = new CompileOptions { CreationDate = date, CompressStreams = false };
/// var sources = new[] { new MarkdownSource("a.md", "# Same input") };
/// var first = new PrintMarkCompiler(options).Compile(sources, out _);
/// var second = new PrintMarkCompiler(options).Compile(sources, out _);
/// Console.WriteLine($"identical: {first.AsSpan().SequenceEqual(second)}");
/// </code>
///     <para>
///         File access. The library reads and writes a file only through a <c>Scope</c> of DemaConsulting.FileScope that
///         the caller creates, owns, and disposes (keep it open until the compilation ends), or, for the content of a
///         document, through a resolver that the caller provides in <c>CompileOptions.Resources</c> (a <c>Scope</c>, a
///         <c>MemoryResources</c>, or a resolver of its own). The content is the pictures, the files that they name, and
///         the fonts and images of themes; when the compiler is also given a scope to write the PDF file, the resolver
///         reads the content and that scope only writes the PDF destination. Everything else goes through a scope:
///         Markdown files, metadata files, project files, theme files, attachments, and the PDF file. A relative path
///         is resolved against the base folder of the scope, never against the working folder of the process.
///         <c>Scope.Trusted()</c> follows links and enforces no roots, which is how a command-line tool works. A host that
///         reads files it does not trust (documents from users, a repository checkout, an agent) uses
///         <c>Scope.Create</c> with a base folder, a <c>LinkMode</c> (<c>Within</c> follows a link only when its target is
///         inside a root, and <c>Block</c> refuses every link), and the allowed <c>Roots</c>; <c>Scope.Contained</c> is a
///         shorthand for it. Every root must already exist as a regular file or a folder (a root that is missing makes
///         <c>Scope.Create</c> throw <c>PathException</c>, an <c>ArgumentException</c>; a file root allows exactly that file, read-only), and the <c>BaseDirectory</c> must be
///         a full path; the base folder is normally one of the roots, so create the folder first, as the example does. A path that the scope refuses is an <c>UnauthorizedAccessException</c>, a malformed path is
///         an <c>ArgumentException</c>, and a file that is missing is an <c>IOException</c>, all thrown by the members
///         that read or write one file that the caller names (<c>MarkdownSource.FromFile</c>,
///         <c>ThemeSource.FromFile</c>, and the compile overloads that write the PDF file). Loading a project reports
///         every file problem, even the project file itself, as a diagnostic of the project, and an image, a font, or a
///         file that a document names is a diagnostic of the compilation. Writing the PDF file is atomic: the file is
///         complete or the existing one is untouched. A host that holds its files in memory gives a <c>MemoryResources</c>
///         as <c>CompileOptions.Resources</c> instead, and the compilation of Markdown sources then reads no file at all;
///         the resolver is the whole file policy of the content: a <c>Scope</c> decides with its roots and link mode, and
///         a <c>Scope.Trusted()</c> follows what an SVG or a diagram names, like a path in the Markdown. A project
///         still reads through its own scope.
///     </para>
///     <code language="csharp">
/// using System;
/// using System.IO;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// // Create the workspace of the example: a root must exist before Scope.Create, or it throws PathException
/// var workspace = Path.GetFullPath("workspace");
/// Directory.CreateDirectory(workspace);
///
/// // Within: links may be followed only when they stay inside the root; every path must be under a root
/// using var boundary = Scope.Create(new ScopeOptions
/// {
///     BaseDirectory = workspace,
///     LinkMode = LinkMode.Within,
///     Roots = [workspace]
/// });
///
/// var compiler = new PrintMarkCompiler();
/// var sources = new[] { new MarkdownSource("a.md", "# Inside") };
/// compiler.Compile(sources, boundary, "out/a.pdf");
///
/// try
/// {
///     compiler.Compile(sources, boundary, "../outside.pdf");
/// }
/// catch (UnauthorizedAccessException exception)
/// {
///     Console.WriteLine($"Refused by the scope: {exception.Message}");
/// }
/// </code>
///     <para>
///         Thread safety. <c>PrintMarkCompiler</c>, <c>CompileOptions</c>, <c>ProjectOverrides</c>,
///         <c>MarkdownSource</c>, <c>ThemeSource</c>, <c>CompileResult</c>, <c>Diagnostic</c>, the metadata types, and a
///         loaded <c>PrintMarkProject</c> are immutable and safe to share between threads; every compilation works on its
///         own data, so one compiler can serve many requests at once. A <c>Scope</c> is the caller's, and FileScope
///         documents it as immutable after creation and safe to use from several
///         threads, so one scope can serve many concurrent compilations (they read, and write different files, through
///         it); but <c>Dispose</c> must not run while an operation is in progress, so dispose it only after every
///         compilation that uses it has returned.
///     </para>
///     <para>
///         Cancellation and progress. A host that runs the library in its own process can use the overloads of
///         <c>PrintMarkProject.Load</c> and <c>LoadFiles</c> that end with a <c>CancellationToken</c> and every
///         <c>PrintMarkCompiler.Compile</c> overload that ends with a token, and an <c>IProgress&lt;CompileProgress&gt;</c> to <c>Compile</c>. Every
///         signature of the earlier versions is kept, so a program that was built against one keeps working without a
///         rebuild. A
///         token that is cancelled ends the call with an <c>OperationCanceledException</c> (never a diagnostic) at the next
///         part, page, block, file, or picture, and a cancelled compilation writes nothing: no stream byte, no file, no
///         temporary file, and an existing file stays as it was. The report names the <c>CompilePhase</c>, the part, and the
///         page; <c>Report</c> is called synchronously on the thread that compiles, at the boundary that it describes. A
///         <c>Progress&lt;T&gt;</c> posts its handler to the context that it captured, so a host that cancels from the
///         callback and needs the cancellation to take effect at that exact boundary passes a synchronous
///         <c>IProgress&lt;CompileProgress&gt;</c> implementation. See <c>CompileProgress</c>.
///     </para>
///     <para>
///         Help for people and AI tools. The embedded help cards in <c>DemaConsulting.PrintMark.Help</c> are the
///         authoritative reference for what this API reference leaves out: theme keys, Markdown extensions, the project
///         schema, the metadata keys, and the diagnostic codes. There is one <c>NamespaceDoc</c> class per public
///         namespace; ApiMark reads it when it generates this reference.
///     </para>
/// </remarks>
internal static class NamespaceDoc
{
}
