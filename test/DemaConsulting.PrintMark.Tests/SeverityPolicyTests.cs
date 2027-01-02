namespace DemaConsulting.PrintMark.Tests;

/// <summary>
///     Unit tests for the per-code severity overrides of the Compiler unit: the pure <see cref="SeverityPolicy"/> that
///     turns the severities of the stages into the severities that a host asked for, and the checks and layering of the
///     override maps.
/// </summary>
public class SeverityPolicyTests
{
    /// <summary>
    ///     Makes a diagnostic of a code and severity with a source and a line, so that the fields that an override must not
    ///     change can be compared.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <param name="code">The code.</param>
    /// <param name="message">The message.</param>
    /// <returns>The diagnostic.</returns>
    private static Diagnostic Make(DiagnosticSeverity severity, string code, string message = "text") =>
        new(severity, code, message, "a.md", 3);

    /// <summary>
    ///     Makes an override map.
    /// </summary>
    /// <param name="entries">The codes and severities.</param>
    /// <returns>The map.</returns>
    private static Dictionary<string, DiagnosticSeverity> Map(params (string Code, DiagnosticSeverity Severity)[] entries) =>
        entries.ToDictionary(entry => entry.Code, entry => entry.Severity, StringComparer.Ordinal);

    /// <summary>
    ///     Proves that an override gives the diagnostics of its code the severity that was asked for, in every direction
    ///     (lowering an error, raising a warning, raising a note), and that the other fields stay as they were.
    /// </summary>
    /// <param name="natural">The severity that the stage reported.</param>
    /// <param name="asked">The severity of the override.</param>
    [Theory]
    [InlineData(DiagnosticSeverity.Error, DiagnosticSeverity.Warning)]
    [InlineData(DiagnosticSeverity.Error, DiagnosticSeverity.Info)]
    [InlineData(DiagnosticSeverity.Warning, DiagnosticSeverity.Error)]
    [InlineData(DiagnosticSeverity.Warning, DiagnosticSeverity.Info)]
    [InlineData(DiagnosticSeverity.Info, DiagnosticSeverity.Error)]
    [InlineData(DiagnosticSeverity.Info, DiagnosticSeverity.Warning)]
    public void SeverityPolicy_Apply_NamedCode_GetsTheAskedSeverityAndKeepsTheOtherFields(DiagnosticSeverity natural, DiagnosticSeverity asked)
    {
        // Arrange: one diagnostic of the named code
        var original = Make(natural, DiagnosticCodes.MissingGlyph, "no glyph");

        // Act: apply the override in the compile stages
        var result = SeverityPolicy.Apply([original], Map((DiagnosticCodes.MissingGlyph, asked)), loadStage: false);

        // Assert: only the severity differs
        var changed = Assert.Single(result);
        Assert.Equal(original with { Severity = asked }, changed);
        Assert.Equal(("PM0035", "no glyph", "a.md", 3), (changed.Code, changed.Message, changed.Source, changed.Line));
    }

    /// <summary>
    ///     Proves that a code without an override is returned exactly as the stage reported it, whatever the other
    ///     overrides are, and that the order and the number of the diagnostics never change.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Apply_OtherCodes_StayAsReportedInTheSameOrder()
    {
        // Arrange: three codes, of which only the middle one has an override
        var first = Make(DiagnosticSeverity.Error, DiagnosticCodes.UnsupportedLinkTarget);
        var second = Make(DiagnosticSeverity.Warning, DiagnosticCodes.TableTooNarrow);
        var third = Make(DiagnosticSeverity.Info, DiagnosticCodes.EmptyDocument);
        var fourth = Make(DiagnosticSeverity.Warning, DiagnosticCodes.TableTooNarrow, "again");

        // Act
        var result = SeverityPolicy.Apply([first, second, third, fourth], Map((DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Info)), loadStage: false);

        // Assert: the untouched codes are the same values, both diagnostics of the named code changed, and the order holds
        Assert.Equal(
            [first, second with { Severity = DiagnosticSeverity.Info }, third, fourth with { Severity = DiagnosticSeverity.Info }],
            result);
    }

    /// <summary>
    ///     Proves that with no overrides the result has the same diagnostics and is a new list, so that a caller cannot change
    ///     the list that was passed in through the result.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Apply_NoOverrides_ReturnsACopyWithTheSameDiagnostics()
    {
        // Arrange
        var diagnostics = new List<Diagnostic> { Make(DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey) };

        // Act
        var result = SeverityPolicy.Apply(diagnostics, SeverityPolicy.None, loadStage: false);
        result.Clear();

        // Assert: the input is untouched
        Assert.Single(diagnostics);
    }

    /// <summary>
    ///     Proves that applying the same overrides twice gives the same result as applying them once.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Apply_IsIdempotent()
    {
        // Arrange
        var overrides = Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error), (DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info));
        var diagnostics = new[]
        {
            Make(DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph),
            Make(DiagnosticSeverity.Error, DiagnosticCodes.UnknownKey),
            Make(DiagnosticSeverity.Info, DiagnosticCodes.EmptyDocument)
        };

        // Act
        var once = SeverityPolicy.Apply(diagnostics, overrides, loadStage: false);
        var twice = SeverityPolicy.Apply(once, overrides, loadStage: false);

        // Assert
        Assert.Equal(once, twice);
    }

    /// <summary>
    ///     Proves that an error of the load stage is never lowered, whatever the override says, because a project with an
    ///     error is not compiled and the error may stand for a model that is missing.
    /// </summary>
    /// <param name="asked">The severity of the override.</param>
    [Theory]
    [InlineData(DiagnosticSeverity.Warning)]
    [InlineData(DiagnosticSeverity.Info)]
    public void SeverityPolicy_Apply_LoadStage_ErrorIsNeverLowered(DiagnosticSeverity asked)
    {
        // Arrange: an error of the project file problem code, and a warning of the same code
        var error = Make(DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, "bad file");
        var warning = Make(DiagnosticSeverity.Warning, DiagnosticCodes.ProjectFileProblem, "odd file");

        // Act
        var result = SeverityPolicy.Apply([error, warning], Map((DiagnosticCodes.ProjectFileProblem, asked)), loadStage: true);

        // Assert: the error stays an error, the warning of the same code follows the override
        Assert.Equal([error, warning with { Severity = asked }], result);
    }

    /// <summary>
    ///     Proves that in the load stage an override can still raise a warning or a note to an error, which is what makes the
    ///     project have errors.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Apply_LoadStage_WarningAndNoteCanBeRaisedToError()
    {
        // Arrange
        var overrides = Map((DiagnosticCodes.UnknownKey, DiagnosticSeverity.Error), (DiagnosticCodes.PandocKeyIgnored, DiagnosticSeverity.Error));

        // Act
        var result = SeverityPolicy.Apply(
            [Make(DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey), Make(DiagnosticSeverity.Info, DiagnosticCodes.PandocKeyIgnored)],
            overrides,
            loadStage: true);

        // Assert
        Assert.All(result, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
    }

    /// <summary>
    ///     Proves that after the compile stages an error can be lowered, because such an error never stops the file from
    ///     being produced.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Apply_CompileStage_ErrorCanBeLowered()
    {
        // Act
        var result = SeverityPolicy.Apply([Make(DiagnosticSeverity.Error, DiagnosticCodes.MissingGlyph)], Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Warning)), loadStage: false);

        // Assert
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(result).Severity);
    }

    /// <summary>
    ///     Proves that the retired code PM0008 is accepted as an override, as every other code of the catalog is.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Validated_RetiredCode_IsAccepted()
    {
        // Act
#pragma warning disable CS0618 // The retired code stays defined on purpose
        var copy = SeverityPolicy.Validated(Map((DiagnosticCodes.UnencodableCharacter, DiagnosticSeverity.Info)), "options");
#pragma warning restore CS0618

        // Assert
        Assert.Equal(DiagnosticSeverity.Info, copy["PM0008"]);
    }

    /// <summary>
    ///     Proves that the check copies the map, so that changing the map afterwards has no effect, and keeps every entry.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Validated_ValidMap_IsACopyWithEveryEntry()
    {
        // Arrange
        var original = Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Info), (DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Error));

        // Act
        var copy = SeverityPolicy.Validated(original, "options");
        original[DiagnosticCodes.MissingGlyph] = DiagnosticSeverity.Error;
        original.Remove(DiagnosticCodes.TableTooNarrow);

        // Assert
        Assert.Equal(2, copy.Count);
        Assert.Equal(DiagnosticSeverity.Info, copy[DiagnosticCodes.MissingGlyph]);
        Assert.Equal(DiagnosticSeverity.Error, copy[DiagnosticCodes.TableTooNarrow]);
    }

    /// <summary>
    ///     Proves that a code that the catalog does not define (a typo, a code that was never issued, a lower-case code, a
    ///     text that is no code) and a severity that is not defined are refused with an argument exception that names the
    ///     parameter, and that a null map is refused.
    /// </summary>
    /// <param name="code">The code to refuse.</param>
    [Theory]
    [InlineData("PM9999")]
    [InlineData("PM0047")]
    [InlineData("pm0027")]
    [InlineData("PM27")]
    [InlineData("")]
    public void SeverityPolicy_Validated_UndefinedCode_IsRefused(string code)
    {
        // Act
        var exception = Assert.Throws<ArgumentException>(() => SeverityPolicy.Validated(Map((code, DiagnosticSeverity.Info)), "options"));

        // Assert
        Assert.Equal("options", exception.ParamName);
        Assert.Throws<ArgumentException>(() => SeverityPolicy.Validated(Map((DiagnosticCodes.MissingGlyph, (DiagnosticSeverity)42)), "options"));
        Assert.Throws<ArgumentNullException>(() => SeverityPolicy.Validated(null!, "options"));
    }

    /// <summary>
    ///     Proves that layering two maps lets the upper map win for a code that both name, keeps the codes that only one
    ///     names, and changes neither map.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Layered_UpperWinsForTheSameCodeAndNeitherMapChanges()
    {
        // Arrange
        var lower = Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error), (DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Info));
        var upper = Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Warning), (DiagnosticCodes.UnknownKey, DiagnosticSeverity.Error));

        // Act
        var merged = SeverityPolicy.Layered(lower, upper);

        // Assert
        Assert.Equal(
            Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Warning), (DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Info), (DiagnosticCodes.UnknownKey, DiagnosticSeverity.Error)).OrderBy(pair => pair.Key),
            merged.OrderBy(pair => pair.Key));
        Assert.Equal(DiagnosticSeverity.Error, lower[DiagnosticCodes.MissingGlyph]);
        Assert.Equal(2, upper.Count);
    }

    /// <summary>
    ///     Proves that layering with an empty map on either side gives the other map.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Layered_EmptySide_GivesTheOtherMap()
    {
        // Arrange
        var map = Map((DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Error));

        // Act / Assert
        Assert.Same(map, SeverityPolicy.Layered(map, SeverityPolicy.None));
        Assert.Same(map, SeverityPolicy.Layered(SeverityPolicy.None, map));
    }

    /// <summary>
    ///     Proves that the form of a code is <c>PM</c> and four digits in upper case, and nothing else.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it is well formed.</param>
    [Theory]
    [InlineData("PM0027", true)]
    [InlineData("PM9999", true)]
    [InlineData("pm0027", false)]
    [InlineData("PM027", false)]
    [InlineData("PM00270", false)]
    [InlineData("PM00X7", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SeverityPolicy_IsWellFormedCode_AcceptsOnlyPmAndFourDigits(string? text, bool expected)
    {
        // Act / Assert
        Assert.Equal(expected, SeverityPolicy.IsWellFormedCode(text));
    }

    /// <summary>
    ///     Proves that the level words are the three lower-case words and nothing else.
    /// </summary>
    /// <param name="text">The word.</param>
    /// <param name="expected">Whether it is a level.</param>
    [Theory]
    [InlineData("info", true)]
    [InlineData("warning", true)]
    [InlineData("error", true)]
    [InlineData("Error", false)]
    [InlineData("warn", false)]
    [InlineData("none", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SeverityPolicy_TryParseLevel_AcceptsOnlyTheThreeWords(string? text, bool expected)
    {
        // Act / Assert
        Assert.Equal(expected, SeverityPolicy.TryParseLevel(text, out _));
    }

    /// <summary>
    ///     Settles diagnostics of a compile stage, which reported their severity after strict mode, with the given overrides.
    /// </summary>
    /// <param name="diagnostics">The diagnostics.</param>
    /// <param name="content">The overrides of the project file.</param>
    /// <param name="host">The overrides of the host.</param>
    /// <returns>The settled list.</returns>
    private static List<Diagnostic> SettleCompile(IReadOnlyList<Diagnostic> diagnostics, Dictionary<string, DiagnosticSeverity> content, Dictionary<string, DiagnosticSeverity> host) =>
        SeverityPolicy.Settle(diagnostics, static d => d.Severity, false, content, host, loadStage: false, "printmark.yaml");

    /// <summary>
    ///     Proves that content may only raise: the severity that the stage reported is the floor, whatever it is, so lowering
    ///     an error and lowering a warning are both refused and reported once for each code, at the end, however many
    ///     diagnostics the code has, while raising is allowed; the note names the code, the level asked for, and the level
    ///     that stays.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Settle_Content_MayOnlyRaise()
    {
        // Arrange: two errors of one code, warnings of two other codes, and the lowering and the raising by content
        var diagnostics = new[]
        {
            Make(DiagnosticSeverity.Error, DiagnosticCodes.UnsupportedLinkTarget),
            Make(DiagnosticSeverity.Error, DiagnosticCodes.UnsupportedLinkTarget),
            Make(DiagnosticSeverity.Warning, DiagnosticCodes.TableTooNarrow),
            Make(DiagnosticSeverity.Warning, DiagnosticCodes.MissingGlyph)
        };
        var content = Map(
            (DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Info),
            (DiagnosticCodes.TableTooNarrow, DiagnosticSeverity.Error),
            (DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Info));

        // Act
        var result = SettleCompile(diagnostics, content, Map());

        // Assert: the errors stay, the warning is raised, the other warning stays; one note for each refused code, at the end
        Assert.Equal(
            [DiagnosticSeverity.Error, DiagnosticSeverity.Error, DiagnosticSeverity.Error, DiagnosticSeverity.Warning, DiagnosticSeverity.Info, DiagnosticSeverity.Info],
            result.Select(d => d.Severity));
        var notes = result.Where(d => d.Code == DiagnosticCodes.SeverityOverrideRefused).ToList();
        Assert.Equal(2, notes.Count);
        Assert.Same(notes[1], result[^1]);
        Assert.Equal(("printmark.yaml", (int?)null), (notes[0].Source, notes[0].Line));
        Assert.Contains("PM0006 to info, but it stays error", notes[0].Message, StringComparison.Ordinal);
        Assert.Contains("PM0035 to info, but it stays warning", notes[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the host wins over content for a code that both name, and that its level for the note code applies
    ///     to the note; the host may set any level, also below what the stage reported.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Settle_Host_WinsOverContentAndDecidesTheNote()
    {
        // Arrange: content lowers two codes; the host names one of them and the code of the note
        var diagnostics = new[]
        {
            Make(DiagnosticSeverity.Error, DiagnosticCodes.UnsupportedLinkTarget),
            Make(DiagnosticSeverity.Error, DiagnosticCodes.MissingGlyph)
        };
        var content = Map((DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Info), (DiagnosticCodes.MissingGlyph, DiagnosticSeverity.Info));
        var host = Map((DiagnosticCodes.UnsupportedLinkTarget, DiagnosticSeverity.Warning), (DiagnosticCodes.SeverityOverrideRefused, DiagnosticSeverity.Warning));

        // Act
        var result = SettleCompile(diagnostics, content, host);

        // Assert: the host's warning for the first, the level that stays for the second, and a note at the host's level for the second only
        Assert.Equal(DiagnosticSeverity.Warning, result[0].Severity);
        Assert.Equal(DiagnosticSeverity.Error, result[1].Severity);
        var note = Assert.Single(result, d => d.Code == DiagnosticCodes.SeverityOverrideRefused);
        Assert.Equal(DiagnosticSeverity.Warning, note.Severity);
        Assert.Contains("PM0035", note.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves the rules of the load stage: strict mode (of the project or of the host, it is one flag here) is applied to
    ///     the natural severities by the function that the caller gives; content can only raise, so it never lowers a
    ///     warning, a warning that strict mode made an error, or an error that the stage reported, and gets a note for each;
    ///     and the host may lower all of them except the error of the stage.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Settle_LoadStage_ContentOnlyRaisesWithAndWithoutStrict()
    {
        // Arrange: a warning and an error of the load, natural severities, and a strict mode that makes warnings errors
        var warning = Make(DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey);
        var error = Make(DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem);
        var content = Map((DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info), (DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Info));
        var host = Map((DiagnosticCodes.UnknownKey, DiagnosticSeverity.Info), (DiagnosticCodes.ProjectFileProblem, DiagnosticSeverity.Info));
        static DiagnosticSeverity Strict(Diagnostic d) => d.Severity == DiagnosticSeverity.Warning ? DiagnosticSeverity.Error : d.Severity;

        // Act: content with and without strict mode, and the host's own overrides with strict mode
        var notStrict = SeverityPolicy.Settle([warning, error], Strict, false, content, Map(), loadStage: true, null);
        var strict = SeverityPolicy.Settle([warning, error], Strict, true, content, Map(), loadStage: true, null);
        var hostChose = SeverityPolicy.Settle([warning, error], Strict, true, Map(), host, loadStage: true, null);

        // Assert
        Assert.Equal([DiagnosticSeverity.Warning, DiagnosticSeverity.Error, DiagnosticSeverity.Info, DiagnosticSeverity.Info], notStrict.Select(d => d.Severity));
        Assert.Equal([DiagnosticSeverity.Error, DiagnosticSeverity.Error, DiagnosticSeverity.Info, DiagnosticSeverity.Info], strict.Select(d => d.Severity));
        Assert.Equal([DiagnosticSeverity.Info, DiagnosticSeverity.Error], hostChose.Select(d => d.Severity));
        Assert.Contains("PM0013 to info, but it stays warning", notStrict[^2].Message, StringComparison.Ordinal);
        Assert.Contains("PM0013 to info, but it stays error", strict[^2].Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCodes.SeverityOverrideRefused, strict[^1].Code);
        Assert.Contains("never lowered", strict[^1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a raise by content applies in the load stage, with and without strict mode, and that a raise to the
    ///     level that the stage already gives is not a refusal.
    /// </summary>
    [Fact]
    public void SeverityPolicy_Settle_LoadStage_ContentRaiseIsApplied()
    {
        // Arrange: a note and a warning of the load; content raises the note to an error and names the warning's own level
        var note = Make(DiagnosticSeverity.Info, DiagnosticCodes.PandocKeyIgnored);
        var warning = Make(DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey);
        var content = Map((DiagnosticCodes.PandocKeyIgnored, DiagnosticSeverity.Error), (DiagnosticCodes.UnknownKey, DiagnosticSeverity.Warning));
        static DiagnosticSeverity Strict(Diagnostic d) => d.Severity == DiagnosticSeverity.Warning ? DiagnosticSeverity.Error : d.Severity;

        // Act
        var result = SeverityPolicy.Settle([note, warning], Strict, false, content, Map(), loadStage: true, null);

        // Assert: raised, equal, and no report
        Assert.Equal([DiagnosticSeverity.Error, DiagnosticSeverity.Warning], result.Select(d => d.Severity));
    }
}
