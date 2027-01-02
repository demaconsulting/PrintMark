namespace DemaConsulting.PrintMark;

/// <summary>
///     The per-code severity overrides of a build: the one pure function that turns the severities that the stages
///     reported into the severities that the host asked for, and the helpers that check and layer the override maps.
/// </summary>
/// <remarks>
///     <para>
///         <b>Why a final pass.</b> Strict mode is applied in four places (the load of a project, the layout, the PDF/A
///         check, and the parsing of links), each of which decides the severity of its own diagnostics. An override has to
///         beat all of them for the code it names, in both directions, so it is applied once, after every stage, to the
///         finished list; no producer needs to know about overrides, and strict mode itself is unchanged.
///     </para>
///     <para>
///         <b>Rules.</b> An override maps a code to <see cref="DiagnosticSeverity.Info"/>,
///         <see cref="DiagnosticSeverity.Warning"/>, or <see cref="DiagnosticSeverity.Error"/> and is applied to every
///         diagnostic of that code (each place), whatever strict mode made of it. A code with no override is left exactly
///         as the stage reported it. An override changes the severity only: the fallback that was applied (the <c>?</c> for
///         a missing glyph, the broken word) and every other field of the diagnostic stay as they were. One exception
///         protects the flow of loading: a diagnostic that is an <see cref="DiagnosticSeverity.Error"/> while a project is
///         loaded is never lowered (see <c>loadStage</c> of <see cref="Apply"/>).
///     </para>
///     <para>
///         <b>Host and content.</b> The overrides of the host (the command line, <see cref="CompileOptions.SeverityOverrides"/>,
///         <see cref="ProjectOverrides.SeverityOverrides"/>) may set any code to any level, because the host chose them. The
///         <c>severity</c> key of a project file is content: it may only raise a code, never lower it below the level that
///         the stage gives it (strict mode, of the project or of the host, included; see <see cref="Settle"/>).
///     </para>
///     <para>
///         The functions are pure and thread-safe: they read their arguments, keep no state, and never change the list or
///         the dictionaries that are passed in.
///     </para>
/// </remarks>
internal static class SeverityPolicy
{
    /// <summary>
    ///     The length of a well-formed code: <c>PM</c> and four digits.
    /// </summary>
    private const int CodeLength = 6;

    /// <summary>
    ///     Gets the map that overrides nothing, shared by every object that has no override.
    /// </summary>
    public static IReadOnlyDictionary<string, DiagnosticSeverity> None { get; } =
        new Dictionary<string, DiagnosticSeverity>(StringComparer.Ordinal);

    /// <summary>
    ///     Tells whether a text has the form of a diagnostic code: <c>PM</c> followed by four digits.
    /// </summary>
    /// <remarks>
    ///     A well-formed code need not be defined: a project file written for a later version may name a code that this
    ///     version does not know, which is a warning and not an error (see <see cref="DiagnosticCatalog.Contains"/>).
    /// </remarks>
    /// <param name="text">The text to test.</param>
    /// <returns><see langword="true"/> for the form <c>PM0000</c>; the case matters.</returns>
    public static bool IsWellFormedCode(string? text) =>
        text is not null
        && text.Length == CodeLength
        && text.StartsWith("PM", StringComparison.Ordinal)
        && !text.AsSpan(2).ContainsAnyExceptInRange('0', '9');

    /// <summary>
    ///     Tells whether a word names a severity in the words of a project file and of the command line.
    /// </summary>
    /// <param name="text">The word; the comparison is ordinal, so the caller folds the case when it wants to.</param>
    /// <param name="severity">Receives the severity.</param>
    /// <returns><see langword="true"/> for <c>info</c>, <c>warning</c>, or <c>error</c>.</returns>
    public static bool TryParseLevel(string? text, out DiagnosticSeverity severity)
    {
        switch (text)
        {
            case "info":
                severity = DiagnosticSeverity.Info;
                return true;
            case "warning":
                severity = DiagnosticSeverity.Warning;
                return true;
            case "error":
                severity = DiagnosticSeverity.Error;
                return true;
            default:
                severity = default;
                return false;
        }
    }

    /// <summary>
    ///     Checks a map of overrides given by a host and copies it, so that the caller cannot change it afterwards.
    /// </summary>
    /// <remarks>
    ///     A typo must not silently do nothing, so a code that is not in <see cref="DiagnosticCatalog"/> is refused (a
    ///     retired code such as PM0008 is accepted, because the catalog still lists it). A
    ///     project file is more lenient than a host, because a file is written for other versions of the library.
    /// </remarks>
    /// <param name="overrides">The map to check; must not be null.</param>
    /// <param name="paramName">The name of the parameter that holds the map, for the exception.</param>
    /// <returns>A read-only copy with ordinal keys.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="overrides"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when a code is not defined in <see cref="DiagnosticCatalog"/> (the code must be written as it is in
    ///     <see cref="DiagnosticCodes"/>, upper case), or a severity is not a defined value.
    /// </exception>
    public static IReadOnlyDictionary<string, DiagnosticSeverity> Validated(IReadOnlyDictionary<string, DiagnosticSeverity> overrides, string paramName)
    {
        if (overrides is null)
        {
            throw new ArgumentNullException(paramName);
        }

        var copy = new Dictionary<string, DiagnosticSeverity>(StringComparer.Ordinal);
        foreach (var (code, severity) in overrides)
        {
            if (!DiagnosticCatalog.Contains(code))
            {
                throw new ArgumentException($"'{code}' is not a diagnostic code that PrintMark defines; the codes are listed in DiagnosticCatalog.", paramName);
            }

            if (!Enum.IsDefined(severity))
            {
                throw new ArgumentException($"The severity override of '{code}' is not a defined DiagnosticSeverity.", paramName);
            }

            copy[code] = severity;
        }

        return copy;
    }

    /// <summary>
    ///     Layers two maps of overrides: the entries of the upper map win over those of the lower map for the same code.
    /// </summary>
    /// <param name="lower">The overrides of the lower level.</param>
    /// <param name="upper">The overrides of the upper level.</param>
    /// <returns>
    ///     A map with the entries of both; <paramref name="lower"/> itself or <paramref name="upper"/> itself (they are
    ///     never changed) when the other is empty.
    /// </returns>
    public static IReadOnlyDictionary<string, DiagnosticSeverity> Layered(IReadOnlyDictionary<string, DiagnosticSeverity> lower, IReadOnlyDictionary<string, DiagnosticSeverity> upper)
    {
        if (upper.Count == 0)
        {
            return lower;
        }

        if (lower.Count == 0)
        {
            return upper;
        }

        var merged = new Dictionary<string, DiagnosticSeverity>(lower, StringComparer.Ordinal);
        foreach (var (code, severity) in upper)
        {
            merged[code] = severity;
        }

        return merged;
    }

    /// <summary>
    ///     Applies the overrides to a finished list of diagnostics.
    /// </summary>
    /// <remarks>
    ///     A diagnostic whose code has an override gets that severity, whatever it was (strict mode has already had its
    ///     say, so the override beats it in both directions); every other diagnostic is returned as it is. The order and
    ///     the number of the diagnostics never change, and only <see cref="Diagnostic.Severity"/> of the changed ones
    ///     differs. With no overrides the result is a copy of the list.
    /// </remarks>
    /// <param name="diagnostics">The diagnostics of the stages; must not be null.</param>
    /// <param name="overrides">The overrides by code; must not be null.</param>
    /// <param name="loadStage">
    ///     <see langword="true"/> for the diagnostics of loading a project: there an <see cref="DiagnosticSeverity.Error"/>
    ///     keeps its severity whatever the override says, because a project with an error is not compiled and the error
    ///     may stand for a model that is missing or partial, so lowering it would let the build carry on from nothing. An
    ///     override can still raise a load warning or note to an error, which makes <see cref="PrintMarkProject.HasErrors"/>
    ///     true. <see langword="false"/> for the later stages, where an error never stops the file from being produced and
    ///     so can be lowered by a host that accepts the consequence.
    /// </param>
    /// <returns>The diagnostics with the overrides applied, in the same order.</returns>
    public static List<Diagnostic> Apply(IReadOnlyList<Diagnostic> diagnostics, IReadOnlyDictionary<string, DiagnosticSeverity> overrides, bool loadStage)
    {
        var result = new List<Diagnostic>(diagnostics.Count);
        foreach (var diagnostic in diagnostics)
        {
            // Only a code that has an override changes; an error of the load stage is kept, because the load flow depends on it
            var changes = overrides.TryGetValue(diagnostic.Code, out var severity)
                && severity != diagnostic.Severity
                && !(loadStage && diagnostic.Severity == DiagnosticSeverity.Error);
            result.Add(changes ? diagnostic with { Severity = severity } : diagnostic);
        }

        return result;
    }

    /// <summary>
    ///     Settles the severities of the diagnostics of a stage with the two kinds of overrides: those of the host and those
    ///     of the content (the <c>severity</c> key of a project file), which may only raise a severity.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>Who may do what.</b> The host chose its overrides, so a code that the host names gets that level, whatever
    ///         the content says and whatever strict mode made of it (an error of loading excepted, see
    ///         <paramref name="loadStage"/>). The content is not the host's choice: a code that only the content names may be
    ///         raised, but never lowered below the level the stage gives it. That level, the floor, is the severity the
    ///         diagnostic has after strict mode (the strict mode of the project file and of the host alike), so an error of
    ///         loading, which is never lowered, is a floor too. The file therefore cannot tolerate a diagnostic, with or
    ///         without the strict mode of the host.
    ///     </para>
    ///     <para>
    ///         <b>The report.</b> Each code whose lowering was refused is reported once, at the end of the list, as
    ///         <see cref="DiagnosticCodes.SeverityOverrideRefused"/> (information), which names the code, the level that was
    ///         asked for, and the level that stays; a host override of that code applies to the report too. The order and the
    ///         number of the other diagnostics never change.
    ///     </para>
    /// </remarks>
    /// <param name="diagnostics">The diagnostics of the stage.</param>
    /// <param name="strictLevel">
    ///     Gives the severity that strict mode makes of a diagnostic (for a stage that reports before strict mode has acted: the
    ///     loader turns a warning into an error). It is asked with the diagnostic as the stage reported it.
    /// </param>
    /// <param name="strict">
    ///     Whether strict mode still has to be applied to <paramref name="diagnostics"/>: <see langword="true"/> for the
    ///     diagnostics of loading, which are reported with their natural severity; <see langword="false"/> for the
    ///     stages of a compilation, which applied strict mode themselves, so that <paramref name="strictLevel"/> only
    ///     returns the severity as reported.
    /// </param>
    /// <param name="content">The overrides of the content (the project file); they rank below the host and only raise.</param>
    /// <param name="host">The overrides of the host, layered in their order; they beat the content.</param>
    /// <param name="loadStage">
    ///     <see langword="true"/> for the diagnostics of loading, where an <see cref="DiagnosticSeverity.Error"/> that the
    ///     stage reported is never lowered (see <see cref="Apply"/>), by the host or by the content.
    /// </param>
    /// <param name="source">The file that names the overrides of the content, for the report; or <see langword="null"/>.</param>
    /// <returns>The diagnostics with the final severities, and the reports of refused lowering at the end.</returns>
    public static List<Diagnostic> Settle(
        IReadOnlyList<Diagnostic> diagnostics,
        Func<Diagnostic, DiagnosticSeverity> strictLevel,
        bool strict,
        IReadOnlyDictionary<string, DiagnosticSeverity> content,
        IReadOnlyDictionary<string, DiagnosticSeverity> host,
        bool loadStage,
        string? source)
    {
        var result = new List<Diagnostic>(diagnostics.Count);
        List<(string Code, DiagnosticSeverity Asked, DiagnosticSeverity Floor, bool LoadError)>? refused = null;
        foreach (var diagnostic in diagnostics)
        {
            var natural = diagnostic.Severity;
            var current = strict ? strictLevel(diagnostic) : natural;

            // An error of loading keeps its severity: the load flow depends on it, whoever asks
            var loadError = loadStage && natural == DiagnosticSeverity.Error;
            if (host.TryGetValue(diagnostic.Code, out var chosen))
            {
                current = loadError ? DiagnosticSeverity.Error : chosen;
            }
            else if (content.TryGetValue(diagnostic.Code, out var asked))
            {
                // The floor is the level the stage gives (strict mode included; an error of loading is already an error):
                // content may raise above it and never lower below it
                if (asked < current)
                {
                    // One report for each code, for the most serious level that stays (a code can have several levels in a list)
                    var known = (refused ??= []).FindIndex(entry => entry.Code == diagnostic.Code);
                    if (known < 0)
                    {
                        refused.Add((diagnostic.Code, asked, current, loadError));
                    }
                    else if (current > refused[known].Floor)
                    {
                        refused[known] = (diagnostic.Code, asked, current, loadError);
                    }
                }
                else
                {
                    current = asked;
                }
            }

            result.Add(current == natural ? diagnostic : diagnostic with { Severity = current });
        }

        if (refused is not null)
        {
            // The report is a diagnostic like any other, so the host may decide it too
            var reportLevel = host.TryGetValue(DiagnosticCodes.SeverityOverrideRefused, out var decided) ? decided : DiagnosticSeverity.Info;
            foreach (var (code, asked, floor, loadError) in refused)
            {
                var reason = loadError
                    ? "an error that a project reports while it is loaded is never lowered"
                    : "the severity key of a project file can only raise a severity, never lower it below the level the compiler gives it";
                var report = new Diagnostic(
                    reportLevel,
                    DiagnosticCodes.SeverityOverrideRefused,
                    $"The project file sets {code} to {Word(asked)}, but it stays {Word(floor)}: {reason}; only the host can lower it with its own severity override.",
                    source,
                    null);
                result.Add(report);
            }
        }

        return result;
    }

    /// <summary>
    ///     Gives the word of a severity in a project file and on the command line.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <returns><c>info</c>, <c>warning</c>, or <c>error</c>.</returns>
    private static string Word(DiagnosticSeverity severity) =>
        severity switch
        {
            DiagnosticSeverity.Info => "info",
            DiagnosticSeverity.Warning => "warning",
            _ => "error"
        };
}
