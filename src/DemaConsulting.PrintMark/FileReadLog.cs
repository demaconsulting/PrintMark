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

using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark;

/// <summary>
///     The set of files that a run read, kept by file identity so that a host can refuse to replace one of them with an
///     output.
/// </summary>
/// <remarks>
///     <para>
///         A document names its files itself (Markdown, metadata, themes, attachments, includes, pictures, diagram data,
///         fonts), and an output that replaces one of them destroys an input of the next run. Instead of listing the files
///         that might matter, the library records every file that it reads through a <see cref="Scope"/> or an
///         <see cref="IResourceResolver"/> in one log, and a host asks the log whether an output path is one of them
///         (<see cref="Contains"/>) just before it replaces the path. Pass one log to <see cref="CompileOptions.ReadLog"/>
///         and <see cref="ProjectOverrides.ReadLog"/> to collect the reads of the load and of the compilation.
///     </para>
///     <para>
///         A file is recorded by its identity (<see cref="FileId"/>: volume and file index, or device and inode), never by
///         the text of its path, so a link, a junction, a letter-case variant, and a hard link of a file that was read all
///         count as that file. On a file system that reports no identity the real path is compared instead, which does not
///         recognize a hard link. Files that are read outside the library's resolvers (the fonts installed on the machine)
///         and files that a custom <see cref="IResourceResolver"/> opens without reporting a real path in
///         <see cref="Resource.Identity"/> are not recorded; a host that reads a file itself records it with
///         <see cref="Add"/>.
///     </para>
///     <para>
///         The log is safe to use from several threads.
///     </para>
/// </remarks>
/// <example>
///     Refuse to replace a file that the compilation read.
///     <code language="csharp">
/// using System;
/// using DemaConsulting.FileScope;
/// using DemaConsulting.PrintMark;
///
/// using var scope = Scope.Trusted();
/// var reads = new FileReadLog();
/// var project = PrintMarkProject.Load(scope, "printmark.yaml", new ProjectOverrides { ReadLog = reads });
/// var pdf = new PrintMarkCompiler(new CompileOptions { ReadLog = reads }).Compile(project, out _);
/// if (reads.Contains(scope, "out/book.pdf"))
/// {
///     throw new InvalidOperationException("The output is a file that the compilation read.");
/// }
///
/// scope.WriteFile("out/book.pdf", pdf);
/// </code>
/// </example>
public sealed class FileReadLog
{
    /// <summary>
    ///     The text that starts the identity of a resource that came from memory, which is not a file.
    /// </summary>
    private const string MemoryIdentityPrefix = "memory:";

    /// <summary>
    ///     Guards every field below.
    /// </summary>
    private readonly Lock _gate = new();

    /// <summary>
    ///     The identities of the files that were read.
    /// </summary>
    private readonly HashSet<FileId> _ids = [];

    /// <summary>
    ///     The real paths of the files that were read and whose file system reports no identity (a best-effort fallback).
    /// </summary>
    private readonly HashSet<string> _paths = new(PathIdentity.Comparer);

    /// <summary>
    ///     The recorders of the resolvers that were watched, and how many of their accesses were taken into the sets.
    /// </summary>
    private readonly List<(RecordingResources Recorder, int Taken)> _recorders = [];

    /// <summary>
    ///     Records the identity of the existing file at a path of a scope.
    /// </summary>
    /// <param name="scope">The scope that the path belongs to. Must not be null.</param>
    /// <param name="path">The path of the file as the scope reads it. Must not be null.</param>
    /// <remarks>
    ///     Use it for a file that the host reads itself and turns into a source that has no file of its own (a
    ///     <see cref="MarkdownSource"/> or a <see cref="ThemeSource"/> made from text or from a stream); the factories that
    ///     read a file (<see cref="MarkdownSource.FromFile"/>, <see cref="ThemeSource.FromFile"/>,
    ///     <see cref="ThemeSource.FromHostFile"/>) keep the identity of the file themselves. A path that does not exist, that the scope refuses, or
    ///     whose identity cannot be found records nothing, because there is no file to protect. The identity is
    ///     taken when the method is called; a file that is replaced afterwards is a different file.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="path"/> is null.</exception>
    public void Add(Scope scope, string path)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(path);

        // A file that is not there (or not allowed) was not read, so there is nothing to keep
        if (!ExistingFile(scope, path))
        {
            return;
        }

        Identify(scope, path, out var id, out var real);
        lock (_gate)
        {
            Record(id, real);
        }
    }

    /// <summary>
    ///     Decorates a resolver so that every file it opens is recorded.
    /// </summary>
    /// <param name="inner">The resolver that does the work. Must not be null.</param>
    /// <returns>A resolver that behaves as <paramref name="inner"/> and records what it opens.</returns>
    /// <remarks>
    ///     The files are identified from <see cref="Resource.Identity"/> (the real path of an opened file) when
    ///     <see cref="Contains"/> is first asked, so the decoration costs one list entry per resolution. An identity of a
    ///     resource that is not a file on disk (it starts with <c>memory:</c>) and a resolution that was refused or found
    ///     nothing records nothing.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="inner"/> is null.</exception>
    public IResourceResolver Watch(IResourceResolver inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        var recorder = inner.Recording();
        lock (_gate)
        {
            _recorders.Add((recorder, 0));
        }

        return recorder;
    }

    /// <summary>
    ///     Decides whether the existing file at a path is one of the files that were read.
    /// </summary>
    /// <param name="scope">The scope that the path belongs to. Must not be null.</param>
    /// <param name="path">The path of the output that is about to be written. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> when a file exists at the path and it is one of the files that were read;
    ///     <see langword="false"/> when nothing exists there (a new file cannot have been read), when the scope refuses the
    ///     path (the write is refused by the same scope), or when the file is not one of them.
    /// </returns>
    /// <remarks>
    ///     The path is followed through links, as a read follows them, so a link to a file that was read answers
    ///     <see langword="true"/>. When the scope reports no identity for the file the real path is looked for in the
    ///     log, which is the best a file system without identities allows.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="scope"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="IOException">
    ///     Thrown when a file exists at the path and neither its identity nor its real path can be found: the answer cannot
    ///     be given, and a host must treat that as a refusal.
    /// </exception>
    public bool Contains(Scope scope, string path)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(path);

        if (!ExistingFile(scope, path))
        {
            return false;
        }

        // The file exists: it is a read file when its identity (or, without one, its real path) was recorded
        if (!Identify(scope, path, out var id, out var real))
        {
            throw new IOException($"The identity of '{path}' cannot be determined, so it cannot be compared with the files that were read");
        }

        lock (_gate)
        {
            TakeRecordedAccesses();
            return (id != default && _ids.Contains(id)) || (real is not null && _paths.Contains(real));
        }
    }

    /// <summary>
    ///     Decorates a resolver with the log when there is one.
    /// </summary>
    /// <param name="log">The log, or <see langword="null"/> to record nothing.</param>
    /// <param name="inner">The resolver, or <see langword="null"/>.</param>
    /// <returns><paramref name="inner"/> itself when either argument is null; otherwise the watched resolver.</returns>
    internal static IResourceResolver? Watch(FileReadLog? log, IResourceResolver? inner) =>
        log is null || inner is null ? inner : log.Watch(inner);

    /// <summary>
    ///     Identifies an existing file that was read, kept by a source (<see cref="MarkdownSource"/>,
    ///     <see cref="ThemeSource"/>) until a run uses it.
    /// </summary>
    /// <param name="Id">The file identity, or the default value when the file system reports none.</param>
    /// <param name="RealPath">The real path of the file, or <see langword="null"/> when it cannot be found.</param>
    internal readonly record struct Origin(FileId Id, string? RealPath);

    /// <summary>
    ///     Captures the identity of the file that a factory has just read through a scope.
    /// </summary>
    /// <param name="scope">The scope that read the file.</param>
    /// <param name="path">The path of the file as the scope reads it.</param>
    /// <returns>The identity of the file, or <see langword="null"/> when there is no such file or no identity can be found.</returns>
    /// <remarks>
    ///     The identity is taken from the scope that read the file (after the read, as a read handle has no identity), so
    ///     the source keeps the file itself and not the text of a path, which another scope would resolve elsewhere.
    /// </remarks>
    internal static Origin? Capture(Scope scope, string path) =>
        ExistingFile(scope, path) && Identify(scope, path, out var id, out var real) ? new Origin(id, real) : null;

    /// <summary>
    ///     Captures the identity of the resource that a factory has just read through a resolver.
    /// </summary>
    /// <param name="identity">The <see cref="Resource.Identity"/> of the resource that was opened.</param>
    /// <returns>The identity of the file, or <see langword="null"/> when the resource is not a file on disk.</returns>
    internal static Origin? Capture(string? identity)
    {
        if (identity is null || identity.StartsWith(MemoryIdentityPrefix, StringComparison.Ordinal) || !Path.IsPathFullyQualified(identity))
        {
            return null;
        }

        // The file system may report no identity (the resource was opened, so it exists): the real path is then all there is
        return FileId.TryGet(identity, out var id) ? new Origin(id, null) : new Origin(default, identity);
    }

    /// <summary>
    ///     Records the file that a source was read from when there is a log.
    /// </summary>
    /// <param name="log">The log, or <see langword="null"/> to record nothing.</param>
    /// <param name="origin">The identity that the source kept, or <see langword="null"/> for a source that has no file.</param>
    internal static void Note(FileReadLog? log, Origin? origin)
    {
        if (log is null || origin is not { } found)
        {
            return;
        }

        lock (log._gate)
        {
            log.Record(found.Id, found.RealPath);
        }
    }

    /// <summary>
    ///     Records a file read through a scope when there is a log.
    /// </summary>
    /// <param name="log">The log, or <see langword="null"/> to record nothing.</param>
    /// <param name="scope">The scope that read the file.</param>
    /// <param name="path">The path of the file as the scope reads it.</param>
    internal static void Note(FileReadLog? log, Scope scope, string path) => log?.Add(scope, path);

    /// <summary>
    ///     Tells whether a regular file exists at a path, without throwing for a path that the scope refuses.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="path">The path.</param>
    /// <returns><see langword="true"/> when the scope allows the path and the file exists.</returns>
    private static bool ExistingFile(Scope scope, string path)
    {
        try
        {
            return scope.TryFileExists(path, out var exists, out _) && exists;
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Finds the identity and the real path of an existing file.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <param name="path">The path of the file.</param>
    /// <param name="id">Receives the file identity, or the default value when the file system reports none.</param>
    /// <param name="real">Receives the real path, or <see langword="null"/> when it cannot be found.</param>
    /// <returns><see langword="true"/> when at least one of them was found.</returns>
    /// <remarks>
    ///     The scope is asked first (it follows its link mode); a scope refuses the facts of a hard-linked file inside its
    ///     roots, so the identity is then taken from the real path, which follows every link as a trusted read does.
    /// </remarks>
    private static bool Identify(Scope scope, string path, out FileId id, out string? real)
    {
        id = default;
        real = null;
        try
        {
            if (scope.TryGetInfo(path, out var info, out _) && info.FileId != default)
            {
                id = info.FileId;
            }

            if (scope.TryGetRealPath(path, out var found, out _) && found is not null)
            {
                real = found;
                if (id == default && FileId.TryGet(found, out var fromPath))
                {
                    id = fromPath;
                }
            }
        }
        catch (Exception ex) when (ex is PathException or IOException or UnauthorizedAccessException)
        {
            // What could not be found is simply not known; the caller decides what that means
        }

        return id != default || real is not null;
    }

    /// <summary>
    ///     Adds a file to the sets: by identity when it has one, else by real path.
    /// </summary>
    /// <param name="id">The identity, or the default value.</param>
    /// <param name="real">The real path, or <see langword="null"/>.</param>
    /// <remarks>The caller holds the gate.</remarks>
    private void Record(FileId id, string? real)
    {
        if (id != default)
        {
            _ids.Add(id);
        }
        else if (real is not null)
        {
            _paths.Add(real);
        }
    }

    /// <summary>
    ///     Takes the files that the watched resolvers opened since the last call into the sets.
    /// </summary>
    /// <remarks>The caller holds the gate. Identities are read here, not at the open, so a watched resolver is the stock decorator.</remarks>
    private void TakeRecordedAccesses()
    {
        for (var index = 0; index < _recorders.Count; index++)
        {
            var (recorder, taken) = _recorders[index];
            var accesses = recorder.Accesses;
            for (var next = taken; next < accesses.Count; next++)
            {
                var identity = accesses[next].Identity;
                if (Capture(identity) is { } origin)
                {
                    Record(origin.Id, origin.RealPath);
                }
            }

            _recorders[index] = (recorder, accesses.Count);
        }
    }
}
