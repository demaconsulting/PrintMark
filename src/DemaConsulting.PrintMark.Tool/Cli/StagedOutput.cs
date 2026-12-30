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

namespace DemaConsulting.PrintMark.Tool.Cli;

/// <summary>
///     An output file that is written to a new temporary file beside its target and replaces the target only when the
///     run is over and the target is not a file that the run read.
/// </summary>
/// <remarks>
///     <para>
///         An output (the PDF file, the log, the results file) must never replace or truncate a file that the run read, and
///         which files the run reads is known only when the run is over. So nothing is written in place: the content goes
///         to a temporary file in the folder of the target (FileScope names it <c>.fs-</c>, twelve lowercase hexadecimal
///         digits, and <c>.tmp</c>), and <see cref="TryCommit"/> compares the target with the read set
///         (<see cref="FileReadLog"/>, by file identity) and then replaces the target in one step, or refuses and removes
///         the temporary file, which leaves the target exactly as it was.
///     </para>
///     <para>
///         The temporary file is created new, so opening a staged output never changes or truncates anything that already
///         exists, and a run that is killed leaves the old target untouched and a temporary file beside it. The missing
///         folders of the target are created when the temporary file is. Not thread-safe.
///     </para>
/// </remarks>
internal sealed class StagedOutput : IDisposable
{
    /// <summary>
    ///     The scope that the target belongs to.
    /// </summary>
    private readonly Scope _scope;

    /// <summary>
    ///     The write stream over the temporary file, or <see langword="null"/> once it was committed or discarded.
    /// </summary>
    private AtomicWriteStream? _stream;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StagedOutput"/> class.
    /// </summary>
    /// <param name="scope">The scope that the target belongs to.</param>
    /// <param name="path">The path of the target as written.</param>
    /// <param name="stream">The open stream over the temporary file.</param>
    private StagedOutput(Scope scope, string path, AtomicWriteStream stream)
    {
        _scope = scope;
        Path = path;
        _stream = stream;
    }

    /// <summary>
    ///     Gets the path of the target as written.
    /// </summary>
    public string Path { get; }

    /// <summary>
    ///     Gets the stream that the content is written to.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown after the output was committed, refused, or disposed.</exception>
    public Stream Stream => _stream ?? throw new ObjectDisposedException(nameof(StagedOutput));

    /// <summary>
    ///     Opens a staged output: creates the temporary file beside the target (and the missing folders of the target).
    /// </summary>
    /// <param name="scope">The scope that decides whether the target may be written and that writes it.</param>
    /// <param name="path">The path of the target as written. Must not be null.</param>
    /// <returns>The open staged output; the target is untouched.</returns>
    /// <exception cref="PathException">Thrown when the path is malformed.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the scope refuses the path or the folder may not be written.</exception>
    /// <exception cref="IOException">Thrown when the target is a folder or the temporary file cannot be created.</exception>
    public static StagedOutput Open(Scope scope, string path)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(path);

        return new StagedOutput(scope, path, scope.OpenWriteAtomic(path));
    }

    /// <summary>
    ///     Replaces the target with the content when the target is not a file that the run read.
    /// </summary>
    /// <param name="reads">The files that the run read. Must not be null.</param>
    /// <returns>
    ///     <see langword="true"/> when the target was replaced; <see langword="false"/> when the target is one of the files
    ///     that were read, in which case the temporary file was removed and the target is untouched.
    /// </returns>
    /// <remarks>
    ///     Whatever the answer, the staged output is closed afterwards. When the check or the replacement fails, the
    ///     temporary file is removed and the target is as it was before the exception propagates.
    /// </remarks>
    /// <exception cref="IOException">
    ///     Thrown when the target exists and its identity cannot be found (the check fails closed), or when the target cannot
    ///     be replaced (for example another process holds it open).
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when the target may not be replaced.</exception>
    public bool TryCommit(FileReadLog reads)
    {
        ArgumentNullException.ThrowIfNull(reads);

        var stream = _stream ?? throw new ObjectDisposedException(nameof(StagedOutput));
        try
        {
            // The decision is made against the files that the run actually read, by file identity, just before the replacement
            if (reads.Contains(_scope, Path))
            {
                return false;
            }

            stream.Commit();
            return true;
        }
        finally
        {
            // A committed, refused, or failed output has nothing left to discard but the temporary file, which disposing removes
            Dispose();
        }
    }

    /// <summary>
    ///     Discards the output when it was not committed: the temporary file is removed and the target is untouched.
    /// </summary>
    /// <remarks>Safe to call more than once, and after <see cref="TryCommit"/>.</remarks>
    public void Dispose()
    {
        var stream = _stream;
        _stream = null;
        stream?.Dispose();
    }
}
