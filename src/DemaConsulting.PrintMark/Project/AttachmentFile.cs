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
