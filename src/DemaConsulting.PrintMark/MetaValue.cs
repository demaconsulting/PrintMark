using System.Collections.ObjectModel;
using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark;

/// <summary>
///     A value of the document metadata tree: a <see cref="MetaScalar"/> (text), a <see cref="MetaList"/>, or a
///     <see cref="MetaMap"/>.
/// </summary>
/// <remarks>
///     <para>
///         The metadata of a document (title, author, version, and any other key the author writes) keeps its
///         structure: <c>author: [{name: A. Writer, role: Author}]</c> is a list of maps, not a flat string. A value
///         is found by a dotted path (<c>author.0.name</c>) with <see cref="TryGet"/>, and <see cref="MetaMap.With"/>
///         sets one by the same kind of path. All values are text; the trees are immutable.
///     </para>
///     <para>
///         <see cref="Flatten"/> gives a sorted dictionary of the scalars by dotted path; it is a derived view that is
///         meant for tests and diagnostics, not a second source of truth.
///     </para>
/// </remarks>
public abstract class MetaValue
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MetaValue"/> class; only the three value kinds of this library derive from it.
    /// </summary>
    private protected MetaValue()
    {
    }

    /// <summary>
    ///     Gets the place where the value was written: the file and line of its key (or of the item of a list), or the
    ///     command-line option that gave it, or <see langword="null"/> when it was made by the library. It stays with the
    ///     value when metadata levels are layered, so a report about a key can name the level that really holds it.
    /// </summary>
    internal SourcePlace? Place { get; init; }

    /// <summary>
    ///     Finds the value at a dotted path below this value.
    /// </summary>
    /// <param name="path">
    ///     The path: map keys and zero-based list indexes separated by dots, such as <c>author.0.name</c>. An empty path
    ///     is this value.
    /// </param>
    /// <param name="value">Receives the value when found.</param>
    /// <returns><see langword="true"/> when a value exists at the path.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    public bool TryGet(string path, out MetaValue value)
    {
        ArgumentNullException.ThrowIfNull(path);

        MetaValue current = this;
        if (path.Length > 0)
        {
            foreach (var segment in path.Split('.'))
            {
                var next = current.Child(segment);
                if (next is null)
                {
                    value = this;
                    return false;
                }

                current = next;
            }
        }

        value = current;
        return true;
    }

    /// <summary>
    ///     Lists every scalar below this value by dotted path, in ordinal order of the path.
    /// </summary>
    /// <returns>The scalars as path and text; empty collections contribute nothing.</returns>
    public IReadOnlyDictionary<string, string> Flatten()
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        FlattenInto(string.Empty, result);
        return new ReadOnlyDictionary<string, string>(result);
    }

    /// <summary>
    ///     Selects scalars by a path in which <c>*</c> matches every key or index.
    /// </summary>
    /// <param name="segments">The path segments.</param>
    /// <returns>The scalars the path reaches, in document order.</returns>
    internal IEnumerable<MetaScalar> Select(IReadOnlyList<string> segments) => SelectFrom(segments, 0);

    /// <summary>
    ///     Gets the child with a key or index segment.
    /// </summary>
    /// <param name="segment">The key or the index.</param>
    /// <returns>The child, or null when there is none.</returns>
    internal abstract MetaValue? Child(string segment);

    /// <summary>
    ///     Gets this value as a leaf: the scalar itself for a scalar, nothing for a collection.
    /// </summary>
    /// <returns>The scalar, or an empty sequence.</returns>
    internal virtual IEnumerable<MetaScalar> AsLeaf() => [];

    /// <summary>
    ///     Lists every scalar below this value (or this scalar itself) in document order.
    /// </summary>
    /// <returns>The scalars.</returns>
    internal IEnumerable<MetaScalar> Leaves() =>
        AsLeaf().Concat(Children().SelectMany(child => child.Value.Leaves()));

    /// <summary>
    ///     Gets the children with their path segments, in order.
    /// </summary>
    /// <returns>The children.</returns>
    internal abstract IEnumerable<KeyValuePair<string, MetaValue>> Children();

    /// <summary>
    ///     Adds the scalars below this value to a dictionary.
    /// </summary>
    /// <param name="prefix">The path of this value.</param>
    /// <param name="result">Receives the scalars.</param>
    private void FlattenInto(string prefix, SortedDictionary<string, string> result)
    {
        foreach (var scalar in AsLeaf())
        {
            result[prefix] = scalar.Text;
        }

        foreach (var (key, child) in Children())
        {
            child.FlattenInto(prefix.Length == 0 ? key : $"{prefix}.{key}", result);
        }
    }

    /// <summary>
    ///     Walks the path from a segment index.
    /// </summary>
    /// <param name="segments">The path segments.</param>
    /// <param name="index">The segment to apply to this value.</param>
    /// <returns>The scalars reached.</returns>
    private IEnumerable<MetaScalar> SelectFrom(IReadOnlyList<string> segments, int index)
    {
        if (index == segments.Count)
        {
            foreach (var scalar in AsLeaf())
            {
                yield return scalar;
            }

            yield break;
        }

        if (segments[index] == "*")
        {
            foreach (var (_, child) in Children())
            {
                foreach (var found in child.SelectFrom(segments, index + 1))
                {
                    yield return found;
                }
            }

            yield break;
        }

        var next = Child(segments[index]);
        if (next is null)
        {
            yield break;
        }

        foreach (var found in next.SelectFrom(segments, index + 1))
        {
            yield return found;
        }
    }
}

/// <summary>
///     A text value of the metadata tree, with the file it was written in.
/// </summary>
public sealed class MetaScalar : MetaValue
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MetaScalar"/> class.
    /// </summary>
    /// <param name="text">The text. Must not be null.</param>
    /// <param name="origin">The name of the file that declared the value, or <see langword="null"/> for the command line.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public MetaScalar(string text, string? origin = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Text = text;
        Origin = origin;
    }

    /// <summary>
    ///     Gets the text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Gets the name of the file that declared the value, or <see langword="null"/> when it came from the command line.
    /// </summary>
    /// <remarks>A value that names a file (an image path) is relative to the folder of its origin.</remarks>
    public string? Origin { get; }

    /// <summary>
    ///     Gets a value indicating whether the value was a plain (unquoted) YAML scalar. A value from the command line or from
    ///     code counts as plain. A reader of a YAML 1.2 boolean uses this: quoted text is not a boolean.
    /// </summary>
    internal bool IsPlain { get; init; } = true;

    /// <inheritdoc />
    internal override MetaValue? Child(string segment) => null;

    /// <inheritdoc />
    internal override IEnumerable<MetaScalar> AsLeaf() => [this];

    /// <inheritdoc />
    internal override IEnumerable<KeyValuePair<string, MetaValue>> Children() => [];
}

/// <summary>
///     A list value of the metadata tree.
/// </summary>
public sealed class MetaList : MetaValue
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="MetaList"/> class.
    /// </summary>
    /// <param name="items">The items in order. Must not be null or contain null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="items"/> contains null.</exception>
    public MetaList(IEnumerable<MetaValue> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = items.ToList().AsReadOnly();
        if (Items.Any(item => item is null))
        {
            throw new ArgumentException("The items must not contain null.", nameof(items));
        }
    }

    /// <summary>
    ///     Gets the items in order.
    /// </summary>
    public IReadOnlyList<MetaValue> Items { get; }

    /// <inheritdoc />
    internal override MetaValue? Child(string segment) =>
        int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index < Items.Count
            ? Items[index]
            : null;

    /// <inheritdoc />
    internal override IEnumerable<KeyValuePair<string, MetaValue>> Children() =>
        Items.Select((item, index) => new KeyValuePair<string, MetaValue>(index.ToString(CultureInfo.InvariantCulture), item));
}

/// <summary>
///     A map value of the metadata tree; the root of the metadata is always a map.
/// </summary>
public sealed class MetaMap : MetaValue
{
    /// <summary>
    ///     The map with no entries.
    /// </summary>
    public static readonly MetaMap Empty = new([]);

    /// <summary>
    ///     Initializes a new instance of the <see cref="MetaMap"/> class.
    /// </summary>
    /// <param name="entries">The entries in order; a repeated key keeps the last value. Must not be null or contain null values.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entries"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a key or value is null.</exception>
    public MetaMap(IEnumerable<KeyValuePair<string, MetaValue>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var copy = new OrderedDictionary<string, MetaValue>(StringComparer.Ordinal);
        foreach (var (key, value) in entries)
        {
            if (key is null || value is null)
            {
                throw new ArgumentException("Keys and values must not be null.", nameof(entries));
            }

            copy[key] = value;
        }

        Entries = new ReadOnlyDictionary<string, MetaValue>(copy);
    }

    /// <summary>
    ///     Gets the entries in the order they were first added; the order is part of the contract (the storage keeps it by
    ///     design, not by the way a hash table happens to enumerate), and a key that is added again keeps its place.
    /// </summary>
    public IReadOnlyDictionary<string, MetaValue> Entries { get; }

    /// <summary>
    ///     Combines two maps: maps merge by key (recursively), scalars and lists of the second map replace those of the first.
    /// </summary>
    /// <param name="over">The map whose values win. Must not be null.</param>
    /// <returns>The combined map.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="over"/> is null.</exception>
    public MetaMap Merge(MetaMap over)
    {
        ArgumentNullException.ThrowIfNull(over);

        var result = new OrderedDictionary<string, MetaValue>(Entries, StringComparer.Ordinal);
        foreach (var (key, value) in over.Entries)
        {
            result[key] = value is MetaMap overMap && result.TryGetValue(key, out var existing) && existing is MetaMap existingMap
                ? existingMap.Merge(overMap)
                : value;
        }

        return new MetaMap(result) { Place = over.Place ?? Place };
    }

    /// <summary>
    ///     Returns a copy with a value set at a dotted path, creating maps for missing key segments.
    /// </summary>
    /// <param name="path">
    ///     The dotted path, such as <c>author.0.name</c>. A segment of digits is a list index: it sets the item of an
    ///     existing list, appends an item when it equals the length of the list, or creates a list with one item when it is
    ///     <c>0</c> and nothing exists at that key. On a map, a numeric segment that names a key the map already has is
    ///     that map key, as before. Any other index (past the end of a list, into a text, a key a map does not have, or
    ///     other than <c>0</c> where nothing exists) cannot be applied; an index never creates a map key. Any other
    ///     segment is a map key.
    /// </param>
    /// <param name="value">The value to set. Must not be null.</param>
    /// <returns>The new map; this map is never changed.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the path is empty, has an empty segment, or has an index that cannot be applied (the message gives
    ///     the reason); an existing list or map is never replaced and nothing is partly created.
    /// </exception>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public MetaMap With(string path, MetaValue value)
    {
        if (!TryWith(path, value, out var result, out var reason))
        {
            throw new ArgumentException(reason, nameof(path));
        }

        return result;
    }

    /// <summary>
    ///     Sets a value at a dotted path like <see cref="With"/>, but reports a path whose index cannot be applied instead
    ///     of throwing.
    /// </summary>
    /// <param name="path">The dotted path; see <see cref="With"/> for the rules of an index segment.</param>
    /// <param name="value">The value to set. Must not be null.</param>
    /// <param name="result">Receives the new map, or this map unchanged when the path was refused.</param>
    /// <param name="reason">Receives the reason when the path was refused, else null.</param>
    /// <returns><see langword="true"/> when the value was set; <see langword="false"/> when an index cannot be applied.</returns>
    /// <exception cref="ArgumentException">Thrown when the path is empty or has an empty segment.</exception>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    internal bool TryWith(string path, MetaValue value, out MetaMap result, out string? reason)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(value);

        var segments = path.Split('.');
        if (segments.Any(segment => segment.Length == 0))
        {
            throw new ArgumentException($"The path '{path}' has an empty segment.", nameof(path));
        }

        var changed = SetAt(this, segments, 0, value, out reason);
        result = changed is MetaMap map ? map : this;
        return changed is not null;
    }

    /// <inheritdoc />
    internal override MetaValue? Child(string segment) => Entries.GetValueOrDefault(segment);

    /// <inheritdoc />
    internal override IEnumerable<KeyValuePair<string, MetaValue>> Children() => Entries;

    /// <summary>
    ///     Sets a value below a node and returns the changed copy; nothing is changed when the path is refused.
    /// </summary>
    /// <param name="node">The node to change, or null when nothing exists there yet.</param>
    /// <param name="segments">The path segments.</param>
    /// <param name="index">The segment to apply to the node.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="reason">Receives the reason when the path was refused, else null.</param>
    /// <returns>The new node, or null when an index cannot be applied.</returns>
    private static MetaValue? SetAt(MetaValue? node, string[] segments, int index, MetaValue value, out string? reason)
    {
        reason = null;
        if (index == segments.Length)
        {
            return value;
        }

        var segment = segments[index];
        var isIndex = TryParseIndex(segment, out var position);
        switch (node)
        {
            case MetaList list when isIndex:
                return SetInList(list, position, segments, index, value, out reason);

            case MetaList:
                reason = $"{Name(segments, index)} is a list and '{segment}' is not a list index";
                return null;

            case MetaMap missing when isIndex && !missing.Entries.ContainsKey(segment):
                reason = $"{Name(segments, index)} is a map with no key '{segment}'; an index cannot be added to a map";
                return null;

            case MetaScalar when isIndex:
                reason = $"{Name(segments, index)} holds a text, not a list, so it has no index {segment}";
                return null;

            case null when isIndex:
                if (position != 0)
                {
                    reason = $"{Name(segments, index)} does not exist, so only index 0 can create the list";
                    return null;
                }

                var first = SetAt(null, segments, index + 1, value, out reason);
                return first is null ? null : new MetaList([first]) { Place = value.Place };

            default:
                // A key segment (or a numeric key the map already has): a map is extended, and a text is replaced by a map
                var entries = node is MetaMap existing
                    ? new OrderedDictionary<string, MetaValue>(existing.Entries, StringComparer.Ordinal)
                    : new OrderedDictionary<string, MetaValue>(StringComparer.Ordinal);
                var child = SetAt(entries.GetValueOrDefault(segment), segments, index + 1, value, out reason);
                if (child is null)
                {
                    return null;
                }

                entries[segment] = child;
                return new MetaMap(entries) { Place = node is MetaMap current ? current.Place : value.Place };
        }
    }

    /// <summary>
    ///     Sets a value at an index of a list: an item within the list is changed and an index equal to its length appends.
    /// </summary>
    /// <param name="list">The list.</param>
    /// <param name="position">The index.</param>
    /// <param name="segments">The path segments.</param>
    /// <param name="index">The segment that holds the index.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="reason">Receives the reason when the path was refused, else null.</param>
    /// <returns>The new list, or null when the index is past the end or a deeper segment cannot be applied.</returns>
    private static MetaList? SetInList(MetaList list, int position, string[] segments, int index, MetaValue value, out string? reason)
    {
        var count = list.Items.Count;
        if (position > count)
        {
            reason = $"index {segments[index]} is past the end of the list {Name(segments, index)} (it has {count} items; use 0 to {count}, where {count} appends an item)";
            return null;
        }

        var changed = SetAt(position < count ? list.Items[position] : null, segments, index + 1, value, out reason);
        if (changed is null)
        {
            return null;
        }

        var items = list.Items.ToList();
        if (position < count)
        {
            items[position] = changed;
        }
        else
        {
            items.Add(changed);
        }

        return new MetaList(items) { Place = list.Place };
    }

    /// <summary>
    ///     Decides whether a path segment is a list index: it is not empty and has only the digits 0 to 9.
    /// </summary>
    /// <param name="segment">The segment.</param>
    /// <param name="position">Receives the index; a number too large for an integer is <see cref="int.MaxValue"/>, which is past the end of any list.</param>
    /// <returns><see langword="true"/> when the segment is an index.</returns>
    private static bool TryParseIndex(string segment, out int position)
    {
        position = 0;
        if (segment.Length == 0 || !segment.All(char.IsAsciiDigit))
        {
            return false;
        }

        position = int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : int.MaxValue;
        return true;
    }

    /// <summary>
    ///     Names the node that a segment is applied to, for a reason text.
    /// </summary>
    /// <param name="segments">The path segments.</param>
    /// <param name="index">The segment applied to the node; the node is the path before it.</param>
    /// <returns>The quoted path of the node, or "the metadata" for the root.</returns>
    private static string Name(string[] segments, int index) =>
        index == 0 ? "the metadata" : $"'{string.Join('.', segments.Take(index))}'";
}
