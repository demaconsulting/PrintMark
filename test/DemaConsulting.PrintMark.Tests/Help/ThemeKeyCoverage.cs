using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Help;

/// <summary>
///     The check that the help cards document the keys of a theme: it reads the example themes of the cards, finds the
///     keys that they show and the place where each key sits, and compares them with the keys that the binder accepts
///     (the sets of <see cref="ThemeKeys"/>). A key is <em>shown</em> when some example theme of a card has it at the
///     place of its set, and <em>explained</em> when the card that shows it names the key in an inline code span of its
///     text. The check works on the plain data of <see cref="CardText"/>, so that the tests can feed it the real cards
///     and doctored ones.
/// </summary>
internal static partial class ThemeKeyCoverage
{
    /// <summary>
    ///     The kinds of layer whose keys a watermark layer takes: a watermark has the keys of an image layer and of a text
    ///     layer, so a layer of one of these kinds shows the key of a watermark too.
    /// </summary>
    private static readonly string[] WatermarkSharesWith = ["watermark", "image", "text"];

    /// <summary>
    ///     The names of the fixed styles, which a custom style name must differ from.
    /// </summary>
    private static readonly string[] FixedStyleNames = [.. ThemeKeys.StyleNames.Keys];

    /// <summary>
    ///     One example of a card that holds a theme file (a source example or a snippet that starts with
    ///     <c>printmark-theme</c>).
    /// </summary>
    /// <param name="CardId">The id of the card that has the example.</param>
    /// <param name="Name">The name of the example.</param>
    /// <param name="Content">The text of the theme.</param>
    internal sealed record ThemeExample(string CardId, string Name, string Content);

    /// <summary>
    ///     The part of a card that the check reads: its example themes and its text.
    /// </summary>
    /// <param name="Id">The id of the card.</param>
    /// <param name="Examples">The example themes of the card.</param>
    /// <param name="Body">The text of the card.</param>
    internal sealed record CardText(string Id, IReadOnlyList<ThemeExample> Examples, string Body);

    /// <summary>
    ///     One thing that a theme key must have: a key of a set, for the kind of layer where the set depends on one.
    /// </summary>
    /// <param name="Set">The set that lists the key.</param>
    /// <param name="Kind">
    ///     The kind of layer that must show the key, or <see langword="null"/> when the place has no kind or any kind of
    ///     layer shows the key.
    /// </param>
    /// <param name="Key">The key.</param>
    internal sealed record Requirement(ThemeKeySet Set, string? Kind, string Key)
    {
        /// <summary>
        ///     Gets the name of the key in a message: the place, the kind of layer, and the key.
        /// </summary>
        public string Label =>
            (Set.Path.Length == 0 ? "<root>" : Set.Path) + (Kind is null ? string.Empty : $"({Kind})") + "." + Key;
    }

    /// <summary>
    ///     One key of an example theme with the place where it sits.
    /// </summary>
    /// <param name="Place">The path of the map that holds the key.</param>
    /// <param name="Kind">The kind of the layer that holds the key, or <see langword="null"/> outside the layers.</param>
    /// <param name="Key">The key.</param>
    private sealed record Shown(string Place, string? Kind, string Key);

    /// <summary>
    ///     Matches an inline code span of Markdown.
    /// </summary>
    [GeneratedRegex("`([^`\\r\\n]+)`", RegexOptions.CultureInvariant)]
    private static partial Regex CodeSpan();

    /// <summary>
    ///     Reads the cards of a catalog into the plain data that the check needs.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <returns>One entry for every card, with the example themes that it has.</returns>
    public static List<CardText> FromCatalog(HelpCatalog catalog) =>
    [
        .. catalog.Cards.Select(card => new CardText(card.Id, ThemeExamples(card), card.Body))
    ];

    /// <summary>
    ///     Gets the example themes of a card: its source examples and its snippets whose text starts a theme file.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns>The examples.</returns>
    public static List<ThemeExample> ThemeExamples(HelpCard card) =>
    [
        .. card.Examples
            .Where(e => e.Kind is HelpExample.SourceKind or HelpExample.SnippetKind && IsTheme(e.Content))
            .Select(e => new ThemeExample(card.Id, e.Name, e.Content))
    ];

    /// <summary>
    ///     Derives what the cards must show and explain from the sets of keys: every key of every set, once for each kind
    ///     of layer that a place depends on (the keys that every kind of layer has are required once).
    /// </summary>
    /// <param name="sets">The sets of the table of keys.</param>
    /// <returns>The requirements.</returns>
    public static List<Requirement> Requirements(IEnumerable<ThemeKeySet> sets)
    {
        var all = sets.ToList();
        var requirements = new List<Requirement>();
        foreach (var group in all.GroupBy(set => set.Path))
        {
            var members = group.ToList();

            // The keys that every set of the place has are the common keys of layers: required once, for any kind
            var common = members.Count > 1
                ? members.Select(set => set.Keys).Aggregate((a, b) => [.. a.Intersect(b)])
                : [];
            requirements.AddRange(common.Select(key => new Requirement(members[0], null, key)));
            foreach (var set in members)
            {
                requirements.AddRange(set.Keys.Except(common).Select(key => new Requirement(set, set.Kind, key)));
            }
        }

        return requirements;
    }

    /// <summary>
    ///     Checks the cards against the sets of keys: every key must be shown and explained.
    /// </summary>
    /// <param name="sets">The sets of the table of keys.</param>
    /// <param name="cards">The cards.</param>
    /// <returns>
    ///     The problems, one for each key that no example shows at its place, or that the card showing it does not explain;
    ///     empty when every key is shown and explained.
    /// </returns>
    public static List<string> Check(IEnumerable<ThemeKeySet> sets, IReadOnlyList<CardText> cards) =>
        [.. Analyze(sets, cards).SelectMany(finding => new[] { finding.ShownProblem, finding.ExplainedProblem }.OfType<string>())];

    /// <summary>
    ///     Checks that every key is shown at its place by an example theme of some card. A key that the binder accepts only
    ///     to report that it belongs to a later release cannot be in an example that loads without a problem, so it is
    ///     exempt from this check (the explanation check still names it).
    /// </summary>
    /// <param name="sets">The sets of the table of keys.</param>
    /// <param name="cards">The cards.</param>
    /// <returns>The problems, one for each key that no example shows at its place; empty when every key is shown.</returns>
    public static List<string> CheckShown(IEnumerable<ThemeKeySet> sets, IReadOnlyList<CardText> cards) =>
        [.. Analyze(sets, cards).Select(finding => finding.ShownProblem).OfType<string>()];

    /// <summary>
    ///     Checks that every key is explained: named in an inline code span of the text of the card that shows it, or, for a
    ///     key that no example can show because the binder only reports it as a later feature, of the text of any card. A key
    ///     that no example shows is reported by <see cref="CheckShown"/> only.
    /// </summary>
    /// <param name="sets">The sets of the table of keys.</param>
    /// <param name="cards">The cards.</param>
    /// <returns>The problems, one for each key that is shown but not explained; empty when every key is explained.</returns>
    public static List<string> CheckExplained(IEnumerable<ThemeKeySet> sets, IReadOnlyList<CardText> cards) =>
        [.. Analyze(sets, cards).Select(finding => finding.ExplainedProblem).OfType<string>()];

    /// <summary>
    ///     What the check found about one key: the problem that no example shows it, and the problem that no text explains it.
    /// </summary>
    /// <param name="ShownProblem">The problem of a key that no example shows at its place, or <see langword="null"/>.</param>
    /// <param name="ExplainedProblem">The problem of a key that no text explains, or <see langword="null"/>.</param>
    private sealed record Finding(string? ShownProblem, string? ExplainedProblem);

    /// <summary>
    ///     Reads what every card shows and explains and judges every key of the sets.
    /// </summary>
    /// <param name="sets">The sets of the table of keys.</param>
    /// <param name="cards">The cards.</param>
    /// <returns>One finding for each requirement.</returns>
    private static List<Finding> Analyze(IEnumerable<ThemeKeySet> sets, IReadOnlyList<CardText> cards)
    {
        // Read what every card shows, once
        var shown = cards.ToDictionary(card => card, card => ShownKeys(card.Examples));
        var spans = cards.ToDictionary(card => card, card => ExplainedKeys(card.Body));
        var findings = new List<Finding>();
        foreach (var requirement in Requirements(sets))
        {
            var places = PlaceExpression(requirement.Set.Path);

            // Ignored keys are only reported by the binder (a later feature) and cannot be in a working example
            var mustBeShown = !requirement.Set.IsIgnored(requirement.Key);
            var showing = cards.Where(card => shown[card].Any(s => Matches(requirement, places, s))).ToList();
            if (mustBeShown && showing.Count == 0)
            {
                findings.Add(new Finding($"{requirement.Label}: no example theme shows the key at this place", null));
                continue;
            }

            // A key that no example can show is explained by the theme card or one of its child cards, never by a card of
            // another subject that happens to use the same word
            var explaining = (mustBeShown ? showing : cards.Where(IsThemeCard)).Where(card => spans[card].Contains(requirement.Key)).ToList();
            if (explaining.Count == 0)
            {
                var where = mustBeShown ? string.Join(", ", showing.Select(card => card.Id)) : "any theme card";
                findings.Add(new Finding(null, $"{requirement.Label}: not named in an inline code span of {where}"));
            }
        }

        return findings;
    }

    /// <summary>
    ///     Removes the code formatting from every span of a text that explains a key, so that the key is no longer
    ///     explained there.
    /// </summary>
    /// <param name="body">The text.</param>
    /// <param name="key">The key.</param>
    /// <returns>The text without the backticks of the spans that name the key.</returns>
    public static string RemoveExplanations(string body, string key) =>
        CodeSpan().Replace(body, match => Names(match.Groups[1].Value).Contains(key) ? match.Groups[1].Value : match.Value);

    /// <summary>
    ///     Gets a value that tells whether a card belongs to the theme subtree: the <c>theme</c> card or one of its children.
    /// </summary>
    /// <param name="card">The card.</param>
    /// <returns><see langword="true"/> for the theme card and its child cards.</returns>
    private static bool IsThemeCard(CardText card) =>
        card.Id == "theme" || card.Id.StartsWith("theme/", StringComparison.Ordinal);

    /// <summary>
    ///     Gets a value that tells whether a text starts a theme file: it has the version key at the root.
    /// </summary>
    /// <param name="content">The text of the example.</param>
    /// <returns><see langword="true"/> for a theme.</returns>
    private static bool IsTheme(string content) =>
        content.StartsWith("printmark-theme:", StringComparison.Ordinal);

    /// <summary>
    ///     Gets the keys that the inline code spans of a text name: a span that is one key, or a map of keys written
    ///     <c>{a, b: 1}</c>.
    /// </summary>
    /// <param name="body">The text.</param>
    /// <returns>The names.</returns>
    private static HashSet<string> ExplainedKeys(string body) =>
        [.. CodeSpan().Matches(body).SelectMany(match => Names(match.Groups[1].Value))];

    /// <summary>
    ///     Gets the key names that one inline code span names.
    /// </summary>
    /// <param name="span">The text of the span without the backticks.</param>
    /// <returns>
    ///     The key, the key of a pair written <c>key: value</c>, or the keys of a map written in braces.
    /// </returns>
    private static IEnumerable<string> Names(string span)
    {
        var text = span.Trim();
        if (text.StartsWith('{') && text.EndsWith('}'))
        {
            return text[1..^1].Split(',').Select(member => member.Split(':')[0].Trim());
        }

        var pair = text.IndexOf(": ", StringComparison.Ordinal);
        return [pair > 0 ? text[..pair] : text];
    }

    /// <summary>
    ///     Reads every key of the example themes with its place and, inside a layer, the kind of the layer.
    /// </summary>
    /// <param name="examples">The example themes.</param>
    /// <returns>The keys.</returns>
    private static List<Shown> ShownKeys(IReadOnlyList<ThemeExample> examples)
    {
        var keys = new List<Shown>();
        foreach (var example in examples)
        {
            var diagnostics = new List<Diagnostic>();
            var root = YamlReader.Read(example.Content, $"{example.CardId}#{example.Name}", diagnostics)
                ?? throw new InvalidOperationException($"The theme example {example.CardId}#{example.Name} is not valid YAML.");
            Walk(root, string.Empty, null, keys);
        }

        return keys;
    }

    /// <summary>
    ///     Walks a node of an example theme and records the keys of every map.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="place">The path of the node: the keys down to it, with <c>[]</c> after a list.</param>
    /// <param name="layerKind">The kind of the layer that holds the node, or <see langword="null"/>.</param>
    /// <param name="keys">Receives the keys.</param>
    private static void Walk(YamlNode node, string place, string? layerKind, List<Shown> keys)
    {
        switch (node)
        {
            case YamlMap map:
                // A map in the list of layers starts a layer, and its kind is the kind of everything below it
                var kind = place.EndsWith("layers[]", StringComparison.Ordinal)
                    ? (map.Find("kind")?.Value as YamlScalar)?.Value
                    : layerKind;
                foreach (var entry in map.Entries)
                {
                    keys.Add(new Shown(place, kind, entry.Key));
                    Walk(entry.Value, place.Length == 0 ? entry.Key : place + "." + entry.Key, kind, keys);
                }

                break;
            case YamlSequence sequence:
                foreach (var item in sequence.Items)
                {
                    Walk(item, place + "[]", layerKind, keys);
                }

                break;
        }
    }

    /// <summary>
    ///     Gets a value that tells whether a key of an example satisfies a requirement: it has the key, sits at the place of
    ///     the set, and, for a layer, has the kind.
    /// </summary>
    /// <param name="requirement">The requirement.</param>
    /// <param name="places">The expression of the place of the set.</param>
    /// <param name="shown">The key of the example.</param>
    /// <returns><see langword="true"/> when the key satisfies the requirement.</returns>
    private static bool Matches(Requirement requirement, Regex places, Shown shown)
    {
        if (shown.Key != requirement.Key || !places.IsMatch(shown.Place))
        {
            return false;
        }

        return requirement.Kind switch
        {
            null => true,
            "watermark" => shown.Kind is not null && WatermarkSharesWith.Contains(shown.Kind),
            _ => shown.Kind == requirement.Kind
        };
    }

    /// <summary>
    ///     Turns the path of a set into an expression that matches the place of a key in an example. See
    ///     <see cref="ThemeKeySet"/> for the forms of a path.
    /// </summary>
    /// <param name="path">The path of the set.</param>
    /// <returns>The expression, anchored at both ends.</returns>
    private static Regex PlaceExpression(string path)
    {
        var builder = new System.Text.StringBuilder("^");
        var first = true;
        foreach (var segment in SplitSegments(path))
        {
            var optional = segment.EndsWith('?');
            var body = optional ? segment[..^1] : segment;
            var piece = SegmentExpression(body);
            var joined = first ? piece : @"\." + piece;
            builder.Append(optional ? $"(?:{joined})?" : joined);
            first = false;
        }

        return new Regex(builder.Append('$').ToString(), RegexOptions.CultureInvariant);
    }

    /// <summary>
    ///     Splits a path at the dots that are not inside parentheses.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The segments; none for the root.</returns>
    private static List<string> SplitSegments(string path)
    {
        var segments = new List<string>();
        if (path.Length == 0)
        {
            return segments;
        }

        var depth = 0;
        var start = 0;
        for (var i = 0; i < path.Length; i++)
        {
            switch (path[i])
            {
                case '(':
                    depth++;
                    break;
                case ')':
                    depth--;
                    break;
                case '.' when depth == 0:
                    segments.Add(path[start..i]);
                    start = i + 1;
                    break;
            }
        }

        segments.Add(path[start..]);
        return segments;
    }

    /// <summary>
    ///     Turns one segment of a path (a name, <c>*</c>, a list, an alternative, or a custom style) into an expression.
    /// </summary>
    /// <param name="segment">The segment, without a trailing <c>?</c>.</param>
    /// <returns>The expression.</returns>
    private static string SegmentExpression(string segment)
    {
        if (segment.StartsWith('(') && segment.EndsWith(')'))
        {
            // The alternatives may be paths of several segments themselves
            var alternatives = segment[1..^1].Split('|').Select(alternative => string.Join(@"\.", SplitSegments(alternative).Select(SegmentExpression)));
            return "(?:" + string.Join('|', alternatives) + ")";
        }

        return segment switch
        {
            "*" => @"[^.\[\]]+",
            "{custom}" => "(?!(?:" + string.Join('|', FixedStyleNames.Select(Regex.Escape)) + @")(?![^.]))[^.\[\]]+",
            _ => Regex.Escape(segment)
        };
    }
}
