namespace DemaConsulting.PrintMark;

/// <summary>
///     Values that override what a project file says: the settings of the command line, each of which counts only
///     when it is given.
/// </summary>
/// <remarks>
///     <para>
///         The metadata values (<see cref="Title"/>, <see cref="Author"/>, <see cref="Meta"/>) form the highest level
///         of the metadata precedence: front matter of the input files, then the metadata files, then the inline
///         <c>metadata</c> of the project, then these. <see cref="Meta"/> keys are dotted paths into the metadata
///         tree (<c>author.0.name</c>), and a value replaces what the lower levels hold at that path; a path with a list
///         index sets an item, appends one, or creates a list, and an index that cannot be applied is ignored with a
///         PM0037 warning.
///     </para>
///     <para>
///         <b>Defaults and precedence.</b> Every value is optional, and the default of each is "no override": the project
///         file decides. The overrides apply to a project that is loaded (<see cref="PrintMarkProject.Load(DemaConsulting.FileScope.Scope, string, ProjectOverrides?)"/> and
///         <see cref="PrintMarkProject.LoadFiles(DemaConsulting.FileScope.Scope, IReadOnlyList{string}, ProjectOverrides?)"/>); a compilation of Markdown sources has no project and takes its
///         settings from <see cref="CompileOptions"/> instead. Of the theme, the order is the built-in theme, the theme
///         files of the project, <see cref="ThemeFiles"/>, <see cref="Themes"/>, the heading numbering of the project, and
///         the <c>overrides</c> of the project file; the layout options of <see cref="CompileOptions"/> (page size,
///         justification, heading numbers) are above all of them. The metadata options of <see cref="CompileOptions"/>
///         (title, author, subject, keywords, language) win over the metadata that these overrides produce, for the PDF
///         information. An object is immutable once created, and the list and the dictionary are copied when they are set,
///         so an instance can be shared by any number of loads and threads.
///     </para>
/// </remarks>
/// <example>
///     Load a project with a new title, a signer, strict mode, a fixed output path, and a theme held as text.
///     <code language="csharp">
/// using System;
/// using System.Collections.Generic;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// var overrides = new ProjectOverrides
/// {
///     Title = "Release 2.1",
///     Meta = new Dictionary&lt;string, string&gt; { ["approver.0.name"] = "Sam Reed" },
///     Strict = true,
///     Output = "out/release.pdf",
///     Themes = [new ThemeSource("host-theme", "printmark-theme: 1\ntypography:\n  justify: true\n")]
/// };
/// using var scope = Scope.Trusted();
/// var project = PrintMarkProject.Load(scope, "printmark.yaml", overrides);
/// Console.WriteLine($"errors: {project.HasErrors}, output: {project.ResolvedOutputPath}");
/// </code>
/// </example>
public sealed class ProjectOverrides
{
    private IReadOnlyDictionary<string, string> _meta = new Dictionary<string, string>();

    private IReadOnlyList<string> _themeFiles = [];

    private IReadOnlyList<ThemeSource> _themes = [];

    /// <summary>
    ///     Gets the title that replaces the metadata value <c>title</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default, which leaves the <c>title</c> of the project metadata. A title that is set
    ///     replaces the <c>title</c> of every lower level, and it is applied after <see cref="Meta"/>, so it also wins over
    ///     a <c>Meta</c> entry for <c>title</c>. The title of <see cref="CompileOptions.Title"/> still wins over it for the
    ///     PDF information.
    /// </remarks>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets the author that replaces the metadata value <c>author</c>, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default, which leaves the <c>author</c> of the project metadata. An author that is
    ///     set replaces the <c>author</c> of every lower level with one text, and so replaces a whole list of authors
    ///     (the signers of the authors group of a signatories part); it is applied after <see cref="Meta"/>, so it also
    ///     wins over a <c>Meta</c> entry such as <c>author.0.name</c>. To change one signer, use <see cref="Meta"/>.
    /// </remarks>
    public string? Author { get; init; }

    /// <summary>
    ///     Gets the metadata values to set, by dotted path.
    /// </summary>
    /// <remarks>
    ///     Empty by default (no override). A read-only copy of the dictionary that was set (compared by ordinal keys), so
    ///     changing that dictionary afterwards has no effect; it must not be null (<see cref="ArgumentNullException"/>).
    ///     The values are text. The entries are applied one by one in the enumeration order of the dictionary that was set,
    ///     above the inline metadata of the project, so an entry sees the result of the entries before it. A key is a path
    ///     into the metadata tree: <c>subject</c>, <c>approver.0.name</c>. A segment of digits is a list index:
    ///     <list type="bullet">
    ///         <item><description>an index within an existing list (lower than its length) sets that item or one of its fields;</description></item>
    ///         <item><description>an index equal to the length of the list appends a new item;</description></item>
    ///         <item><description>index <c>0</c> where the key holds no list at all creates a list with one item (so <c>approver.0.name</c> works on a project without <c>approver</c>);</description></item>
    ///         <item><description>any other index cannot be applied: an index past the end of a list, an index into a text, a numeric segment on a map that does not have that key (an index never creates a map key), a nonzero index where nothing exists yet, or a segment that is not a number on a list. The override is ignored, an existing list or map is never replaced or changed, and a PM0037 warning names the path and the reason (an error in a strict project).</description></item>
    ///     </list>
    ///     A numeric segment on a map that already has that key is just that map key (<c>versions.1.name</c> where the map
    ///     <c>versions</c> has the key <c>1</c>), and it behaves as before this rule existed.
    ///     Because the entries apply in order, an item must be added before a later entry sets a field of it: with three
    ///     revisions, <c>revisions.3.version</c> must come before <c>revisions.3.date</c>, and a host that passes a sorted
    ///     dictionary must remember that an ordinal sort puts <c>10</c> before <c>2</c>. A segment that is not a number
    ///     is a map key and behaves as before: it sets or creates the key, and a text at that key is replaced by a map. A
    ///     revision entry has the fields
    ///     <c>version</c>, <c>date</c>, <c>description</c>, and <c>author</c>: <c>revisions.1.version</c> is the version of
    ///     the second entry, and <c>revisions.1.description</c> its description. The help cards <c>revisions</c> and
    ///     <c>signatures</c> list every key (the other fields of an entry, the signer fields, groups, and columns). A key
    ///     that is not a valid path (an empty segment) is reported as a
    ///     <c>PM0012</c> error of the project and the entry is skipped.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the dictionary that is set is null.</exception>
    public IReadOnlyDictionary<string, string> Meta
    {
        get => _meta;
        init => _meta = new Dictionary<string, string>(value ?? throw new ArgumentNullException(nameof(value)), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets a value indicating whether warnings are errors regardless of the project file; <see langword="null"/>
    ///     leaves the decision to the project file.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default: the project decides (<c>strict</c> in the project file, off when it says
    ///     nothing). <see langword="true"/> makes the project strict, whatever the file says. <see langword="false"/> does
    ///     not switch a strict project off: a project is strict when its file or the overrides ask for it. Strict mode
    ///     turns the warnings of loading, the unresolved links, the pictures and layer images that are missing or cannot be
    ///     read, and the findings of the PDF/A check into errors; the card
    ///     <c>errors/strict</c> lists what it changes.
    /// </remarks>
    public bool? Strict { get; init; }

    /// <summary>
    ///     The copied severity overrides.
    /// </summary>
    private IReadOnlyDictionary<string, DiagnosticSeverity> _severityOverrides = SeverityPolicy.None;

    /// <summary>
    ///     Gets the severities that replace the severity of the diagnostics of the named codes, by code; they rank above
    ///     the <c>severity</c> key of the project file.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Empty by default (no override). A read-only copy of the dictionary that was set, compared by ordinal keys;
    ///         it must not be null (<see cref="ArgumentNullException"/>). Each key is a code of
    ///         <see cref="DiagnosticCatalog"/> (<c>PM0027</c>); a code that is not defined is refused when a project is
    ///         loaded with the overrides (<see cref="ArgumentException"/>), where a project file only warns about it. Each
    ///         value is <see cref="DiagnosticSeverity.Info"/>, <see cref="DiagnosticSeverity.Warning"/>, or
    ///         <see cref="DiagnosticSeverity.Error"/>.
    ///     </para>
    ///     <para>
    ///         For one code, the last layer that names it wins: the severity that the stage reports (with strict mode
    ///         applied), the <c>severity</c> key of the project file, these overrides, then
    ///         <see cref="CompileOptions.SeverityOverrides"/>. These overrides are the host's choice, so they may set any
    ///         code to any level, also below what <see cref="Strict"/> gives it. The <c>severity</c> key of the project file
    ///         is content and may not: when <see cref="Strict"/> is <see langword="true"/> it is a floor, so the file may
    ///         raise a code but never takes one below the level that strict mode gives it (a strict load with
    ///         <c>severity: {PM0013: info}</c> in the file keeps an unknown key an error, and reports the refusal once as
    ///         <see cref="DiagnosticCodes.SeverityOverrideRefused"/>; <c>Strict = true</c> with
    ///         <c>PM0013 = Info</c> here gives information). A project that is strict only by its own <c>strict: true</c>
    ///         is not under the floor. An override beats <see cref="Strict"/> in both directions,
    ///         for the code it names only (a strict project with <c>PM0013 = Warning</c> keeps an unknown key a warning; a
    ///         project that is not strict with <c>PM0013 = Error</c> fails on it); every other code follows strict mode
    ///         as before. The overrides apply to the diagnostics of loading and, because the project remembers them, to
    ///         those of every compilation of the project, so <see cref="PrintMarkCompiler.Compile(PrintMarkProject, System.IO.Stream)"/>
    ///         needs no repeat.
    ///     </para>
    ///     <para>
    ///         An error of loading is never lowered, whatever is asked: a project with an error is not compiled, and the
    ///         error may stand for a model that is missing or partial. Raising a warning or a note of loading to
    ///         <see cref="DiagnosticSeverity.Error"/> is allowed and makes <see cref="PrintMarkProject.HasErrors"/> true,
    ///         so the project is not compiled.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the dictionary that is set is null.</exception>
    public IReadOnlyDictionary<string, DiagnosticSeverity> SeverityOverrides
    {
        get => _severityOverrides;
        init => _severityOverrides = new Dictionary<string, DiagnosticSeverity>(value ?? throw new ArgumentNullException(nameof(value)), StringComparer.Ordinal);
    }

    /// <summary>
    ///     Gets the output file path, used literally (no fields are expanded), or <see langword="null"/> to use the
    ///     <c>output</c> of the project.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default, which uses the <c>output</c> of the project file (expanded, and relative to the
    ///     folder of the project). A path that is set wins over it and is used as written: no fields are expanded, and a
    ///     relative path is resolved by the file scope against its base folder (not the folder of the project file). It is
    ///     <see cref="PrintMarkProject.ResolvedOutputPath"/>, and the file scope still decides whether it may be written.
    ///     The host must choose a path that is not an input file of the project. It cannot be combined with
    ///     <see cref="OutputDirectory"/>: loading a project with both set throws <see cref="ArgumentException"/>.
    /// </remarks>
    public string? Output { get; init; }

    /// <summary>
    ///     Gets the folder that the output file is written in, with the file name made from the <c>output</c> of the project,
    ///     or <see langword="null"/> to write relative to the folder of the project file.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see langword="null"/> by default. A folder that is set moves the output without changing its name: the
    ///         <c>output</c> template of the project is expanded exactly as it is without the folder (from the layered
    ///         metadata: the front matter of the input files, the metadata files, the inline <c>metadata</c> of the project,
    ///         and <see cref="Meta"/>; a field without a value is a <c>PM0012</c> error and <c>{field|default}</c> works),
    ///         it must still be a relative path without <c>..</c> (subfolders are allowed), and the expanded path is joined
    ///         to this folder instead of to the folder of the project file. That is how every document of a repository
    ///         keeps the naming convention of one shared project while the caller chooses where the PDF files go.
    ///     </para>
    ///     <para>
    ///         A project that has no <c>output</c> (a Pandoc defaults file, or a list of Markdown files loaded with
    ///         <see cref="PrintMarkProject.LoadFiles(DemaConsulting.FileScope.Scope, IReadOnlyList{string}, ProjectOverrides?)"/>) has no file name for the folder to hold, and no name is invented: the
    ///         load reports a <c>PM0012</c> error and there is no output path. Give the
    ///         project an <c>output</c>, or use <see cref="Output"/>. The folder is a path chosen by the host, as
    ///         <see cref="Output"/> is, so it may lie outside the roots of a contained scope and it is not checked by the
    ///         loader; the folder need not exist, because the file scope that writes the file creates missing folders. The
    ///         path of the file is <see cref="PrintMarkProject.ResolvedOutputPath"/> (a relative folder stays relative to
    ///         the base folder of the file scope), and the host writes it through a scope that allows that folder, for
    ///         example the scope that is not confined (<see cref="PrintMarkCompiler.Compile(PrintMarkProject, DemaConsulting.FileScope.Scope, string?)"/>).
    ///     </para>
    ///     <para>
    ///         The value must not be empty or white space, and it cannot be combined with <see cref="Output"/>: both are
    ///         refused when the project is loaded (<see cref="ArgumentException"/>), because one names the file and the
    ///         other the folder of a file that is named by the project.
    ///     </para>
    /// </remarks>
    public string? OutputDirectory { get; init; }

    /// <summary>
    ///     Gets the log that receives the identity of every file that loading the project reads, and that the compilation of
    ///     the loaded project goes on filling, or <see langword="null"/> to let the project keep a log of its own.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see langword="null"/> by default: the loaded project then holds a private <see cref="FileReadLog"/> that the
    ///         overloads of <see cref="PrintMarkCompiler"/> that write a file use to
    ///         refuse an output that is a file the run read. A host that writes the output itself passes its own log here,
    ///         and asks it <see cref="FileReadLog.Contains"/> for the output path just before it replaces it.
    ///     </para>
    ///     <para>
    ///         The log gets the project file, the Markdown, code, and picture files that the parts list, the metadata files,
    ///         the theme files and the files they extend, the fonts and images that the themes name, and the attachments
    ///         (files of the project that are read as attachments included). Reading is recorded also when the project
    ///         has errors. The compilation adds the includes, pictures, diagram data, and fonts that it reads.
    ///     </para>
    /// </remarks>
    public FileReadLog? ReadLog { get; init; }
    /// <summary>
    ///     Gives the overrides that a load uses after checking the combinations that no single property can check.
    /// </summary>
    /// <remarks>
    ///     The two output settings are properties with <see langword="init"/> accessors, so neither can see the other when
    ///     it is set; the public entry points that load a project call this method instead, before any file is read. It
    ///     has no side effect.
    /// </remarks>
    /// <param name="overrides">The overrides of the caller, or <see langword="null"/> for none.</param>
    /// <returns>The overrides, or a default instance (no override at all) when <paramref name="overrides"/> is null.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when both <see cref="Output"/> and <see cref="OutputDirectory"/> are set, when
    ///     <see cref="OutputDirectory"/> is empty or white space, or when <see cref="SeverityOverrides"/> names a code that
    ///     <see cref="DiagnosticCatalog"/> does not define or a severity that is not defined.
    /// </exception>
    internal static ProjectOverrides Validated(ProjectOverrides? overrides)
    {
        overrides ??= new ProjectOverrides();

        // A code that no release defines is a typo; refusing it here keeps it from silently doing nothing
        _ = SeverityPolicy.Validated(overrides.SeverityOverrides, nameof(overrides));

        // A folder that is set must name something, and the exact output path leaves no file name for the folder to hold
        if (overrides.OutputDirectory is not null && string.IsNullOrWhiteSpace(overrides.OutputDirectory))
        {
            throw new ArgumentException("The output directory must not be empty or white space.", nameof(overrides));
        }

        if (overrides.OutputDirectory is not null && overrides.Output is not null)
        {
            throw new ArgumentException("The overrides cannot set both Output (the exact output file) and OutputDirectory (the folder for the file that the project names).", nameof(overrides));
        }

        return overrides;
    }

    /// <summary>
    ///     Gets the folder that the relative paths of a Pandoc defaults file are relative to: <see langword="true"/> for the
    ///     folder of the defaults file, <see langword="false"/> for the working folder, or <see langword="null"/> to let the
    ///     file decide.
    /// </summary>
    /// <remarks>
    ///     <see langword="null"/> by default: the <c>base</c> key of <c>x-printmark</c> in the defaults file decides, and
    ///     without it the paths are relative to the working folder (the base folder of the scope), as in Pandoc. A value
    ///     that is set wins over the key of the file. It applies to <c>input-files</c>, <c>metadata-files</c>, and
    ///     <c>resource-path</c> of a Pandoc defaults file only; a native project file is not affected, and <c>${.}</c> is
    ///     the folder of the defaults file with either value.
    /// </remarks>
    public bool? DefaultsFileBase { get; init; }

    /// <summary>
    ///     Gets the theme files that apply after the theme files of the project, in order.
    /// </summary>
    /// <remarks>
    ///     Empty by default. A read-only copy of the list that was set; it must not be null
    ///     (<see cref="ArgumentNullException"/>). The files are read through the scope that loads the project, in list
    ///     order, after the theme files of the project and before <see cref="Themes"/>; they rank below the heading
    ///     numbering and the <c>overrides</c> of the project file. Unlike a <see cref="ThemeSource"/>, a file may extend
    ///     another theme file.
    /// </remarks>
    public IReadOnlyList<string> ThemeFiles
    {
        get => _themeFiles;
        init => _themeFiles = (value ?? throw new ArgumentNullException(nameof(value))).ToList().AsReadOnly();
    }

    /// <summary>
    ///     Gets the themes, given as text, that apply after the theme files of the project and the theme files of
    ///     <see cref="ThemeFiles"/>, in list order.
    /// </summary>
    /// <remarks>
    ///     A read-only copy of the list that was set, so changing that list afterwards has no effect; empty by default.
    ///     The list must not be null and must not contain null entries. The themes rank above every theme file (those of
    ///     the project and <see cref="ThemeFiles"/>), and below the heading numbering of the project, the <c>overrides</c>
    ///     of the project file, and the layout options of the compiler; a later theme wins over an earlier one. The fonts
    ///     and images that a theme names are read through
    ///     the scope that the project is loaded with, from <see cref="ThemeSource.BaseFolder"/> and then the
    ///     <c>resource-path</c> of the project. A theme that has an error makes <see cref="PrintMarkProject.HasErrors"/>
    ///     true, as a bad theme file does. A theme that has no file is not embedded when the project attaches its files.
    ///     A theme made with <see cref="ThemeSource.FromHostFile"/> is a host input: it is read through its own host scope,
    ///     reads its fonts and images only from the folder of its file, and is embedded.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when the list that is set is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the list that is set contains a null entry.</exception>
    public IReadOnlyList<ThemeSource> Themes
    {
        get => _themes;
        init
        {
            var copy = ReadOnlyCopy.Of(value);
            if (copy.Any(theme => theme is null))
            {
                throw new ArgumentException("The themes must be a list without null entries.", nameof(value));
            }

            _themes = copy;
        }
    }
}
