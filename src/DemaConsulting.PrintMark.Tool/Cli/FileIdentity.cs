// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     Decides whether two file names reach the same file on this file system.
/// </summary>
/// <remarks>
///     The tool must never overwrite or truncate one of its inputs with an output (the PDF file or the log file), and
///     two names can reach one file in ways that a text comparison misses: a symbolic link or junction on the file
///     itself or on any folder of its path, and a letter-case variant on a case-insensitive volume. The unit answers
///     the question by resolving every link of the path and, when the paths differ only in case, by asking the file
///     system. Stateless and thread-safe.
/// </remarks>
internal static class FileIdentity
{
    /// <summary>
    ///     The most links that are followed while one path is resolved; a longer chain, or a loop, ends the resolution
    ///     and leaves the rest of the path as it is.
    /// </summary>
    private const int MaxLinkDepth = 40;

    /// <summary>
    ///     Gets the canonical full path of a file: the full path in which every existing link, in every folder of the
    ///     path and in the file name, is replaced by its final target.
    /// </summary>
    /// <param name="path">The path as typed; the file need not exist.</param>
    /// <returns>The canonical full path; the part of the path that does not exist is appended as typed.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty or not a valid path.</exception>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">Thrown when <paramref name="path"/> has an unsupported format.</exception>
    /// <exception cref="PathTooLongException">Thrown when the full path exceeds the system-defined maximum length.</exception>
    /// <remarks>
    ///     A link that cannot be resolved (a loop, or one that the user may not read) is not followed, so the result
    ///     then names the link itself.
    /// </remarks>
    internal static string GetCanonicalPath(string path) => Canonicalize(Path.GetFullPath(path), 0);

    /// <summary>
    ///     Determines whether two paths name the same file on this file system.
    /// </summary>
    /// <param name="first">The first path as typed; the file need not exist.</param>
    /// <param name="second">The second path as typed; the file need not exist.</param>
    /// <returns>
    ///     <see langword="true"/> when the canonical paths are equal, or differ only in letter case and the file system
    ///     treats them as one file; otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when a path is empty or not a valid path.</exception>
    /// <exception cref="ArgumentNullException">Thrown when a path is <see langword="null"/>.</exception>
    /// <remarks>
    ///     Whether letter case matters is a property of the volume (Windows and the default macOS volumes ignore it;
    ///     Linux does not), so it is asked of the file system instead of the platform: when the two canonical paths
    ///     differ only in case, they are the same file when both exist and carry the same size and time stamps. On a
    ///     case-sensitive volume a second file with a case-variant name does not exist, or is another file; two such
    ///     files with the same size and both time stamps would be taken for one, which is the safe side because the
    ///     tool then refuses to write instead of overwriting.
    /// </remarks>
    internal static bool IsSameFile(string first, string second)
    {
        var a = GetCanonicalPath(first);
        var b = GetCanonicalPath(second);
        if (string.Equals(a, b, StringComparison.Ordinal))
        {
            return true;
        }

        if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || !File.Exists(a) || !File.Exists(b))
        {
            return false;
        }

        var infoA = new FileInfo(a);
        var infoB = new FileInfo(b);
        return infoA.Length == infoB.Length
               && infoA.LastWriteTimeUtc == infoB.LastWriteTimeUtc
               && infoA.CreationTimeUtc == infoB.CreationTimeUtc;
    }

    /// <summary>
    ///     Resolves every link of a full path, walking from the root to the last name.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <param name="depth">The number of links followed so far in the chain of calls that led here.</param>
    /// <returns>The full path without links.</returns>
    private static string Canonicalize(string fullPath, int depth)
    {
        // Walk the path from its root: a link can stand at any name, and each step is resolved before the next name is
        // added, so a link in a folder is replaced by its target before the names below it are looked at
        var root = Path.GetPathRoot(fullPath) ?? string.Empty;
        var current = root;
        var names = fullPath[root.Length..]
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        foreach (var name in names)
        {
            current = Path.Join(current, name);

            // A target may lie below a link of its own, so it is resolved in full; the depth limit ends a loop
            var target = depth < MaxLinkDepth ? ResolveLink(current) : null;
            if (target is not null)
            {
                current = Canonicalize(target, depth + 1);
            }
        }

        return current;
    }

    /// <summary>
    ///     Gets the final target of a link.
    /// </summary>
    /// <param name="path">The full path of a file or folder; it need not exist.</param>
    /// <returns>
    ///     The full path of the final target, or <see langword="null"/> when the path is not a link or the link
    ///     cannot be resolved.
    /// </returns>
    private static string? ResolveLink(string path)
    {
        try
        {
            FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
            return info.LinkTarget is null ? null : info.ResolveLinkTarget(returnFinalTarget: true)?.FullName;
        }
        catch (IOException)
        {
            // A loop or a broken link: the link is compared by its own path
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
