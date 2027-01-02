using DemaConsulting.FileScope;
using DemaConsulting.PdfKit;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     A file to embed in the PDF file as an attachment (an associated file of PDF/A-3).
/// </summary>
/// <param name="Name">The name of the attachment, a path with forward slashes that is unique in the document.</param>
/// <param name="Bytes">The content of the file.</param>
/// <param name="MediaType">The media (MIME) type.</param>
/// <param name="Description">A description that viewers show, or <see langword="null"/> for none.</param>
/// <param name="Relationship">How the file relates to the document.</param>
internal sealed record AttachmentFile(
    string Name,
    byte[] Bytes,
    string MediaType,
    string? Description,
    PdfAssociatedFileRelationship Relationship)
{
    /// <summary>
    ///     Gets the media type for the extension of a file name; <c>application/octet-stream</c> for an unknown extension.
    /// </summary>
    /// <param name="name">The file name or path.</param>
    /// <returns>The media type.</returns>
    public static string MediaTypeOf(string name) =>
        Path.GetExtension(name).ToLowerInvariant() switch
        {
            ".md" or ".markdown" => "text/markdown",
            ".yaml" or ".yml" => "application/yaml",
            ".json" => "application/json",
            ".txt" => "text/plain",
            ".csv" => "text/csv",
            ".xml" => "application/xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };

    /// <summary>
    ///     Makes an attachment name from a path of a source: forward slashes, no empty, <c>.</c>, or <c>..</c> parts, and no
    ///     drive or root, so that the name is the same wherever the project is built.
    /// </summary>
    /// <param name="path">The path or name of a source.</param>
    /// <returns>The name; <c>source.md</c> when nothing is left.</returns>
    public static string NameOf(string path)
    {
        var parts = path.Replace('\\', '/').Split('/').Where(part => part.Length > 0 && part != "." && part != ".." && !part.EndsWith(':'));
        var name = string.Join('/', parts);
        return name.Length == 0 ? "source.md" : name;
    }

    /// <summary>
    ///     Makes an attachment name from a path of a file relative to a folder, so that the name depends on where the file
    ///     is inside the project and never on the working folder of the build.
    /// </summary>
    /// <remarks>
    ///     The paths are first made lexical-clean (<c>.</c> parts dropped, <c>a/..</c> collapsed). A file is below the
    ///     folder only when the folder is a leading part of the path and nothing but names follows it; a path that still
    ///     has a <c>..</c> after the folder (it leaves the folder), or that starts somewhere else, is outside, and an
    ///     outside file is named by its file name alone. Callers that can reach the file system pass full paths (see
    ///     <see cref="NameIn(Scope?, string, string)"/>), because only full paths tell whether a path that leaves the
    ///     folder with <c>..</c> comes back into it.
    /// </remarks>
    /// <param name="folder">
    ///     The folder that names are relative to (the folder of the project file, or the common folder of the inputs), in
    ///     the same coordinates as <paramref name="path"/>; empty for the base folder of the scope.
    /// </param>
    /// <param name="path">The path of the file, in the same coordinates as <paramref name="folder"/>.</param>
    /// <returns>
    ///     The path below <paramref name="folder"/> with forward slashes, or just the file name when the file is not below
    ///     the folder (or is at a root of the file system while the folder is empty); see <see cref="NameOf(string)"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="folder"/> or <paramref name="path"/> is null.</exception>
    public static string NameIn(string folder, string path)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(path);

        var folderParts = Segments(folder);
        var pathParts = Segments(path);
        var normalized = path.Replace('\\', '/');
        var rooted = normalized.StartsWith('/') || (normalized.Length >= 2 && char.IsAsciiLetter(normalized[0]) && normalized[1] == ':');
        var inside = pathParts.Count > folderParts.Count
            && !(rooted && folderParts.Count == 0)
            && folderParts.Zip(pathParts).All(pair => string.Equals(pair.First, pair.Second, StringComparison.Ordinal))
            && !pathParts.Skip(folderParts.Count).Contains("..");
        string name;
        if (inside)
        {
            name = string.Join('/', pathParts.Skip(folderParts.Count));
        }
        else
        {
            name = pathParts.Count > 0 && pathParts[^1] != ".." ? pathParts[^1] : path;
        }

        return NameOf(name);
    }

    /// <summary>
    ///     Makes an attachment name like <see cref="NameIn(string, string)"/>, but from the full paths of the folder and
    ///     the file when a scope is given, so that the answer is the same wherever the build runs: a path that leaves the
    ///     folder with <c>..</c> and comes back is below it however many <c>..</c> the base folder of the build needs.
    /// </summary>
    /// <param name="scope">The file scope whose base folder the paths are relative to, or <see langword="null"/> to use the paths as they are.</param>
    /// <param name="folder">The folder that names are relative to; empty for the base folder of the scope.</param>
    /// <param name="path">The path of the file.</param>
    /// <returns>The name; see <see cref="NameIn(string, string)"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="folder"/> or <paramref name="path"/> is null.</exception>
    public static string NameIn(Scope? scope, string folder, string path) =>
        NameIn(FullPath(scope, folder), FullPath(scope, path));

    /// <summary>
    ///     Makes the full path of a path of a scope, without touching the file system, so that two builds from different
    ///     base folders see the same path for the same file.
    /// </summary>
    /// <param name="scope">The file scope, or <see langword="null"/> when no file system is known.</param>
    /// <param name="path">The path as a path of the scope; empty for the base folder.</param>
    /// <returns>
    ///     The full path; the path itself when there is no scope or the scope cannot make sense of the path (which is
    ///     reported where the file is read).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    public static string FullPath(Scope? scope, string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (scope is null)
        {
            return path;
        }

        try
        {
            return path.Length == 0 ? scope.BaseDirectory : scope.Resolve(path);
        }
        catch (Exception ex) when (ex is PathException or ObjectDisposedException)
        {
            return path;
        }
    }

    /// <summary>
    ///     Finds the deepest folder that holds all the given files, so that names made relative to it are the same wherever
    ///     the files are built from.
    /// </summary>
    /// <param name="paths">The paths of the files, as full paths when the file system is known. Must not be null.</param>
    /// <returns>The common folder with forward slashes; empty when the files share no folder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="paths"/> is null.</exception>
    public static string CommonFolder(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        List<string>? common = null;
        foreach (var path in paths)
        {
            // Only the folders count, so the last segment (the file name) is left out
            var folders = Segments(path).SkipLast(1).ToList();
            common = common is null
                ? folders
                : [.. common.Zip(folders).TakeWhile(pair => string.Equals(pair.First, pair.Second, StringComparison.Ordinal)).Select(pair => pair.First)];
        }

        return string.Join('/', common ?? []);
    }

    /// <summary>
    ///     Checks an attachment name that a project writes: it must be a relative path of names, so that it cannot reach
    ///     outside the document or depend on the machine.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="problem">Receives what is wrong with the name, or an empty string.</param>
    /// <returns><see langword="true"/> when the name is usable.</returns>
    public static bool IsValidName(string name, out string problem)
    {
        problem = string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            problem = "is empty";
            return false;
        }

        var normalized = name.Replace('\\', '/');
        if (normalized.StartsWith('/') || (normalized.Length >= 2 && char.IsAsciiLetter(normalized[0]) && normalized[1] == ':'))
        {
            problem = "must be relative, not a rooted or drive path";
            return false;
        }

        foreach (var part in normalized.Split('/'))
        {
            if (part.Length == 0 || part is "." or "..")
            {
                problem = "must not have an empty, '.', or '..' part";
                return false;
            }

            if (part.Contains(':', StringComparison.Ordinal) || part.Any(char.IsControl))
            {
                problem = "must not contain ':' or control characters";
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Checks a media type that a host gives for an attachment made in memory: it is written as the <c>/Subtype</c> name
    ///     of the embedded file, so it must be a MIME name, which is <c>type/subtype</c> without parameters.
    /// </summary>
    /// <remarks>
    ///     The rule is the restricted name of RFC 6838: each of the two parts is one to 127 characters from the ASCII
    ///     letters and digits and <c>!#$&amp;^_.+-</c>, and starts with a letter or a digit; there is no white space and no
    ///     parameter (<c>text/plain; charset=utf-8</c> is refused). Only <see langword="null"/> means "derive it from the
    ///     name", so empty or white space text is invalid here. The rule is for the attachments of the host; the media
    ///     types that a project file writes stay free text, as they always were.
    /// </remarks>
    /// <param name="mediaType">The media type as written. Must not be null.</param>
    /// <param name="problem">Receives what is wrong with the media type, or an empty string.</param>
    /// <returns><see langword="true"/> when the media type is usable.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mediaType"/> is null.</exception>
    public static bool IsValidMediaType(string mediaType, out string problem)
    {
        ArgumentNullException.ThrowIfNull(mediaType);

        problem = string.Empty;
        if (mediaType.Length == 0 || mediaType.All(char.IsWhiteSpace))
        {
            problem = "is empty";
            return false;
        }

        // Exactly one slash separates the type from the subtype, and nothing else (no parameters, no white space)
        var parts = mediaType.Split('/');
        if (parts.Length != 2 || parts.Any(part => !IsRestrictedName(part)))
        {
            problem = "must be of the form 'type/subtype' with letters, digits, and the characters !#$&^_.+- only (no parameters or white space)";
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Writes a media type that passed <see cref="IsValidMediaType(string, out string)"/> in the one spelling that the
    ///     file uses, so that the bytes do not depend on how the host wrote the case.
    /// </summary>
    /// <param name="mediaType">A valid media type. Must not be null.</param>
    /// <returns>The media type in lower case.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="mediaType"/> is null.</exception>
    public static string NormalizeMediaType(string mediaType)
    {
        ArgumentNullException.ThrowIfNull(mediaType);
        return mediaType.ToLowerInvariant();
    }

    /// <summary>
    ///     Maps the relationship of the public API to the one of the PDF library.
    /// </summary>
    /// <param name="relationship">The relationship of an <see cref="AttachmentSource"/>.</param>
    /// <returns>The relationship that is written to the file.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="relationship"/> is not a defined value.</exception>
    public static PdfAssociatedFileRelationship ToPdf(AttachmentRelationship relationship) =>
        relationship switch
        {
            AttachmentRelationship.Unspecified => PdfAssociatedFileRelationship.Unspecified,
            AttachmentRelationship.Source => PdfAssociatedFileRelationship.Source,
            AttachmentRelationship.Data => PdfAssociatedFileRelationship.Data,
            AttachmentRelationship.Alternative => PdfAssociatedFileRelationship.Alternative,
            AttachmentRelationship.Supplement => PdfAssociatedFileRelationship.Supplement,
            _ => throw new ArgumentOutOfRangeException(nameof(relationship), relationship, "The relationship is not defined.")
        };

    /// <summary>
    ///     Tells whether one part (the type or the subtype) of a media type is a restricted name of RFC 6838.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <returns><see langword="true"/> when the part is one to 127 permitted characters and starts with a letter or digit.</returns>
    private static bool IsRestrictedName(string part) =>
        part.Length is >= 1 and <= 127
        && char.IsAsciiLetterOrDigit(part[0])
        && part.All(c => char.IsAsciiLetterOrDigit(c) || "!#$&^_.+-".Contains(c, StringComparison.Ordinal));

    /// <summary>
    ///     Splits a path into its non-empty parts, treating both kinds of slash as separators, and cleans it lexically:
    ///     <c>.</c> parts are dropped and a <c>..</c> removes the part before it. A <c>..</c> with nothing to remove stays,
    ///     because it leaves the folder that the path starts in.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The parts, without empty and <c>.</c> parts.</returns>
    private static List<string> Segments(string path)
    {
        var parts = new List<string>();
        foreach (var part in path.Replace('\\', '/').Split('/').Where(part => part.Length > 0 && part != "."))
        {
            if (part == ".." && parts.Count > 0 && parts[^1] != ".." && !parts[^1].EndsWith(':'))
            {
                parts.RemoveAt(parts.Count - 1);
            }
            else
            {
                parts.Add(part);
            }
        }

        return parts;
    }

    /// <summary>
    ///     Reads a relationship name.
    /// </summary>
    /// <param name="text">The name: source, data, supplement, alternative, or unspecified.</param>
    /// <param name="relationship">Receives the relationship.</param>
    /// <returns><see langword="true"/> when the name is known.</returns>
    public static bool TryParseRelationship(string text, out PdfAssociatedFileRelationship relationship)
    {
        switch (text)
        {
            case "source":
                relationship = PdfAssociatedFileRelationship.Source;
                return true;
            case "data":
                relationship = PdfAssociatedFileRelationship.Data;
                return true;
            case "supplement":
                relationship = PdfAssociatedFileRelationship.Supplement;
                return true;
            case "alternative":
                relationship = PdfAssociatedFileRelationship.Alternative;
                return true;
            case "unspecified":
                relationship = PdfAssociatedFileRelationship.Unspecified;
                return true;
            default:
                relationship = PdfAssociatedFileRelationship.Unspecified;
                return false;
        }
    }
}

/// <summary>
///     One extra file of the <c>attachments.files</c> list of a project.
/// </summary>
/// <param name="Path">The path of the file as a scope path.</param>
/// <param name="Name">The attachment name, or <see langword="null"/> for the path.</param>
/// <param name="Description">The description, or <see langword="null"/>.</param>
/// <param name="MediaType">The media type, or <see langword="null"/> for the one of the extension.</param>
/// <param name="Relationship">The relationship, or <see langword="null"/> for the project default.</param>
internal sealed record AttachmentEntry(
    string Path,
    string? Name,
    string? Description,
    string? MediaType,
    PdfAssociatedFileRelationship? Relationship);

/// <summary>
///     The <c>attachments</c> key of a project.
/// </summary>
/// <param name="Sources">Whether the Markdown sources are embedded.</param>
/// <param name="ProjectFiles">Whether the project file and the theme files that were applied are embedded.</param>
/// <param name="Files">The extra files.</param>
/// <param name="Relationship">The relationship of the sources and project files.</param>
internal sealed record AttachmentSpec(
    bool Sources,
    bool ProjectFiles,
    IReadOnlyList<AttachmentEntry> Files,
    PdfAssociatedFileRelationship Relationship);
