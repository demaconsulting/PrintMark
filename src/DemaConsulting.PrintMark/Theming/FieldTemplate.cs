using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     A place in a file: the name of the file and a one-based line. It names the metadata of a document (the front matter
///     of a source, or the <c>metadata</c> key of a project or defaults file) and the template of a theme that reads a
///     field, so that a diagnostic about a field can be followed to where the fix is written.
/// </summary>
/// <param name="File">
///     The name of the file as it was read; for a value that no file holds, the name of the command-line option that gave it
///     (<c>--meta</c>, <c>--title</c>, or <c>--author</c>).
/// </param>
/// <param name="Line">The one-based line in the file, or <see langword="null"/> for a command-line option, which has no line.</param>
internal sealed record SourcePlace(string File, int? Line)
{
    /// <summary>
    ///     Gets the place as <c>file:line</c>, or only the name when there is no line.
    /// </summary>
    /// <returns>The text.</returns>
    public override string ToString() =>
        Line is { } line ? $"{File}:{line.ToString(System.Globalization.CultureInfo.InvariantCulture)}" : File;
}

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
    ///     Gets the place of the metadata source of the document itself (the front matter of its first source, or its
    ///     project or defaults file), which every report of a missing field (<see cref="DiagnosticCodes.MissingField"/>) for
    ///     a key that is set in no file names as its file and line, or <see langword="null"/> when it is not known (the
    ///     report then names the place that the caller gave the expansion, as before). It is never the <c>metadata</c> key of
    ///     a project that other documents may share.
    /// </summary>
    public SourcePlace? MetadataPlace { get; init; }

    /// <summary>
    ///     Gets the collector of the names of the fields that have no value (no default, and not left out with a conditional
    ///     group), or <see langword="null"/> when the caller does not ask. A call site that must not go on with a missing
    ///     field (the output path, which decides where the file is written) reads it to refuse the field instead of reporting
    ///     <see cref="DiagnosticCodes.MissingField"/>.
    /// </summary>
    public List<(string Name, bool IsConstant)>? MissingFields { get; init; }

    /// <summary>
    ///     Gives the place of the nearest existing key of a field in the metadata: the file and line where it was written
    ///     (kept per key when the levels of the metadata were layered, so that <c>author.0.email</c> of a list that a front
    ///     matter wrote names that front matter).
    /// </summary>
    /// <param name="name">The dotted name of the field.</param>
    /// <returns>The place, or <see langword="null"/> when no key of the field exists, or the key has no known place.</returns>
    public SourcePlace? PlaceOfNearestKey(string name)
    {
        MetaValue current = Metadata;
        SourcePlace? nearest = null;
        foreach (var segment in name.Split('.'))
        {
            if (segment == "*" || current.Child(segment) is not { } next)
            {
                break;
            }

            current = next;
            nearest = next.Place ?? nearest;
        }

        return nearest;
    }

    /// <summary>
    ///     Gives the place that a report of a missing field names: where the metadata of the field's nearest existing key
    ///     was written (<see cref="PlaceOfNearestKey"/>), and for a key that is set in no file, the metadata source of the
    ///     document itself (<see cref="MetadataPlace"/>, never the metadata of a project that other documents share).
    /// </summary>
    /// <param name="name">The dotted name of the field.</param>
    /// <returns>The place, or <see langword="null"/> when none is known.</returns>
    public SourcePlace? PlaceOfField(string name) => PlaceOfNearestKey(name) ?? MetadataPlace;

    /// <summary>
    ///     Gets the places of the templates that the theme was read from, so that a call site can name the theme file and
    ///     line of the template it expands, or <see langword="null"/> when they are not known.
    /// </summary>
    public TemplateOrigins? TemplateOrigins { get; init; }

    /// <summary>
    ///     Gives the place to name for a template that a theme wrote: the file and line of the theme when they are known, and
    ///     otherwise the given name of the surface (such as <c>page furniture</c>) with no line.
    /// </summary>
    /// <param name="template">The template as it is written in the theme.</param>
    /// <param name="surface">The name of the surface that expands the template, used when the theme place is not known.</param>
    /// <returns>The source and the line to hand to the expansion.</returns>
    public (string Source, int? Line) PlaceOfTemplate(string template, string surface) =>
        TemplateOrigins is not null && TemplateOrigins.TryGet(template, out var place) ? (place.File, place.Line) : (surface, null);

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
///         The rows of a stacked signatory block opt in to widths: <c>{group:60pt}</c> is the field <c>group</c> with a width
///         (the text after the first colon of the name) and, after a second colon, an alignment word
///         (<c>{group:60pt:right}</c>), which the layout of the row reads and this class ignores.
///     </para>
///     <para>
///         <c>{? ...}</c> is a conditional group: the whole group, literal text included, is left out when every field in it
///         is empty or unset, and is written otherwise (<c>"{docnumber}{? Rev {docrev}}"</c>); see
///         <see cref="ResolveGroups"/> for the rules and the diagnostics.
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
///         The text of a metadata value (not the template, and not a theme constant) has its line breaks turned into line
///         feeds when it is expanded: <c>&lt;br&gt;</c>, <c>&lt;br/&gt;</c>, and <c>&lt;br /&gt;</c> in any case, and the
///         line endings of a quoted or block scalar; the one line feed that a block scalar keeps at its end is dropped. The
///         line breaker ends a line at a line feed, so a field such as a role can run over several lines.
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
    /// <param name="widths">
    ///     Whether a field may carry a width and an alignment (<c>{name:60pt}</c>, <c>{name:12ch:right|default}</c>): the part
    ///     after the first colon of the name is then a width (and, after a second colon, an alignment) and not part of the name,
    ///     and is ignored here (the caller reads it with
    ///     <see cref="SplitWidth"/>). Off by default, so a colon stays part of a name everywhere but in a signatory row.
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
        Func<string, string>? filter = null,
        bool widths = false)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(diagnostics);

        // Conditional groups are decided first, on the unfiltered values, so that every caller of Expand gets them
        template = ResolveGroups(template, context, diagnostics, source, line, widths: widths);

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

                var value = ExpandField(template.Substring(index + 1, end - index - 1), template, context, diagnostics, source, line, widths);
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
    ///     Decides every conditional group <c>{? ...}</c> of a template and returns the template without them: a group whose
    ///     fields are all empty is removed with its literal text, and any other group is replaced by its text (its fields
    ///     still unexpanded).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Callers that split a template into character styles with <see cref="SplitSpans"/> before expanding each
    ///         piece call this first, so that a span boundary can never fall inside a group; <see cref="Expand"/> calls it
    ///         itself, and the result of this method contains no group, so calling it again changes nothing.
    ///     </para>
    ///     <para>
    ///         A group starts at <c>{?</c> and ends at the next single <c>}</c> that is not part of a field or of a doubled
    ///         <c>}}</c>. The scan is strictly left to right: a <c>}</c> that follows a field closes the field, and when
    ///         another <c>}</c> follows, that pair is a literal brace and the group stays open. <c>{{?</c> is a literal
    ///         <c>{?</c>. A group is empty when every field in it has no value (missing, empty, or <c>{name|}</c>); the test
    ///         is on the unfiltered value. A group with no field has no condition and always stays. Whitespace is kept as
    ///         written. A group inside a group, and a group that is never closed, are
    ///         <see cref="DiagnosticCodes.BadField"/> errors and the group is removed. A field of a removed group reports
    ///         nothing about a missing value, only a malformed name or an unknown late field.
    ///     </para>
    /// </remarks>
    /// <param name="template">The template text. Must not be null.</param>
    /// <param name="context">The values that decide whether the fields of a group are empty. Must not be null.</param>
    /// <param name="diagnostics">Receives the problems found. Must not be null.</param>
    /// <param name="source">The file the template was written in, for diagnostics; may be null.</param>
    /// <param name="line">The line of the template, for diagnostics; may be null.</param>
    /// <param name="isNotAField">
    ///     A predicate for the text between the braces of a brace expression that is not a field (the line tokens of a
    ///     signatory row), which therefore does not count as a field of a group; or null when every expression is a field.
    /// </param>
    /// <param name="widths">Whether a field may carry a width (see <see cref="Expand"/>); the width does not change the name that decides a group.</param>
    /// <returns>The template without conditional groups.</returns>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="template"/>, <paramref name="context"/>, or <paramref name="diagnostics"/> is null.
    /// </exception>
    public static string ResolveGroups(
        string template,
        FieldContext context,
        List<Diagnostic> diagnostics,
        string? source = null,
        int? line = null,
        Func<string, bool>? isNotAField = null,
        bool widths = false)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(diagnostics);

        // The common case has no group at all and is returned as it is
        if (!template.Contains("{?", StringComparison.Ordinal))
        {
            return template;
        }

        // The text outside any group is collected in 'result'; inside a group the text goes to 'inner' until the group ends
        var result = new System.Text.StringBuilder();
        var inner = new System.Text.StringBuilder();
        var inGroup = false;
        var depth = 0;
        var nested = false;
        var fieldCount = 0;
        var hasValue = false;
        var scratch = new List<Diagnostic>();
        var problems = new List<Diagnostic>();
        var index = 0;
        while (index < template.Length)
        {
            var target = inGroup ? inner : result;
            var c = template[index];
            if ((c == '{' || c == '}') && index + 1 < template.Length && template[index + 1] == c)
            {
                // A doubled brace is a literal brace, in or out of a group; it is kept doubled for Expand
                target.Append(c).Append(c);
                index += 2;
            }
            else if (c == '{' && index + 1 < template.Length && template[index + 1] == '?')
            {
                if (inGroup)
                {
                    if (!nested)
                    {
                        Bad(diagnostics, source, line, $"The template '{template}' has a conditional group '{{?' inside another one; a group cannot contain another '{{?', so the outer group is left out.");
                    }

                    nested = true;
                    depth++;
                }
                else
                {
                    inGroup = true;
                    depth = 1;
                    nested = false;
                    fieldCount = 0;
                    hasValue = false;
                    problems.Clear();
                    inner.Clear();
                }

                index += 2;
            }
            else if (c == '}')
            {
                if (!inGroup)
                {
                    // A stray brace is reported by Expand
                    result.Append(c);
                }
                else if (--depth == 0)
                {
                    inGroup = false;
                    var stays = !nested && (fieldCount == 0 || hasValue);
                    if (stays)
                    {
                        result.Append(inner);
                    }
                    else
                    {
                        // A removed group is not expanded later, so its problems are reported here
                        diagnostics.AddRange(problems);
                    }
                }

                index++;
            }
            else if (c == '{')
            {
                var end = template.IndexOf('}', index + 1);
                if (end < 0)
                {
                    // Expand reports an unclosed field; inside a group it is reported here because the group swallows the rest
                    if (inGroup)
                    {
                        Bad(diagnostics, source, line, $"The template '{template}' has a '{{' that is never closed; write '{{{{' for a literal brace.");
                    }
                    else
                    {
                        result.Append(template, index, template.Length - index);
                    }

                    index = template.Length;
                    continue;
                }

                var expression = template.Substring(index + 1, end - index - 1);
                target.Append('{').Append(expression).Append('}');

                // A character style marker (']{.class}') or a line token is text for the later stages, not a field of the group
                var isMarker = (index > 0 && template[index - 1] == ']' && TryReadClass(template, index, out _, out _))
                    || (isNotAField is not null && isNotAField(expression));
                if (inGroup && !isMarker)
                {
                    fieldCount++;
                    scratch.Clear();
                    var value = ExpandField(expression, template, context, scratch, source, line, widths, note: false);
                    hasValue |= value.Length > 0;

                    // Only a problem with the field itself is kept; the missing value of a field is no problem here
                    problems.AddRange(scratch.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
                }

                index = end + 1;
            }
            else
            {
                target.Append(c);
                index++;
            }
        }

        if (inGroup)
        {
            Bad(diagnostics, source, line, $"The template '{template}' has a conditional group '{{?' that is never closed; end it with '}}' (a doubled '}}}}' is a literal brace and does not end it), or write '{{{{?' for a literal '{{?'.");
        }

        return result.ToString();
    }

    /// <summary>
    ///     Splits the name part of a field expression (the text before the <c>|</c>) into the field name, the text of its
    ///     width, and the text of its alignment: <c>group:60pt:right</c> is the field <c>group</c> with the width
    ///     <c>60pt</c> and the alignment <c>right</c>. The split is at the first colon and at the next one.
    /// </summary>
    /// <remarks>
    ///     Only callers that opt in to widths (the rows of the stacked signatory layout) use it; everywhere else a colon is
    ///     part of the name. The texts of the width and of the alignment are not checked here.
    /// </remarks>
    /// <param name="namePart">The expression up to the <c>|</c>. Must not be null.</param>
    /// <param name="width">Receives the trimmed text between the first and the second colon, or after the first one when there is no second (empty for <c>name:</c>); <see langword="null"/> when there is no colon.</param>
    /// <param name="align">Receives the trimmed text after the second colon (empty for <c>name:60pt:</c>); <see langword="null"/> when there is no second colon.</param>
    /// <returns>The trimmed field name without the width and the alignment.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="namePart"/> is null.</exception>
    public static string SplitWidth(string namePart, out string? width, out string? align)
    {
        ArgumentNullException.ThrowIfNull(namePart);

        var colon = namePart.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0)
        {
            width = null;
            align = null;
            return namePart.Trim();
        }

        var rest = namePart[(colon + 1)..];
        var second = rest.IndexOf(':', StringComparison.Ordinal);
        if (second < 0)
        {
            width = rest.Trim();
            align = null;
        }
        else
        {
            width = rest[..second].Trim();
            align = rest[(second + 1)..].Trim();
        }

        return namePart[..colon].Trim();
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
    /// <param name="widths">Whether a width and alignment suffix (<c>name:60pt:right</c>) is cut off the name.</param>
    /// <param name="note">
    ///     Whether a missing field is noted in <see cref="FieldContext.MissingFields"/>; off for the trial expansion that
    ///     decides a conditional group, whose fields are not part of the text unless the group stays.
    /// </param>
    /// <returns>The value.</returns>
    private static string ExpandField(
        string expression,
        string template,
        FieldContext context,
        List<Diagnostic> diagnostics,
        string? source,
        int? line,
        bool widths,
        bool note = true)
    {
        var bar = expression.IndexOf('|', StringComparison.Ordinal);
        var name = (bar < 0 ? expression : expression[..bar]).Trim();
        if (widths)
        {
            name = SplitWidth(name, out _, out _);
        }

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
            if (note)
            {
                context.MissingFields?.Add((name, isConstant));
            }

            diagnostics.Add(MissingField(name, isConstant, context, source, line));
        }

        return string.Empty;
    }

    /// <summary>
    ///     Makes the report of a field that has no value: information, and a warning when the context is strict, never an
    ///     error. The report names the metadata of the document (the file and line of its place) as its location, so that
    ///     a tool that reads <c>file:line:</c> can attach it to the file that lacks the key, and the message names the file
    ///     and line of the theme template that reads the field, where they are known, since that is where a default is
    ///     written. An undefined theme constant is not a fault of the metadata: its location is the template that reads it,
    ///     when known.
    /// </summary>
    /// <param name="name">The name of the field.</param>
    /// <param name="isConstant">Whether the name is a theme constant (<c>theme.x</c>).</param>
    /// <param name="context">The values, which may know the place of the metadata.</param>
    /// <param name="source">The file or surface the template was written in, or null.</param>
    /// <param name="line">The line of the template in that file when it is a file of the theme, or null.</param>
    /// <returns>The diagnostic.</returns>
    internal static Diagnostic MissingField(string name, bool isConstant, FieldContext context, string? source, int? line)
    {
        var template = source is not null && line is not null ? new SourcePlace(source, line.Value) : null;
        SourcePlace? metadata;
        if (isConstant)
        {
            metadata = template is null ? context.MetadataPlace : null;
        }
        else
        {
            metadata = context.PlaceOfField(name);
        }
        var where = template is null ? string.Empty : $" (the template is at {template})";
        var give = string.Empty;
        if (metadata is not null)
        {
            give = context.PlaceOfNearestKey(name) is null
                ? " in the metadata of this document (the location of this message)"
                : " in the metadata (the location of this message)";
        }
        var message = isConstant
            ? $"The theme constant '{{{name}}}' is not defined; define it under 'constants' in the theme or write '{{{name}|default}}'{where}."
            : $"The field '{{{name}}}' has no value and expands to nothing; give it a value{give} or write '{{{name}|default}}'{where}.";
        return new Diagnostic(
            context.Strict ? DiagnosticSeverity.Warning : DiagnosticSeverity.Info,
            DiagnosticCodes.MissingField,
            message,
            metadata?.File ?? source,
            metadata is null ? line : metadata.Line);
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
            return context.Part.TryGetValue(name[partPrefix.Length..], out var partValue) ? BreakLines(partValue) : null;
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
            var matched = context.Metadata.Select(segments).Select(scalar => BreakLines(scalar.Text)).ToList();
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

        return string.Join(", ", value.Leaves().Select(scalar => BreakLines(scalar.Text)).Where(text => text.Length > 0));
    }

    /// <summary>
    ///     Matches an HTML line break tag (<c>&lt;br&gt;</c>, <c>&lt;br/&gt;</c>, <c>&lt;br /&gt;</c>) in any case.
    /// </summary>
    private static readonly System.Text.RegularExpressions.Regex BreakTag = new(
        @"<br\s*/?>",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>
    ///     Turns the line breaks that an author wrote in a field value into line feeds, which the line breaker ends a line at.
    /// </summary>
    /// <remarks>
    ///     <c>&lt;br&gt;</c>, <c>&lt;br/&gt;</c> and <c>&lt;br /&gt;</c> (any case) and the line endings of a quoted or block
    ///     scalar become one line feed each; the one line feed that a block scalar (<c>|</c>) keeps at its end is dropped.
    ///     Only the text of a value is changed, never a template, so a metadata value cannot change what a template means
    ///     and other readers of the metadata (the title of the PDF file) still see the text as it was written.
    /// </remarks>
    /// <param name="text">The text of a value.</param>
    /// <returns>The text with line feeds in place of the line breaks.</returns>
    private static string BreakLines(string text)
    {
        if (!text.Contains('<', StringComparison.Ordinal) && !text.Contains('\n', StringComparison.Ordinal) && !text.Contains('\r', StringComparison.Ordinal))
        {
            return text;
        }

        var broken = BreakTag.Replace(text, "\n").Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return broken.EndsWith('\n') ? broken[..^1] : broken;
    }

    /// <summary>
    ///     Gives a copy of a metadata value in which every text has its line breaks turned into line feeds, as a field value
    ///     has when it is expanded (see <see cref="Expand"/>).
    /// </summary>
    /// <remarks>
    ///     For the places that read the values of the metadata without a template, such as the signers of a signatories
    ///     block, so that a role written with a break tag or over several lines breaks its line there as well. The value
    ///     itself is not changed.
    /// </remarks>
    /// <param name="value">The value. Must not be null.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public static MetaValue WithLineBreaks(MetaValue value)
    {
        ArgumentNullException.ThrowIfNull(value);

        switch (value)
        {
            case MetaScalar scalar:
                var broken = BreakLines(scalar.Text);
                return broken == scalar.Text ? scalar : new MetaScalar(broken, scalar.Origin) { Place = scalar.Place };
            case MetaList list:
                return new MetaList(list.Items.Select(WithLineBreaks)) { Place = list.Place };
            case MetaMap map:
                return new MetaMap(map.Entries.Select(entry => new KeyValuePair<string, MetaValue>(entry.Key, WithLineBreaks(entry.Value)))) { Place = map.Place };
            default:
                return value;
        }
    }

    /// <summary>
    ///     Gives a copy of a metadata tree in which every text has its line breaks turned into line feeds.
    /// </summary>
    /// <param name="metadata">The metadata. Must not be null.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="metadata"/> is null.</exception>
    public static MetaMap WithLineBreaks(MetaMap metadata) => (MetaMap)WithLineBreaks((MetaValue)metadata);

    /// <summary>
    ///     Reports a malformed template.
    /// </summary>
    /// <param name="diagnostics">Receives the problem.</param>
    /// <param name="source">The file name.</param>
    /// <param name="line">The line.</param>
    /// <param name="message">The message.</param>
    private static void Bad(List<Diagnostic> diagnostics, string? source, int? line, string message) =>
        diagnostics.Add(new Diagnostic(DiagnosticSeverity.Error, DiagnosticCodes.BadField, message, source, line));

    /// <summary>
    ///     Splits a template into the pieces that a character style covers, before any field is expanded.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <c>[text]{.class}</c> marks <c>text</c> (which may hold fields such as <c>[{page}]{.number}</c>) with the
    ///         character style <c>class</c>. A class is a letter followed by letters, digits, underscores, and hyphens. A
    ///         <c>[</c> without a matching <c>]{.class}</c>, and a <c>]{.class}</c> without an opener, stay literal text, and
    ///         so does an empty <c>[]{.class}</c>. The closest unmatched <c>[</c> before a closer is its opener, so spans do not
    ///         nest. A field (<c>{name}</c> or <c>{name|default}</c>) is never searched for brackets, and <c>{{</c> and
    ///         <c>}}</c> stay literal braces (they remain in the text of the pieces for <see cref="Expand"/>).
    ///     </para>
    ///     <para>
    ///         The split is made on the template, never on an expanded value, so that metadata cannot inject a span. A
    ///         template without a span is returned as one piece of the whole template, unchanged.
    ///     </para>
    /// </remarks>
    /// <param name="template">The template text. Must not be null.</param>
    /// <returns>The pieces in order; never empty. The class of a piece is <see langword="null"/> for text outside a span.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="template"/> is null.</exception>
    public static IReadOnlyList<TemplateSpan> SplitSpans(string template)
    {
        ArgumentNullException.ThrowIfNull(template);

        if (!template.Contains("]{.", StringComparison.Ordinal))
        {
            return [new TemplateSpan(template, null)];
        }

        var pieces = new List<TemplateSpan>();
        var opener = -1;
        var consumed = 0;
        var index = 0;
        while (index < template.Length)
        {
            var c = template[index];
            if ((c == '{' || c == '}') && index + 1 < template.Length && template[index + 1] == c)
            {
                index += 2;
            }
            else if (c == '{' && index + 1 < template.Length && template[index + 1] == '?')
            {
                // The opener of a conditional group is not a field: the text inside it is searched for brackets like any other
                index += 2;
            }
            else if (c == '{')
            {
                // A field is opaque: its default text may hold brackets that mean nothing here
                var end = template.IndexOf('}', index + 1);
                index = end < 0 ? template.Length : end + 1;
            }
            else if (c == '[')
            {
                opener = index;
                index++;
            }
            else if (c == ']' && opener >= 0 && TryReadClass(template, index + 1, out var className, out var closerEnd) && index > opener + 1)
            {
                if (opener > consumed)
                {
                    pieces.Add(new TemplateSpan(template[consumed..opener], null));
                }

                pieces.Add(new TemplateSpan(template[(opener + 1)..index], className));
                consumed = closerEnd;
                opener = -1;
                index = closerEnd;
            }
            else
            {
                index++;
            }
        }

        if (consumed < template.Length)
        {
            pieces.Add(new TemplateSpan(template[consumed..], null));
        }

        return pieces.Count == 0 ? [new TemplateSpan(template, null)] : pieces;
    }

    /// <summary>
    ///     Tells whether a class name is valid: a letter followed by letters, digits, underscores, and hyphens.
    /// </summary>
    /// <param name="name">The name. Must not be null.</param>
    /// <returns><see langword="true"/> when the name can be the class of a span.</returns>
    public static bool IsClassName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return name.Length > 0 && char.IsAsciiLetter(name[0]) && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
    }

    /// <summary>
    ///     Reads <c>{.class}</c> at a position.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The position of the opening brace.</param>
    /// <param name="className">Receives the class name.</param>
    /// <param name="end">Receives the position after the closing brace.</param>
    /// <returns><see langword="true"/> when a valid class marker starts at the position.</returns>
    internal static bool TryReadClass(string text, int start, out string className, out int end)
    {
        className = string.Empty;
        end = start;
        if (start + 2 >= text.Length || text[start] != '{' || text[start + 1] != '.')
        {
            return false;
        }

        var close = text.IndexOf('}', start + 2);
        if (close < 0 || !IsClassName(text[(start + 2)..close]))
        {
            return false;
        }

        className = text[(start + 2)..close];
        end = close + 1;
        return true;
    }

    /// <summary>
    ///     Lists the fields of a template, in order, without expanding anything: the name before the <c>|</c> and whether a
    ///     default follows it.
    /// </summary>
    /// <remarks>
    ///     The scan follows the brace rules of <see cref="ResolveGroups"/>: <c>{{</c> and <c>}}</c> are literal braces, the
    ///     opener <c>{?</c> of a conditional group and the single <c>}</c> that closes one are not fields, and neither is a
    ///     character style marker (<c>]{.class}</c>) or an expression that <paramref name="isNotAField"/> accepts. A field
    ///     inside a conditional group is listed whether or not the group stays, so that the names of a template can be
    ///     checked without values. An unclosed brace ends the scan. The method is a pure function of the template.
    /// </remarks>
    /// <param name="template">The template text. Must not be null.</param>
    /// <param name="isNotAField">
    ///     A predicate for the text between the braces of an expression that is not a field (the line tokens of a signatory
    ///     row); or null when every expression is a field.
    /// </param>
    /// <param name="widths">Whether a field may carry a width (see <see cref="Expand"/>): the names are then listed without it, and the texts of the width and the alignment are in <see cref="TemplateField.Width"/> and <see cref="TemplateField.Align"/>.</param>
    /// <returns>The fields in order of appearance, with duplicates; empty when there is none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="template"/> is null.</exception>
    public static IReadOnlyList<TemplateField> FieldNames(string template, Func<string, bool>? isNotAField = null, bool widths = false)
    {
        ArgumentNullException.ThrowIfNull(template);

        var fields = new List<TemplateField>();
        var index = 0;
        while (index < template.Length)
        {
            var c = template[index];
            if ((c == '{' || c == '}') && index + 1 < template.Length && template[index + 1] == c)
            {
                index += 2;
            }
            else if (c == '{' && index + 1 < template.Length && template[index + 1] == '?')
            {
                index += 2;
            }
            else if (c == '{')
            {
                var end = template.IndexOf('}', index + 1);
                if (end < 0)
                {
                    break;
                }

                var expression = template.Substring(index + 1, end - index - 1);
                var isMarker = (index > 0 && template[index - 1] == ']' && TryReadClass(template, index, out _, out _))
                    || (isNotAField is not null && isNotAField(expression));
                if (!isMarker)
                {
                    var bar = expression.IndexOf('|', StringComparison.Ordinal);
                    var name = (bar < 0 ? expression : expression[..bar]).Trim();
                    string? width = null;
                    string? align = null;
                    if (widths)
                    {
                        name = SplitWidth(name, out width, out align);
                    }

                    fields.Add(new TemplateField(name, bar >= 0, width, align));
                }

                index = end + 1;
            }
            else
            {
                index++;
            }
        }

        return fields;
    }
}

/// <summary>
///     One piece of a template that <see cref="FieldTemplate.SplitSpans"/> found: the text (still holding its fields) and the
///     class of the character style that covers it.
/// </summary>
/// <param name="Text">The text of the piece, unexpanded.</param>
/// <param name="Class">The class name, or <see langword="null"/> for text outside a span.</param>
internal readonly record struct TemplateSpan(string Text, string? Class);

/// <summary>
///     One field of a template that <see cref="FieldTemplate.FieldNames"/> found.
/// </summary>
/// <param name="Name">The name of the field, trimmed, without the default.</param>
/// <param name="HasDefault">Whether a default follows the name (<c>{name|default}</c>, and <c>{name|}</c> for an empty one).</param>
/// <param name="Width">The text of the width after the colon (<c>{name:60pt}</c>), unchecked; <see langword="null"/> when the field has none or widths were not asked for.</param>
/// <param name="Align">The text of the alignment after the width (<c>{name:60pt:right}</c>), unchecked; <see langword="null"/> when the field has none or widths were not asked for.</param>
internal readonly record struct TemplateField(string Name, bool HasDefault, string? Width = null, string? Align = null);
