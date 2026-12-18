using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for the key table of the ThemeBinder unit against an independent baseline: the vocabulary that the
///     binder accepted before its keys moved into the table (<see cref="ThemeKeysBaseline"/>, generated from the binder of
///     commit <c>9650de7</c>, never from the table). The table may gain keys, but a key that the original binder accepted
///     must stay in the table and stay accepted by the binder, and the binder must keep naming each place the way it did.
///     This file is the behavior-preservation evidence; the probe of <c>ThemeKeysTests.cs</c> only proves that the table
///     and the binder agree.
/// </summary>
public partial class ThemeKeysTests
{
    /// <summary>
    ///     Proves that the table lists, at every place of the baseline, every key that the original binder accepted there
    ///     (a key may be added to the table, never removed), and that an open place is still open.
    /// </summary>
    [Fact]
    public void ThemeKeys_Baseline_EveryKeyThatTheOriginalBinderAcceptedIsStillInTheTable()
    {
        // Arrange: the baseline of the original binder and the table
        var baseline = ThemeKeysBaseline.Sets;

        // Act: compare them place by place
        var problems = BaselineTableProblems(ThemeKeys.All);

        // Assert: the baseline is real (59 places, hundreds of keys), and nothing it lists was dropped from the table
        Assert.True(baseline.Count >= 59);
        Assert.True(baseline.Sum(set => set.Keys.Count) > 450);
        Assert.Empty(problems);
    }

    /// <summary>
    ///     Proves that the comparison with the baseline is not blind (the negative controls): a table that lacks one key of
    ///     the baseline, one that lacks a whole place, one that lacks the kind of a layer place, and one that closes the
    ///     open set of style names are all reported, while a table with an added key is not.
    /// </summary>
    [Fact]
    public void ThemeKeys_Baseline_DetectsARemovedKeyPlaceOrOpenSet()
    {
        // Arrange: doctored copies of the table
        var withoutKey = Replace(ThemeKeys.All, ThemeKeys.Typography, ThemeKeys.Typography with { Keys = [.. ThemeKeys.Typography.Keys.Where(key => key != "kerning")] });
        var withoutPlace = ThemeKeys.All.Where(set => set != ThemeKeys.Typography).ToList();
        var withoutKind = ThemeKeys.All.Where(set => set != ThemeKeys.LayerRule).ToList();
        var closed = Replace(ThemeKeys.All, ThemeKeys.StyleNames, ThemeKeys.StyleNames with { Open = false });
        var withAddedKey = Replace(ThemeKeys.All, ThemeKeys.Typography, ThemeKeys.Typography with { Keys = [.. ThemeKeys.Typography.Keys, "zz-added"] });

        // Act
        var keyProblems = BaselineTableProblems(withoutKey);
        var placeProblems = BaselineTableProblems(withoutPlace);
        var kindProblems = BaselineTableProblems(withoutKind);
        var openProblems = BaselineTableProblems(closed);

        // Assert: each removal is named, and the addition is allowed
        var keyProblem = Assert.Single(keyProblems);
        Assert.Contains("'kerning'", keyProblem, StringComparison.Ordinal);
        Assert.Contains("typography", keyProblem, StringComparison.Ordinal);
        Assert.Contains(placeProblems, p => p.Contains("typography", StringComparison.Ordinal) && p.Contains("no set", StringComparison.Ordinal));
        Assert.Contains(kindProblems, p => p.Contains("(rule)", StringComparison.Ordinal) && p.Contains("no set", StringComparison.Ordinal));
        Assert.Contains(openProblems, p => p.Contains("open", StringComparison.Ordinal));
        Assert.Empty(BaselineTableProblems(withAddedKey));
    }

    /// <summary>
    ///     Proves that the binder still accepts every key that the original binder accepted, at every concrete form of every
    ///     place of the baseline, and names the place in its unknown-key warning as it did: the theme is written from the
    ///     keys of the baseline, not from the table, so a key that the table lost is found here, and a place that the
    ///     binder no longer reads is found too.
    /// </summary>
    [Fact]
    public void ThemeKeys_Baseline_TheBinderAcceptsEveryKeyOfTheBaselineAtEveryFormOfItsPlace()
    {
        // Arrange: the baseline
        var baseline = ThemeKeysBaseline.Sets;

        // Act: bind each place at each concrete form with the baseline keys and a made-up key
        var problems = baseline.SelectMany(set => BaselineBinderProblems(set, ThemeKeysBaseline.Places)).ToList();
        var probedForms = baseline
            .Where(set => !set.Open)
            .SelectMany(set => Places(set.Path).Select(segments => (set.Path, set.Kind, Form: PlaceName(segments))))
            .Order()
            .ToList();
        var recordedForms = ThemeKeysBaseline.Places.Select(p => (p.Path, p.Kind, p.Form)).Order().ToList();

        // Assert: the binder agrees with the baseline everywhere, and the forms that were probed are the forms recorded
        Assert.Empty(problems);
        Assert.Equal(recordedForms, probedForms);
        Assert.True(recordedForms.Count >= 190);
    }

    /// <summary>
    ///     Proves that the check of the binder against the baseline is not blind (the negative controls): a baseline with a
    ///     key that the binder does not accept, a baseline that says a closed place is open, and a baseline that names a place
    ///     differently from the binder are all reported.
    /// </summary>
    [Fact]
    public void ThemeKeys_Baseline_DetectsAKeyThatTheBinderRejectsAndAPlaceThatItNamesDifferently()
    {
        // Arrange: the typography entry of the baseline, three times doctored
        var original = ThemeKeysBaseline.Sets.Single(set => set.Path == "typography");
        var extraKey = original with { KeyText = original.KeyText + " zz-invented" };
        var wronglyOpen = original with { Open = true };
        var renamed = ThemeKeysBaseline.Places
            .Select(p => p.Path == "typography" ? p with { Place = "'typo'" } : p)
            .ToList();

        // Act
        var keyProblems = BaselineBinderProblems(extraKey, ThemeKeysBaseline.Places);
        var openProblems = BaselineBinderProblems(wronglyOpen, ThemeKeysBaseline.Places);
        var nameProblems = BaselineBinderProblems(original, renamed);

        // Assert: the rejected key, the open place, and the different name are each named; the real entry has no problem
        Assert.Contains(keyProblems, p => p.Contains("'zz-invented'", StringComparison.Ordinal) && p.Contains("accepted", StringComparison.Ordinal));
        Assert.Contains(openProblems, p => p.Contains("open", StringComparison.Ordinal));
        Assert.Contains(nameProblems, p => p.Contains("'typo'", StringComparison.Ordinal));
        Assert.Empty(BaselineBinderProblems(original, ThemeKeysBaseline.Places));
    }

    /// <summary>
    ///     Replaces one set of a table.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="old">The set to replace.</param>
    /// <param name="replacement">The set that takes its place.</param>
    /// <returns>The doctored table.</returns>
    private static List<ThemeKeySet> Replace(IEnumerable<ThemeKeySet> table, ThemeKeySet old, ThemeKeySet replacement) =>
        [.. table.Select(set => set == old ? replacement : set)];

    /// <summary>
    ///     Compares a table with the baseline: every place of the baseline must have a set, with every key that the original
    ///     binder accepted, and an open place must still be open.
    /// </summary>
    /// <param name="table">The table to compare.</param>
    /// <returns>The problems; empty when nothing of the baseline was lost.</returns>
    private static List<string> BaselineTableProblems(IEnumerable<ThemeKeySet> table)
    {
        var sets = table.ToList();
        var problems = new List<string>();
        foreach (var baseline in ThemeKeysBaseline.Sets)
        {
            var label = baseline.Path.Length == 0 ? "<root>" : baseline.Path;
            var kind = baseline.Kind is null ? string.Empty : $"({baseline.Kind})";
            var found = sets.Where(set => set.Path == baseline.Path && set.Kind == baseline.Kind).ToList();
            if (found.Count != 1)
            {
                problems.Add($"{label}{kind}: the table has no set for this place and kind, or more than one");
                continue;
            }

            problems.AddRange(baseline.Keys
                .Except(found[0].Keys)
                .Select(key => $"{label}{kind}: the original binder accepted '{key}' but the table does not list it"));
            if (baseline.Open != found[0].Open)
            {
                problems.Add($"{label}{kind}: the original binder had the place {(baseline.Open ? "open" : "closed")} but the table does not");
            }
        }

        return problems;
    }

    /// <summary>
    ///     Binds a place of the baseline at every concrete form with the keys of the baseline and a made-up key, and
    ///     compares the result with what the original binder did.
    /// </summary>
    /// <param name="baseline">The baseline entry.</param>
    /// <param name="places">How the original binder named each form of each place.</param>
    /// <returns>The problems; empty when the binder keeps accepting the keys and naming the place as before.</returns>
    private static List<string> BaselineBinderProblems(ThemeKeysBaseline.Vocabulary baseline, IReadOnlyList<ThemeKeysBaseline.PlaceText> places)
    {
        var problems = new List<string>();
        var keys = baseline.Keys;
        foreach (var segments in Places(baseline.Path))
        {
            var run = Run(baseline.Path, baseline.Kind, baseline.Open, keys, segments);
            var added = run.With.Where(d => IsUnknown(d, Bogus)).ToList();
            var unknown = run.With
                .Where(d => d.Code == DiagnosticCodes.UnknownKey && !IsUnknown(d, Bogus))
                .Select(d => UnknownKeyMessage().Match(d.Message).Groups["key"].Value)
                .ToList();
            problems.AddRange(unknown.Select(key => $"{run.Place}: the original binder accepted '{key}' here but the binder reports it as unknown"));

            // An open place reports nothing; a closed place reports the made-up key once, named as the original binder named it
            if (baseline.Open)
            {
                problems.AddRange(added.Select(_ => $"{run.Place}: the original binder kept this place open but the binder reports '{Bogus}'"));
                continue;
            }

            var recorded = places.FirstOrDefault(p => p.Path == baseline.Path && p.Kind == baseline.Kind && p.Form == run.Place);
            if (recorded is null)
            {
                problems.Add($"{run.Place}: the baseline has no record of how the original binder named this form");
                continue;
            }

            var expected = new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.UnknownKey,
                $"Unknown key '{Bogus}' in {recorded.Place}; it is ignored.",
                Source,
                BogusLine(run.Text));
            if (added.Count != 1 || added[0] != expected)
            {
                problems.Add($"{run.Place}: the made-up key is reported as [{string.Join("; ", added.Select(d => $"{d.Severity} {d.Code} {d.Source}:{d.Line} '{d.Message}'"))}], expected one warning '{expected.Message}'");
            }
        }

        return problems;
    }
}
