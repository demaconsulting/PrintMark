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
internal sealed record SignatoryGroup(string Id, string Key, string Heading, string Empty, bool ShowEmpty);

/// <summary>
///     One column of the signer table.
/// </summary>
/// <param name="Field">
///     What the column shows: <c>signature</c> (an empty line to sign on), <c>date</c> (an empty line to date), or the key
///     of the signer entry in the metadata (<c>name</c>, <c>role</c>, <c>company</c>, or any other).
/// </param>
/// <param name="Header">The text of the column header.</param>
/// <param name="Weight">The relative width of the column.</param>
/// <param name="Align">The alignment of the text of the column.</param>
internal sealed record SignatoryColumn(string Field, string Header, double Weight, TextAlignment Align = TextAlignment.Left)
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
///     The line that a signature or a date is written on.
/// </summary>
/// <param name="Color">The color of the line.</param>
/// <param name="Width">The thickness of the line in points.</param>
/// <param name="Inset">The space between the edge of the cell and the end of the line, in points.</param>
/// <param name="BottomGap">The space between the line and the bottom of the row, in points.</param>
internal sealed record SignatoryLine(Rgb Color, double Width, double Inset, double BottomGap)
{
    /// <summary>
    ///     Gets the default: a dark 0.75 pt line.
    /// </summary>
    public static SignatoryLine Default { get; } = new(new Rgb(0x33, 0x33, 0x33), 0.75, 4, 7);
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
        && Math.Abs(RowHeight - other.RowHeight) < 1e-9
        && GroupHeadingStyle == other.GroupHeadingStyle
        && EmptyStyle == other.EmptyStyle
        && Line == other.Line
        && RepeatHeadings == other.RepeatHeadings
        && Anchors == other.Anchors
        && Fields == other.Fields;

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(SignatoryStyle?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Title);
        hash.Add(Groups.Count);
        hash.Add(Columns.Count);
        hash.Add(RowHeight);
        hash.Add(Anchors);
        hash.Add(Line);
        return hash.ToHashCode();
    }
}

/// <summary>
///     One column of the revision table.
/// </summary>
/// <param name="Field">The key of the revision entry in the metadata (<c>version</c>, <c>date</c>, <c>description</c>, <c>author</c>, or any other).</param>
/// <param name="Header">The text of the column header.</param>
/// <param name="Weight">The relative width of the column.</param>
/// <param name="Align">The alignment of the text of the column.</param>
internal sealed record RevisionColumn(string Field, string Header, double Weight, TextAlignment Align = TextAlignment.Left);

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
