using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The values a field template is expanded against, and the seam through which later stages add fields.
/// </summary>
/// <remarks>
///     <para>
///         <b>Static fields</b> are known when the project is loaded: the metadata tree and the fields of a part
///         (<c>part.id</c>, <c>part.index</c>, and the front matter of the part as <c>part.*</c>). <b>Late fields</b>
///         (<see cref="LateFieldNames"/>) are only known while pages are laid out. A template that is expanded in a
///         static place (the output name, an image path) may not use them: that is an error, <see cref="DiagnosticCodes.BadField"/>.
///     </para>
///     <para>
///         <b>Extension point for the page layout step:</b> derive a context that overrides
///         <see cref="TryGetLateField"/> to supply <c>page</c>, <c>pages</c>, <c>section</c>, and the other late
///         fields; <see cref="FieldTemplate"/> then expands them instead of reporting an error.
///     </para>
///     <para>
///         <b>Theme constants</b> (<see cref="Constants"/>) are the values of the <c>constants</c> map of the bound
///         theme. They are read as <c>{theme.name}</c> and come only from the theme, never from the metadata.
///     </para>
/// </remarks>
internal class FieldContext
{
    /// <summary>
    ///     The names of the fields that are only known while pages are laid out.
    /// </summary>
    public static readonly IReadOnlySet<string> LateFieldNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "page", "page.number", "pages", "pages.total", "physical-page", "section", "section-number", "part"
    };

    /// <summary>
    ///     Initializes a new instance of the <see cref="FieldContext"/> class.
    /// </summary>
    /// <param name="metadata">The metadata tree.</param>
    /// <param name="part">The static fields of the current part by name without the <c>part.</c> prefix, or null.</param>
    /// <param name="strict">Whether a missing field is a warning instead of a note.</param>
    /// <param name="constants">The theme constants by name without the <c>theme.</c> prefix, or null for none.</param>
    public FieldContext(
        MetaMap metadata,
        IReadOnlyDictionary<string, string>? part = null,
        bool strict = false,
        IReadOnlyDictionary<string, string>? constants = null)
    {
        Metadata = metadata;
        Part = part ?? new Dictionary<string, string>();
        Strict = strict;
        Constants = constants ?? new Dictionary<string, string>();
    }

    /// <summary>
    ///     Gets the metadata tree.
    /// </summary>
    public MetaMap Metadata { get; }

    /// <summary>
    ///     Gets the static fields of the current part, without the <c>part.</c> prefix.
    /// </summary>
    public IReadOnlyDictionary<string, string> Part { get; }

    /// <summary>
    ///     Gets the theme constants, without the <c>theme.</c> prefix.
    /// </summary>
    public IReadOnlyDictionary<string, string> Constants { get; }

    /// <summary>
    ///     Gets a value indicating whether a missing field is reported as a warning instead of a note.
    /// </summary>
    public bool Strict { get; }

    /// <summary>
    ///     Supplies the value of a late field.
    /// </summary>
    /// <param name="name">The field name, one of <see cref="LateFieldNames"/>.</param>
    /// <param name="value">Receives the value.</param>
    /// <returns>
    ///     <see langword="true"/> when the value is known; the static context knows none, so a late field is an error there.
    /// </returns>
    public virtual bool TryGetLateField(string name, out string value)
    {
        value = string.Empty;
        return false;
    }
}

/// <summary>
///     Expands field templates such as <c>"{title} {version}.pdf"</c>.
/// </summary>
/// <remarks>
///     <para>
///         Syntax: <c>{name}</c> is a field; the name is a dotted path into the metadata (<c>author.0.name</c>), where
///         <c>*</c> matches every key or index (<c>{author.*.name}</c>) and several values are joined with ", ".
///         <c>{name|default}</c> uses the default when the field is missing or empty (<c>{edition|}</c> is "empty is fine").
///         <c>{{</c> and <c>}}</c> are literal braces. A list or map value expands to all its text values joined with ", ".
///     </para>
///     <para>
///         Names are resolved in this order: a malformed name is an error; a late field (exact name); the prefix
///         <c>part.</c> (the fields of the current part); the prefix <c>theme.</c> (the constants of the theme, never the
///         metadata); otherwise a path into the metadata. The bare name <c>theme</c> is a metadata key. The value of a
///         constant is literal text: it is not expanded again. When the metadata has a value at the same <c>theme.</c>
///         path, the constant still wins and <see cref="DiagnosticCodes.BadField"/> is reported as a warning.
///     </para>
///     <para>
///         A missing field without a default expands to nothing and is reported with
///         <see cref="DiagnosticCodes.MissingField"/> (Info; Warning when the context is strict). Malformed syntax and
///         late fields in a context that does not know them are <see cref="DiagnosticCodes.BadField"/> errors.
///     </para>
///     <para>
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class FieldTemplate
{
    /// <summary>
    ///     Expands a template.
    /// </summary>
    /// <param name="template">The template text.</param>
    /// <param name="context">The values and the late field source.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <param name="source">The file the template was written in, for diagnostics; may be null.</param>
    /// <param name="line">The line of the template, for diagnostics; may be null.</param>
    /// <param name="filter">
    ///     A function applied to each field value (not to the literal text), such as a file name sanitizer; or null.
    /// </param>
    /// <returns>The expanded text.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="template"/>, <paramref name="context"/>, or <paramref name="diagnostics"/> is null.
    /// </exception>
    public static string Expand(
        string template,
        FieldContext context,
        List<Diagnostic> diagnostics,
        string? source = null,
        int? line = null,
        Func<string, string>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(diagnostics);

        var result = new System.Text.StringBuilder();
        var index = 0;
        while (index < template.Length)
        {
            var c = template[index];
            if (c == '{' && index + 1 < template.Length && template[index + 1] == '{')
            {
                result.Append('{');
                index += 2;
            }
            else if (c == '}' && index + 1 < template.Length && template[index + 1] == '}')
            {
                result.Append('}');
                index += 2;
            }
            else if (c == '}')
            {
                Bad(diagnostics, source, line, $"The template '{template}' has a '}}' without a '{{'; write '}}}}' for a literal brace.");
                index++;
            }
            else if (c == '{')
            {
                var end = template.IndexOf('}', index + 1);
                if (end < 0)
                {
                    Bad(diagnostics, source, line, $"The template '{template}' has a '{{' that is never closed; write '{{{{' for a literal brace.");
                    break;
                }

                var value = ExpandField(template.Substring(index + 1, end - index - 1), template, context, diagnostics, source, line);
                result.Append(filter is null ? value : filter(value));
                index = end + 1;
            }
            else
            {
                result.Append(c);
                index++;
            }
        }

        return result.ToString();
    }

    /// <summary>
    ///     Expands one field expression (the text between the braces).
    /// </summary>
    /// <param name="expression">The expression, <c>name</c> or <c>name|default</c>.</param>
    /// <param name="template">The whole template, for messages.</param>
    /// <param name="context">The values.</param>
    /// <param name="diagnostics">Receives problems.</param>
    /// <param name="source">The file name for diagnostics.</param>
    /// <param name="line">The line for diagnostics.</param>
    /// <returns>The value.</returns>
    private static string ExpandField(
        string expression,
        string template,
        FieldContext context,
        List<Diagnostic> diagnostics,
        string? source,
        int? line)
    {
        var bar = expression.IndexOf('|', StringComparison.Ordinal);
        var name = (bar < 0 ? expression : expression[..bar]).Trim();
        var fallback = bar < 0 ? null : expression[(bar + 1)..];

        if (name.Length == 0 || name.Split('.').Any(segment => segment.Length == 0))
        {
            Bad(diagnostics, source, line, $"The template '{template}' has a field with a bad name '{{{expression}}}'.");
            return string.Empty;
        }

        if (FieldContext.LateFieldNames.Contains(name))
        {
            if (context.TryGetLateField(name, out var late))
            {
                return late;
            }

            Bad(diagnostics, source, line, $"The field '{{{name}}}' is only known while pages are laid out and cannot be used here.");
            return string.Empty;
        }

        const string themePrefix = "theme.";
        var isConstant = name.StartsWith(themePrefix, StringComparison.Ordinal);
        if (isConstant && context.Metadata.TryGet(name, out _))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.BadField,
                $"The field '{{{name}}}' is a theme constant; the metadata key '{name}' is not readable through it and is ignored here.",
                source,
                line));
        }

        var value = Lookup(name, context);
        if (!string.IsNullOrEmpty(value))
        {
            return value;
        }

        if (fallback is not null)
        {
            return fallback;
        }

        // A value that exists but is empty is deliberate (the keyword none); only a value that is missing is reported
        if (value is null)
        {
            var message = isConstant
                ? $"The theme constant '{{{name}}}' is not defined; define it under 'constants' in the theme or write '{{{name}|default}}'."
                : $"The field '{{{name}}}' has no value and expands to nothing; give it a value or write '{{{name}|default}}'.";
            diagnostics.Add(new Diagnostic(
                context.Strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info,
                DiagnosticCodes.MissingField,
                message,
                source,
                line));
        }

        return string.Empty;
    }

    /// <summary>
    ///     Looks a name up in the static values.
    /// </summary>
    /// <param name="name">The dotted name.</param>
    /// <param name="context">The values.</param>
    /// <returns>The text; <see langword="null"/> when there is no such field.</returns>
    private static string? Lookup(string name, FieldContext context)
    {
        const string partPrefix = "part.";
        if (name.StartsWith(partPrefix, StringComparison.Ordinal))
        {
            return context.Part.TryGetValue(name[partPrefix.Length..], out var partValue) ? partValue : null;
        }

        const string themePrefix = "theme.";
        if (name.StartsWith(themePrefix, StringComparison.Ordinal))
        {
            return context.Constants.TryGetValue(name[themePrefix.Length..], out var constant) ? constant : null;
        }

        var segments = name.Split('.');
        if (segments.Contains("*"))
        {
            // A wildcard that matched values (even only deliberately empty ones) is a value that exists; only a
            // wildcard that matched nothing is missing
            var matched = context.Metadata.Select(segments).Select(scalar => scalar.Text).ToList();
            if (matched.Count == 0)
            {
                return null;
            }

            return string.Join(", ", matched.Where(text => text.Length > 0));
        }

        if (!context.Metadata.TryGet(name, out var value))
        {
            return null;
        }

        return string.Join(", ", value.Leaves().Select(scalar => scalar.Text).Where(text => text.Length > 0));
    }

    /// <summary>
    ///     Reports a malformed template.
    /// </summary>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <param name="source">The file name.</param>
    /// <param name="line">The line.</param>
    /// <param name="message">The message.</param>
    private static void Bad(List<Diagnostic> diagnostics, string? source, int? line, string message) =>
        diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, DiagnosticCodes.BadField, message, source, line));
}
