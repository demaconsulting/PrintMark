namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     One group of signers (authors, reviewers, approvers, or any list the document has) with its heading and what to
///     print when nobody is listed.
/// </summary>
/// <param name="Id">The identifier of the group, unique in the theme; parts and layers select groups by it.</param>
/// <param name="Key">The dotted metadata path of the list of signers (<c>author</c>, <c>approver</c>, <c>signers.legal</c>).</param>
/// <param name="Heading">The heading printed above the group.</param>
/// <param name="Empty">The text printed when the group has no signer; a field template such as <c>N/A - {justification|none required}</c>.</param>
/// <param name="ShowEmpty">Whether a group without signers is printed (with the empty text) at all.</param>
/// <param name="ShowHeading">
///     Whether the heading of the group is printed above it: <see langword="true"/> or <see langword="false"/> overrides
///     <see cref="SignatoryStyle.GroupHeadings"/> for this group, and <see langword="null"/> follows the theme. The text of the
///     heading is still the <c>{group}</c> field of the rows when the heading is not printed.
/// </param>
internal sealed record SignatoryGroup(string Id, string Key, string Heading, string Empty, bool ShowEmpty, bool? ShowHeading = null);

/// <summary>
///     One column of the signer table.
/// </summary>
/// <param name="Field">
///     What the column shows: <c>signature</c> (an empty line to sign on), <c>date</c> (an empty line to date), or the key
///     of the signer entry in the metadata (<c>name</c>, <c>role</c>, <c>company</c>, or any other).
/// </param>
/// <param name="Header">The text of the column header.</param>
/// <param name="Weight">The relative width of the column.</param>
/// <param name="Align">
///     The alignment of the text of the column, or <see langword="null"/> when the theme gives none (the <c>align</c> of the
///     style <c>table</c> applies, then left).
/// </param>
internal sealed record SignatoryColumn(string Field, string Header, double Weight, TextAlignment? Align = null)
{
    /// <summary>
    ///     Gets a value indicating whether the column holds a line to write on instead of text.
    /// </summary>
    public bool IsLine => Field is "signature" or "date";
}

/// <summary>
///     The invisible text that an e-signature service (DocuSign) finds to place a signature field: one anchor on the
///     signature line and one on the date line of every signer.
/// </summary>
/// <param name="Enabled">Whether the anchors are written.</param>
/// <param name="Signature">
///     The anchor of the signature line; <c>{n}</c> is the one-based number of the signer in the document, <c>{group}</c>
///     the id of the group, and <c>{index}</c> the one-based place in the group.
/// </param>
/// <param name="Date">The anchor of the date line, or <see langword="null"/> for none.</param>
/// <param name="Color">The color of the anchor text; white by default so that it cannot be seen on paper.</param>
/// <param name="Size">The font size of the anchor text in points.</param>
/// <param name="OffsetX">How far the anchor starts right of the start of the line, in points.</param>
/// <param name="OffsetY">How far the baseline of the anchor is below the top of the line, in points.</param>
internal sealed record AnchorStyle(bool Enabled, string Signature, string? Date, Rgb Color, double Size, double OffsetX, double OffsetY)
{
    /// <summary>
    ///     Gets the default: anchors on, <c>\s{n}\</c> and <c>\d{n}\</c> in white 3 pt text.
    /// </summary>
    public static AnchorStyle Default { get; } = new(true, @"\s{n}\", @"\d{n}\", new Rgb(255, 255, 255), 3, 0, 0);
}

/// <summary>
///     How the signer blocks of a theme are arranged.
/// </summary>
internal enum SignatoryLayout
{
    /// <summary>One table row per signer, with a column for each field (the default).</summary>
    Table,

    /// <summary>One block of text rows per signer, written from row templates with signature and date lines in them.</summary>
    Stacked
}

/// <summary>
///     How a signature or date line of the stacked layout is drawn.
/// </summary>
internal enum SignatoryLineStyle
{
    /// <summary>A drawn rule (a filled thin rectangle, an artifact of the PDF file) just below the baseline of the row (the default).</summary>
    Rule,

    /// <summary>Underscore characters in the font of the row, drawn as an artifact so that assistive technology does not read them.</summary>
    Underscore
}

/// <summary>
///     The line that a signature or a date is written on.
/// </summary>
/// <param name="Color">The color of the line.</param>
/// <param name="Width">The thickness of the line in points.</param>
/// <param name="Inset">The space between the edge of the cell and the end of the line, in points (table layout).</param>
/// <param name="BottomGap">The space between the line and the bottom of the row, in points (table layout).</param>
/// <param name="Style">How the line of the stacked layout is drawn.</param>
/// <param name="Length">The length in points of a line token of a row template that gives no length of its own.</param>
/// <param name="Drop">The distance in points of a drawn rule below the baseline of its row (stacked layout, rule style).</param>
internal sealed record SignatoryLine(
    Rgb Color,
    double Width,
    double Inset,
    double BottomGap,
    SignatoryLineStyle Style = SignatoryLineStyle.Rule,
    double Length = 160,
    double Drop = 1.5)
{
    /// <summary>
    ///     Gets the default: a dark 0.75 pt line.
    /// </summary>
    public static SignatoryLine Default { get; } = new(new Rgb(0x33, 0x33, 0x33), 0.75, 4, 7);
}

/// <summary>
///     Where and how the empty text of a group (printed when nobody is listed) is placed.
/// </summary>
/// <param name="Align">The alignment inside the area, or <see langword="null"/> for the alignment of the empty style.</param>
/// <param name="InsetLeft">How far in points the area starts right of the left edge of the block (or of the first column).</param>
/// <param name="InsetRight">How far in points the area ends left of the right edge of the block (or of the last column).</param>
/// <param name="Columns">
///     The fields of the first and the last column of the area (table layout only), or <see langword="null"/> for the whole
///     width; the stacked layout has no columns and ignores it, as it ignores the inset and the alignment of a group that
///     is laid out by <see cref="SignatoryStyle.EmptyRows"/>.
/// </param>
internal sealed record SignatoryEmptyText(TextAlignment? Align = null, double InsetLeft = 0, double InsetRight = 0, IReadOnlyList<string>? Columns = null)
{
    /// <summary>
    ///     Gets the fields of the first and the last column of the area: a private, read-only copy of the collection that
    ///     was supplied, or <see langword="null"/> for the whole width.
    /// </summary>
    public IReadOnlyList<string>? Columns
    {
        get;
        init => field = ThemeCollections.SnapshotOrNull(value, nameof(Columns));
    } = ThemeCollections.SnapshotOrNull(Columns, nameof(Columns));

    /// <summary>
    ///     Gets the default: the alignment of the empty style across the whole width.
    /// </summary>
    public static SignatoryEmptyText Default { get; } = new();

    /// <summary>
    ///     Determines whether another value is the same, comparing the columns by content.
    /// </summary>
    /// <param name="other">The value to compare with.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(SignatoryEmptyText? other) =>
        other is not null
        && Align == other.Align
        && ThemeCollections.Normalize(InsetLeft) == ThemeCollections.Normalize(other.InsetLeft)
        && ThemeCollections.Normalize(InsetRight) == ThemeCollections.Normalize(other.InsetRight)
        && (Columns is null ? other.Columns is null : other.Columns is not null && Columns.SequenceEqual(other.Columns));

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(SignatoryEmptyText?)"/>: it covers the same values,
    ///     normalized the same way, and the content of the columns.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Align);
        hash.Add(ThemeCollections.Normalize(InsetLeft));
        hash.Add(ThemeCollections.Normalize(InsetRight));
        hash.Add(Columns is null);
        foreach (var column in Columns ?? [])
        {
            hash.Add(column);
        }

        return hash.ToHashCode();
    }
}

/// <summary>
///     Which line a token of a row template of the stacked layout asks for.
/// </summary>
internal enum SignatoryLineKind
{
    /// <summary>The line to sign on (<c>{signature-line}</c>).</summary>
    Signature,

    /// <summary>The line to date on (<c>{date-line}</c>).</summary>
    Date
}

/// <summary>
///     A line token of a row template: <c>{signature-line}</c>, <c>{date-line:44ch}</c>, or <c>{signature-line:120pt}</c>.
/// </summary>
/// <param name="Kind">Which line.</param>
/// <param name="Characters">
///     The length in characters (<c>ch</c>: that many underscores), or <see langword="null"/> when the length is in points.
/// </param>
/// <param name="Points">The length in points, or <see langword="null"/> when the token has no length of its own or it is in characters.</param>
internal sealed record SignatoryLineToken(SignatoryLineKind Kind, int? Characters, double? Points)
{
    /// <summary>
    ///     The most characters that a line may have.
    /// </summary>
    public const int MaxCharacters = 200;

    /// <summary>
    ///     The longest line in points that a token may ask for.
    /// </summary>
    public const double MaxPoints = 2000;

    /// <summary>
    ///     Tries to read the text between the braces of a token as a line token.
    /// </summary>
    /// <remarks>
    ///     The name is <c>signature-line</c> or <c>date-line</c>, optionally followed by a colon and a length: a number with
    ///     <c>ch</c> (characters, 1 to 200), or a number with <c>pt</c>, <c>mm</c>, <c>cm</c>, <c>in</c>, or no unit
    ///     (points, 1 to 2000). Any other text is not a line token.
    /// </remarks>
    /// <param name="expression">The text between the braces. Must not be null.</param>
    /// <param name="token">Receives the token when <paramref name="expression"/> is one.</param>
    /// <param name="problem">Receives what is wrong with the length of a token whose name is right; <see langword="null"/> otherwise.</param>
    /// <returns><see langword="true"/> when the name is a line name (the token is valid when <paramref name="problem"/> is null).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="expression"/> is null.</exception>
    public static bool TryParse(string expression, out SignatoryLineToken? token, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(expression);

        token = null;
        problem = null;
        var colon = expression.IndexOf(':', StringComparison.Ordinal);
        var name = (colon < 0 ? expression : expression[..colon]).Trim();
        var kind = name switch
        {
            "signature-line" => SignatoryLineKind.Signature,
            "date-line" => SignatoryLineKind.Date,
            _ => (SignatoryLineKind?)null
        };
        if (kind is null)
        {
            return false;
        }

        if (colon < 0)
        {
            token = new SignatoryLineToken(kind.Value, null, null);
            return true;
        }

        var length = expression[(colon + 1)..].Trim();
        if (length.EndsWith("ch", StringComparison.Ordinal))
        {
            if (int.TryParse(length[..^2].Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var characters)
                && characters is >= 1 and <= MaxCharacters)
            {
                token = new SignatoryLineToken(kind.Value, characters, null);
                return true;
            }

            problem = $"The length '{length}' of '{{{name}}}' must be a whole number of characters from 1 to {MaxCharacters} followed by ch (for example 44ch).";
            return true;
        }

        if (Length.TryParse(length, out var parsed) && parsed.Unit is not (LengthUnit.Percent or LengthUnit.Em))
        {
            var points = parsed.ToPoints(0);
            if (points is >= 1 and <= MaxPoints)
            {
                token = new SignatoryLineToken(kind.Value, null, points);
                return true;
            }
        }

        problem = $"The length '{length}' of '{{{name}}}' must be from 1pt to {MaxPoints.ToString(System.Globalization.CultureInfo.InvariantCulture)}pt in points, millimeters, centimeters, or inches (such as 120pt or 5cm), or a number of characters such as 44ch.";
        return true;
    }
}

/// <summary>
///     The width of a text field or a gap in a row template of the stacked layout: <c>{group:60pt}</c>,
///     <c>{name:30ch}</c>, <c>{gap:5mm}</c>.
/// </summary>
/// <remarks>
///     The syntax is that of the length of a line token (<see cref="SignatoryLineToken"/>): a number with <c>pt</c>,
///     <c>mm</c>, <c>cm</c>, <c>in</c>, or no unit (points), or a whole number of characters with <c>ch</c>, the width of the
///     digit "0" in the font of the row. <c>em</c> and <c>%</c> are not widths here. A width must be greater than zero and
///     at most <see cref="MaxPoints"/>.
/// </remarks>
/// <param name="Points">The width in points, or <see langword="null"/> when it is in characters.</param>
/// <param name="Characters">The width in characters (<c>ch</c>), or <see langword="null"/> when it is in points.</param>
internal readonly record struct SignatoryRowWidth(double? Points, int? Characters)
{
    /// <summary>
    ///     The most characters that a width may have.
    /// </summary>
    public const int MaxCharacters = SignatoryLineToken.MaxCharacters;

    /// <summary>
    ///     The widest field or gap in points.
    /// </summary>
    public const double MaxPoints = SignatoryLineToken.MaxPoints;

    /// <summary>
    ///     Tries to read the text after the colon of a field or gap as a width.
    /// </summary>
    /// <param name="text">The text (surrounding white space is ignored); <see langword="null"/> is not a width.</param>
    /// <param name="width">Receives the width; the default value when the text is not a width.</param>
    /// <param name="problem">Receives what is wrong with the text; <see langword="null"/> when it is a width.</param>
    /// <returns><see langword="true"/> when the text is a width.</returns>
    public static bool TryParse(string? text, out SignatoryRowWidth width, out string? problem)
    {
        width = default;
        problem = null;
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.EndsWith("ch", StringComparison.Ordinal))
        {
            if (int.TryParse(trimmed[..^2].Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var characters)
                && characters is >= 1 and <= MaxCharacters)
            {
                width = new SignatoryRowWidth(null, characters);
                return true;
            }
        }
        else if (Length.TryParse(trimmed, out var parsed) && parsed.Unit is not (LengthUnit.Percent or LengthUnit.Em))
        {
            var points = parsed.ToPoints(0);
            if (points > 0 && points <= MaxPoints)
            {
                width = new SignatoryRowWidth(points, null);
                return true;
            }
        }

        problem = $"must be more than 0 and at most {MaxPoints.ToString(System.Globalization.CultureInfo.InvariantCulture)}pt in points, millimeters, centimeters, or inches (such as 60pt or 2cm), or a whole number of characters such as 12ch";
        return false;
    }

    /// <summary>
    ///     Gets the width in points.
    /// </summary>
    /// <param name="characterWidth">The width of the digit "0" in the font of the row, in points; what <c>ch</c> counts.</param>
    /// <returns>The width in points.</returns>
    public double ToPoints(double characterWidth) => Points ?? ((Characters ?? 0) * characterWidth);
}

/// <summary>
///     The alignment word after the width of a text field in a row template of the stacked layout:
///     <c>{group:80pt:right}</c>.
/// </summary>
/// <remarks>
///     The word is <c>left</c>, <c>center</c>, or <c>right</c> in lower case (as the <c>align</c> keys of a theme); no word
///     means <c>left</c>. The alignment places the text inside the width of the field, line by line when the text wraps;
///     it needs a width.
/// </remarks>
internal static class SignatoryRowAlign
{
    /// <summary>
    ///     Tries to read the text after the width of a field as an alignment.
    /// </summary>
    /// <param name="text">The text (surrounding white space is ignored); <see langword="null"/> is no alignment given, which is left.</param>
    /// <param name="align">Receives the alignment; left when the text is null or not an alignment.</param>
    /// <param name="problem">Receives what is wrong with the text; <see langword="null"/> when it is an alignment.</param>
    /// <returns><see langword="true"/> when the text is null or an alignment.</returns>
    public static bool TryParse(string? text, out TextAlignment align, out string? problem)
    {
        align = TextAlignment.Left;
        problem = null;
        if (text is null)
        {
            return true;
        }

        switch (text.Trim())
        {
            case "left":
                return true;
            case "center":
                align = TextAlignment.Center;
                return true;
            case "right":
                align = TextAlignment.Right;
                return true;
            default:
                problem = "must be left, center, or right";
                return false;
        }
    }
}

/// <summary>
///     The brace expressions of a row template of the stacked layout that are not fields: the lines
///     (<see cref="SignatoryLineToken"/>) and the gap <c>{gap:60pt}</c>.
/// </summary>
internal static class SignatoryRowToken
{
    /// <summary>
    ///     Tells whether an expression is a gap: the name <c>gap</c> followed by a colon and a width. <c>{gap}</c> without a colon
    ///     is an ordinary field named <c>gap</c>.
    /// </summary>
    /// <param name="expression">The text between the braces. Must not be null.</param>
    /// <param name="widthText">Receives the text after the colon (not yet checked); <see langword="null"/> when it is not a gap.</param>
    /// <returns><see langword="true"/> when the expression is a gap.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="expression"/> is null.</exception>
    public static bool IsGap(string expression, out string? widthText)
    {
        ArgumentNullException.ThrowIfNull(expression);

        widthText = null;
        var colon = expression.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0 || expression[..colon].Trim() != "gap")
        {
            return false;
        }

        widthText = expression[(colon + 1)..].Trim();
        return true;
    }

    /// <summary>
    ///     Tells whether an expression is a line token or a gap, and so not a field.
    /// </summary>
    /// <param name="expression">The text between the braces. Must not be null.</param>
    /// <returns><see langword="true"/> when the expression is a line token (valid or not) or a gap.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="expression"/> is null.</exception>
    public static bool IsNotAField(string expression) =>
        (SignatoryLineToken.TryParse(expression, out var token, out _) && token is not null) || IsGap(expression, out _);
}

/// <summary>
///     The empty PDF signature fields that can be written on the signature lines (off by default).
/// </summary>
/// <param name="Enabled">Whether a signature field is written for each signer.</param>
/// <param name="Name">The name of the field; <c>{n}</c> is the number of the signer, <c>{group}</c> the group id, <c>{index}</c> the place in the group.</param>
/// <param name="Height">The height of the field above the line, in points.</param>
internal sealed record SignatureFieldStyle(bool Enabled, string Name, double Height)
{
    /// <summary>
    ///     Gets the default: no fields.
    /// </summary>
    public static SignatureFieldStyle Default { get; } = new(false, "Signature{n}", 22);
}

/// <summary>
///     How the signatory blocks look and what they contain: the groups, the columns, the lines, and the anchors.
/// </summary>
/// <remarks>
///     The look of the table itself (header fill, borders, padding, text size) is that of <see cref="Theme.EffectiveTable"/>,
///     so signatory tables match the other tables of the document.
/// </remarks>
internal sealed record SignatoryStyle
{
    /// <summary>
    ///     Gets the title of a <c>kind: signatories</c> part when the part gives none.
    /// </summary>
    public string Title { get; init; } = "Signatures";

    /// <summary>
    ///     Gets the groups of signers in document order; the order is also the order of the signer numbers. The style
    ///     keeps its own read-only copy of the collection that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SignatoryGroup> Groups
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Groups), 0);
    } = DefaultGroups;

    /// <summary>
    ///     Gets the columns of the signer table. The style keeps its own read-only copy of the collection that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<SignatoryColumn> Columns
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Columns), 0);
    } = DefaultColumns;

    /// <summary>
    ///     Gets a value indicating whether the table has a header row with the column headers.
    /// </summary>
    public bool ColumnHeaders { get; init; } = true;

    /// <summary>
    ///     Gets the least height of a signer row in points; the row grows when its text wraps.
    /// </summary>
    public double RowHeight { get; init; } = 34;

    /// <summary>
    ///     Gets the name of the style of a group heading.
    /// </summary>
    public string GroupHeadingStyle { get; init; } = "h3";

    /// <summary>
    ///     Gets a value indicating whether the heading of each group is printed above it (and repeated, with the continued
    ///     marker, where the group continues on a following page). A group can override it with
    ///     <see cref="SignatoryGroup.ShowHeading"/>. Turning it off hides only the heading block: the <c>{group}</c> field of
    ///     a stacked row still prints the heading text.
    /// </summary>
    public bool GroupHeadings { get; init; } = true;

    /// <summary>
    ///     Tells whether the heading of a group is printed: the choice of the group, else the choice of the theme.
    /// </summary>
    /// <param name="group">The group. Must not be null.</param>
    /// <returns><see langword="true"/> when the heading block of the group is drawn.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> is null.</exception>
    public bool ShowsHeading(SignatoryGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return group.ShowHeading ?? GroupHeadings;
    }

    /// <summary>
    ///     Gets the name of the style of the empty text of a group.
    /// </summary>
    public string EmptyStyle { get; init; } = "body";

    /// <summary>
    ///     Gets the line that signatures and dates are written on.
    /// </summary>
    public SignatoryLine Line { get; init; } = SignatoryLine.Default;

    /// <summary>
    ///     Gets a value indicating whether the group heading and the column header are repeated on a page that continues a group.
    /// </summary>
    public bool RepeatHeadings { get; init; } = true;

    /// <summary>
    ///     Gets the e-signature anchors.
    /// </summary>
    public AnchorStyle Anchors { get; init; } = AnchorStyle.Default;

    /// <summary>
    ///     Gets the PDF signature fields.
    /// </summary>
    public SignatureFieldStyle Fields { get; init; } = SignatureFieldStyle.Default;

    /// <summary>
    ///     Gets how the signers are arranged: as a table (the default) or as stacked blocks of rows.
    /// </summary>
    public SignatoryLayout Layout { get; init; } = SignatoryLayout.Table;

    /// <summary>
    ///     Gets the row templates of one signer block of the stacked layout (see <see cref="SignatoryLineToken"/> for the line
    ///     tokens). The style keeps its own read-only copy of the collection that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<string> Rows
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Rows), 0);
    } = DefaultRows;

    /// <summary>
    ///     Gets the row templates of the stacked layout for a group that has no signers (see <see cref="Rows"/> for the syntax;
    ///     the extra field <c>{empty}</c> is the empty text of the group), or <see langword="null"/> (the default) when the
    ///     empty text of such a group is one paragraph, as it always was. The table layout ignores it. The style keeps its own
    ///     read-only copy of the collection that was supplied.
    /// </summary>
    public IReadOnlyList<string>? EmptyRows
    {
        get;
        init => field = ThemeCollections.SnapshotOrNull(value, nameof(EmptyRows));
    }

    /// <summary>
    ///     Gets the name of the block style of the rows of the stacked layout.
    /// </summary>
    public string RowStyle { get; init; } = "body";

    /// <summary>
    ///     Gets the space in points between two signer blocks of the stacked layout.
    /// </summary>
    public double SignerGap { get; init; } = 14;

    /// <summary>
    ///     Gets the space in points between two row templates of one signer block in the stacked layout; 0 by default.
    /// </summary>
    public double RowGap { get; init; }

    /// <summary>
    ///     Gets where and how the empty text of a group is placed.
    /// </summary>
    public SignatoryEmptyText EmptyText { get; init; } = SignatoryEmptyText.Default;

    /// <summary>
    ///     Gets the text that marks a heading that continues on a following page: the repeated group heading of a part and
    ///     the heading of the continuation pages of a layer end with it, after a space. An empty text turns the marker off.
    /// </summary>
    public string ContinuedMarker { get; init; } = "(continued)";

    /// <summary>
    ///     Gets the name of the page template of the pages that carry the signers that did not fit a box of a layer, or
    ///     <see langword="null"/> for the content template of the theme.
    /// </summary>
    public string? ContinuationTemplate { get; init; }

    /// <summary>
    ///     The row templates of a theme that says nothing about them: an immutable list that every default style shares.
    /// </summary>
    private static readonly IReadOnlyList<string> DefaultRows = ThemeCollections.Snapshot<string>(
        ["{signature-line} {date-line}", "{name}", "{role}", "{company}"],
        nameof(DefaultRows),
        0);


    /// <summary>
    ///     The groups of a theme that says nothing about them: an immutable list that every default style shares.
    /// </summary>
    private static readonly IReadOnlyList<SignatoryGroup> DefaultGroups = ThemeCollections.Snapshot<SignatoryGroup>(
        [
            new SignatoryGroup("authors", "author", "Authors", "N/A", true),
            new SignatoryGroup("reviewers", "reviewer", "Reviewers", "N/A", false),
            new SignatoryGroup("approvers", "approver", "Approvers", "N/A", true)
        ],
        nameof(DefaultGroups),
        0);

    /// <summary>
    ///     The columns of a theme that says nothing about them: an immutable list that every default style shares.
    /// </summary>
    private static readonly IReadOnlyList<SignatoryColumn> DefaultColumns = ThemeCollections.Snapshot<SignatoryColumn>(
        [
            new SignatoryColumn("name", "Name", 26),
            new SignatoryColumn("role", "Role", 20),
            new SignatoryColumn("company", "Company", 20),
            new SignatoryColumn("signature", "Signature", 24),
            new SignatoryColumn("date", "Date", 10)
        ],
        nameof(DefaultColumns),
        0);

    /// <summary>
    ///     Gets the style that every theme starts from.
    /// </summary>
    public static SignatoryStyle Default { get; } = new();

    /// <summary>
    ///     Determines whether another style has the same values, comparing the lists by content.
    /// </summary>
    /// <param name="other">The style to compare with.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(SignatoryStyle? other) =>
        other is not null
        && Title == other.Title
        && Groups.SequenceEqual(other.Groups)
        && Columns.SequenceEqual(other.Columns)
        && ColumnHeaders == other.ColumnHeaders
        && ThemeCollections.Normalize(RowHeight) == ThemeCollections.Normalize(other.RowHeight)
        && GroupHeadingStyle == other.GroupHeadingStyle
        && GroupHeadings == other.GroupHeadings
        && EmptyStyle == other.EmptyStyle
        && Line == other.Line
        && RepeatHeadings == other.RepeatHeadings
        && Anchors == other.Anchors
        && Fields == other.Fields
        && Layout == other.Layout
        && Rows.SequenceEqual(other.Rows)
        && (EmptyRows is null ? other.EmptyRows is null : other.EmptyRows is not null && EmptyRows.SequenceEqual(other.EmptyRows))
        && RowStyle == other.RowStyle
        && ThemeCollections.Normalize(SignerGap) == ThemeCollections.Normalize(other.SignerGap)
        && ThemeCollections.Normalize(RowGap) == ThemeCollections.Normalize(other.RowGap)
        && EmptyText.Equals(other.EmptyText)
        && ContinuedMarker == other.ContinuedMarker
        && ContinuationTemplate == other.ContinuationTemplate;

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(SignatoryStyle?)"/>: it covers every value that
    ///     the comparison covers, normalized the same way, and the content of the lists.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Title);
        foreach (var group in Groups)
        {
            hash.Add(group);
        }

        foreach (var column in Columns)
        {
            hash.Add(column);
        }

        hash.Add(ColumnHeaders);
        hash.Add(ThemeCollections.Normalize(RowHeight));
        hash.Add(GroupHeadingStyle);
        hash.Add(GroupHeadings);
        hash.Add(EmptyStyle);
        hash.Add(Line);
        hash.Add(RepeatHeadings);
        hash.Add(Anchors);
        hash.Add(Fields);
        hash.Add(Layout);
        foreach (var row in Rows)
        {
            hash.Add(row);
        }

        hash.Add(EmptyRows is null);
        foreach (var row in EmptyRows ?? [])
        {
            hash.Add(row);
        }

        hash.Add(RowStyle);
        hash.Add(ThemeCollections.Normalize(SignerGap));
        hash.Add(ThemeCollections.Normalize(RowGap));
        hash.Add(EmptyText);
        hash.Add(ContinuedMarker);
        hash.Add(ContinuationTemplate);
        return hash.ToHashCode();
    }
}

/// <summary>
///     One column of the revision table.
/// </summary>
/// <param name="Field">The key of the revision entry in the metadata (<c>version</c>, <c>date</c>, <c>description</c>, <c>author</c>, or any other).</param>
/// <param name="Header">The text of the column header.</param>
/// <param name="Weight">The relative width of the column.</param>
/// <param name="Align">
///     The alignment of the text of the column, or <see langword="null"/> when the theme gives none (the <c>align</c> of the
///     style <c>table</c> applies, then left).
/// </param>
internal sealed record RevisionColumn(string Field, string Header, double Weight, TextAlignment? Align = null);

/// <summary>
///     How the revision history of a <c>kind: revisions</c> part looks and what it contains.
/// </summary>
internal sealed record RevisionStyle
{
    /// <summary>
    ///     Gets the title of the part when the part gives none.
    /// </summary>
    public string Title { get; init; } = "Revision History";

    /// <summary>
    ///     Gets the dotted metadata path of the list of revisions.
    /// </summary>
    public string Key { get; init; } = "revisions";

    /// <summary>
    ///     Gets the columns of the table. The style keeps its own read-only copy of the collection that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyList<RevisionColumn> Columns
    {
        get;
        init => field = ThemeCollections.Snapshot(value, nameof(Columns), 0);
    } = DefaultColumns;

    /// <summary>
    ///     Gets the text printed when the document has no revision.
    /// </summary>
    public string Empty { get; init; } = "No revisions recorded.";

    /// <summary>
    ///     Gets a value indicating whether the newest revision (the last one written) is printed first.
    /// </summary>
    public bool NewestFirst { get; init; }


    /// <summary>
    ///     The columns of a theme that says nothing about them: an immutable list that every default style shares.
    /// </summary>
    private static readonly IReadOnlyList<RevisionColumn> DefaultColumns = ThemeCollections.Snapshot<RevisionColumn>(
        [
            new RevisionColumn("version", "Revision", 12),
            new RevisionColumn("date", "Date", 16),
            new RevisionColumn("description", "Description", 52),
            new RevisionColumn("author", "Author", 20)
        ],
        nameof(DefaultColumns),
        0);

    /// <summary>
    ///     Gets the style that every theme starts from.
    /// </summary>
    public static RevisionStyle Default { get; } = new();

    /// <summary>
    ///     Determines whether another style has the same values, comparing the columns by content.
    /// </summary>
    /// <param name="other">The style to compare with.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(RevisionStyle? other) =>
        other is not null
        && Title == other.Title
        && Key == other.Key
        && Columns.SequenceEqual(other.Columns)
        && Empty == other.Empty
        && NewestFirst == other.NewestFirst;

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(RevisionStyle?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode() => HashCode.Combine(Title, Key, Columns.Count, Empty, NewestFirst);
}
