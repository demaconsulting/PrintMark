using System.Reflection;
using System.Text.RegularExpressions;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the key table of the ThemeBinder unit: the table lists exactly the keys that the binder accepts at
///     each place of a theme file. Each test binds themes that put every key of a set at its place, together with a
///     made-up key, and compares the complete ordered diagnostics of the theme with and without the made-up key: the
///     made-up key must add exactly one unknown-key warning (PM0013) with the expected severity, source, line, and
///     message, and nothing else may change. The independent baseline of the keys that the binder accepted before the
///     table existed is checked in <c>ThemeKeysBaselineTests.cs</c>.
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
    ///     The entries that the map above the keys of a place needs before the binder reads the place at all, by path: a
    ///     background focus is read only when the background has an image, and an image layer's focus only when the layer
    ///     has a source.
    /// </summary>
    private static readonly Dictionary<string, string> ParentEntries = new(StringComparer.Ordinal)
    {
        ["page-templates.*.background.focus"] = "image: a.svg",
        ["page-templates.*.layers[].focus"] = "src: a.svg"
    };

    /// <summary>
    ///     The sets of the table that are not places of their own and so are not in <see cref="ThemeKeys.All"/>; each is
    ///     probed by a test of its own. <see cref="ThemeKeys.CaptionBlock"/> is the second check that the binder makes of
    ///     the keys of a caption.
    /// </summary>
    private static readonly ThemeKeySet[] ProbedHelpers = [ThemeKeys.CaptionBlock];

    /// <summary>
    ///     Matches the message of the unknown-key warning and captures the key.
    /// </summary>
    [GeneratedRegex("^Unknown key '(?<key>[^']*)' in ", RegexOptions.CultureInvariant)]
    private static partial Regex UnknownKeyMessage();

    /// <summary>
    ///     Matches the whole message of the unknown-key warning for a key that has no close match among the known keys.
    /// </summary>
    [GeneratedRegex("^Unknown key '[^']*' in .+; it is ignored\\.$", RegexOptions.CultureInvariant)]
    private static partial Regex UnknownKeyMessageShape();

    /// <summary>
    ///     One segment of a concrete place: its name and whether it holds a list of maps.
    /// </summary>
    /// <param name="Name">The name of the segment.</param>
    /// <param name="IsList">Whether the segment holds a list of maps.</param>
    private sealed record Segment(string Name, bool IsList);

    /// <summary>
    ///     The result of binding the probe theme of one concrete form of a place, with and without the made-up key.
    /// </summary>
    /// <param name="Place">The name of the concrete form.</param>
    /// <param name="Text">The theme text with the made-up key.</param>
    /// <param name="With">The complete ordered diagnostics of the theme with the made-up key.</param>
    /// <param name="Without">The complete ordered diagnostics of the theme without the made-up key.</param>
    private sealed record ProbeRun(string Place, string Text, List<Diagnostic> With, List<Diagnostic> Without);

    /// <summary>
    ///     Proves that every set of the table matches the binder at its place: binding a theme that has every key of the
    ///     set reports none of them, and a made-up key next to them adds exactly one warning, at every concrete form of
    ///     the place (header and footer, every kind of row, every kind of layer), while every other diagnostic of the
    ///     theme stays as it was, in the same order.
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
        var wrongIgnored = ThemeKeys.Typography with { Ignored = ["kerning"] };

        // Act
        var extraProblems = Probe(extraKey);
        var placeProblems = Probe(wrongPlace);
        var openProblems = Probe(wronglyOpen);
        var ignoredProblems = Probe(wrongIgnored);

        // Assert: a listed key that the binder rejects is named
        Assert.Contains(extraProblems, p => p.Contains("'zz-extra'", StringComparison.Ordinal) && p.Contains("listed", StringComparison.Ordinal));

        // Assert: a place that the binder does not reach is named
        Assert.Contains(placeProblems, p => p.Contains("zz.nowhere", StringComparison.Ordinal) && p.Contains("not reached", StringComparison.Ordinal));

        // Assert: an open set that the binder does not keep open is named
        Assert.Contains(openProblems, p => p.Contains("open", StringComparison.Ordinal));

        // Assert: a key that the table calls a later feature, but that the binder does not report as one, is named
        Assert.Contains(ignoredProblems, p => p.Contains("later-feature", StringComparison.Ordinal));

        // Assert: the real set has none of these problems
        Assert.Empty(Probe(ThemeKeys.Typography));
    }

    /// <summary>
    ///     Proves that the table lists every set that it defines, that no place is listed twice, and that no set repeats a
    ///     key, so that a set that is added but not listed (and so not probed) is found. Every set field of the table,
    ///     public or not, must be in the list or be named as a probed helper.
    /// </summary>
    [Fact]
    public void ThemeKeys_All_ContainsEveryStaticSetOfTheTable()
    {
        // Arrange: every set field of the table, public and not, found by reflection
        var defined = DefinedSets();

        // Act
        var listed = ThemeKeys.All;
        var unaccounted = UnaccountedSets(defined, listed, ProbedHelpers);
        var duplicatePlaces = listed.GroupBy(set => (set.Path, set.Kind)).Where(group => group.Count() > 1).Select(group => group.Key.Path).ToList();
        var repeatedKeys = listed.Concat(ProbedHelpers).Where(set => set.Keys.Distinct().Count() != set.Keys.Length).Select(set => set.Path).ToList();

        // Assert
        Assert.NotEmpty(defined);
        Assert.Empty(unaccounted);
        Assert.Empty(duplicatePlaces);
        Assert.Empty(repeatedKeys);
    }

    /// <summary>
    ///     Proves that the reflection check is not blind (the negative controls): the internal set of the caption keys is
    ///     found when it is neither listed nor named as a helper, a helper that is also listed is found, and a helper that
    ///     the table does not define is found.
    /// </summary>
    [Fact]
    public void ThemeKeys_All_ReportsASetThatIsNeitherListedNorAProbedHelper()
    {
        // Arrange
        var defined = DefinedSets();
        var stray = new ThemeKeySet("zz.stray", ["zz"]);

        // Act
        var unnamedHelper = UnaccountedSets(defined, ThemeKeys.All, []);
        var listedHelper = UnaccountedSets(defined, ThemeKeys.All, [.. ProbedHelpers, ThemeKeys.Typography]);
        var undefinedHelper = UnaccountedSets(defined, ThemeKeys.All, [.. ProbedHelpers, stray]);
        var droppedSet = UnaccountedSets(defined, [.. ThemeKeys.All.Where(set => set != ThemeKeys.Typography)], ProbedHelpers);

        // Assert: the internal caption set is found when it is not named, and the other mistakes are found too
        Assert.Contains(unnamedHelper, p => p.Contains(ThemeKeys.CaptionBlock.Path, StringComparison.Ordinal) && p.Contains("neither", StringComparison.Ordinal));
        Assert.Contains(listedHelper, p => p.Contains("typography", StringComparison.Ordinal) && p.Contains("also listed", StringComparison.Ordinal));
        Assert.Contains(undefinedHelper, p => p.Contains("zz.stray", StringComparison.Ordinal) && p.Contains("not defined", StringComparison.Ordinal));
        Assert.Contains(droppedSet, p => p.Contains("typography", StringComparison.Ordinal) && p.Contains("neither", StringComparison.Ordinal));
        Assert.Empty(UnaccountedSets(defined, ThemeKeys.All, ProbedHelpers));
    }

    /// <summary>
    ///     Proves the second check that the binder makes of the keys of a caption (the internal set
    ///     <see cref="ThemeKeys.CaptionBlock"/>): it accepts every key of the caption set, adds only the three keys that a
    ///     caption never uses, and the binder reports each of those three exactly once (the first check names them and the
    ///     second must not repeat them), each followed by the made-up key, in the order of the theme.
    /// </summary>
    [Fact]
    public void ThemeKeys_CaptionBlock_AddsOnlyTheThreeUnusedKeysAndTheBinderReportsEachOnce()
    {
        // Arrange: the keys that the second check lists beyond the caption set, written in the order of the theme
        string[] unused = ["keep-with-next", "start", "keep-space-at-top"];
        var beyondCaption = ThemeKeys.CaptionBlock.Keys.Except(ThemeKeys.Caption.Keys).ToList();

        // Act: bind the keys of the second check at every form of the place of a caption
        var forms = Places(ThemeKeys.Caption.Path)
            .Select(segments => Run(ThemeKeys.Caption.Path, ThemeKeys.Caption.Kind, false, ThemeKeys.CaptionBlock.Keys, segments))
            .ToList();

        // Assert: the second set is the caption set plus the three keys, in the same place
        Assert.Equal(ThemeKeys.Caption.Path, ThemeKeys.CaptionBlock.Path);
        Assert.Empty(CaptionBlockProblems(ThemeKeys.Caption, ThemeKeys.CaptionBlock));
        Assert.Equal(unused.Order(StringComparer.Ordinal), beyondCaption.Order(StringComparer.Ordinal));

        // Assert: at every form, one warning for each of the three keys and one for the made-up key, nothing repeated
        Assert.Equal(2, forms.Count);
        foreach (var form in forms)
        {
            var reported = form.With.Where(d => d.Code == DiagnosticCodes.UnknownKey).ToList();
            var keys = reported.Select(d => UnknownKeyMessage().Match(d.Message).Groups["key"].Value).ToList();
            Assert.Equal(beyondCaption.Append(Bogus), keys);
            Assert.All(reported, d =>
            {
                Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
                Assert.Equal(Source, d.Source);
                Assert.Equal(BogusLine(form.Text), d.Line);
                Assert.EndsWith(" in the style 'caption'; it is ignored.", d.Message, StringComparison.Ordinal);
            });
        }
    }

    /// <summary>
    ///     Proves that the comparison of the two caption sets is not blind (the negative controls): a block set that lacks
    ///     a key of the caption set, one that adds an unexpected key, and one at another place are reported.
    /// </summary>
    [Fact]
    public void ThemeKeys_CaptionBlock_DetectsADoctoredBlockSet()
    {
        // Arrange: three doctored copies of the second set
        var lacking = ThemeKeys.CaptionBlock with { Keys = [.. ThemeKeys.CaptionBlock.Keys.Where(key => key != "label-bold")] };
        var extra = ThemeKeys.CaptionBlock with { Keys = [.. ThemeKeys.CaptionBlock.Keys, "zz-extra"] };
        var elsewhere = ThemeKeys.CaptionBlock with { Path = "zz.nowhere" };

        // Act
        var lackingProblems = CaptionBlockProblems(ThemeKeys.Caption, lacking);
        var extraProblems = CaptionBlockProblems(ThemeKeys.Caption, extra);
        var elsewhereProblems = CaptionBlockProblems(ThemeKeys.Caption, elsewhere);

        // Assert
        Assert.Contains(lackingProblems, p => p.Contains("'label-bold'", StringComparison.Ordinal) && p.Contains("lacks", StringComparison.Ordinal));
        Assert.Contains(extraProblems, p => p.Contains("'zz-extra'", StringComparison.Ordinal) && p.Contains("beyond", StringComparison.Ordinal));
        Assert.Contains(elsewhereProblems, p => p.Contains("place", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the key that is accepted only to report a later feature (<c>content.columns</c>) is reported once,
    ///     as a warning with the later-feature code, with the file and line of its node and a message that names the key,
    ///     and that it is not also reported as an unknown key.
    /// </summary>
    [Fact]
    public void ThemeKeys_Ignored_ContentColumnsIsOneLaterFeatureWarningWithItsDetails()
    {
        // Arrange: a template whose content has the key of a later release on line 6
        const string Text = "printmark-theme: 1\npage-templates:\n  t:\n    content:\n      valign: top\n      columns: 2\n";

        // Act: bind the theme over the built-in theme, as the loader does, so that the template inherits a template that exists
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText(Text, Source, diagnostics)!;
        ThemeBinder.Bind(ThemeLayers.Layer([ThemeLayers.BuiltIn(), tree]), diagnostics);

        // Assert: the table calls the key a later feature, and the binder reports exactly that, once, and nothing else
        Assert.True(ThemeKeys.Content.IsIgnored("columns"));
        Assert.False(ThemeKeys.Content.IsIgnored("valign"));
        var expected = new Diagnostic(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.LaterFeature,
            "'content.columns' (PrintMark has no multi-column flow) is not supported yet and is ignored.",
            Source,
            6);
        Assert.Equal(new List<Diagnostic> { expected }, diagnostics);
    }

    /// <summary>
    ///     Proves that a theme that has several problems reports each of them once, in the order in which the binder
    ///     reads the places, with its severity, code, source, line, message, and the closest known key as a suggestion: an
    ///     unknown key at the root, two in one section (one of them close to a known key), and one in a style.
    /// </summary>
    [Fact]
    public void ThemeKeys_Diagnostics_SeveralUnknownKeysAreReportedOnceEachInOrderWithDetails()
    {
        // Arrange: four unknown keys at three places; the lines are counted from the first line of the text
        const string Text = "printmark-theme: 1\nzz-root: 1\ntypography:\n  kerning2: true\n  zz-typo: 2\nstyles:\n  table:\n    padding2: 3\n";

        // Act
        var diagnostics = BindText(Text, "several");

        // Assert: the complete ordered list of diagnostics
        static Diagnostic Warning(int line, string text) => new(DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, text, Source, line);
        Assert.Equal(
            new List<Diagnostic>
            {
                Warning(2, "Unknown key 'zz-root' in the theme; it is ignored."),
                Warning(4, "Unknown key 'kerning2' in 'typography'; it is ignored. Did you mean 'kerning'?"),
                Warning(5, "Unknown key 'zz-typo' in 'typography'; it is ignored."),
                Warning(8, "Unknown key 'padding2' in the style 'table'; it is ignored. Did you mean 'padding'?")
            },
            diagnostics);
    }

    /// <summary>
    ///     Finds every set field of the key table, public or not.
    /// </summary>
    /// <returns>The sets.</returns>
    private static List<ThemeKeySet> DefinedSets() =>
    [
        .. typeof(ThemeKeys)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(ThemeKeySet))
            .Select(field => (ThemeKeySet)field.GetValue(null)!)
    ];

    /// <summary>
    ///     Finds the problems of the accounting of the sets of the table: every defined set must be listed or be a probed
    ///     helper, a helper must not also be listed, and a helper must be defined.
    /// </summary>
    /// <param name="defined">The sets that the table defines.</param>
    /// <param name="listed">The sets that the table lists.</param>
    /// <param name="helpers">The sets that are named as probed helpers.</param>
    /// <returns>The problems; empty when every set is accounted for exactly once.</returns>
    private static List<string> UnaccountedSets(IEnumerable<ThemeKeySet> defined, IEnumerable<ThemeKeySet> listed, IEnumerable<ThemeKeySet> helpers)
    {
        var problems = new List<string>();
        var definedList = defined.ToList();
        var listedList = listed.ToList();
        var helperList = helpers.ToList();
        problems.AddRange(definedList
            .Where(set => !listedList.Contains(set) && !helperList.Contains(set))
            .Select(set => $"{set.Path}: the set is neither listed in the table nor named as a probed helper"));
        problems.AddRange(helperList
            .Where(set => listedList.Contains(set))
            .Select(set => $"{set.Path}: the helper is also listed in the table"));
        problems.AddRange(helperList
            .Where(set => !definedList.Contains(set))
            .Select(set => $"{set.Path}: the helper is not defined by the table"));
        return problems;
    }

    /// <summary>
    ///     Compares the keys of the second check of a caption with the caption set.
    /// </summary>
    /// <param name="caption">The caption set.</param>
    /// <param name="block">The set of the second check.</param>
    /// <returns>The problems; empty when the second set has the caption keys plus the three unused ones, at the same place.</returns>
    private static List<string> CaptionBlockProblems(ThemeKeySet caption, ThemeKeySet block)
    {
        var problems = new List<string>();
        string[] unused = ["keep-with-next", "start", "keep-space-at-top"];
        if (block.Path != caption.Path)
        {
            problems.Add($"{block.Path}: the second set is not at the place of the caption set '{caption.Path}'");
        }

        problems.AddRange(caption.Keys.Except(block.Keys).Select(key => $"'{key}': the second set lacks a key of the caption set"));
        problems.AddRange(block.Keys.Except(caption.Keys).Except(unused).Select(key => $"'{key}': the second set has a key beyond the three that a caption never uses"));
        problems.AddRange(unused.Except(block.Keys).Select(key => $"'{key}': the second set lacks one of the three keys that a caption never uses"));
        return problems;
    }

    /// <summary>
    ///     Binds a theme text without the built-in layer and returns every diagnostic, in the order reported.
    /// </summary>
    /// <param name="text">The theme text.</param>
    /// <param name="what">Names the probe in a failure.</param>
    /// <returns>The diagnostics of reading and binding the text.</returns>
    private static List<Diagnostic> BindText(string text, string what)
    {
        var diagnostics = new List<Diagnostic>();
        var tree = ThemeLayers.FromText(text, Source, diagnostics)
            ?? throw new InvalidOperationException($"The probe text for '{what}' is not a valid theme: {string.Join("; ", diagnostics.Select(d => d.Message))}");
        ThemeBinder.Bind(tree, diagnostics);
        return diagnostics;
    }

    /// <summary>
    ///     Gets the name of a concrete form of a place.
    /// </summary>
    /// <param name="segments">The segments.</param>
    /// <returns>The name; <c>&lt;root&gt;</c> for the root.</returns>
    private static string PlaceName(List<Segment> segments) =>
        segments.Count == 0 ? "<root>" : string.Join('.', segments.Select(s => s.IsList ? s.Name + "[]" : s.Name));

    /// <summary>
    ///     Gets the line of a probe text that has the made-up key.
    /// </summary>
    /// <param name="text">The probe text.</param>
    /// <returns>The one-based line number.</returns>
    private static int BogusLine(string text) =>
        Array.FindIndex(text.Split('\n'), line => line.Contains($"{Bogus}:", StringComparison.Ordinal)) + 1;

    /// <summary>
    ///     Gets a value that tells whether a diagnostic is the unknown-key warning for a key.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when it names the key as unknown.</returns>
    private static bool IsUnknown(Diagnostic diagnostic, string key) =>
        diagnostic.Code == DiagnosticCodes.UnknownKey && diagnostic.Message.StartsWith($"Unknown key '{key}' in ", StringComparison.Ordinal);

    /// <summary>
    ///     Binds the probe theme of one concrete form of a place, with the made-up key and without it.
    /// </summary>
    /// <param name="path">The place, in the grammar of the key table.</param>
    /// <param name="kind">The kind of layer that the place needs, or <see langword="null"/>.</param>
    /// <param name="open">Whether the place is open.</param>
    /// <param name="keys">The keys to put at the place.</param>
    /// <param name="segments">The concrete segments of the place.</param>
    /// <returns>The two lists of diagnostics.</returns>
    private static ProbeRun Run(string path, string? kind, bool open, IEnumerable<string> keys, List<Segment> segments)
    {
        var keyList = keys.ToList();
        var place = PlaceName(segments);
        var text = ProbeText(path, kind, open, keyList, segments, true);
        var without = ProbeText(path, kind, open, keyList, segments, false);
        return new ProbeRun(place, text, BindText(text, place), BindText(without, place));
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
            // Act: bind a theme that has the keys of the set at this form of the place, with and without a made-up key
            var run = Run(set.Path, set.Kind, set.Open, set.Keys, segments);
            var place = run.Place;
            var added = run.With.Where(d => IsUnknown(d, Bogus)).ToList();

            // Assert: the made-up key changes nothing else; every other diagnostic keeps its place in the list
            if (!run.With.Where(d => !IsUnknown(d, Bogus)).SequenceEqual(run.Without))
            {
                problems.Add($"{place}: the made-up key changes the other diagnostics of the theme");
            }

            // Assert: a key that the table lists is never reported as unknown; a later-feature key is reported as one
            foreach (var key in run.Without.Where(d => d.Code == DiagnosticCodes.UnknownKey).Select(d => UnknownKeyMessage().Match(d.Message).Groups["key"].Value))
            {
                problems.Add(set.Keys.Contains(key)
                    ? $"{place}: '{key}' is listed in the table but the binder reports it as unknown"
                    : $"{place}: the binder reports '{key}', which is not the made-up key");
            }

            problems.AddRange(LaterFeatureProblems(set, run));

            // Assert: an open set keeps any name; a closed set reports the made-up key once with its details
            if (set.Open)
            {
                problems.AddRange(added.Select(_ => $"{place}: the set is open, but the binder reports '{Bogus}'"));
                continue;
            }

            if (added.Count == 0)
            {
                problems.Add($"{place}: the place was not reached, the binder did not report the made-up key");
                continue;
            }

            problems.AddRange(UnknownKeyDetailProblems(set, run, added));
        }

        return problems;
    }

    /// <summary>
    ///     Checks that the binder reports a later-feature key as one: a warning of the later-feature code, once for each
    ///     such key, and for no other key.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <param name="run">The probe.</param>
    /// <returns>The problems.</returns>
    private static List<string> LaterFeatureProblems(ThemeKeySet set, ProbeRun run)
    {
        var problems = new List<string>();
        var later = run.Without.Where(d => d.Code == DiagnosticCodes.LaterFeature).ToList();
        var expected = set.Ignored.IsDefaultOrEmpty ? 0 : set.Ignored.Length;
        if (later.Count != expected)
        {
            problems.Add($"{run.Place}: the table lists {expected} later-feature keys but the binder reports {later.Count} later-feature warnings");
        }

        foreach (var key in set.Ignored.IsDefaultOrEmpty ? [] : set.Ignored)
        {
            if (!later.Any(d => d.Severity == DiagnosticSeverity.Warning && d.Source == Source && d.Message.Contains(key, StringComparison.Ordinal)))
            {
                problems.Add($"{run.Place}: the table calls '{key}' a later-feature key but the binder reports no later-feature warning for it");
            }
        }

        return problems;
    }

    /// <summary>
    ///     Checks the details of the warning for the made-up key: one warning, severity, source, line, and message.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <param name="run">The probe.</param>
    /// <param name="added">The warnings for the made-up key.</param>
    /// <returns>The problems.</returns>
    private static List<string> UnknownKeyDetailProblems(ThemeKeySet set, ProbeRun run, List<Diagnostic> added)
    {
        var problems = new List<string>();
        var place = run.Place;
        if (added.Count != 1)
        {
            problems.Add($"{place}: the made-up key is reported {added.Count} times, not once");
        }

        var warning = added[0];
        if (warning.Severity != DiagnosticSeverity.Warning || warning.Source != Source || warning.Line != BogusLine(run.Text))
        {
            problems.Add($"{place}: the warning has severity {warning.Severity}, source '{warning.Source}', line {warning.Line}; expected a warning at '{Source}' line {BogusLine(run.Text)}");
        }

        // The message is the one of the baseline for this form, when the baseline knows the form; else of the same shape
        var baseline = ThemeKeysBaseline.Places.FirstOrDefault(p => p.Path == set.Path && p.Kind == set.Kind && p.Form == place);
        var message = baseline is null
            ? null
            : $"Unknown key '{Bogus}' in {baseline.Place}; it is ignored.";
        if (message is null ? !UnknownKeyMessageShape().IsMatch(warning.Message) : warning.Message != message)
        {
            problems.Add($"{place}: the message of the warning is '{warning.Message}'{(message is null ? string.Empty : $", expected '{message}'")}");
        }

        return problems;
    }

    /// <summary>
    ///     Writes the text of a theme that has the given keys, and optionally a made-up key, at one concrete form of a
    ///     place.
    /// </summary>
    /// <param name="path">The place, in the grammar of the key table.</param>
    /// <param name="kind">The kind of layer that the place needs, or <see langword="null"/>.</param>
    /// <param name="open">Whether the place is open.</param>
    /// <param name="keys">The keys.</param>
    /// <param name="segments">The concrete segments of the place.</param>
    /// <param name="withBogus">Whether to add the made-up key.</param>
    /// <returns>The theme text.</returns>
    private static string ProbeText(string path, string? kind, bool open, List<string> keys, List<Segment> segments, bool withBogus)
    {
        // The keys sit at the end of the path; an open set holds style maps, which never name an unknown key
        var isLayer = path.EndsWith("layers[]", StringComparison.Ordinal);
        string Value(string key)
        {
            if (open)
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
                return kind!;
            }

            return isLayer && key == "enabled" ? "true" : "0";
        }

        var entries = keys.Select(key => $"{key}: {Value(key)}").ToList();
        if (withBogus)
        {
            entries.Add($"{Bogus}: {Value(Bogus)}");
        }

        // Wrap the keys in the maps of the path, from the inside out; a layer always needs a kind to be read
        for (var i = segments.Count - 1; i >= 0; i--)
        {
            var map = "{" + string.Join(", ", entries) + "}";
            var holder = new List<string> { $"{segments[i].Name}: {(segments[i].IsList ? "[" + map + "]" : map)}" };
            if (i == segments.Count - 1 && ParentEntries.TryGetValue(path, out var extra))
            {
                holder.Add(extra);
            }

            if (i > 0 && segments[i - 1].Name == "layers")
            {
                holder.Add($"kind: {kind ?? "text"}");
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
