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
}
