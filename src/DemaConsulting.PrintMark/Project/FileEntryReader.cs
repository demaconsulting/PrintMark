using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Reads an entry of the <c>files</c> of a part that is a map (<c>{path: Rules.inc, as: code, language: vhdl, lines:
///     "10-40"}</c>): the path, the type, and the options of a listing or a figure.
/// </summary>
/// <remarks>
///     <para>
///         <b>Keys.</b> <c>path</c> (required), <c>as</c> (<c>markdown</c>, <c>code</c>, <c>text</c>, or <c>figure</c>),
///         and the options. A code file takes <c>language</c>, <c>lines</c>, <c>caption</c>, <c>label</c>,
///         <c>line-numbers</c>, <c>highlight</c>, and <c>start</c>; a text file the same without <c>language</c>; a figure
///         <c>caption</c>, <c>label</c>, <c>width</c>, <c>alt</c>, and <c>dpi</c>; a Markdown file none.
///     </para>
///     <para>
///         <b>Problems.</b> Every problem names the file and line of the value. An unknown <c>as</c>, a missing or empty
///         <c>path</c>, and a value of the wrong kind (<c>line-numbers: 3</c>) are errors. A value that cannot be used (a bad
///         <c>lines</c> or <c>highlight</c>, an unknown <c>language</c>, a <c>label</c> without the prefix of its target, an
///         unreadable <c>width</c>, a <c>dpi</c> out of range) and an option that does not apply to the type are warnings (errors
///         in strict mode) and are ignored. The type is known here when <c>as</c> is given or the path is one file (a pattern
///         such as <c>src/*</c> may match files of several types, so its options are not checked against a type).
///     </para>
/// </remarks>
internal static class FileEntryReader
{
    /// <summary>
    ///     The keys of an entry.
    /// </summary>
    private static readonly string[] Keys =
    [
        "path", "as", "language", "lines", "caption", "label", "line-numbers", "highlight", "start", "width", "alt", "dpi"
    ];

    /// <summary>
    ///     The options that each type takes.
    /// </summary>
    private static readonly Dictionary<FileKind, string[]> Options = new()
    {
        [FileKind.Markdown] = [],
        [FileKind.Code] = ["language", "lines", "caption", "label", "line-numbers", "highlight", "start"],
        [FileKind.Text] = ["lines", "caption", "label", "line-numbers", "highlight", "start"],
        [FileKind.Figure] = ["caption", "label", "width", "alt", "dpi"]
    };

    /// <summary>
    ///     Reads one map entry.
    /// </summary>
    /// <param name="map">The map.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <returns>The path as written (<see langword="null"/> after an error) and the entry.</returns>
    public static (string? Path, FileEntry Entry) Read(YamlMap map, YamlBinder binder)
    {
        binder.CheckKeys(map, Keys, "a file entry");

        string? path = null;
        if (map.Find("path") is { } pathEntry)
        {
            path = binder.AsText(pathEntry.Value, "'path'");
        }
        else
        {
            binder.Error(map, "A file entry needs a 'path'.");
        }

        FileKind? kind = null;
        if (map.Find("as") is { } asEntry && binder.AsText(asEntry.Value, "'as'") is { } name)
        {
            if (FileKinds.TryParse(name, out var parsed))
            {
                kind = parsed;
            }
            else
            {
                binder.Error(asEntry.Value, $"'as' must be markdown, code, text, or figure, not '{name}'.");
            }
        }

        // The type is known when it was written or when the path is one file; a pattern may match files of several types
        var known = kind ?? (path is not null && !ProjectPaths.IsPattern(path) ? FileKinds.Of(path) : null as FileKind?);
        var entry = new FileEntry(kind, Source: map.Source, Line: map.Line);
        foreach (var key in Keys.Where(key => key is not ("path" or "as")))
        {
            if (map.Find(key) is { } found && known is { } type && !Options[type].Contains(key))
            {
                binder.Report(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.ProjectFileProblem,
                    found.Value,
                    $"'{key}' does not apply to a {FileKinds.NameOf(type)} file and is ignored; {Applies(type)}");
                continue;
            }

            if (map.Find(key) is { } option)
            {
                entry = ReadOption(entry, key, option.Value, binder, path, known);
            }
        }

        return (path, entry);
    }

    /// <summary>
    ///     Says which options a type takes, for the end of a message.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The sentence.</returns>
    private static string Applies(FileKind type) =>
        Options[type].Length == 0
            ? "a Markdown file takes no option (write 'as: code', 'as: text', or 'as: figure' to list it as a listing or a figure)."
            : $"a {FileKinds.NameOf(type)} file takes {string.Join(", ", Options[type])}.";

    /// <summary>
    ///     Reads the value of one option into the entry.
    /// </summary>
    /// <param name="entry">The entry so far.</param>
    /// <param name="key">The key.</param>
    /// <param name="node">The value.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <param name="path">The path as written, or <see langword="null"/>.</param>
    /// <param name="known">The type, or <see langword="null"/> when it is not known here.</param>
    /// <returns>The entry with the option set.</returns>
    private static FileEntry ReadOption(FileEntry entry, string key, YamlNode node, YamlBinder binder, string? path, FileKind? known)
    {
        switch (key)
        {
            case "language":
                return binder.AsText(node, "'language'") is { } language ? entry with { Language = CheckLanguage(language, node, binder) } : entry;
            case "lines":
                return entry with { Lines = ReadRanges(node, "lines", "The whole file is shown.", binder) };
            case "highlight":
                return entry with { Highlight = ReadRanges(node, "highlight", "No line stands out.", binder) };
            case "caption":
                return binder.AsText(node, "'caption'") is { } caption && caption.Trim().Length > 0 ? entry with { Caption = caption.Trim() } : entry;
            case "label":
                return binder.AsText(node, "'label'") is { } label ? entry with { Label = CheckLabel(label, node, binder, known) } : entry;
            case "line-numbers":
                return binder.AsBool(node, "'line-numbers'") is { } numbers ? entry with { LineNumbers = numbers } : entry;
            case "start":
                return binder.AsInt(node, "'start'", 0, 1_000_000_000) is { } start ? entry with { Start = start } : entry;
            case "width":
                return entry with { Width = ReadWidth(node, binder) };
            case "alt":
                return binder.AsText(node, "'alt'") is { } alt ? entry with { Alt = alt } : entry;
            default:
                return entry with { Dpi = ReadDpi(node, binder, path) };
        }
    }

    /// <summary>
    ///     Warns about a language that the highlighter does not know.
    /// </summary>
    /// <param name="language">The language as written.</param>
    /// <param name="node">The value.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <returns>The language as written.</returns>
    private static string CheckLanguage(string language, YamlNode node, YamlBinder binder)
    {
        if (!FileKinds.IsKnownLanguage(language))
        {
            binder.Report(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ProjectFileProblem,
                node,
                $"The language '{language}' is not one that PrintMark highlights; the lines are shown as plain text. It highlights C, C++, C#, PowerShell, JSON, YAML, XML, shell, TOML, INI, Markdown, Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, and VHDL.");
        }

        return language;
    }

    /// <summary>
    ///     Reads a list of line ranges.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="key">The key, for the message.</param>
    /// <param name="fallback">What is done instead when the text is bad, for the message.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <returns>The ranges, or <see langword="null"/> when the value is not text or not a list of ranges.</returns>
    private static IReadOnlyList<LineRange>? ReadRanges(YamlNode node, string key, string fallback, YamlBinder binder)
    {
        if (binder.AsText(node, $"'{key}'") is not { } text)
        {
            return null;
        }

        if (LineSpec.TryParse(text, out var ranges, out var problem))
        {
            return ranges;
        }

        binder.Report(DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, node, $"'{key}': {problem} {fallback}");
        return null;
    }

    /// <summary>
    ///     Checks that a label starts with the prefix of its target.
    /// </summary>
    /// <param name="label">The label as written.</param>
    /// <param name="node">The value.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <param name="known">The type, or <see langword="null"/> when it is not known here.</param>
    /// <returns>The label, or <see langword="null"/> when it has not the prefix (it is ignored).</returns>
    private static string? CheckLabel(string label, YamlNode node, YamlBinder binder, FileKind? known)
    {
        string? prefix = known switch
        {
            FileKind.Figure => "fig:",
            FileKind.Code or FileKind.Text => "lst:",
            _ => null
        };
        if (prefix is null || (label.StartsWith(prefix, StringComparison.Ordinal) && label.Length > prefix.Length))
        {
            return label;
        }

        binder.Report(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.ProjectFileProblem,
            node,
            $"'label' of a {FileKinds.NameOf(known!.Value)} file must start with '{prefix}' and name the target, such as '{prefix}main'; the label '{label}' is ignored.");
        return null;
    }

    /// <summary>
    ///     Reads the width of a figure.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <returns>The width, or <see langword="null"/> when the value is not a length (the natural size is used).</returns>
    private static Length? ReadWidth(YamlNode node, YamlBinder binder)
    {
        if (binder.AsText(node, "'width'") is not { } text)
        {
            return null;
        }

        if (PictureRef.ReadSize(text) is { } width)
        {
            return width;
        }

        binder.Report(DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, node, $"'width' must be a length such as 50%, 8cm, or 400px, not '{text}'; the natural size is used.");
        return null;
    }

    /// <summary>
    ///     Reads the resolution of a figure that is a page.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="binder">The binder that reports problems.</param>
    /// <param name="path">The path as written, which tells whether the picture has a resolution.</param>
    /// <returns>The resolution, or <see langword="null"/> when the value is out of range or the picture has none (the dpi of the figure style is used).</returns>
    private static double? ReadDpi(YamlNode node, YamlBinder binder, string? path)
    {
        if (binder.AsText(node, "'dpi'") is not { } text)
        {
            return null;
        }

        if (!PictureRef.TryReadDpi(text, out var dpi))
        {
            binder.Report(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ProjectFileProblem,
                node,
                $"'dpi' must be a number from {PictureRef.MinDpi:0} to {PictureRef.MaxDpi:0}, not '{text}'; the dpi of the figure style is used.");
            return null;
        }

        if (path is not null && !ProjectPaths.IsPattern(path) && !PictureRef.TakesDpi(FileKinds.ExtensionOf(path)))
        {
            binder.Report(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ProjectFileProblem,
                node,
                $"'dpi' is not used by a '{FileKinds.ExtensionOf(path).TrimStart('.')}' picture (only the pages of a PDF file, a PowerPoint slide, and a Visio page have a resolution) and is ignored.");
            return null;
        }

        return dpi;
    }
}
