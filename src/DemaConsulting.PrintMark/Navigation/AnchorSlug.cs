using System.Globalization;
using System.Text;

namespace DemaConsulting.PrintMark.Navigation;

/// <summary>
///     Makes the anchors that links use to name headings, following the rules that GitHub applies to Markdown
///     headings, so that links written for a repository viewer work in the PDF file too.
/// </summary>
internal static class AnchorSlug
{
    /// <summary>
    ///     The anchor of a heading whose text has nothing a slug can keep.
    /// </summary>
    public const string EmptyAnchor = "heading";

    /// <summary>
    ///     Makes the slug of a heading text: lower case, letters, digits, marks, underscores, and hyphens kept, spaces
    ///     turned into hyphens, everything else dropped. Runs of hyphens are not merged. Letters, digits, and marks
    ///     outside the Basic Multilingual Plane count like any other; enclosing marks are kept with the other marks.
    /// </summary>
    /// <param name="text">The plain text of the heading.</param>
    /// <returns>The slug; <see cref="EmptyAnchor"/> when nothing is left.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static string Slug(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Walk Unicode scalar values, not UTF-16 code units, so that letters, digits, and marks outside the Basic
        // Multilingual Plane (surrogate pairs) are kept whole
        var builder = new StringBuilder(text.Length);
        foreach (var rune in text.Trim().ToLowerInvariant().EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune) || rune.Value is '_' or '-')
            {
                builder.Append(rune.ToString());
            }
            else if (rune.Value is ' ' or '\t')
            {
                builder.Append('-');
            }
            else if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
            {
                builder.Append(rune.ToString());
            }
        }

        return builder.Length == 0 ? EmptyAnchor : builder.ToString();
    }

    /// <summary>
    ///     Splits a custom identifier, written as <c>{#id}</c> (optionally with more attributes after the identifier),
    ///     from the end of a heading text.
    /// </summary>
    /// <param name="text">The plain text of the heading.</param>
    /// <returns>The text without the identifier, and the identifier or <see langword="null"/> when there is none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static (string Text, string? CustomId) SplitCustomId(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.TrimEnd();
        if (!trimmed.EndsWith('}'))
        {
            return (text, null);
        }

        var open = trimmed.LastIndexOf("{#", StringComparison.Ordinal);
        if (open < 0)
        {
            return (text, null);
        }

        var inner = trimmed[(open + 2)..^1].Trim();
        var id = inner.Split(' ', 2)[0];
        if (id.Length == 0 || id.Contains('{', StringComparison.Ordinal))
        {
            return (text, null);
        }

        return (trimmed[..open].TrimEnd(), id);
    }

    /// <summary>
    ///     Splits a Pandoc attribute block, written as <c>{#id .class key=value}</c> or <c>{-}</c> (the short form of
    ///     <c>{.unnumbered}</c>), from the end of a heading text.
    /// </summary>
    /// <remarks>
    ///     A block that holds anything else than attributes (<c>{Placeholder}</c>, <c>{field}</c>) is text and is not split.
    ///     <see cref="SplitCustomId"/> stays for the older, looser form <c>{#id more}</c>.
    /// </remarks>
    /// <param name="text">The plain text of the heading.</param>
    /// <returns>
    ///     The text without the block, and the attributes, or the unchanged text and <see langword="null"/> when the text does
    ///     not end with an attribute block.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static (string Text, HeadingAttributes? Attributes) SplitAttributes(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.TrimEnd();
        if (!trimmed.EndsWith('}'))
        {
            return (text, null);
        }

        var open = trimmed.LastIndexOf('{');
        if (open < 0 || !TryParseAttributes(trimmed[(open + 1)..^1], true, out var attributes))
        {
            return (text, null);
        }

        return (trimmed[..open].TrimEnd(), attributes);
    }

    /// <summary>
    ///     Reads the inside of an attribute block.
    /// </summary>
    /// <param name="inner">The text between the braces.</param>
    /// <param name="allowDash">Whether a lone <c>-</c> is the short form of the class <c>unnumbered</c> (a heading) or not an attribute (a span).</param>
    /// <param name="attributes">Receives the attributes.</param>
    /// <returns><see langword="true"/> when the text is made of attributes only and holds at least one.</returns>
    public static bool TryParseAttributes(string inner, bool allowDash, out HeadingAttributes attributes)
    {
        ArgumentNullException.ThrowIfNull(inner);

        string? id = null;
        var classes = new List<string>();
        var pairs = new List<KeyValuePair<string, string>>();
        attributes = new HeadingAttributes(null, classes, pairs);
        var position = 0;
        var count = 0;
        while (true)
        {
            while (position < inner.Length && char.IsWhiteSpace(inner[position]))
            {
                position++;
            }

            if (position >= inner.Length)
            {
                break;
            }

            // One attribute: a word up to white space, where the value of key=value may be quoted and hold white space
            var start = position;
            var quote = '\0';
            while (position < inner.Length && (quote != '\0' || !char.IsWhiteSpace(inner[position])))
            {
                if (quote == '\0' && inner[position] is '"' or '\'')
                {
                    quote = inner[position];
                }
                else if (quote != '\0' && inner[position] == quote)
                {
                    quote = '\0';
                }

                position++;
            }

            if (quote != '\0' || !TryReadAttribute(inner[start..position], allowDash, ref id, classes, pairs))
            {
                return false;
            }

            count++;
        }

        attributes = new HeadingAttributes(id, classes, pairs);
        return count > 0;
    }

    /// <summary>
    ///     Reads one attribute of an attribute block.
    /// </summary>
    /// <param name="word">The attribute: <c>#id</c>, <c>.class</c>, <c>-</c>, or <c>key=value</c>.</param>
    /// <param name="allowDash">Whether a lone <c>-</c> is an attribute.</param>
    /// <param name="id">Receives the identifier of an <c>#id</c>; the first one wins.</param>
    /// <param name="classes">Receives the class of a <c>.class</c> (<c>unnumbered</c> for <c>-</c>).</param>
    /// <param name="pairs">Receives the pair of a <c>key=value</c>.</param>
    /// <returns><see langword="true"/> when the word is an attribute.</returns>
    private static bool TryReadAttribute(string word, bool allowDash, ref string? id, List<string> classes, List<KeyValuePair<string, string>> pairs)
    {
        if (word == "-")
        {
            if (allowDash)
            {
                classes.Add("unnumbered");
            }

            return allowDash;
        }

        if (word.Length > 1 && word[0] == '#')
        {
            id ??= word[1..];
            return !word.Contains('{', StringComparison.Ordinal) && !word.Contains('}', StringComparison.Ordinal);
        }

        if (word.Length > 1 && word[0] == '.' && Theming.FieldTemplate.IsClassName(word[1..]))
        {
            classes.Add(word[1..]);
            return true;
        }

        var equals = word.IndexOf('=', StringComparison.Ordinal);
        if (equals <= 0 || !(char.IsAsciiLetter(word[0]) || word[0] == '_') || word[..equals].Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or ':' or '.')))
        {
            return false;
        }

        var value = word[(equals + 1)..];
        if (value.Length >= 2 && value[0] is '"' or '\'' && value[^1] == value[0])
        {
            value = value[1..^1];
        }

        pairs.Add(new KeyValuePair<string, string>(word[..equals], value));
        return true;
    }
}

/// <summary>
///     The attributes of a heading, written as a trailing <c>{#id .class key=value}</c> block.
/// </summary>
/// <param name="Id">The identifier of <c>#id</c>, or <see langword="null"/>.</param>
/// <param name="Classes">The classes, in order; <c>{-}</c> counts as the class <c>unnumbered</c>.</param>
/// <param name="Pairs">The <c>key=value</c> pairs, in order, with quotes removed from the value.</param>
internal sealed record HeadingAttributes(string? Id, IReadOnlyList<string> Classes, IReadOnlyList<KeyValuePair<string, string>> Pairs);

/// <summary>
///     The anchors of the headings of one file: hands out unique anchors in document order and finds a heading from
///     an anchor as a link wrote it.
/// </summary>
internal sealed class AnchorTable
{
    /// <summary>
    ///     The slugs that were handed out, to number repeats.
    /// </summary>
    private readonly HashSet<string> _slugs = new(StringComparer.Ordinal);

    /// <summary>
    ///     The destination of each anchor that headings own, by anchor.
    /// </summary>
    private readonly Dictionary<string, string> _anchors = new(StringComparer.Ordinal);

    /// <summary>
    ///     The destination of the automatic slug of a heading that has a custom identifier, by slug.
    /// </summary>
    private readonly Dictionary<string, string> _aliases = new(StringComparer.Ordinal);

    /// <summary>
    ///     The text that starts every destination name of the file.
    /// </summary>
    private readonly string _prefix;

    /// <summary>
    ///     Initializes a new instance of the <see cref="AnchorTable"/> class.
    /// </summary>
    /// <param name="prefix">
    ///     The text that starts every destination name of the file. It identifies the file by its position in the
    ///     document, not by its name, so that the same content gives the same PDF file wherever it is stored.
    /// </param>
    public AnchorTable(string prefix)
    {
        _prefix = prefix;
    }

    /// <summary>
    ///     Gets the destination of the first heading of the file, or <see langword="null"/> when the file has none.
    /// </summary>
    public string? First { get; private set; }

    /// <summary>
    ///     Gets the destination name of an anchor in a file.
    /// </summary>
    /// <param name="prefix">The prefix of the file.</param>
    /// <param name="anchor">The anchor.</param>
    /// <returns>The name; unique in the document because the prefixes are.</returns>
    public static string DestinationName(string prefix, string anchor) => prefix + "#" + anchor;

    /// <summary>
    ///     Adds the next heading of the file.
    /// </summary>
    /// <param name="text">The plain text of the heading, possibly with a trailing <c>{#id}</c>.</param>
    /// <returns>The anchor of the heading, its destination name, and the text without the custom identifier.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public (string Anchor, string Destination, string Text) Add(string text) => Add(text, out _);

    /// <summary>
    ///     Adds the next heading of the file and reads the attributes written after its text.
    /// </summary>
    /// <param name="text">The plain text of the heading, possibly with a trailing <c>{#id .class}</c> or <c>{-}</c>.</param>
    /// <param name="attributes">Receives the attributes, or <see langword="null"/> when the heading has no attribute block.</param>
    /// <returns>The anchor of the heading, its destination name, and the text without the attributes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public (string Anchor, string Destination, string Text) Add(string text, out HeadingAttributes? attributes)
    {
        // The Pandoc attribute block wins; the older loose form {#id more} still names the heading
        var (plain, parsed) = AnchorSlug.SplitAttributes(text);
        attributes = parsed;
        var customId = parsed?.Id;
        if (parsed is null)
        {
            (plain, customId) = AnchorSlug.SplitCustomId(text);
        }

        // The automatic slug is numbered like on GitHub, also when a custom identifier replaces it, so that the
        // numbering of the other headings does not depend on who wrote an identifier
        var slug = AnchorSlug.Slug(plain);
        var candidate = slug;
        var counter = 0;
        while (_slugs.Contains(candidate))
        {
            counter++;
            candidate = slug + "-" + counter.ToString(CultureInfo.InvariantCulture);
        }

        // An anchor that an earlier heading owns through a custom identifier is taken: an automatic anchor that
        // would repeat it is numbered further, so that no two headings share an anchor or a destination
        var automaticNeeded = customId is null || _anchors.ContainsKey(customId);
        while (automaticNeeded && _anchors.ContainsKey(candidate))
        {
            counter++;
            candidate = slug + "-" + counter.ToString(CultureInfo.InvariantCulture);
            while (_slugs.Contains(candidate))
            {
                counter++;
                candidate = slug + "-" + counter.ToString(CultureInfo.InvariantCulture);
            }
        }

        _slugs.Add(candidate);
        var anchor = automaticNeeded ? candidate : customId!;
        var destination = DestinationName(_prefix, anchor);
        _anchors.Add(anchor, destination);
        if (!automaticNeeded)
        {
            _aliases.TryAdd(candidate, destination);
        }

        First ??= destination;
        return (anchor, destination, plain);
    }

    /// <summary>
    ///     Finds the destination of an anchor as a link wrote it: exactly, by the automatic slug of a heading with a
    ///     custom identifier, then ignoring case.
    /// </summary>
    /// <param name="anchor">The anchor.</param>
    /// <param name="destination">Receives the destination name.</param>
    /// <returns><see langword="true"/> when a heading has the anchor.</returns>
    public bool TryFind(string anchor, out string destination)
    {
        if (_anchors.TryGetValue(anchor, out var found) || _aliases.TryGetValue(anchor, out found))
        {
            destination = found;
            return true;
        }

        var match = _anchors.Concat(_aliases).Where(pair => string.Equals(pair.Key, anchor, StringComparison.OrdinalIgnoreCase)).ToList();
        if (match.Count > 0)
        {
            destination = match[0].Value;
            return true;
        }

        destination = string.Empty;
        return false;
    }
}
