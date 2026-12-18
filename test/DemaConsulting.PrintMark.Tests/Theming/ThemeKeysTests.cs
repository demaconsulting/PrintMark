using System.Reflection;
using System.Text.RegularExpressions;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the key table of the ThemeBinder unit: the table lists exactly the keys that the binder accepts at
///     each place of a theme file. Each test binds themes that put every key of a set at its place, together with a
///     made-up key, so the unknown-key warning (PM0013) shows which keys the binder accepts there.
/// </summary>
public partial class ThemeKeysTests
{
    /// <summary>
    ///     The name that the theme text of the tests is read under.
    /// </summary>
    private const string Source = "keys.yaml";

    /// <summary>
    ///     The key that no place accepts: the binder must report this one and no other.
    /// </summary>
    private const string Bogus = "zz-probe";

    /// <summary>
    ///     The entries that the map above the keys of a set needs before the binder reads the set at all, by set: a
    ///     background focus is read only when the background has an image, and an image layer's focus only when the layer
    ///     has a source.
    /// </summary>
    private static readonly Dictionary<ThemeKeySet, string> ParentEntries = new()
    {
        [ThemeKeys.BackgroundFocus] = "image: a.svg",
        [ThemeKeys.LayerFocus] = "src: a.svg"
    };

    /// <summary>
    ///     Matches the message of the unknown-key warning and captures the key.
    /// </summary>
    [GeneratedRegex("^Unknown key '(?<key>[^']*)' in ", RegexOptions.CultureInvariant)]
    private static partial Regex UnknownKeyMessage();

    /// <summary>
    ///     One segment of a concrete place: its name and whether it holds a list of maps.
    /// </summary>
    /// <param name="Name">The name of the segment.</param>
    /// <param name="IsList">Whether the segment holds a list of maps.</param>
    private sealed record Segment(string Name, bool IsList);

    /// <summary>
    ///     Proves that every set of the table matches the binder at its place: binding a theme that has every key of the
    ///     set reports none of them, and a made-up key next to them is the one key that is reported, at every concrete
    ///     form of the place (header and footer, every kind of row, every kind of layer).
    /// </summary>
    [Fact]
    public void ThemeKeys_Table_EveryKeyIsAcceptedAndABogusKeyIsReportedAtEveryPlace()
    {
        // Arrange: every set of the table
        var sets = ThemeKeys.All;

        // Act: probe each set at each concrete form of its place
        var problems = sets.SelectMany(Probe).ToList();

        // Assert: the table and the binder agree everywhere; a failure names the place and the key
        Assert.NotEmpty(sets);
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Proves that the probe is not blind (the negative controls): a set with a key that the binder does not accept, a
    ///     set at a place that the binder never reads, and a set that wrongly claims to be open are all reported.
    /// </summary>
    [Fact]
    public void ThemeKeys_Table_DetectsADoctoredSet()
    {
        // Arrange: three doctored copies of a real set
        var extraKey = ThemeKeys.Typography with { Keys = [.. ThemeKeys.Typography.Keys, "zz-extra"] };
        var wrongPlace = ThemeKeys.Typography with { Path = "zz.nowhere" };
        var wronglyOpen = ThemeKeys.Typography with { Open = true };

        // Act
        var extraProblems = Probe(extraKey);
        var placeProblems = Probe(wrongPlace);
        var openProblems = Probe(wronglyOpen);

        // Assert: a listed key that the binder rejects is named
        Assert.Contains(extraProblems, p => p.Contains("'zz-extra'", StringComparison.Ordinal) && p.Contains("listed", StringComparison.Ordinal));

        // Assert: a place that the binder does not reach is named
        Assert.Contains(placeProblems, p => p.Contains("zz.nowhere", StringComparison.Ordinal) && p.Contains("not reached", StringComparison.Ordinal));

        // Assert: an open set that the binder does not keep open is named
        Assert.Contains(openProblems, p => p.Contains("open", StringComparison.Ordinal));

        // Assert: the real set has none of these problems
        Assert.Empty(Probe(ThemeKeys.Typography));
    }

    /// <summary>
    ///     Proves that the table lists every set that it defines, that no place is listed twice, and that no set repeats a
    ///     key, so that a set that is added but not listed (and so not probed) is found.
    /// </summary>
    [Fact]
    public void ThemeKeys_All_ContainsEveryStaticSetOfTheTable()
    {
        // Arrange: every public set of the table, found by reflection
        var defined = typeof(ThemeKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(ThemeKeySet))
            .Select(field => (ThemeKeySet)field.GetValue(null)!)
            .ToList();

        // Act
        var listed = ThemeKeys.All;
        var missing = defined.Where(set => !listed.Contains(set)).Select(set => set.Path).ToList();
        var duplicatePlaces = listed.GroupBy(set => (set.Path, set.Kind)).Where(group => group.Count() > 1).Select(group => group.Key.Path).ToList();
        var repeatedKeys = listed.Where(set => set.Keys.Distinct().Count() != set.Keys.Count).Select(set => set.Path).ToList();

        // Assert
        Assert.NotEmpty(defined);
        Assert.Empty(missing);
        Assert.Empty(duplicatePlaces);
        Assert.Empty(repeatedKeys);
    }

    /// <summary>
    ///     Probes one set at every concrete form of its place.
    /// </summary>
    /// <param name="set">The set to probe.</param>
    /// <returns>The problems found; empty when the binder accepts exactly the keys of the set at its place.</returns>
    private static List<string> Probe(ThemeKeySet set)
    {
        var problems = new List<string>();
        foreach (var segments in Places(set.Path))
        {
            // Act: bind a theme that has the keys of the set at this form of the place, and read which keys were reported
            var place = segments.Count == 0 ? "<root>" : string.Join('.', segments.Select(s => s.IsList ? s.Name + "[]" : s.Name));
            var diagnostics = new List<Diagnostic>();
            var tree = ThemeLayers.FromText(ProbeText(set, segments), Source, diagnostics)
                ?? throw new InvalidOperationException($"The probe text for '{place}' is not a valid theme: {string.Join("; ", diagnostics.Select(d => d.Message))}");
            ThemeBinder.Bind(tree, diagnostics);
            var unknown = diagnostics
                .Where(d => d.Code == DiagnosticCodes.UnknownKey)
                .Select(d => UnknownKeyMessage().Match(d.Message).Groups["key"].Value)
                .Distinct()
                .ToList();

            // Assert: an open set keeps any name, a closed set reports the made-up key and nothing that the table lists
            if (set.Open)
            {
                problems.AddRange(unknown.Select(key => $"{place}: the set is open, but the binder reports '{key}'"));
                continue;
            }

            foreach (var key in unknown.Where(key => key != Bogus))
            {
                problems.Add(set.Keys.Contains(key)
                    ? $"{place}: '{key}' is listed in the table but the binder reports it as unknown"
                    : $"{place}: the binder reports '{key}', which is neither listed nor made up");
            }

            if (!unknown.Contains(Bogus))
            {
                problems.Add($"{place}: the place was not reached, the binder did not report the made-up key");
            }
        }

        return problems;
    }

    /// <summary>
    ///     Writes the text of a theme that has every key of a set, and a made-up key, at one concrete form of its place.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <param name="segments">The concrete segments of the place.</param>
    /// <returns>The theme text.</returns>
    private static string ProbeText(ThemeKeySet set, List<Segment> segments)
    {
        // The keys of the set sit at the end of the path; an open set holds style maps, which never name an unknown key
        var isLayer = set.Path.EndsWith("layers[]", StringComparison.Ordinal);
        string Value(string key)
        {
            if (set.Open)
            {
                return "{x-probe: 0}";
            }

            if (key == "printmark-theme")
            {
                return "1";
            }

            if (key == "extends")
            {
                return "default";
            }

            if (isLayer && key == "kind")
            {
                return set.Kind!;
            }

            return isLayer && key == "enabled" ? "true" : "0";
        }

        var entries = set.Keys.Select(key => $"{key}: {Value(key)}").Append($"{Bogus}: {Value(Bogus)}").ToList();

        // Wrap the keys in the maps of the path, from the inside out; a layer always needs a kind to be read
        for (var i = segments.Count - 1; i >= 0; i--)
        {
            var map = "{" + string.Join(", ", entries) + "}";
            var holder = new List<string> { $"{segments[i].Name}: {(segments[i].IsList ? "[" + map + "]" : map)}" };
            if (i == segments.Count - 1 && ParentEntries.TryGetValue(set, out var extra))
            {
                holder.Add(extra);
            }

            if (i > 0 && segments[i - 1].Name == "layers")
            {
                holder.Add($"kind: {set.Kind ?? "text"}");
            }

            entries = holder;
        }

        return (segments.Count == 0 ? string.Empty : "printmark-theme: 1\n") + string.Join('\n', entries) + "\n";
    }

    /// <summary>
    ///     Expands the path of a place into every concrete form: each alternative, and with and without an optional segment.
    /// </summary>
    /// <param name="path">The path of the place.</param>
    /// <returns>The concrete forms; the root has one form without segments.</returns>
    private static List<List<Segment>> Places(string path)
    {
        var forms = new List<List<Segment>> { new() };
        foreach (var token in SplitTopLevel(path, '.'))
        {
            // Read the segment: optional marker, list marker, then the forms it may take
            var optional = token.EndsWith('?');
            var text = optional ? token[..^1] : token;
            var isList = text.EndsWith("[]", StringComparison.Ordinal);
            text = isList ? text[..^2] : text;
            List<List<Segment>> options;
            if (text.StartsWith('('))
            {
                // Alternatives may be whole sub-paths such as page-templates.*.styles
                options = [.. SplitTopLevel(text[1..^1], '|').SelectMany(Places)];
            }
            else
            {
                var name = text switch
                {
                    "*" => "probe",
                    "{custom}" => "zz-custom",
                    _ => text
                };
                options = [[new Segment(name, isList)]];
            }

            // Combine with the forms so far: one for each option, and one without the segment when it is optional
            var next = new List<List<Segment>>();
            foreach (var form in forms)
            {
                next.AddRange(options.Select(option => new List<Segment>([.. form, .. option])));
                if (optional)
                {
                    next.Add(form);
                }
            }

            forms = next;
        }

        return forms;
    }

    /// <summary>
    ///     Splits a path at a separator that is not inside parentheses.
    /// </summary>
    /// <param name="text">The text to split.</param>
    /// <param name="separator">The separator.</param>
    /// <returns>The parts; none for an empty text.</returns>
    private static List<string> SplitTopLevel(string text, char separator)
    {
        var parts = new List<string>();
        if (text.Length == 0)
        {
            return parts;
        }

        var depth = 0;
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                depth++;
            }
            else if (text[i] == ')')
            {
                depth--;
            }
            else if (text[i] == separator && depth == 0)
            {
                parts.Add(text[start..i]);
                start = i + 1;
            }
        }

        parts.Add(text[start..]);
        return parts;
    }
}
