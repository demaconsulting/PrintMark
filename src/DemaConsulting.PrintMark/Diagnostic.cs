namespace DemaConsulting.PrintMark;

/// <summary>
///     One problem or note that PrintMark reports while compiling Markdown, located at the source text that caused it.
/// </summary>
/// <remarks>
///     <para>
///         Diagnostics exist so that PrintMark never fails silently and never fails hard on unsupported Markdown:
///         the compiler degrades the construct to a sensible fallback and reports it here, leaving the decision
///         whether that matters to the caller (the command-line tool prints them as <c>file:line</c> messages).
///     </para>
///     <para>
///         The <see cref="Code"/> is a stable identifier (<c>PM</c> followed by four digits) that callers can match
///         on; the <see cref="Message"/> is human-readable text that may change between releases. Instances are
///         immutable and safe to share between threads. The <see cref="Severity"/> is the final one: after strict mode and after
///         the per-code severity overrides of the host (<see cref="CompileOptions.SeverityOverrides"/>). The codes are the constants of <see cref="DiagnosticCodes"/>,
///         which are never renumbered or reused, and <see cref="DiagnosticCatalog"/> lists each with its usual severity
///         and a one-line meaning. What raises each code and how to fix it is the help card <c>errors/codes</c>
///         (<c>PrintMarkHelp.Catalog.Find("errors/codes")</c>, or <c>printmark help errors/codes</c>).
///     </para>
/// </remarks>
/// <example>
///     Group the diagnostics of a result by code.
///     <code language="csharp">
/// using System;
/// using System.Linq;
/// using DemaConsulting.PrintMark;
///
/// var sources = new[] { new MarkdownSource("a.md", "# A\n\nSee [x](missing.md).\n") };
/// new PrintMarkCompiler().Compile(sources, out var result);
/// foreach (var group in result.Diagnostics.GroupBy(d => d.Code))
/// {
///     Console.WriteLine($"{group.Key}: {group.Count()} (first at {group.First().Source}:{group.First().Line})");
/// }
/// </code>
/// </example>
/// <param name="Severity">How serious the diagnostic is.</param>
/// <param name="Code">Stable identifier of the kind of diagnostic, for example <c>PM0001</c>. Never empty.</param>
/// <param name="Message">Human-readable description of the problem and of the fallback that was applied.</param>
/// <param name="Source">
///     Name of the <see cref="MarkdownSource"/> the diagnostic refers to, or <see langword="null"/> when it applies to
///     the document as a whole.
/// </param>
/// <param name="Line">
///     One-based line number in <paramref name="Source"/> where the construct starts, or <see langword="null"/> when
///     there is no specific line. A line that is given must be at least 1.
/// </param>
/// <exception cref="ArgumentException">
///     Thrown when <paramref name="Code"/> is not <c>PM</c> followed by four digits, or <paramref name="Source"/> is
///     empty or white space.
/// </exception>
/// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="Line"/> is given and less than 1.</exception>
public sealed record Diagnostic(
    DiagnosticSeverity Severity,
    string Code,
    string Message,
    string? Source,
    int? Line)
{
    /// <summary>
    ///     The length of a code: <c>PM</c> and four digits.
    /// </summary>
    private const int CodeLength = 6;

    /// <summary>
    ///     The validated code.
    /// </summary>
    private readonly string _code = ValidateCode(Code);

    /// <summary>
    ///     The validated source name.
    /// </summary>
    private readonly string? _source = ValidateSource(Source);

    /// <summary>
    ///     The validated line.
    /// </summary>
    private readonly int? _line = ValidateLine(Line);

    /// <summary>
    ///     Gets the stable identifier of the kind of diagnostic: <c>PM</c> followed by four digits, for example <c>PM0001</c>.
    /// </summary>
    public string Code
    {
        get => _code;
        init => _code = ValidateCode(value);
    }

    /// <summary>
    ///     Gets the name of the <see cref="MarkdownSource"/> the diagnostic refers to, or <see langword="null"/> when it
    ///     applies to the document as a whole; never empty.
    /// </summary>
    public string? Source
    {
        get => _source;
        init => _source = ValidateSource(value);
    }

    /// <summary>
    ///     Gets the one-based line number in <see cref="Source"/> where the construct starts, or <see langword="null"/>
    ///     when there is no specific line.
    /// </summary>
    public int? Line
    {
        get => _line;
        init => _line = ValidateLine(value);
    }

    /// <summary>
    ///     Checks that a code has the form <c>PM</c> followed by four digits.
    /// </summary>
    /// <param name="code">The code to check.</param>
    /// <returns>The code, unchanged.</returns>
    /// <exception cref="ArgumentException">Thrown when the code is null, empty, or not of the form <c>PM0000</c>.</exception>
    private static string ValidateCode(string code)
    {
        if (code is null
            || code.Length != CodeLength
            || !code.StartsWith("PM", StringComparison.Ordinal)
            || code.AsSpan(2).ContainsAnyExceptInRange('0', '9'))
        {
            throw new ArgumentException("A diagnostic code is 'PM' followed by four digits, such as 'PM0001'.", nameof(code));
        }

        return code;
    }

    /// <summary>
    ///     Checks that a source name, when there is one, is not empty.
    /// </summary>
    /// <param name="source">The source name, or <see langword="null"/>.</param>
    /// <returns>The source name, unchanged.</returns>
    /// <exception cref="ArgumentException">Thrown when the name is empty or white space.</exception>
    private static string? ValidateSource(string? source)
    {
        if (source is not null && string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException("The source of a diagnostic is a name or null, never empty.", nameof(source));
        }

        return source;
    }

    /// <summary>
    ///     Checks that a line number, when there is one, is one-based.
    /// </summary>
    /// <param name="line">The line, or <see langword="null"/>.</param>
    /// <returns>The line, unchanged.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the line is less than 1.</exception>
    private static int? ValidateLine(int? line)
    {
        if (line is < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(line), line, "A line number is one-based.");
        }

        return line;
    }
}
