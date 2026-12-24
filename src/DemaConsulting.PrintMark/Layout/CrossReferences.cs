using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     A target that a numbered cross-reference can name: its label, the number it printed, and where it is.
/// </summary>
/// <param name="Kind">What the label names.</param>
/// <param name="Name">The label without its prefix (<c>boot</c> for <c>fig:boot</c>).</param>
/// <param name="Number">
///     The number as a reference writes it after the prefix (<c>3</c>, <c>2.1</c>, or <c>A</c> for an appendix); empty when
///     the target printed no number.
/// </param>
/// <param name="Destination">The name of the destination in the PDF file that a link goes to, or <see langword="null"/> when the target has none.</param>
/// <param name="Title">The text of the target (the title of a heading, the text of a caption), which a reference to a target without a number writes instead.</param>
/// <param name="IsAppendix">Whether the target is an appendix or part of one.</param>
/// <param name="Depth">The depth of a heading in the outline, 1 for the outermost; 0 for a target that is not a heading.</param>
/// <param name="SourceName">The name of the source the target came from, or <see langword="null"/>.</param>
/// <param name="Line">The line of the target in its source, or <see langword="null"/>.</param>
internal sealed record LabelEntry(
    LabelKind Kind,
    string Name,
    string Number,
    string? Destination,
    string Title,
    bool IsAppendix,
    int Depth,
    string? SourceName,
    int? Line)
{
    /// <summary>
    ///     Gets a value that tells whether the target printed a number.
    /// </summary>
    public bool HasNumber => Number.Length > 0;

    /// <summary>
    ///     Gets the number as a whole number when the target is counted (a figure, table, equation, or listing), so that
    ///     consecutive numbers can be written as a range; <see langword="null"/> for any other target.
    /// </summary>
    public int? Ordinal =>
        Kind != LabelKind.Section && int.TryParse(Number, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    /// <summary>
    ///     Gets the prefix of the label in the syntax of pandoc-crossref (<c>fig</c>, <c>tbl</c>, <c>sec</c>, <c>eq</c>, <c>lst</c>).
    /// </summary>
    public string Prefix => LabelRegistry.PrefixOf(Kind);
}

/// <summary>
///     The labels of the figures, tables, sections, equations, and listings of a document, by kind and name: what a
///     numbered cross-reference looks up.
/// </summary>
/// <remarks>
///     <para>
///         The registry knows two generations. The labels registered in the run that is under way are the current ones; the
///         labels of the run before (kept by <see cref="BeginRun"/>) answer a reference to a target that comes later in the
///         document, which is how a forward reference resolves in the second run. A label is registered once; a second
///         registration of the same kind and name is refused and the first one stays.
///     </para>
///     <para>
///         The registry is not thread-safe; it belongs to one <see cref="BlockLayouter"/>.
///     </para>
/// </remarks>
internal sealed class LabelRegistry
{
    /// <summary>
    ///     The labels registered in this run.
    /// </summary>
    private readonly Dictionary<(LabelKind, string), LabelEntry> _current = [];

    /// <summary>
    ///     The labels of the run before.
    /// </summary>
    private Dictionary<(LabelKind, string), LabelEntry> _earlier = [];

    /// <summary>
    ///     Gets the number of labels registered in this run.
    /// </summary>
    public int Count => _current.Count;

    /// <summary>
    ///     Gets the labels registered in this run, in no particular order.
    /// </summary>
    public IEnumerable<LabelEntry> Entries => _current.Values;

    /// <summary>
    ///     Gets the prefix that a kind of label has in the syntax of pandoc-crossref.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns><c>fig</c>, <c>tbl</c>, <c>sec</c>, <c>eq</c>, or <c>lst</c>.</returns>
    public static string PrefixOf(LabelKind kind) => kind switch
    {
        LabelKind.Figure => "fig",
        LabelKind.Table => "tbl",
        LabelKind.Equation => "eq",
        LabelKind.Listing => "lst",
        _ => "sec"
    };

    /// <summary>
    ///     Starts a run: the labels of the run that ended are kept as the earlier ones (or dropped) and the current ones start
    ///     empty.
    /// </summary>
    /// <param name="keepEarlier">Whether the labels registered so far answer the references of the new run that look ahead.</param>
    public void BeginRun(bool keepEarlier)
    {
        _earlier = keepEarlier ? new Dictionary<(LabelKind, string), LabelEntry>(_current) : [];
        _current.Clear();
    }

    /// <summary>
    ///     Registers a label.
    /// </summary>
    /// <param name="entry">The label. Must not be null.</param>
    /// <param name="existing">Receives the label registered before when the registration is refused; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the label was registered; <see langword="false"/> when the kind and name are taken.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entry"/> is null.</exception>
    public bool Register(LabelEntry entry, out LabelEntry? existing)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (_current.TryGetValue((entry.Kind, entry.Name), out existing))
        {
            return false;
        }

        _current.Add((entry.Kind, entry.Name), entry);
        existing = null;
        return true;
    }

    /// <summary>
    ///     Finds a label: in this run, else in the run before.
    /// </summary>
    /// <param name="kind">The kind of the label.</param>
    /// <param name="name">The name of the label.</param>
    /// <param name="entry">Receives the label.</param>
    /// <returns><see langword="true"/> when the label is known.</returns>
    public bool TryResolve(LabelKind kind, string name, out LabelEntry entry)
    {
        if (_current.TryGetValue((kind, name), out var found) || _earlier.TryGetValue((kind, name), out found))
        {
            entry = found;
            return true;
        }

        entry = null!;
        return false;
    }

    /// <summary>
    ///     Finds a label that was registered in this run.
    /// </summary>
    /// <param name="kind">The kind of the label.</param>
    /// <param name="name">The name of the label.</param>
    /// <returns><see langword="true"/> when the label was registered in this run.</returns>
    public bool IsCurrent(LabelKind kind, string name) => _current.ContainsKey((kind, name));
}

/// <summary>
///     A piece of the text of a reference: the text and the destination that it links to, if any.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Destination">The destination that the text links to, or <see langword="null"/> for text that is not a link.</param>
internal sealed record ReferencePiece(string Text, string? Destination);

/// <summary>
///     One reference of a cross-reference with what it resolved to.
/// </summary>
/// <param name="Item">The reference as written.</param>
/// <param name="Entry">The target it names, or <see langword="null"/> when no label of that name is known.</param>
internal sealed record ReferenceTarget(ReferenceItem Item, LabelEntry? Entry);

/// <summary>
///     Writes the references of a cross-reference as text: the prefix, the number, the separators, and the page.
/// </summary>
/// <remarks>
///     <para>
///         The formatter is pure: it takes the resolved references and the cross-reference style of the theme and returns
///         the pieces of text, each with the destination it links to. Neighboring references of one kind, written the same
///         way, form a group: a group of one is the singular prefix and the number (<c>Figure 3</c>, all of it one link), a
///         group of several is the plural prefix followed by the numbers, each a link of its own
///         (<c>Figures 1, 2</c>), and three or more consecutive whole numbers collapse to a range (<c>Figures 1-3</c>).
///         Groups are separated by the delimiter. A reference that asks for the page is a group of its own and is written
///         with the page template of the theme.
///     </para>
///     <para>
///         A reference to an unknown label is written with <c>??</c> in place of the number; a reference to a target that
///         has no number is written as the title of the target, without a prefix.
///     </para>
/// </remarks>
internal static class CrossReferenceFormatter
{
    /// <summary>
    ///     The text written in place of a number that is not known.
    /// </summary>
    public const string Unknown = "??";

    /// <summary>
    ///     How the references of a group are written.
    /// </summary>
    private enum Mode
    {
        /// <summary>The prefix and the numbers.</summary>
        Numbered,

        /// <summary>The titles of targets that have no number.</summary>
        Titled
    }

    /// <summary>
    ///     What makes two neighboring references one group.
    /// </summary>
    private sealed record GroupKey(Mode Mode, ReferencePrefix? Prefix, bool Capitalized, bool Suppress, string? Custom, int Page);

    /// <summary>
    ///     Writes the references of a cross-reference.
    /// </summary>
    /// <param name="targets">The references with their targets, in the order written. Must not be null.</param>
    /// <param name="style">The cross-reference style of the theme. Must not be null.</param>
    /// <param name="pageOf">Gives the label of the page that a destination is on, or <see langword="null"/> when it is not known. Must not be null.</param>
    /// <returns>The pieces of the text, with neighboring pieces that are not links merged.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static IReadOnlyList<ReferencePiece> Format(IReadOnlyList<ReferenceTarget> targets, CrossReferenceStyle style, Func<string?, string?> pageOf)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(pageOf);

        var pieces = new List<ReferencePiece>();
        var groupNumber = 0;
        foreach (var group in Group(targets, style))
        {
            if (groupNumber++ > 0)
            {
                pieces.Add(new ReferencePiece(style.Delimiter, null));
            }

            var written = FormatGroup(group, style);
            if (group[0].Item.Page)
            {
                pieces.AddRange(WithPage(written, group[0].Entry?.Destination, style.Page, pageOf));
            }
            else
            {
                pieces.AddRange(written);
            }
        }

        return Merge(pieces);
    }

    /// <summary>
    ///     Gets the text of the pieces without the links.
    /// </summary>
    /// <param name="pieces">The pieces. Must not be null.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pieces"/> is null.</exception>
    public static string ToText(IReadOnlyList<ReferencePiece> pieces)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        return string.Concat(pieces.Select(piece => piece.Text));
    }

    /// <summary>
    ///     Writes the first letter of each word of a text as a capital.
    /// </summary>
    /// <param name="text">The text. Must not be null.</param>
    /// <returns>The text with each word capitalized; the other letters are not changed.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static string Capitalize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (char.IsLetter(chars[i]) && (i == 0 || char.IsWhiteSpace(chars[i - 1])))
            {
                chars[i] = char.ToUpperInvariant(chars[i]);
            }
        }

        return new string(chars);
    }

    /// <summary>
    ///     Splits the references into groups of neighbors that are written together.
    /// </summary>
    private static List<List<ReferenceTarget>> Group(IReadOnlyList<ReferenceTarget> targets, CrossReferenceStyle style)
    {
        var groups = new List<List<ReferenceTarget>>();
        GroupKey? previous = null;
        var pageGroups = 0;
        foreach (var target in targets)
        {
            var item = target.Item;
            var titled = target.Entry is { HasNumber: false };
            var prefix = titled ? null : style.PrefixOf(item.Kind, target.Entry is { IsAppendix: true, Depth: 1 });

            // A reference that asks for the page stands alone, so each gets its own page
            var key = new GroupKey(titled ? Mode.Titled : Mode.Numbered, prefix, item.Capitalize, item.SuppressPrefix, item.Prefix, item.Page ? ++pageGroups : 0);
            if (previous is not null && key == previous)
            {
                groups[^1].Add(target);
            }
            else
            {
                groups.Add([target]);
            }

            previous = key;
        }

        return groups;
    }

    /// <summary>
    ///     Writes one group: the prefix and the numbers, or the titles.
    /// </summary>
    private static List<ReferencePiece> FormatGroup(List<ReferenceTarget> group, CrossReferenceStyle style)
    {
        var first = group[0];
        var pieces = new List<ReferencePiece>();
        if (first.Entry is { HasNumber: false })
        {
            // A target without a number has nothing to count: its title stands in, linked
            for (var i = 0; i < group.Count; i++)
            {
                var entry = group[i].Entry!;
                pieces.Add(new ReferencePiece(entry.Title.Length > 0 ? entry.Title : Unknown, entry.Destination));
                if (i < group.Count - 1)
                {
                    pieces.Add(new ReferencePiece(style.Delimiter, null));
                }
            }

            return pieces;
        }

        var numbers = Numbers(group, style);
        var prefix = PrefixText(first, group.Count, style);
        if (numbers.Count == 1)
        {
            // One reference is one link, prefix and number together
            var only = numbers[0];
            pieces.Add(new ReferencePiece(prefix.Length > 0 ? prefix + " " + only.Text : only.Text, only.Destination));
            return pieces;
        }

        if (prefix.Length > 0)
        {
            pieces.Add(new ReferencePiece(prefix + " ", null));
        }

        for (var i = 0; i < numbers.Count; i++)
        {
            if (i > 0)
            {
                pieces.Add(new ReferencePiece(style.Delimiter, null));
            }

            pieces.Add(numbers[i]);
        }

        return pieces;
    }

    /// <summary>
    ///     Gets the prefix words of a group: its own words, or those of the theme in the singular or the plural.
    /// </summary>
    private static string PrefixText(ReferenceTarget first, int count, CrossReferenceStyle style)
    {
        var item = first.Item;
        if (item.SuppressPrefix)
        {
            return string.Empty;
        }

        if (item.Prefix is { } custom)
        {
            return custom;
        }

        var words = style.PrefixOf(item.Kind, first.Entry is { IsAppendix: true, Depth: 1 });
        var text = count > 1 ? words.Plural : words.Singular;
        return item.Capitalize ? Capitalize(text) : text;
    }

    /// <summary>
    ///     Writes the numbers of a group, with runs of three or more consecutive whole numbers collapsed to a range.
    /// </summary>
    private static List<ReferencePiece> Numbers(List<ReferenceTarget> group, CrossReferenceStyle style)
    {
        var all = group.Select(target => (Text: target.Entry?.Number ?? Unknown, target.Entry?.Destination, Ordinal: target.Entry?.Ordinal)).ToList();
        var result = new List<ReferencePiece>();
        var index = 0;
        while (index < all.Count)
        {
            var end = index;
            if (style.Ranges && all[index].Ordinal is not null)
            {
                while (end + 1 < all.Count && all[end + 1].Ordinal is { } next && all[end].Ordinal is { } current && next == current + 1)
                {
                    end++;
                }
            }

            if (end - index >= 2)
            {
                result.Add(new ReferencePiece(all[index].Text + style.RangeDelimiter + all[end].Text, all[index].Destination));
                index = end + 1;
            }
            else
            {
                result.Add(new ReferencePiece(all[index].Text, all[index].Destination));
                index++;
            }
        }

        return result;
    }

    /// <summary>
    ///     Writes a group with the page template: <c>{reference}</c> becomes the group and <c>{page}</c> the page.
    /// </summary>
    private static List<ReferencePiece> WithPage(List<ReferencePiece> reference, string? destination, string template, Func<string?, string?> pageOf)
    {
        var page = destination is null ? null : pageOf(destination);
        var pieces = new List<ReferencePiece>();
        var index = 0;
        while (index < template.Length)
        {
            var referenceAt = template.IndexOf("{reference}", index, StringComparison.Ordinal);
            var pageAt = template.IndexOf("{page}", index, StringComparison.Ordinal);
            var at = referenceAt >= 0 && (pageAt < 0 || referenceAt < pageAt) ? referenceAt : pageAt;
            if (at < 0)
            {
                pieces.Add(new ReferencePiece(template[index..], null));
                break;
            }

            if (at > index)
            {
                pieces.Add(new ReferencePiece(template[index..at], null));
            }

            if (at == referenceAt)
            {
                pieces.AddRange(reference);
                index = at + "{reference}".Length;
            }
            else
            {
                pieces.Add(new ReferencePiece(string.IsNullOrEmpty(page) ? "?" : page, null));
                index = at + "{page}".Length;
            }
        }

        return pieces;
    }

    /// <summary>
    ///     Joins neighboring pieces that are not links.
    /// </summary>
    private static List<ReferencePiece> Merge(List<ReferencePiece> pieces)
    {
        var result = new List<ReferencePiece>();
        foreach (var piece in pieces.Where(piece => piece.Text.Length > 0))
        {
            if (result.Count > 0 && result[^1].Destination is null && piece.Destination is null)
            {
                result[^1] = new ReferencePiece(result[^1].Text + piece.Text, null);
            }
            else
            {
                result.Add(piece);
            }
        }

        return result;
    }
}
