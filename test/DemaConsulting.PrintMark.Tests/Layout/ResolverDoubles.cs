using System.Diagnostics.CodeAnalysis;
using DemaConsulting.FileScope;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     A resolver that stands in front of another one and can fail with an I/O error for the references that end with a
///     given name (as the operating system does for a file that exists but cannot be read), and counts the references that
///     it is asked for; no file-system trick (a lock, a permission) is used, because none behaves the same on every system.
/// </summary>
/// <param name="inner">The resolver that answers every other reference.</param>
/// <param name="unreadableName">The end of the references that fail with an <see cref="IOException"/>, or <see langword="null"/> for none.</param>
internal sealed class FaultyResolver(IResourceResolver inner, string? unreadableName = null) : IResourceResolver
{
    private int _opens;

    /// <summary>
    ///     Gets the number of references that were asked for.
    /// </summary>
    public int Opens => Volatile.Read(ref _opens);

    /// <inheritdoc/>
    public bool TryOpen(string reference, ContentLocation referrer, [NotNullWhen(true)] out Resource? resource, out PathDecision decision)
    {
        Interlocked.Increment(ref _opens);
        if (unreadableName is not null && reference.Replace('\\', '/').EndsWith(unreadableName, StringComparison.Ordinal))
        {
            throw new IOException($"The file '{reference}' is being used by another process.");
        }

        return inner.TryOpen(reference, referrer, out resource, out decision);
    }
}

/// <summary>
///     A resolver that fails the test when it is asked for anything: what a compilation that must not touch a file is given,
///     to prove that it did not.
/// </summary>
internal sealed class ThrowingResolver : IResourceResolver
{
    /// <inheritdoc/>
    public bool TryOpen(string reference, ContentLocation referrer, [NotNullWhen(true)] out Resource? resource, out PathDecision decision) =>
        throw new InvalidOperationException($"The resolver was asked for '{reference}'.");
}
