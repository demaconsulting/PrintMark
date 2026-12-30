using System.Globalization;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     Typed access to a <see cref="YamlNode"/> tree for the binders of project and Pandoc files: it checks the shape
///     of a value, reports a wrong shape as a diagnostic with the place, and warns about unknown keys with a
///     suggestion.
/// </summary>
/// <remarks>
///     One binder collects the diagnostics of one file. Instances are not thread-safe.
/// </remarks>
/// <param name="diagnostics">The list that receives the diagnostics.</param>
internal sealed class YamlBinder(List<Diagnostic> diagnostics)
{
    /// <summary>
    ///     The prefix of keys that are free-form and never reported as unknown.
    /// </summary>
    private const string FreeFormPrefix = "x-";

    /// <summary>
    ///     Gets a value indicating whether a problem is reported once for each node of the tree: the same message at the
    ///     same node (not merely the same file and line) is not reported again. A binder that binds shared nodes more than
    ///     once (the theme binder, whose page templates bind the nodes they inherit) turns this on; two problems at two
    ///     nodes on one line are always both reported.
    /// </summary>
    public bool OncePerNode { get; init; }

    /// <summary>
    ///     The problems that were reported, by node (compared by reference) and then by code and message.
    /// </summary>
    private readonly Dictionary<YamlNode, HashSet<(string Code, string Message)>> _reported = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Adds a problem to the diagnostics, unless it repeats one at the same node and the binder reports once per node.
    /// </summary>
    /// <param name="node">The node the problem belongs to.</param>
    /// <param name="diagnostic">The problem.</param>
    private void Add(YamlNode node, Diagnostic diagnostic)
    {
        if (OncePerNode)
        {
            if (!_reported.TryGetValue(node, out var known))
            {
                known = [];
                _reported[node] = known;
            }

            if (!known.Add((diagnostic.Code, diagnostic.Message)))
            {
                return;
            }
        }

        diagnostics.Add(diagnostic);
    }

    /// <summary>
    ///     Reports an error at a node.
    /// </summary>
    /// <param name="node">The node with the problem.</param>
    /// <param name="message">The message.</param>
    public void Error(YamlNode node, string message) =>
        Add(node, new Diagnostic(DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, message, node.Source, node.Line));

    /// <summary>
    ///     Reports a warning or note with a code at a node.
    /// </summary>
    /// <param name="severity">The severity.</param>
    /// <param name="code">The diagnostic code.</param>
    /// <param name="node">The node the problem belongs to.</param>
    /// <param name="message">The message.</param>
    public void Report(DiagnosticSeverity severity, string code, YamlNode node, string message) =>
        Add(node, new Diagnostic(severity, code, message, node.Source, node.Line));

    /// <summary>
    ///     Reports a warning about a key or value that a later release of PrintMark will honor.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">What is ignored, such as <c>key 'page-runs'</c>.</param>
    public void Later(YamlNode node, string what) =>
        Report(DiagnosticSeverity.Warning, DiagnosticCodes.LaterFeature, node, $"{what} is not supported yet and is ignored.");

    /// <summary>
    ///     Requires a map.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in the message.</param>
    /// <returns>The map, or null after an error was reported.</returns>
    public YamlMap? AsMap(YamlNode node, string what)
    {
        if (node is YamlMap map)
        {
            return map;
        }

        Error(node, $"{what} must be a map, not {node.KindName}.");
        return null;
    }

    /// <summary>
    ///     Requires a list.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in the message.</param>
    /// <returns>The list, or null after an error was reported.</returns>
    public YamlSequence? AsSequence(YamlNode node, string what)
    {
        if (node is YamlSequence sequence)
        {
            return sequence;
        }

        Error(node, $"{what} must be a list, not {node.KindName}.");
        return null;
    }

    /// <summary>
    ///     Requires text.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in the message.</param>
    /// <returns>The text, or null after an error was reported.</returns>
    public string? AsText(YamlNode node, string what)
    {
        if (node is YamlScalar scalar)
        {
            return scalar.Value;
        }

        Error(node, $"{what} must be text, not {node.KindName}.");
        return null;
    }

    /// <summary>
    ///     Requires a boolean: a plain word of the YAML 1.2 Core schema (<c>true</c>, <c>True</c>, <c>TRUE</c>,
    ///     <c>false</c>, <c>False</c>, or <c>FALSE</c>); <c>yes</c>, <c>on</c>, and the other booleans of YAML 1.1 are text.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in the message.</param>
    /// <returns>The value, or null after an error was reported.</returns>
    public bool? AsBool(YamlNode node, string what)
    {
        if (node is YamlScalar scalar && scalar.TryGetBool(out var value))
        {
            return value;
        }

        Error(node, $"{what} must be true or false.");
        return null;
    }

    /// <summary>
    ///     Requires a whole number from a range, written as a decimal integer of the YAML 1.2 Core schema (an optional sign
    ///     and digits). Only a plain (unquoted) scalar has numeric meaning, so a quoted number is text and is refused.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in the message.</param>
    /// <param name="min">The smallest allowed value.</param>
    /// <param name="max">The largest allowed value.</param>
    /// <returns>The value, or null after an error was reported.</returns>
    public int? AsInt(YamlNode node, string what, int min, int max)
    {
        if (node is YamlScalar { IsPlain: true } scalar
            && YamlScalar.TryParseCoreInt(scalar.Value, out var value)
            && value >= min && value <= max)
        {
            return value;
        }

        Error(node, $"{what} must be a whole number from {min} to {max}.");
        return null;
    }

    /// <summary>
    ///     Requires a list of text, or one text (taken as a list of one).
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="what">Names the value in the message.</param>
    /// <returns>The texts; entries that are not text are reported and left out.</returns>
    public List<string> AsTextList(YamlNode node, string what)
    {
        var result = new List<string>();
        if (node is YamlScalar scalar)
        {
            result.Add(scalar.Value);
            return result;
        }

        if (AsSequence(node, what) is { } sequence)
        {
            foreach (var item in sequence.Items)
            {
                if (AsText(item, $"An entry of {what}") is { } text)
                {
                    result.Add(text);
                }
            }
        }

        return result;
    }

    /// <summary>
    ///     Warns about every key of a map that is not in the list of known keys, with the closest known key as a hint.
    /// </summary>
    /// <remarks>
    ///     The warning names the file of the value of the key, not the file of the map: a map that was merged from the
    ///     layers of several theme files carries the name of the last file, while every entry (and its value) keeps the file
    ///     and line where it was written.
    /// </remarks>
    /// <param name="map">The map to check.</param>
    /// <param name="known">The keys that are valid here.</param>
    /// <param name="place">Names the place in the message, such as <c>the project file</c>.</param>
    public void CheckKeys(YamlMap map, IReadOnlyCollection<string> known, string place)
    {
        foreach (var entry in map.Entries)
        {
            if (known.Contains(entry.Key) || entry.Key.StartsWith(FreeFormPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            var hint = Suggest(entry.Key, known);
            var text = hint is null
                ? $"Unknown key '{entry.Key}' in {place}; it is ignored."
                : $"Unknown key '{entry.Key}' in {place}; it is ignored. Did you mean '{hint}'?";
            Add(entry.Value, new Diagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.UnknownKey, text, entry.Value.Source, entry.Line));
        }
    }

    /// <summary>
    ///     Finds the known key that is closest to a mistyped one.
    /// </summary>
    /// <param name="key">The unknown key.</param>
    /// <param name="known">The known keys.</param>
    /// <returns>The suggestion, or null when no key is close enough.</returns>
    internal static string? Suggest(string key, IEnumerable<string> known)
    {
        string? best = null;
        var bestDistance = int.MaxValue;
        var limit = Math.Max(2, key.Length / 3);

        // Ordinal ordering makes the choice between equally close keys deterministic
        foreach (var candidate in known.OrderBy(k => k, StringComparer.Ordinal))
        {
            var distance = Distance(key.ToLowerInvariant(), candidate.ToLowerInvariant());
            if (distance <= limit && distance < bestDistance)
            {
                best = candidate;
                bestDistance = distance;
            }
        }

        return best;
    }

    /// <summary>
    ///     Computes the edit distance between two short texts.
    /// </summary>
    /// <param name="a">The first text.</param>
    /// <param name="b">The second text.</param>
    /// <returns>The number of single-character edits that turn one text into the other.</returns>
    private static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}
