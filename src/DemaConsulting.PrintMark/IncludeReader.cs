using DemaConsulting.FileScope;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark;

/// <summary>
///     Reads the files that fenced code blocks include (<c>```cs {include="src/Parser.cs"}</c>) through the resolver that
///     reads the other files of the content, so that the file access mode and the allowed roots of the caller apply to them
///     exactly as they apply to a picture.
/// </summary>
/// <remarks>
///     <para>
///         The path is relative to the folder of the Markdown file that has the fence, as the path of an image is. Whether
///         the file may be read is decided by the resolver alone (the roots, the link mode, and the limits), never by
///         looking at the text of the path. The text is read as UTF-8 by the decoder of every text input (a byte order
///         mark is honored; bytes that are not clean text are reported as PM0055 by the parser). The file is only
///         ever shown as a listing: it is not parsed, so an included file cannot include another.
///     </para>
///     <para>
///         Instances are not thread-safe; one is made for each compilation.
///     </para>
/// </remarks>
internal sealed class IncludeReader
{
    /// <summary>
    ///     The resolver that the files are read through, with the limits applied, or <see langword="null"/> when there is no
    ///     file to read.
    /// </summary>
    private readonly IResourceResolver? _resources;

    /// <summary>
    ///     Initializes a new instance of the <see cref="IncludeReader"/> class.
    /// </summary>
    /// <param name="resources">The resolver that reads the content, or <see langword="null"/> when the compilation has no files.</param>
    /// <param name="limits">The limits on what is read, or <see langword="null"/> for the defaults (16 MiB for each resource).</param>
    public IncludeReader(IResourceResolver? resources, ResourceLimits? limits = null)
    {
        _resources = resources?.WithLimits(limits ?? new ResourceLimits());
    }

    /// <summary>
    ///     Reads an included file.
    /// </summary>
    /// <param name="sourceName">The name of the Markdown source that has the fence; its folder is where the path starts.</param>
    /// <param name="reference">The path as written in the fence.</param>
    /// <param name="text">Receives the text of the file.</param>
    /// <param name="problem">Receives the reason when the file cannot be read.</param>
    /// <param name="decoding">Receives what the bytes of the file decoded to, including what was found out about them, or <see langword="null"/> when the file was not read.</param>
    /// <returns><see langword="true"/> when the file was read.</returns>
    public bool TryRead(string sourceName, string reference, out string text, out string problem, out TextDecoding? decoding)
    {
        text = string.Empty;
        problem = string.Empty;
        decoding = null;
        if (_resources is null)
        {
            problem = $"The file '{reference}' cannot be read: there is no file scope or resource resolver (compile a file or a project, or set CompileOptions.Resources).";
            return false;
        }

        var folder = ProjectPaths.FolderOf(sourceName);
        if (!ProjectPaths.TryResolve(reference, folder, folder, out var path, out var malformed))
        {
            problem = malformed;
            return false;
        }

        try
        {
            if (_resources.TryOpen(path, ContentLocation.Root, out var resource, out var decision))
            {
                using (resource)
                {
                    decoding = TextDecoder.Decode(resource.Stream);
                    text = decoding.Text;
                    return true;
                }
            }

            // A refusal is final and its message already ends with the fix that it suggests
            problem = decision.IsMissing()
                ? $"The file '{reference}' was not found (looked next to the Markdown file)."
                : $"The file '{reference}' was not found or may not be read through the file scope: {decision.Message}";
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            problem = $"The file '{reference}' cannot be read: {ex.Message}";
        }

        return false;
    }
}
