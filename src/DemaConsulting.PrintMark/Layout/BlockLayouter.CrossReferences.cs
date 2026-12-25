using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The part of the block layouter that writes numbered cross-references (<c>@fig:boot</c>): it registers the labels of
///     figures, tables, listings, and headings where their numbers are made, resolves the references against them, and
///     reports what cannot be resolved.
/// </summary>
/// <remarks>
///     <para>
///         <b>Registry seam.</b> Every target that a reference can name registers its label through
///         <see cref="RegisterLabel(LabelKind, string, string, string?, string, string?, int?)"/>; the layouter does it for
///         figures, tables, listings, and headings itself. A feature
///         that makes a new kind of numbered target (the numbered equations of TeX math, <see cref="LabelKind.Equation"/>)
///         calls the same method where it prints the number, with the destination that its row carries (a
///         <see cref="FlowRow.Anchors"/> entry or a navigation mark), and its references then resolve like any other.
///     </para>
///     <para>
///         <b>Runs.</b> A reference to a target further down in the document cannot be resolved while the layout reads the
///         document once. The layouter writes it as a placeholder, remembers it, and says at <see cref="FinishReferences"/>
///         that another run is needed; the paginator then lays the document out again with
///         <see cref="Reset(bool)"/> keeping the labels, and the reference resolves. A reference that asks for the page is
///         resolved with the page labels of the run before (<see cref="SetPageLabels"/>) and asks for another run until
///         they stop changing.
///     </para>
/// </remarks>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     The labels of the targets laid out so far.
    /// </summary>
    private readonly LabelRegistry _labels = new();

    /// <summary>
    ///     A reference that named a label that was not known when it was laid out.
    /// </summary>
    /// <param name="Item">The reference.</param>
    /// <param name="SourceName">The source it is in.</param>
    /// <param name="Line">The line it is on.</param>
    private sealed record PendingReference(ReferenceItem Item, string? SourceName, int? Line);

    /// <summary>
    ///     The references that could not be resolved when they were laid out, in the order met.
    /// </summary>
    private readonly List<PendingReference> _pendingReferences = [];

    /// <summary>
    ///     The labels of targets without a number that were already reported, so that each is reported once.
    /// </summary>
    private readonly HashSet<(LabelKind, string)> _reportedUnnumbered = [];

    /// <summary>
    ///     The labels of the pages that destinations are on, as the run before found them.
    /// </summary>
    private IReadOnlyDictionary<string, string> _pageLabels = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    ///     The number of listing destinations (<c>pm:listing-n</c>) named so far.
    /// </summary>
    private int _listingDestinations;

    /// <summary>
    ///     Whether the run ended with a result that another run would change.
    /// </summary>
    private bool _anotherRun;

    /// <summary>
    ///     Gets the labels of the targets laid out in this run.
    /// </summary>
    public LabelRegistry Labels => _labels;

    /// <summary>
    ///     Gets a value that tells whether a reference of this run asked for the page of its target.
    /// </summary>
    public bool UsesPageReferences { get; private set; }

    /// <summary>
    ///     Gets a value that tells whether the run is to be repeated: a reference looked ahead to a label that is known now,
    ///     or the pages that references name were not the pages of this run.
    /// </summary>
    public bool NeedsAnotherRun => _anotherRun;

    /// <summary>
    ///     Registers the label of a target that a numbered cross-reference can name.
    /// </summary>
    /// <remarks>
    ///     This is the call that a feature makes when it prints the number of a new kind of target (an equation). The label
    ///     is registered once: a second registration of the same kind and name is reported (a warning, an error when the
    ///     project is strict) and refused, and the references go to the first. The number is the text a reference writes
    ///     after the prefix, so it is the number that the target prints without its own decoration (<c>5</c>, not
    ///     <c>(5)</c>).
    /// </remarks>
    /// <param name="kind">What the label names.</param>
    /// <param name="name">The label without its prefix (<c>energy</c> for <c>eq:energy</c>). Must not be null or empty.</param>
    /// <param name="number">The number as a reference writes it; empty for a target that printed none.</param>
    /// <param name="destination">The name of the destination that links go to, or <see langword="null"/> for a target that has none.</param>
    /// <param name="title">The text of the target, which a reference to it writes when it has no number.</param>
    /// <param name="source">The source the target came from, for diagnostics, or <see langword="null"/>.</param>
    /// <param name="line">The line of the target, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the label was registered; <see langword="false"/> when the kind and name were taken.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="name"/> is null or empty.</exception>
    public bool RegisterLabel(LabelKind kind, string name, string number, string? destination, string title = "", string? source = null, int? line = null) =>
        RegisterLabel(new LabelEntry(kind, name, number, destination, title, false, 0, source, line));

    /// <summary>
    ///     Registers a label with all the properties of the target.
    /// </summary>
    /// <param name="entry">The label. Must not be null; its name must not be empty.</param>
    /// <returns><see langword="true"/> when the label was registered; <see langword="false"/> when the kind and name were taken.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="entry"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name of the label is empty.</exception>
    internal bool RegisterLabel(LabelEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrEmpty(entry.Name);

        if (_labels.Register(entry, out var existing))
        {
            return true;
        }

        var where = string.Empty;
        if (existing!.SourceName is not null)
        {
            var at = existing.Line is { } first ? ":" + first.ToString(CultureInfo.InvariantCulture) : string.Empty;
            where = $" (first at {existing.SourceName}{at})";
        }
        _diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Warning,
            DiagnosticCodes.DuplicateLabel,
            $"The label '{entry.Prefix}:{entry.Name}' is used twice{where}; references go to the first.",
            entry.SourceName,
            entry.Line));
        return false;
    }

    /// <summary>
    ///     Gives the layouter the labels of the pages that destinations are on, as the paginator found them in the run that
    ///     ended.
    /// </summary>
    /// <remarks>
    ///     A reference that asks for the page writes the label of the page of its target. The labels that the run used were
    ///     those of the run before, so when a reference asked for a page and the labels are not the ones used, the run
    ///     is to be repeated (<see cref="NeedsAnotherRun"/>).
    /// </remarks>
    /// <param name="labels">The page label of each destination name. Must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="labels"/> is null.</exception>
    public void SetPageLabels(IReadOnlyDictionary<string, string> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);

        if (!UsesPageReferences)
        {
            return;
        }

        var same = labels.Count == _pageLabels.Count && labels.All(pair => _pageLabels.TryGetValue(pair.Key, out var used) && used == pair.Value);
        if (!same)
        {
            _pageLabels = labels;
            _anotherRun = true;
        }
    }

    /// <summary>
    ///     Ends the run of the references: the references that looked ahead and found their label now ask for another run,
    ///     and the references that found no label are reported.
    /// </summary>
    public void FinishReferences()
    {
        var reported = new HashSet<(LabelKind, string)>();
        foreach (var pending in _pendingReferences)
        {
            var item = pending.Item;
            if (_labels.IsCurrent(item.Kind, item.Name))
            {
                _anotherRun = true;
            }
            else if (reported.Add((item.Kind, item.Name)))
            {
                var prefix = LabelRegistry.PrefixOf(item.Kind);
                _diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Warning,
                    DiagnosticCodes.UnknownReference,
                    $"The cross-reference '@{prefix}:{item.Name}' names no label: nothing has the identifier {{#{prefix}:{item.Name}}}; it is written with {CrossReferenceFormatter.Unknown} in place of the number.",
                    pending.SourceName,
                    pending.Line));
            }
        }

        _pendingReferences.Clear();
    }

    /// <summary>
    ///     Forgets the labels, pending references, and listing destinations of the layout, keeping the labels of the run that
    ///     ended as the earlier ones when asked to.
    /// </summary>
    /// <param name="keepLabels">Whether the labels registered so far answer the references of the next run that look ahead, and the page labels are kept.</param>
    private void ResetReferences(bool keepLabels)
    {
        _labels.BeginRun(keepLabels);
        _pendingReferences.Clear();
        _reportedUnnumbered.Clear();
        _listingDestinations = 0;
        _anotherRun = false;
        UsesPageReferences = false;
        if (!keepLabels)
        {
            _pageLabels = new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    /// <summary>
    ///     Gets the name of a label for a kind of target: the written identifier without its prefix.
    /// </summary>
    /// <param name="label">The identifier as written (<c>fig:boot</c>), or <see langword="null"/>.</param>
    /// <param name="kind">The kind of the target that carries the label.</param>
    /// <returns>The name (<c>boot</c>), or <see langword="null"/> when there is no label or it has another prefix.</returns>
    private static string? LabelName(string? label, LabelKind kind)
    {
        var prefix = LabelRegistry.PrefixOf(kind) + ":";
        return label is not null && label.StartsWith(prefix, StringComparison.Ordinal) && label.Length > prefix.Length ? label[prefix.Length..] : null;
    }

    /// <summary>
    ///     Registers the label of a caption (a figure, a table, or a listing).
    /// </summary>
    /// <param name="label">The identifier as written, or <see langword="null"/>.</param>
    /// <param name="kind">The kind of the target.</param>
    /// <param name="counter">The number of the caption; 0 when it took none.</param>
    /// <param name="destination">The destination of the caption, or <see langword="null"/>.</param>
    /// <param name="caption">The caption text, or <see langword="null"/> when there is none.</param>
    /// <param name="block">The block, for diagnostics.</param>
    private void RegisterCaptionLabel(string? label, LabelKind kind, int counter, string? destination, IReadOnlyList<IInline>? caption, Block block)
    {
        if (LabelName(label, kind) is { } name)
        {
            var title = caption is null ? string.Empty : PlainOf(caption);
            RegisterLabel(new LabelEntry(kind, name, counter > 0 ? counter.ToString(CultureInfo.InvariantCulture) : string.Empty, destination, title.Trim(), false, 0, block.SourceName, block.Line));
        }
    }

    /// <summary>
    ///     Registers the label of a heading that has an identifier of the form <c>sec:name</c>.
    /// </summary>
    /// <param name="heading">The heading.</param>
    /// <param name="destination">The destination of the heading.</param>
    /// <param name="number">The number the heading printed, or <see langword="null"/> when it printed none.</param>
    /// <param name="depth">The depth of the heading in the outline.</param>
    /// <param name="title">The plain text of the heading.</param>
    private void RegisterHeadingLabel(Heading heading, string destination, HeadingNumber? number, int depth, string title)
    {
        if (LabelName(heading.Anchor, LabelKind.Section) is { } name)
        {
            RegisterLabel(new LabelEntry(LabelKind.Section, name, number?.Plain ?? string.Empty, destination, title, number?.IsAppendix ?? false, depth, heading.SourceName, heading.Line));
        }
    }

    /// <summary>
    ///     Resolves the references of a cross-reference and writes them as text.
    /// </summary>
    /// <param name="reference">The cross-reference.</param>
    /// <param name="block">The block it is in, for diagnostics, or <see langword="null"/> to resolve without recording anything.</param>
    /// <returns>The pieces of the text.</returns>
    private IReadOnlyList<ReferencePiece> WriteReference(CrossReference reference, Block? block)
    {
        var targets = new List<ReferenceTarget>(reference.Items.Count);
        foreach (var item in reference.Items)
        {
            if (_labels.TryResolve(item.Kind, item.Name, out var entry))
            {
                if (!entry.HasNumber && block is not null && _reportedUnnumbered.Add((item.Kind, item.Name)))
                {
                    _diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning,
                        DiagnosticCodes.LabelWithoutNumber,
                        $"The cross-reference '@{entry.Prefix}:{item.Name}' names a target that has no number (numbering is off for it, or it has no numbered caption); its title is written instead.",
                        block.SourceName,
                        block.Line));
                }

                targets.Add(new ReferenceTarget(item, entry));
            }
            else
            {
                if (block is not null)
                {
                    _pendingReferences.Add(new PendingReference(item, block.SourceName, block.Line));
                }

                targets.Add(new ReferenceTarget(item, null));
            }
        }

        if (block is not null && reference.Items.Any(item => item.Page))
        {
            UsesPageReferences = true;
        }

        return CrossReferenceFormatter.Format(targets, _theme.Markdown.CrossReferences, destination => _pageLabels.TryGetValue(destination!, out var label) ? label : null);
    }

    /// <summary>
    ///     Adds a cross-reference to the items of a line: its text, each number a link to its target.
    /// </summary>
    /// <remarks>
    ///     In the structure each link is a <c>Reference</c> element with a <c>Link</c> inside, like the number of a
    ///     footnote. Inside a link of the text the reference is only text, because a link cannot hold a link.
    /// </remarks>
    /// <param name="reference">The cross-reference.</param>
    /// <param name="style">The style of the text around the reference.</param>
    /// <param name="parent">The structure element of the block that holds the reference.</param>
    /// <param name="block">The block that holds the reference.</param>
    /// <param name="items">The list that receives the items.</param>
    private void AddCrossReference(CrossReference reference, RunStyle style, StructureNode parent, Block block, List<IInlineItem> items)
    {
        var look = _theme.Markdown.CrossReferences;
        foreach (var piece in WriteReference(reference, block))
        {
            var run = style;
            if (piece.Destination is { } destination && look.Link && style.Link is null)
            {
                var holder = new StructureNode(StructureKind.Reference, parent);
                var link = new StructureNode(StructureKind.Link, holder, dest: destination);
                run = style with
                {
                    Color = look.Color ?? _theme.Link.Color,
                    Underline = look.Underline ?? _theme.Link.Underline,
                    Link = link
                };
            }

            AddText(piece.Text, run, block, items);
        }
    }

    /// <summary>
    ///     Gets the plain text of inline content with its cross-references written as they print.
    /// </summary>
    /// <remarks>
    ///     The table of contents, the bookmarks, and the lists show the text of headings and captions, which may hold a
    ///     reference; the text of a reference is the one that the layout writes, not the one that was typed.
    /// </remarks>
    /// <param name="inlines">The inline content.</param>
    /// <returns>The plain text.</returns>
    private string PlainOf(IReadOnlyList<IInline> inlines) =>
        LineBreaker.RemoveBreakHints(string.Concat(inlines.Select(inline => inline switch
        {
            CrossReference reference => CrossReferenceFormatter.ToText(WriteReference(reference, null)),
            Emphasis emphasis => PlainOf(emphasis.Content),
            Strong strong => PlainOf(strong.Content),
            Strikethrough strike => PlainOf(strike.Content),
            Superscript superscript => PlainOf(superscript.Content),
            Subscript subscript => PlainOf(subscript.Content),
            Span span => PlainOf(span.Content),
            Link link => PlainOf(link.Content),
            _ => inline.PlainText
        })));
}
