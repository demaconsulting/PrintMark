using System.Globalization;
using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     One part of a document as the paginator receives it: its identity, the page template it asks for, whether it
///     must start a new page, and its content.
/// </summary>
/// <param name="Id">The identifier of the part.</param>
/// <param name="Index">The zero-based index of the part.</param>
/// <param name="Template">The name of the page template, or <see langword="null"/> for the default of the theme.</param>
/// <param name="StartsNewPage">Whether the part starts on a new page (<c>start: next</c>) instead of following the previous part.</param>
/// <param name="Document">The content of the part.</param>
internal sealed record PartInput(string Id, int Index, string? Template, bool StartsNewPage, Document Document)
{
    /// <summary>
    ///     Gets the kind of the part: content flows from the document, a cover is one page of its template with no content.
    /// </summary>
    public PartKind Kind { get; init; } = PartKind.Content;

    /// <summary>
    ///     Gets the name of the page template of the first page of the part, or <see langword="null"/> for the template of the part.
    /// </summary>
    public string? FirstTemplate { get; init; }

    /// <summary>
    ///     Gets where the part starts; <c>StartsNewPage</c> means <see cref="PartStart.Next"/> when this is <see cref="PartStart.Any"/>.
    /// </summary>
    public PartStart Start { get; init; } = PartStart.Any;

    /// <summary>
    ///     Gets the name of the page run that the part joins.
    /// </summary>
    public string Run { get; init; } = "main";

    /// <summary>
    ///     Gets the title of a generated part (table of contents or list), or <see langword="null"/> for the default.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    ///     Gets the deepest heading level that a table of contents lists, or <see langword="null"/> for the default of the theme.
    /// </summary>
    public int? Depth { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the numbering of the run restarts at this part.
    /// </summary>
    public bool Restart { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the headings of the part take section numbers.
    /// </summary>
    public bool Numbered { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether the headings of the part appear in the generated table of contents; the outline
    ///     of the PDF file, the section numbers, and the links are not affected.
    /// </summary>
    public bool InToc { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether the headings of the part are appendices (lettered A, B, C).
    /// </summary>
    public bool Appendix { get; init; }

    /// <summary>
    ///     Gets the static fields of the part (<c>{part.title}</c>, ...), besides <c>id</c> and <c>index</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string> Fields { get; init; } = new Dictionary<string, string>();

    /// <summary>
    ///     Gets the identifiers of the signatory groups that a signatories part shows, or <see langword="null"/> for all groups.
    /// </summary>
    public IReadOnlyList<string>? Groups { get; init; }

    /// <summary>
    ///     Gets whether a signatories part writes the e-signature anchors, or <see langword="null"/> for the setting of the theme.
    /// </summary>
    public bool? Anchors { get; init; }

    /// <summary>
    ///     Gets whether a signatories part writes PDF signature fields, or <see langword="null"/> for the setting of the theme.
    /// </summary>
    public bool? SignatureFields { get; init; }
}

/// <summary>
///     What the paginator needs to know about the document besides its parts and theme.
/// </summary>
/// <param name="Runs">The page runs by name.</param>
/// <param name="FirstPageSide">The side of the first physical page.</param>
/// <param name="WriteLabels">Whether the layout carries PDF page labels (when the project defines page runs).</param>
internal sealed record LayoutOptions(IReadOnlyDictionary<string, RunSpec> Runs, PageSide FirstPageSide, bool WriteLabels)
{
    /// <summary>
    ///     Gets the defaults: one arabic run <c>main</c>, physical page 1 is a right-hand page, no page labels.
    /// </summary>
    public static LayoutOptions Default { get; } = new(
        new Dictionary<string, RunSpec> { ["main"] = new(PageNumberStyle.Arabic, 1, BlankPolicy.Count) },
        PageSide.Recto,
        false);

    /// <summary>
    ///     Gets the images that the layers draw; <see langword="null"/> for none.
    /// </summary>
    public ImageLibrary? Images { get; init; }

    /// <summary>
    ///     Gets the number of layout passes after which the page numbers of a table of contents are given up as unstable.
    /// </summary>
    public int MaxTocPasses { get; init; } = 5;

    /// <summary>
    ///     Gets the place of the metadata of the document (the front matter of a source, or the <c>metadata</c> key of the
    ///     project or defaults file), which a report of a field with no value names as its file and line; <see langword="null"/>
    ///     when it is not known.
    /// </summary>
    public SourcePlace? MetadataPlace { get; init; }

    /// <summary>
    ///     Gets the token and the progress sink of the compilation that the layout is part of; the default never cancels and
    ///     reports nothing, which is what a layout run on its own uses.
    /// </summary>
    public CompileControl Control { get; init; } = CompileControl.None;
}

/// <summary>
///     Places the rows of a document on pages and adds the page furniture: the entry point of the layout stage.
/// </summary>
/// <remarks>
///     <para>
///         The paginator holds every decision about where pages end: how much room a page has, which rows may be
///         separated, and what repeats on every page. It works in two passes. <b>Pass 1</b> (flow) asks
///         <see cref="BlockLayouter"/> for the rows of each part (the width comes from the page template of the part),
///         joins the parts into one stream of rows, and fills pages top to bottom, recording which heading starts on
///         which page. <b>Pass 2</b> (resolve) gives every page its <see cref="PageIdentity"/>, computes the late fields
///         (<c>{page}</c>, <c>{pages}</c>, <c>{section}</c>, ...) from what pass 1 recorded, places the rows at the
///         position that the side of the page gives the content frame (a mirrored gutter moves it), and paints the header
///         and footer with <see cref="LayerPainters"/>. Pass 1 reads no late field except for the signers that a
///         signatories layer continues: it plans them with the page states of the last pass and flows again until the
///         plan agrees with the final pages.
///     </para>
///     <para>
///         A page break goes as late as possible, but never between a row and the next one when the row asks to stay with
///         it (headings), and never so that a paragraph leaves fewer lines than the theme's orphan and widow settings at
///         the bottom or the top of a page. When no such position exists on a page the rule gives way, so that every row
///         is placed and layout always ends. A part with <c>start: next</c>, a part with another page template than the
///         one before it, and a heading whose style says <c>start: next</c> start a new page.
///     </para>
///     <para>
///         A theme without page templates (the shape of the theme that existed before page templates) is laid out through
///         a template made from its <c>Page</c> and <c>Furniture</c>, so there is one code path. The function is pure: the
///         same input always gives the same layout.
///     </para>
///     <para>
///         A page whose template has a signatories layer may have signers that do not fit the box of the layer. They are
///         put on continuation pages that follow that page, in pass 1b, as pages of the same part and page run, so that
///         they count in the page numbers, the page labels, and the destinations like any other page.
///     </para>
/// </remarks>
internal static partial class Paginator
{
    /// <summary>
    ///     Tolerance in points when testing whether a row still fits, so that rounding cannot push a row that fits
    ///     exactly to the next page.
    /// </summary>
    private const double Tolerance = 0.001;

    /// <summary>
    ///     Tolerance in points when comparing the content widths of the templates of one part.
    /// </summary>
    private const double WidthTolerance = 0.01;

    /// <summary>
    ///     The name of the main page run, the only one in this release.
    /// </summary>
    private const string MainRun = "main";

    /// <summary>
    ///     One row with where it belongs.
    /// </summary>
    /// <remarks>
    ///     <paramref name="Template"/> is the template of the page that this row would start (the first row of a part takes
    ///     the first-page template of the part); <paramref name="StartSide"/> merges the start rule of the part (for its
    ///     first row) with the start rule of the heading style, so both together cause one break and at most one blank page.
    /// </remarks>
    private sealed record Entry(FlowRow Row, PartInput Part, PageTemplate Template, bool ForceBreak, bool FirstOfPart, PageSide? StartSide);

    /// <summary>
    ///     One part with what pass 1 decided about it: the templates, the content width, and the rows of a content or cover
    ///     part (<see langword="null"/> for a generated part, whose rows depend on the page labels).
    /// </summary>
    private sealed record PartPlan(PartInput Part, PageTemplate Template, PageTemplate FirstTemplate, double Width, IReadOnlyList<FlowRow>? Rows, bool IsCover);

    /// <summary>
    ///     One physical page while the layout is being resolved: the rows it holds, the template it uses, and how it is numbered.
    /// </summary>
    private sealed class PageBuild
    {
        /// <summary>
        ///     Gets the entries (rows with where they belong) placed on the page, including the repeated table header; empty for a blank page.
        /// </summary>
        public List<Entry> Rows { get; init; } = [];

        /// <summary>
        ///     Gets the stretches of footnotes that stand at the bottom of the page.
        /// </summary>
        public IReadOnlyList<NotePiece> Notes { get; init; } = [];

        /// <summary>
        ///     Gets the template of the page.
        /// </summary>
        public required PageTemplate Template { get; init; }

        /// <summary>
        ///     Gets the part of the first content of the page, or <see langword="null"/> for an empty document without parts.
        /// </summary>
        public PartInput? Part { get; init; }

        /// <summary>
        ///     Gets the role of the page: the first page of its part, a later page, or an inserted blank page.
        /// </summary>
        public PageRole Role { get; init; }

        /// <summary>
        ///     Gets or sets the name of the page run the page is numbered in.
        /// </summary>
        public string Run { get; set; } = MainRun;

        /// <summary>
        ///     Gets a value indicating whether the numbering of the run starts again at this page.
        /// </summary>
        public bool Restart { get; init; }

        /// <summary>
        ///     Gets a value indicating whether the page is a blank page inserted to bring the next part to its side.
        /// </summary>
        public bool IsBlank { get; init; }

        /// <summary>
        ///     Gets or sets a value indicating whether the page takes a number (a blank page may be left out of the count).
        /// </summary>
        public bool Numbered { get; set; } = true;

        /// <summary>
        ///     Gets or sets the number of the page in its run; meaningful only when <see cref="Numbered"/> is set.
        /// </summary>
        public int Number { get; set; }

        /// <summary>
        ///     Gets or sets the one-based stretch of the run since its last restart that the page belongs to.
        /// </summary>
        public int Segment { get; set; }

        /// <summary>
        ///     Gets or sets what pass 1 planned for the signatories layers of the page (which signers continue on the pages
        ///     after it); empty when nothing was planned or nothing continues.
        /// </summary>
        public string PlannedRollover { get; set; } = string.Empty;

        /// <summary>
        ///     Gets what the page continues when it carries the signers that did not fit the box of a signatories layer;
        ///     <see langword="null"/> for any other page, whose rows stand in the content frame.
        /// </summary>
        public ContinuationFrame? Continuation { get; init; }
    }

    /// <summary>
    ///     What the late fields of a page are: its identity, the pages of its run, the pages of the document, and its section.
    /// </summary>
    /// <param name="Identity">The identity of the page.</param>
    /// <param name="InRun">The number of numbered pages in the stretch of its run.</param>
    /// <param name="Total">The number of physical pages.</param>
    /// <param name="SectionText">The text of the current section.</param>
    /// <param name="SectionNumber">The number of the current section.</param>
    private sealed record PageState(PageIdentity Identity, int InRun, int Total, string SectionText, string SectionNumber);

    /// <summary>
    ///     Works out the identity and the late fields of every page from the pages as they are laid out.
    /// </summary>
    private static List<PageState> StatesOf(List<PageBuild> builds, LayoutOptions options)
    {
        var counted = new Dictionary<(string, int), int>();
        foreach (var build in builds.Where(build => build.Numbered))
        {
            counted[(build.Run, build.Segment)] = counted.GetValueOrDefault((build.Run, build.Segment)) + 1;
        }

        var states = new List<PageState>(builds.Count);
        var section = (Text: string.Empty, Number: string.Empty);
        for (var index = 0; index < builds.Count; index++)
        {
            var build = builds[index];
            var physical = index + 1;
            var label = LabelOf(build, options);
            var identity = new PageIdentity(
                physical,
                SideOf(physical, options.FirstPageSide),
                build.Part?.Id ?? "body",
                build.Part?.Index ?? 0,
                build.Role,
                build.Run,
                build.Number,
                label);

            // The current section is the last level-1 heading that starts on or before this page
            foreach (var mark in build.Rows.Select(entry => entry.Row.Mark).Where(mark => mark is { Level: 1 }))
            {
                section = (mark!.Text, mark.Number ?? string.Empty);
            }

            states.Add(new PageState(identity, counted.GetValueOrDefault((build.Run, build.Segment)), builds.Count, section.Text, section.Number));
        }

        return states;
    }

    /// <summary>
    ///     Makes the field values of a page.
    /// </summary>
    private static PageFieldContext FieldsOf(PageBuild build, PageState state, MetaMap metadata, bool strict, Theme theme, SourcePlace? metadataPlace)
    {
        var part = new Dictionary<string, string>(build.Part?.Fields ?? new Dictionary<string, string>(), StringComparer.Ordinal)
        {
            ["id"] = state.Identity.PartId,
            ["index"] = (state.Identity.PartIndex + 1).ToString(CultureInfo.InvariantCulture)
        };
        return new PageFieldContext(metadata, part, strict, state.Identity, state.InRun, state.Total, state.SectionText, state.SectionNumber, theme.Constants)
        {
            MetadataPlace = metadataPlace,
            TemplateOrigins = theme.TemplateOrigins
        };
    }

    /// <summary>
    ///     Describes which signers continue after a page, for each signatories layer of its template: what pass 1 planned is
    ///     compared with what the final page identity gives, so that a signer is never painted away without a page for it.
    /// </summary>
    private static string RolloverSignature(PageTemplate template, IReadOnlyList<PageLayerPainter.SignatoryRollover> rollovers) =>
        string.Join(
            "|",
            rollovers.Select(rollover => string.Create(
                CultureInfo.InvariantCulture,
                $"{template.Layers.ToList().IndexOf(rollover.Layer)}:{rollover.PlacedAny}:{string.Join(";", rollover.Rest.Groups.Select(group => group.Definition.Id + "=" + string.Join(",", group.Signers.Select(signer => signer.Number))))}")));

    /// <summary>
    ///     Lays a document out as pages with the page template of the theme (or its <c>Page</c> and <c>Furniture</c>).
    /// </summary>
    /// <param name="document">The document to lay out. Must not be null.</param>
    /// <param name="theme">The theme that provides the page geometry and styles. Must not be null.</param>
    /// <param name="fonts">The fonts to measure with. Must not be null.</param>
    /// <param name="title">
    ///     The document title that fills the <c>{title}</c> field of the header and footer. Must not be null; may be empty.
    /// </param>
    /// <returns>The pages (at least one, even for an empty document) and the diagnostics found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static PageLayout Paginate(Document document, Theme theme, FontLibrary fonts, string title)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(title);

        var metadata = MetaMap.Empty.With("title", new MetaScalar(title));
        return Paginate([new PartInput("body", 0, null, false, document)], theme, fonts, metadata);
    }

    /// <summary>
    ///     Lays the parts of a document out as pages.
    /// </summary>
    /// <param name="parts">The content parts in order. Must not be null.</param>
    /// <param name="theme">The theme. Must not be null.</param>
    /// <param name="fonts">The fonts to measure with. Must not be null.</param>
    /// <param name="metadata">The metadata that the static fields of the furniture are filled from. Must not be null.</param>
    /// <param name="strict">Whether a missing field is a warning instead of a note.</param>
    /// <param name="options">The page runs, the side of the first page, and whether page labels are written; <see langword="null"/> for the defaults.</param>
    /// <returns>The pages and the diagnostics found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static PageLayout Paginate(
        IReadOnlyList<PartInput> parts,
        Theme theme,
        FontLibrary fonts,
        MetaMap metadata,
        bool strict = false,
        LayoutOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(metadata);

        options ??= LayoutOptions.Default;
        var layouter = new BlockLayouter(theme, fonts, options.Images, options.Control.Token);

        // A reference to a label further down, or to a page, needs the labels of the run before: the layout is repeated
        // (the same document, so the same numbers) until nothing changes, which for a document without such references
        // is one run
        var limit = Math.Max(options.MaxTocPasses, 3);
        PageLayout layout;
        var run = 0;
        do
        {
            // A run boundary: a cancelled compilation does not start another run of the layout
            options.Control.Check();
            run++;
            layout = PaginateRun(parts, theme, fonts, metadata, strict, options, layouter, run >= limit);
        }
        while (layouter.NeedsAnotherRun && run < limit);

        return layout;
    }

    /// <summary>
    ///     Lays the parts of a document out as pages once, with the labels that the layouter kept from the run before.
    /// </summary>
    /// <param name="parts">The content parts in order.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="fonts">The fonts to measure with.</param>
    /// <param name="metadata">The metadata that the static fields of the furniture are filled from.</param>
    /// <param name="strict">Whether a missing field is a warning instead of a note.</param>
    /// <param name="options">The page runs, the side of the first page, and whether page labels are written.</param>
    /// <param name="layouter">The block layouter of the whole layout, which holds the labels of the earlier runs.</param>
    /// <param name="last">Whether this is the last run that is made, so that a result that has not settled is reported.</param>
    /// <returns>The pages and the diagnostics found.</returns>
    private static PageLayout PaginateRun(
        IReadOnlyList<PartInput> parts,
        Theme theme,
        FontLibrary fonts,
        MetaMap metadata,
        bool strict,
        LayoutOptions options,
        BlockLayouter layouter,
        bool last)
    {
        layouter.Reset(keepLabels: true);
        var diagnostics = new List<Diagnostic>();
        var context = new FurnitureContext(theme, fonts, layouter, diagnostics, options.Images);
        IReadOnlyDictionary<string, PageTemplate> templates = theme.Templates.Count == 0
            ? new Dictionary<string, PageTemplate>(StringComparer.Ordinal) { ["default"] = LegacyTemplate(theme) }
            : theme.Templates;

        // Pass 1: the plan of each part (template, width, and the rows of content and cover parts, laid out once so that
        // section and caption numbers run once); the rows of generated parts follow from the labels of the pages
        var plans = new List<PartPlan>();
        var partNumber = 0;
        foreach (var part in parts)
        {
            // A part boundary: the part is announced (the progress callback may cancel here) before any block of it is laid out
            options.Control.Advance(new CompileProgress(CompilePhase.Layout, part.Id, ++partNumber, parts.Count, 0, 0));
            var template = ChooseTemplate(part, theme, templates, diagnostics);
            var firstTemplate = part.FirstTemplate is null ? template : ChooseNamed(part, part.FirstTemplate, templates, diagnostics);
            var width = template.Margins.Frame(template.Geometry, PageSide.Recto).Width;
            if (Math.Abs(firstTemplate.Margins.Frame(firstTemplate.Geometry, PageSide.Recto).Width - width) > WidthTolerance)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Error,
                    DiagnosticCodes.GeometryMismatch,
                    $"The first-page template '{firstTemplate.Name}' of part '{part.Id}' has another content width than the template '{template.Name}' of the part; the templates of one part must have the same content width (their heights and top and bottom margins may differ).",
                    null,
                    null));
            }

            var isCover = part.Kind is PartKind.Cover or PartKind.BackCover;
            var isGenerated = part.Kind.IsGenerated();
            IReadOnlyList<FlowRow>? rows = null;
            if (isCover)
            {
                rows = [new FlowRow(0, 0, [], false, 0, 1)];
            }
            else if (!isGenerated)
            {
                var partTheme = template.ScopedTheme ?? theme;
                rows = ContinueWith(layouter, partTheme, part, width, ContentHeightOf(template, firstTemplate, context));
                if (part.Kind == PartKind.Signatories)
                {
                    var signatories = partTheme.Signatories;
                    var groups = SignatoryModel.Select(SignatoryModel.Resolve(signatories, FieldTemplate.WithLineBreaks(metadata), diagnostics), part.Groups);
                    rows = layouter.AppendSignatories(new SignatoryRequest(
                        groups,
                        signatories.Columns,
                        width,
                        part.Anchors ?? signatories.Anchors.Enabled,
                        part.Groups is not null,
                        new FieldContext(metadata, part.Fields, strict, partTheme.Constants)
                        {
                            MetadataPlace = options.MetadataPlace,
                            TemplateOrigins = partTheme.TemplateOrigins
                        })
                    {
                        SignatureFields = part.SignatureFields ?? signatories.Fields.Enabled,
                        PageHeight = ContentHeightOf(template, firstTemplate, context)
                    });
                }
            }

            plans.Add(new PartPlan(part, template, firstTemplate, width, rows, isCover));
        }

        layouter.FinishReferences();
        diagnostics.InsertRange(0, layouter.Diagnostics);
        var firstPart = parts.FirstOrDefault(part => !part.Kind.IsGenerated());

        // The page that an empty document needs is the first page of its first part: the first-page template wins
        var emptyTemplate = firstPart is null
            ? ChooseTemplate(null, theme, templates, diagnostics)
            : plans.First(plan => ReferenceEquals(plan.Part, firstPart)).FirstTemplate;

        // The destinations that a generated part can list, in document order; the headings of a part that asks to stay
        // out of the contents are left out here (its figures and tables are still listed), and so is a heading marked as
        // unlisted ({.unlisted}); the outline, the numbering, and the links use other data and are not affected
        var navItems = plans
            .Where(plan => plan.Rows is not null)
            .SelectMany(plan => plan.Rows!.Select(row => row.Nav).OfType<NavMark>().Where(nav => nav.Listed && (plan.Part.InToc || nav.Kind != NavKind.Heading)))
            .ToList();
        var hasGenerated = plans.Any(plan => plan.Part.Kind.IsGenerated());

        // The entries of all parts for the page labels that the generated parts print
        List<Entry> BuildEntries(IReadOnlyDictionary<string, string> labels)
        {
            var entries = new List<Entry>();
            PageTemplate? previous = null;
            var previousWasCover = false;
            var previousWasGenerated = false;
            foreach (var plan in plans)
            {
                var part = plan.Part;
                var template = plan.Template;
                var isGenerated = part.Kind.IsGenerated();
                IReadOnlyList<FlowRow> rows;
                if (plan.Rows is { } fixedRows)
                {
                    rows = fixedRows;
                }
                else
                {
                    var known = layouter.Diagnostics.Count;
                    layouter.UseTheme(template.ScopedTheme ?? theme);
                    rows = layouter.LayoutGenerated(part.Kind, part.Title, part.Depth, navItems, labels, plan.Width);
                    diagnostics.AddRange(layouter.Diagnostics.Skip(known));
                }

                // A cover is one page of its own; so is any part that has a first-page template or a start rule.
                // Consecutive generated parts (a contents page and its lists) follow each other on the same page unless one asks for a new page.
                var followsGenerated = previousWasGenerated && !(isGenerated && part.Start == PartStart.Any && !part.StartsNewPage);
                var startsNew = part.StartsNewPage || part.Start != PartStart.Any || part.FirstTemplate is not null
                    || plan.IsCover || previousWasCover || (isGenerated && !previousWasGenerated) || followsGenerated;
                var partSide = part.Start switch
                {
                    PartStart.Recto => (PageSide?)PageSide.Recto,
                    PartStart.Verso => PageSide.Verso,
                    _ => null
                };
                for (var i = 0; i < rows.Count; i++)
                {
                    // The start rule of the part and that of a heading style on its first row are one rule: one break, at most one blank page
                    var first = i == 0;
                    var side = first ? partSide ?? rows[i].StartSide : rows[i].StartSide;
                    var force = entries.Count > 0
                        && ((first && (startsNew || !ReferenceEquals(previous, template)))
                            || rows[i].StartsPage
                            || rows[i].StartSide is not null);
                    entries.Add(new Entry(rows[i], part, first ? plan.FirstTemplate : template, force, first, side));
                }

                if (rows.Count > 0)
                {
                    previous = template;
                    previousWasCover = plan.IsCover;
                    previousWasGenerated = isGenerated;
                }
            }

            return entries;
        }

        // The page states of the last pass (null in the first): the identity of a page that a layer is planned with. A layer
        // whose condition or text uses a late field ({page}, {pages}, {section}) is planned with the value that the page had
        // the last time round; the passes go on until the plan agrees with what pass 2 paints
        IReadOnlyList<PageState>? hints = null;

        // The pages that carry the signers that did not fit the box of a signatories layer: made in pass 1 so that they
        // count in the numbering, the page labels, and the destinations like any page; pass 2 draws the signers that do
        // fit on the page of the layer from the same plan
        void AddContinuationPages(List<PageBuild> builds)
        {
            var build = builds[^1];
            var template = build.Template;
            if (build.Part is not { } part || !template.Layers.Any(layer => layer is SignatoriesLayer))
            {
                return;
            }

            // The identity of the page is that of the last pass when there is one; else its side and part are known, its label is not
            var physical = builds.Count;
            var side = SideOf(physical, options.FirstPageSide);
            var state = hints is not null && physical <= hints.Count
                ? hints[physical - 1]
                : new PageState(new PageIdentity(physical, side, part.Id, part.Index, build.Role, build.Run, 0, string.Empty), 0, 0, string.Empty, string.Empty);
            var fields = FieldsOf(build, state, metadata, strict, theme, options.MetadataPlace);
            var frame = template.Margins.Frame(template.Geometry, side);
            var planned = new List<Diagnostic>();
            var rollovers = PageLayerPainter.PlanRollover(template, template.Geometry, frame, side, fields, context, planned);
            build.PlannedRollover = RolloverSignature(template, rollovers);

            // What the plan reports (a style that is not defined, a signer entry that cannot be read) is reported once by the
            // layouter, so it is kept here; the same report from pass 2 is a repeat that the callers remove
            diagnostics.AddRange(planned);
            foreach (var rollover in rollovers)
            {
                var layer = rollover.Layer;
                var signatories = rollover.Theme.Signatories;
                var name = layer.ContinuationTemplate ?? signatories.ContinuationTemplate ?? theme.Defaults.ContentTemplate;
                var chosen = ChooseContinuation(name, layer, template, theme, templates, diagnostics);

                // A continuation page never rolls over again: it has no signatories layer of its own, and a layer that was
                // placed against one of them is placed as if it had no relative edge
                var continuation = PageLayerPainter.ForContinuation(chosen);
                var (top, bottom) = ContentArea(continuation, context);
                var marker = signatories.ContinuedMarker;
                var title = layer.Title;
                var continuationTitle = layer.ContinuationTitle ?? (title is { Length: > 0 } && marker.Length > 0 ? title + " " + marker : title);

                // The rows stand in the box of the layer, as on its own page: at its width less the padding, with the vertical
                // padding taken out of the room of the page. A box with no room for a signer on this template (its geometry may
                // differ from that of the page of the layer) falls back to the content frame, without padding and border
                var em = rollover.Theme.Body.Text.Size;
                var box = PageLayerPainter.ContinuationBox(layer, continuation, SideOf(builds.Count + 1, options.FirstPageSide), em);
                var padding = layer.Padding;
                var boxed = box.Width - padding.Left - padding.Right > 0;
                var width = box.Width - padding.Left - padding.Right;
                if (!boxed)
                {
                    width = continuation.Margins.Frame(continuation.Geometry, PageSide.Recto).Width;
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Error,
                        DiagnosticCodes.SignatoryProblem,
                        $"The signatories layer '{layer.Id ?? "(unnamed)"}' has no room for the signers that continue on the page template '{continuation.Name}': its box is {box.Width:0.##} points wide there with {padding.Left + padding.Right:0.##} points of padding, so the signers continue at the width of the content frame without the padding and the border. Widen the box or reduce the padding.",
                        null,
                        null));
                }

                var verticalPadding = boxed ? padding.Top + padding.Bottom : 0;

                // The first of these pages says that it continues the layer only when the layer's own page showed signers; every
                // page after it always does, and repeats the title at its top
                if (rollover.PlacedAny)
                {
                    title = continuationTitle;
                }
                var request = rollover.Rest with
                {
                    Width = width,
                    Title = title,
                    RepeatTitle = continuationTitle,
                    PageHeight = Math.Max(bottom - top - verticalPadding, 1)
                };

                // The blocks are laid out in the styles of the page of the layer, at the width of the box, with
                // the columns of the first page so that the signers look the same
                var known = layouter.Diagnostics.Count;
                layouter.UseTheme(rollover.Theme);
                var layout = layouter.BuildSignatoryLayout(request, 0);
                diagnostics.AddRange(layouter.Diagnostics.Skip(known));
                var entries = layout.Rows.Select(row => new Entry(row, part, continuation, false, false, null)).ToList();

                // The title leaves exactly the space that its style states below it, whether it stands above the box or inside
                // it, and whether the row under it is a signer (which has the larger of that space and the gap between two
                // signers) or a group heading (which has the larger of that space and its own space above), as on every page
                // after this one; the gap is measured from the bottom of the title to the top of that row
                if (layout.TitleRowCount > 0 && entries.Count > layout.TitleRowCount)
                {
                    var under = entries[layout.TitleRowCount];
                    entries[layout.TitleRowCount] = under with { Row = under.Row with { GapBefore = layout.TitleGap } };
                }

                var lead = layout.RepeatTitle.Select(row => new Entry(row, part, continuation, false, false, null)).ToList();
                var splits = SplitIntoPages(
                    entries,
                    entry =>
                    {
                        var (entryTop, entryBottom) = ContentArea(entry.Template, context);
                        return (entryTop + (boxed ? padding.Top : 0), entryBottom - (boxed ? padding.Bottom : 0));
                    },
                    theme.Typography,
                    theme.Markdown.Footnotes,
                    lead,
                    layout.RepeatTitleGap);
                for (var i = 0; i < splits.Count; i++)
                {
                    var split = splits[i];

                    // The title of the layer is the first rows of the first page and the repeated lead of every page after it
                    var titleRows = 0;
                    if (i == 0)
                    {
                        titleRows = Math.Min(layout.TitleRowCount, split.Rows.Count);
                    }
                    else if (lead.Count > 0 && split.Rows.Count > 0 && ReferenceEquals(split.Rows[0], lead[0]))
                    {
                        titleRows = lead.Count;
                    }

                    builds.Add(new PageBuild
                    {
                        Rows = split.Rows,
                        Template = continuation,
                        Part = part,
                        Role = PageRole.Body,
                        Run = build.Run,
                        Continuation = boxed ? new ContinuationFrame(layer, em, titleRows) : null
                    });
                }
            }
        }

        // Pass 1b and 1c: the physical pages and their numbers
        List<PageBuild> BuildPages(List<Entry> entries)
        {
            var pageEntries = SplitIntoPages(entries, entry => ContentArea(entry.Template, context), theme.Typography, theme.Markdown.Footnotes);

            // Pass 1b: the physical pages; a start rule that lands on the wrong side gets a blank page in front of it
            var builds = new List<PageBuild>();
            if (pageEntries.Count == 0)
            {
                builds.Add(new PageBuild { Template = emptyTemplate, Part = firstPart, Role = PageRole.First, Run = firstPart?.Run ?? MainRun });
            }

            var blankReported = false;
            foreach (var split in pageEntries)
            {
                // A page boundary of the first pass: no further page is split off once the compilation is cancelled
                options.Control.Check();
                var rows = split.Rows;
                var head = rows[0];
                if (head.StartSide is { } wanted && SideOf(builds.Count + 1, options.FirstPageSide) != wanted)
                {
                    var before = builds.Count > 0 ? builds[^1] : null;
                    builds.Add(new PageBuild
                    {
                        Template = BlankTemplate(theme, templates, before?.Template ?? head.Template, diagnostics, ref blankReported),
                        Part = before?.Part ?? head.Part,
                        Role = PageRole.Blank,
                        Run = before?.Run ?? head.Part.Run,
                        IsBlank = true
                    });
                }

                builds.Add(new PageBuild
                {
                    Rows = rows,
                    Notes = split.Notes,
                    Template = head.Template,
                    Part = head.Part,
                    Role = head.FirstOfPart ? PageRole.First : PageRole.Body,
                    Run = head.Part.Run,
                    Restart = head.FirstOfPart && head.Part.Restart
                });
                AddContinuationPages(builds);
            }

            // Pass 1c: page numbers by run; the pages of a run (or of the stretch of it since a restart) are counted together
            var next = new Dictionary<string, int>(StringComparer.Ordinal);
            var segment = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var build in builds)
            {
                var spec = RunOf(options, build.Run);
                if (!next.ContainsKey(build.Run) || build.Restart)
                {
                    next[build.Run] = spec.Start;
                    segment[build.Run] = segment.GetValueOrDefault(build.Run) + 1;
                }

                build.Segment = segment[build.Run];
                build.Numbered = !(build.IsBlank && spec.Blanks == BlankPolicy.Skip);
                if (build.Numbered)
                {
                    build.Number = next[build.Run]++;
                }
            }

            return builds;
        }

        // Whether what pass 1 planned for the signatories layers of every page is what the final identity of the page gives:
        // the plan is made with the page states of the last pass, so the two agree once those states are the final ones
        bool RolloversAgree(List<PageBuild> builds, List<PageState> states)
        {
            for (var index = 0; index < builds.Count; index++)
            {
                var build = builds[index];
                var template = build.Template;
                if (!template.Layers.Any(layer => layer is SignatoriesLayer))
                {
                    continue;
                }

                var side = states[index].Identity.Side;
                var fields = FieldsOf(build, states[index], metadata, strict, theme, options.MetadataPlace);
                var frame = template.Margins.Frame(template.Geometry, side);
                var rollovers = PageLayerPainter.PlanRollover(template, template.Geometry, frame, side, fields, context, []);
                if (RolloverSignature(template, rollovers) != build.PlannedRollover)
                {
                    return false;
                }
            }

            return true;
        }

        // Settling: the page labels that a generated part prints depend on how many pages it takes, so the pages are
        // laid out again with the labels of the last pass until the labels stop changing; the signers that continue
        // after a layer depend on the late fields of the page of the layer, so the pages are also laid out again with the
        // page states of the last pass until what was planned for every layer is what the final page paints; a document
        // with neither is laid out once
        var hasRollover = templates.Values.Any(template => template.Layers.Any(layer => layer is SignatoriesLayer));
        var settled = new Dictionary<string, string>(StringComparer.Ordinal);
        List<PageBuild> builds;
        List<PageState> states;
        var pass = 0;
        while (true)
        {
            // A settling pass boundary: another pass of the page layout is not started once the compilation is cancelled
            options.Control.Check();
            pass++;
            builds = BuildPages(BuildEntries(settled));
            states = StatesOf(builds, options);
            var planAgrees = !hasRollover || RolloversAgree(builds, states);
            var printed = settled;
            var labelsStable = true;
            if (hasGenerated)
            {
                printed = LabelsOf(builds, options);
                labelsStable = printed.Count == settled.Count && printed.All(pair => settled.TryGetValue(pair.Key, out var used) && used == pair.Value);
            }

            if (labelsStable && planAgrees)
            {
                break;
            }

            if (pass >= options.MaxTocPasses)
            {
                if (!labelsStable)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Warning,
                        DiagnosticCodes.TableOfContentsUnstable,
                        $"The page numbers of the table of contents did not settle after {options.MaxTocPasses} passes; the numbers of the last pass are printed and some may be off by a page.",
                        null,
                        null));
                }

                if (!planAgrees)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticSeverity.Error,
                        DiagnosticCodes.SignatoryProblem,
                        $"The signers that a signatories layer continues on the following pages did not settle after {options.MaxTocPasses} passes: the layer shows or hides itself, or changes its height, depending on a late field ({{page}}, {{pages}}, {{physical-page}}, {{section}}) of a page whose number it changes itself. Some signers may be missing from the output; do not use a late field in the 'when' condition or the text of a signatories layer that rolls over.",
                        null,
                        null));
                }

                break;
            }

            settled = printed;
            hints = states;
        }

        // The pages that references name are the pages of this run; when they are not the pages the run used, it is repeated
        layouter.SetPageLabels(LabelsOf(builds, options));
        if (last && layouter.NeedsAnotherRun)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.TableOfContentsUnstable,
                "The pages named by cross-references (or the labels they look ahead to) did not settle in the passes that were made; the pages of the last pass are written and some may be off by a page.",
                null,
                null));
        }

        // Pass 2: identity, late fields, position, furniture
        var pages = new List<Page>(builds.Count);
        var labels = new List<PageLabelRange>();
        var outline = new List<OutlineEntry>();
        for (var index = 0; index < builds.Count; index++)
        {
            var build = builds[index];
            var template = build.Template;
            var state = states[index];
            var identity = state.Identity;

            // A page boundary of the second pass: the page is announced (the progress callback may cancel here) before it is placed
            options.Control.Advance(new CompileProgress(
                CompilePhase.Pagination,
                build.Part?.Id,
                build.Part is null ? 0 : build.Part.Index + 1,
                parts.Count,
                identity.PhysicalIndex,
                builds.Count));
            var spec = RunOf(options, build.Run);
            AddLabel(labels, index, build, spec);

            var frame = template.Margins.Frame(template.Geometry, identity.Side);
            var area = ContentArea(template, context);
            var contentRows = build.Rows.Select(entry => entry.Row).ToList();

            // Decoration of the layers goes before and after the content; the furniture follows the content
            var under = new List<PlacedItem>();
            var over = new List<PlacedItem>();

            // The notes of the page stand at the bottom of the content area; the content above them is placed in what is left
            var noteRows = NoteRows(build.Notes, frame.Width, theme.Markdown.Footnotes);
            var noteHeight = noteRows.Count == 0 ? 0 : NotesHeight(build.Notes, theme.Markdown.Footnotes);

            // The rows that continue a signatories layer stand in its box (its left edge plus the padding, inside its border);
            // any other page places its rows in the content frame
            List<PlacedItem> items;
            if (build.Continuation is { } continued)
            {
                items = PlaceContinuation(continued, template, identity.Side, contentRows, area, noteHeight, under, over);
            }
            else
            {
                items = PlaceRows(contentRows, frame.X, area.Top + ValignOffset(template, contentRows, (area.Top, area.Bottom - noteHeight)));
            }

            if (noteRows.Count > 0)
            {
                items.AddRange(PlaceRows(noteRows, frame.X, area.Bottom - noteHeight));
            }

            // Headings are the entries of the outline, in document order
            if (theme.Navigation.Bookmarks.Enabled)
            {
                outline.AddRange(contentRows
                    .Select(row => row.Nav)
                    .Where(nav => nav is { Kind: NavKind.Heading } && nav.Depth <= theme.Navigation.Bookmarks.Depth)
                    .Select(nav => new OutlineEntry(
                        nav!.Label.Length > 0 ? nav.Label + " " + nav.Text : nav.Text,
                        nav.Depth,
                        nav.Dest,
                        nav.Depth <= theme.Navigation.Bookmarks.OpenDepth)));
            }

            var fields = FieldsOf(build, state, metadata, strict, theme, options.MetadataPlace);
            var layers = LayerPainters.Lower(template, identity.Side, identity.Role);

            PageLayerPainter.Paint(template, template.Geometry, frame, identity.Side, fields, context, under, over);
            items.AddRange(LayerPainters.Paint(layers, template, frame, fields, context));
            items.InsertRange(0, under);
            items.AddRange(over);
            pages.Add(new Page(identity.PhysicalIndex, items) { Identity = identity, Geometry = template.Geometry });
        }

        var geometry = builds[0].Template.Geometry;
        var setup = theme.Templates.Count == 0
            ? theme.Page
            : new PageSetup(geometry.Width, geometry.Height, theme.Page.Margins);
        return new PageLayout(setup, pages, RemoveDuplicates(diagnostics)) { Labels = options.WriteLabels ? labels : null, Outline = outline, PartCount = parts.Count };
    }

    /// <summary>
    ///     Gets the label that a page prints for its number (the text of <c>{page}</c>): the number in the style of the run
    ///     with its prefix; empty for a page that takes no number.
    /// </summary>
    private static string LabelOf(PageBuild build, LayoutOptions options)
    {
        var spec = RunOf(options, build.Run);
        return build.Numbered ? (spec.Prefix ?? string.Empty) + PageNumbering.Format(spec.Style, build.Number) : string.Empty;
    }

    /// <summary>
    ///     Collects the label of the page that each destination is on.
    /// </summary>
    private static Dictionary<string, string> LabelsOf(List<PageBuild> builds, LayoutOptions options)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var build in builds)
        {
            var label = LabelOf(build, options);
            foreach (var row in build.Rows.Select(entry => entry.Row))
            {
                if (row.Nav is { } nav)
                {
                    labels[nav.Dest] = label;
                }

                foreach (var anchor in row.Anchors ?? [])
                {
                    labels[anchor] = label;
                }
            }
        }

        return labels;
    }

    /// <summary>
    ///     Lays out the rows of a part with the styles of its template.
    /// </summary>
    private static IReadOnlyList<FlowRow> ContinueWith(BlockLayouter layouter, Theme theme, PartInput part, double width, double contentHeight)
    {
        layouter.UseTheme(theme);
        return layouter.Continue(part.Document, width, part.Numbered, contentHeight, part.Appendix);
    }

    /// <summary>
    ///     Gets the height of the content area of the page templates of a part: the smaller one of the first page and
    ///     the other pages, which limits the height of a figure.
    /// </summary>
    private static double ContentHeightOf(PageTemplate template, PageTemplate firstTemplate, FurnitureContext context)
    {
        var (top, bottom) = ContentArea(template, context);
        var (firstTop, firstBottom) = ContentArea(firstTemplate, context);
        return Math.Max(Math.Min(bottom - top, firstBottom - firstTop), 1);
    }

    /// <summary>
    ///     Computes how far the content of a page is moved down by the <c>valign</c> of its template.
    /// </summary>
    private static double ValignOffset(PageTemplate template, IReadOnlyList<FlowRow> rows, (double Top, double Bottom) area)
    {
        if (template.Content.Valign == ContentValign.Top || rows.Count == 0)
        {
            return 0;
        }

        var used = rows.Select((row, i) => row.Height + (i == 0 ? row.TopSpace : row.GapBefore)).Sum();
        var free = Math.Max(0, area.Bottom - area.Top - used);
        return template.Content.Valign == ContentValign.Middle ? free / 2 : free;
    }

    /// <summary>
    ///     Gets the side of a physical page.
    /// </summary>
    private static PageSide SideOf(int physicalIndex, PageSide firstPageSide) =>
        (physicalIndex % 2 == 1) == (firstPageSide == PageSide.Recto) ? PageSide.Recto : PageSide.Verso;

    /// <summary>
    ///     Gets the page run of a name; a run that the project does not define counts like the default arabic run.
    /// </summary>
    private static RunSpec RunOf(LayoutOptions options, string name) =>
        options.Runs.TryGetValue(name, out var spec) ? spec : LayoutOptions.Default.Runs[MainRun];

    /// <summary>
    ///     Adds the page to the ranges of the PDF page labels: a page continues the range before it when it is the next
    ///     number in the same style and prefix.
    /// </summary>
    private static void AddLabel(List<PageLabelRange> labels, int index, PageBuild build, RunSpec spec)
    {
        PageNumberStyle? style = build.Numbered ? spec.Style : null;
        var prefix = spec.Prefix;
        var number = build.Numbered ? build.Number : 1;
        if (labels.Count > 0)
        {
            var last = labels[^1];
            var count = index - last.StartPageIndex;
            var continues = last.Style == style
                && last.Prefix == prefix
                && (style is null || last.FirstNumber + count == number);
            if (continues)
            {
                return;
            }
        }

        labels.Add(new PageLabelRange(index, style, prefix, number));
    }

    /// <summary>
    ///     Gets the template of an inserted blank page: the one that <c>defaults.blank-template</c> names (or a template
    ///     named <c>blank</c>), else an empty page of the size of the page before it.
    /// </summary>
    private static PageTemplate BlankTemplate(
        Theme theme,
        IReadOnlyDictionary<string, PageTemplate> templates,
        PageTemplate basis,
        List<Diagnostic> diagnostics,
        ref bool reported)
    {
        if (theme.Defaults.BlankTemplate is { } name)
        {
            if (templates.TryGetValue(name, out var named))
            {
                return named;
            }

            if (!reported)
            {
                reported = true;
                diagnostics.Add(new Diagnostic(
                    DiagnosticSeverity.Error,
                    DiagnosticCodes.UnknownTemplate,
                    $"'defaults.blank-template' names the page template '{name}', which the theme does not define; the templates are {string.Join(", ", templates.Keys.OrderBy(key => key, StringComparer.Ordinal))}.",
                    null,
                    null));
            }
        }
        else if (templates.TryGetValue("blank", out var blank))
        {
            return blank;
        }

        return basis with { Name = "blank", Header = null, Footer = null, Layers = [] };
    }

    /// <summary>
    ///     Gets the page template of the continuation pages of a signatories layer by name, reporting a name that the theme
    ///     does not define and using the content template of the theme (or the template of the layer) instead.
    /// </summary>
    private static PageTemplate ChooseContinuation(
        string name,
        SignatoriesLayer layer,
        PageTemplate layerTemplate,
        Theme theme,
        IReadOnlyDictionary<string, PageTemplate> templates,
        List<Diagnostic> diagnostics)
    {
        if (templates.TryGetValue(name, out var found))
        {
            return found;
        }

        diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Error,
            DiagnosticCodes.UnknownTemplate,
            $"The signatories layer '{layer.Id ?? "(unnamed)"}' of the page template '{layerTemplate.Name}' continues on the page template '{name}', which the theme does not define; the templates are {string.Join(", ", templates.Keys.OrderBy(key => key, StringComparer.Ordinal))}.",
            null,
            null));
        if (templates.TryGetValue(theme.Defaults.ContentTemplate, out var content))
        {
            return content;
        }

        return templates.TryGetValue("default", out var fallback) ? fallback : templates.Values.First();
    }

    /// <summary>
    ///     Gets a page template of a part by name, reporting a name that the theme does not define.
    /// </summary>
    private static PageTemplate ChooseNamed(
        PartInput part,
        string name,
        IReadOnlyDictionary<string, PageTemplate> templates,
        List<Diagnostic> diagnostics)
    {
        if (templates.TryGetValue(name, out var found))
        {
            return found;
        }

        diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Error,
            DiagnosticCodes.UnknownTemplate,
            $"The part '{part.Id}' uses the page template '{name}', which the theme does not define; the templates are {string.Join(", ", templates.Keys.OrderBy(key => key, StringComparer.Ordinal))}.",
            null,
            null));
        return templates.TryGetValue("default", out var fallback) ? fallback : templates.Values.First();
    }

    /// <summary>
    ///     Makes the template that stands for the <c>Page</c> and <c>Furniture</c> of a theme without page templates.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The template.</returns>
    private static PageTemplate LegacyTemplate(Theme theme)
    {
        var page = theme.Page;
        var furniture = theme.Furniture;
        var margins = new Margins(
            Length.Points(page.Margins.Top),
            Length.Points(page.Margins.Right),
            Length.Points(page.Margins.Bottom),
            Length.Points(page.Margins.Left),
            Length.Zero,
            false);

        static SlotSet? Slots(RunningText? running)
        {
            if (running is null)
            {
                return null;
            }

            var cell = new SlotCell([running.Template], null);
            var row = running.Alignment switch
            {
                TextAlignment.Center => new SlotRow(null, cell, null),
                TextAlignment.Right => new SlotRow(null, null, cell),
                _ => new SlotRow(cell, null, null)
            };
            return new SlotSet(null, null, row, row, null, false);
        }

        return new PageTemplate(
            "default",
            new PageGeometry(page.Width, page.Height),
            margins,
            new ContentSpec(ContentValign.Top),
            Slots(furniture.Header),
            Slots(furniture.Footer),
            "furn",
            furniture.HeaderDistance,
            furniture.FooterDistance,
            []);
    }

    /// <summary>
    ///     Chooses the page template of a part.
    /// </summary>
    private static PageTemplate ChooseTemplate(
        PartInput? part,
        Theme theme,
        IReadOnlyDictionary<string, PageTemplate> templates,
        List<Diagnostic> diagnostics)
    {
        var isCover = part?.Kind is PartKind.Cover or PartKind.BackCover;
        var name = part?.Template ?? (part?.Kind switch
        {
            PartKind.Cover => theme.Defaults.CoverTemplate,
            PartKind.BackCover => theme.Defaults.BackCoverTemplate,
            PartKind.Toc or PartKind.ListOfFigures or PartKind.ListOfTables => theme.Defaults.TocTemplate,
            _ => theme.Defaults.ContentTemplate
        });
        if (templates.TryGetValue(name, out var found))
        {
            return found;
        }

        // The built-in default names the template 'body'; a theme that defines only 'default' still works
        if (part?.Template is not null)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Error,
                DiagnosticCodes.UnknownTemplate,
                $"The part '{part.Id}' uses the page template '{name}', which the theme does not define; the templates are {string.Join(", ", templates.Keys.OrderBy(key => key, StringComparer.Ordinal))}.",
                null,
                null));
        }

        var fallback = templates.TryGetValue("default", out var standard) ? standard : templates.Values.First();

        // A cover with no template of its own is a page without page furniture (the built-in cover of a later release)
        if (!isCover || part?.Template is not null)
        {
            return fallback;
        }

        var coverName = part!.Kind == PartKind.BackCover ? "back-cover" : "cover";
        return fallback with { Name = coverName, Header = null, Footer = null };
    }

    /// <summary>
    ///     Computes the vertical extent of the content area of a template: the page between its margins, shortened where
    ///     the header or footer (with its rule) would otherwise reach into it.
    /// </summary>
    private static (double Top, double Bottom) ContentArea(PageTemplate template, FurnitureContext context)
    {
        var frame = template.Margins.Frame(template.Geometry, PageSide.Recto);
        var top = frame.Y;
        var bottom = frame.Y + frame.Height;

        if (template.Header is not null)
        {
            top = Math.Max(top, template.HeaderDistance + LayerPainters.ReservedHeight(template.Header, template, context));
        }

        if (template.Footer is not null)
        {
            bottom = Math.Min(bottom, template.Geometry.Height - template.FooterDistance - LayerPainters.ReservedHeight(template.Footer, template, context));
        }

        return (top, bottom);
    }

    /// <summary>
    ///     Decides which rows go on which page, and which footnotes stand at the bottom of each page.
    /// </summary>
    /// <remarks>
    ///     The notes of a page are derived from the rows that the page ends up with: while the page fills, a row is placed
    ///     only when it fits together with its notes (see <c>Paginator.Notes.cs</c>), and once the break is chosen the plan
    ///     that belongs to the last row kept is the plan of the page, so a row that moved to the next page took its notes
    ///     with it. Notes that did not fit carry to the top of the next page; when the document ends with notes that
    ///     carried over, pages that hold only those notes are added.
    /// </remarks>
    private static List<PageSplit> SplitIntoPages(
        IReadOnlyList<Entry> entries,
        Func<Entry, (double Top, double Bottom)> areaOf,
        Typography typography,
        FootnoteStyle notes,
        IReadOnlyList<Entry>? pageLead = null,
        double pageLeadGap = 0)
    {
        var pages = new List<PageSplit>();
        var index = 0;
        IReadOnlyList<NotePiece> carriedIn = [];
        while (index < entries.Count)
        {
            var (top, bottom) = areaOf(entries[index]);
            var available = bottom - top;

            // The first row of a page is always placed, even if it is taller than the page, so that layout progresses;
            // a page that continues a table starts with the repeated header, which takes its room first, and the row
            // that continues the table then stands below it with its own gap (the gap is dropped only at the top of a page)
            var carry = RepeatedHeader(entries, index);

            // Every page after the first starts with the lead (the repeated title of a layer), then what the page repeats; what
            // stands under the lead is exactly the space that the lead leaves below it (the gap that the row had in the list,
            // such as the space between two signers, belongs to a row that has a row above it, and the lead is not one that
            // the row had), so the title is as far from what is under it on every page; the first row of the page is
            // then no longer at the top of it, so the gap takes the place of its top space
            var lead = index > 0 && pageLead is { Count: > 0 } ? pageLead : [];
            var first = entries[index];
            if (lead.Count > 0)
            {
                if (carry.Count > 0)
                {
                    carry[0] = carry[0] with { Row = carry[0].Row with { GapBefore = pageLeadGap } };
                }
                else
                {
                    first = first with { Row = first.Row with { GapBefore = pageLeadGap } };
                }
            }

            var used = lead.Select((entry, i) => entry.Row.Height + (i == 0 ? entry.Row.TopSpace : entry.Row.GapBefore)).Sum()
                + carry.Sum(entry => entry.Row.GapBefore + entry.Row.Height)
                + (carry.Count > 0 || lead.Count > 0 ? first.Row.GapBefore : first.Row.TopSpace)
                + first.Row.Height;

            // The notes of the first row and the notes that carried over take the room under the row, as far as the cap allows
            var cap = notes.MaxHeight * available;
            var plan = StartNotes(carriedIn, first.Row, Math.Min(cap, Math.Max(available - used, 0)), notes, typography, false);
            var plans = new List<NotePlan> { plan };
            var next = index + 1;
            while (next < entries.Count && !entries[next].ForceBreak)
            {
                var usedAfter = used + entries[next].Row.GapBefore + entries[next].Row.Height;
                if (usedAfter > available + Tolerance || AddNotes(plan, entries[next].Row, usedAfter, available, cap, notes) is not { } grown)
                {
                    break;
                }

                plan = grown;
                plans.Add(plan);
                used = usedAfter;
                next++;
            }

            // Rows up to (not including) 'next' fit; move the break earlier if the rules forbid breaking there
            var end = next < entries.Count && !entries[next].ForceBreak ? ChooseBreak(entries, index, next, typography) : next;

            // The notes of the page are those of the rows it keeps
            var kept = plans[end - index - 1];
            pages.Add(new PageSplit([.. lead, .. carry, first, .. entries.Skip(index + 1).Take(end - index - 1)], kept.Pieces));
            carriedIn = kept.Carry;
            index = end;
        }

        // Notes that carried over from the last page stand on pages of their own, which hold no other content
        while (carriedIn.Count > 0)
        {
            var last = entries[^1];
            var (top, bottom) = areaOf(last);
            var available = bottom - top;
            var plan = StartNotes(carriedIn, new FlowRow(0, 0, [], false, 0, 1), Math.Min(notes.MaxHeight * available, available), notes, typography, true);
            var empty = new Entry(new FlowRow(0, 0, [], false, 0, 1), last.Part, last.Template, true, false, null);
            pages.Add(new PageSplit([empty], plan.Pieces));
            carriedIn = plan.Carry;
        }

        return pages;
    }

    /// <summary>
    ///     Makes the entries of the repeated header for a page that starts inside a table.
    /// </summary>
    /// <param name="entries">All entries.</param>
    /// <param name="index">The index of the first entry of the page.</param>
    /// <returns>The artifact copies of the header rows, or none when the page does not continue a table (or the table repeats no header).</returns>
    private static List<Entry> RepeatedHeader(IReadOnlyList<Entry> entries, int index)
    {
        var row = entries[index].Row;
        if (index == 0
            || row.Table is not { RepeatHeader.Count: > 0 } flow
            || row.IsTableHeader
            || !ReferenceEquals(entries[index - 1].Row.Table, flow))
        {
            return [];
        }

        var first = entries[index];
        return flow.RepeatHeader.Select(header => new Entry(header, first.Part, first.Template, false, false, null)).ToList();
    }

    /// <summary>
    ///     Chooses the row at which the next page starts, as late as the rules allow.
    /// </summary>
    private static int ChooseBreak(IReadOnlyList<Entry> entries, int first, int limit, Typography typography)
    {
        for (var candidate = limit; candidate > first; candidate--)
        {
            if (BreakAllowed(entries[candidate - 1].Row, typography))
            {
                return candidate;
            }
        }

        // No allowed break on this page (for example a heading followed by an unbreakable block that is too long):
        // break where the content stops fitting rather than loop or drop content
        return limit;
    }

    /// <summary>
    ///     Determines whether a page may break after a row.
    /// </summary>
    private static bool BreakAllowed(FlowRow row, Typography typography)
    {
        if (row.KeepWithNext)
        {
            return false;
        }

        // A break inside a paragraph (or code block) must leave enough lines on both sides
        var linesAbove = row.GroupLine + 1;
        var linesBelow = row.GroupLineCount - linesAbove;
        return linesBelow == 0 || (linesAbove >= typography.Orphans && linesBelow >= typography.Widows);
    }

    /// <summary>
    ///     Positions the rows of one page and converts them to placed items.
    /// </summary>
    internal static List<PlacedItem> PlaceRows(List<FlowRow> rows, double left, double top)
    {
        var items = new List<PlacedItem>();
        var cursor = top;

        // The text of a table row is drawn cell by cell (not line by line) so that each cell is one element of the
        // structure; the lines of a row are collected here until the row ends
        var pending = new List<(int Order, int Sequence, RowItemAt Item)>();
        TableRowGroup? pendingGroup = null;

        for (var i = 0; i < rows.Count; i++)
        {
            // The space above a row is dropped at the top of a page, where it would only waste room, unless the style of
            // the block keeps it there (keep-space-at-top)
            var row = rows[i];
            var gap = i == 0 ? row.TopSpace : row.GapBefore;
            var rowTop = cursor + gap;

            // A destination marks the top of the row for links and bookmarks; it draws nothing
            if (row.Nav is { } nav && !row.Artifact)
            {
                items.Add(new PlacedDestination(new Area(left, rowTop, 0, row.Height), nav.Dest));
            }

            // The first row of a footnote is where its reference goes to, and the reference in a line is where the note goes back to
            if (!row.Artifact)
            {
                foreach (var anchor in row.Anchors ?? [])
                {
                    items.Add(new PlacedDestination(new Area(left, rowTop, 0, row.Height), anchor));
                }

                foreach (var note in FootnoteBody.Of(row))
                {
                    items.Add(new PlacedDestination(new Area(left, rowTop, 0, row.Height), note.ReferenceDestination));
                }
            }

            if (!ReferenceEquals(row.RowGroup, pendingGroup))
            {
                FlushRowText(items, pending, left);
                pendingGroup = row.RowGroup;
            }

            // Panels and rules go first so that the text of the row is drawn on top of them
            foreach (var item in row.Items)
            {
                switch (item)
                {
                    case RowFill fill:
                        var joins = fill.JoinsPrevious && i > 0;
                        var fillTop = joins ? rowTop - gap : rowTop;
                        items.Add(new PlacedFill(
                            new Area(left + fill.X, fillTop, fill.Width, row.Height + (joins ? gap : 0)),
                            fill.Color));
                        break;
                    case RowRule rule:
                        items.Add(new PlacedRule(new Area(left + rule.X, rowTop, rule.Width, row.Height), rule.Color));
                        break;
                    case RowBox box:
                        items.Add(new PlacedRule(new Area(left + box.X, rowTop + box.Top, box.Width, box.Height), box.Color));
                        break;
                    case RowStem stem:
                        // The hairline bridges the space above the row, except at the top of a page where nothing is above
                        var bridges = stem.JoinsPrevious && i > 0;
                        var stemTop = bridges ? rowTop - gap : rowTop;
                        items.Add(new PlacedRule(new Area(left + stem.X, stemTop, stem.Width, stem.Bottom + (bridges ? gap : 0)), stem.Color));
                        break;
                    case RowImage image when !image.Inline:
                        items.Add(new PlacedImage(new Area(left + image.X, rowTop + image.Top, image.Width, image.Height), image.Image, image.Node, image.Drawing));
                        break;
                }
            }

            // The text of a row is drawn in the order of the row, with the pictures that stand in the lines between the
            // pieces of text, so that the reading order follows the sentence
            foreach (var item in row.Items.Where(item => item is RowText or RowCellAnchor or RowSignatureField or RowImage { Inline: true }))
            {
                var node = item switch
                {
                    RowText text => text.Node,
                    RowSignatureField field => field.Node,
                    RowImage image => image.Node,
                    _ => ((RowCellAnchor)item).Node
                };

                // The element of an equation in a cell is inside the cell, so the cell is the element or its nearest ancestor
                var cells = row.RowGroup?.Cells;
                var order = cells is null ? 0 : IndexOfCell(cells, node);
                pending.Add((order, pending.Count, new RowItemAt(item, rowTop, row.Height, row.Artifact)));
            }

            if (row.RowGroup is null)
            {
                FlushRowText(items, pending, left);
            }

            cursor = rowTop + row.Height;
        }

        FlushRowText(items, pending, left);
        return items;
    }

    /// <summary>
    ///     A line of text or an empty cell of a row, with the position of its row on the page.
    /// </summary>
    private sealed record RowItemAt(IRowItem Item, double RowTop, double RowHeight, bool Artifact);

    /// <summary>
    ///     Finds the cell that a node is the element of or is inside of (the formula of an equation in a cell).
    /// </summary>
    /// <param name="cells">The cell elements of the table row, left to right.</param>
    /// <param name="node">The node of the item, or <see langword="null"/> for a decorative picture.</param>
    /// <returns>The index of the cell; -1 when the node is in none of them.</returns>
    private static int IndexOfCell(IReadOnlyList<StructureNode> cells, StructureNode? node)
    {
        for (var ancestor = node; ancestor is not null; ancestor = ancestor.Parent)
        {
            for (var i = 0; i < cells.Count; i++)
            {
                if (ReferenceEquals(cells[i], ancestor))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    /// <summary>
    ///     Places the collected text of rows: in the order collected, except that lines of one table row go cell by cell.
    /// </summary>
    private static void FlushRowText(List<PlacedItem> items, List<(int Order, int Sequence, RowItemAt Item)> pending, double left)
    {
        foreach (var (_, _, at) in pending.OrderBy(entry => entry.Order).ThenBy(entry => entry.Sequence))
        {
            switch (at.Item)
            {
                case RowText text:
                    AddText(items, text, left, at.RowTop, at.Artifact || text.Decoration);
                    break;
                case RowCellAnchor anchor:
                    items.Add(new PlacedCellAnchor(new Area(left + anchor.X, at.RowTop, anchor.Width, at.RowHeight), anchor.Node));
                    break;
                case RowSignatureField field:
                    items.Add(new PlacedSignatureField(new Area(left + field.X, at.RowTop + field.Top, field.Width, field.Height), field.Name, field.Node));
                    break;
                case RowImage image:
                    // The picture of a repeated header is decoration like its text: drawn as an artifact, with no element and no link
                    items.Add(new PlacedImage(
                        new Area(left + image.X, at.RowTop + image.Top, image.Width, image.Height),
                        image.Image,
                        at.Artifact ? null : image.Node,
                        image.Drawing,
                        at.Artifact ? null : image.Link));
                    break;
            }
        }

        pending.Clear();
    }

    /// <summary>
    ///     Places one line of text and adds the clickable rectangles of its links.
    /// </summary>
    private static void AddText(List<PlacedItem> items, RowText text, double left, double rowTop, bool artifact = false)
    {
        // A blank line (for example an empty line of code) has nothing to draw
        var line = text.Line;
        if (line.Segments.Count == 0)
        {
            return;
        }

        // Lay the segments out from the origin; every space of a justified line carries its share of the extra width
        var runs = new List<PlacedRun>(line.Segments.Count);
        var x = left + text.X;
        foreach (var segment in line.Segments)
        {
            var width = segment.Width + (line.ExtraSpace * segment.Text.Count(c => c == ' '));
            var style = segment.Style;
            runs.Add(new PlacedRun(
                segment.Text,
                style.Face,
                style.Size,
                style.Color,
                x,
                width,
                style.Underline,
                style.Strikethrough,
                style.Background,
                style.Link,
                style.LetterSpacing,
                style.Rise,
                segment.Fragment,
                segment.WordContinues));
            x += width;
        }

        var bounds = new Area(left + text.X, rowTop + text.Top, x - left - text.X, text.Height);
        items.Add(new PlacedText(
            bounds,
            rowTop + text.Top + text.Baseline,
            runs,
            line.ExtraSpace,
            artifact ? ItemRole.Decoration : ItemRole.Content,
            artifact ? null : text.Node));

        // A repeated table header is decoration: its links are not clickable areas
        if (artifact)
        {
            return;
        }

        // One clickable rectangle for each stretch of the line that belongs to the same link
        var start = 0;
        while (start < runs.Count)
        {
            var link = runs[start].Link;
            var end = start + 1;
            while (end < runs.Count && ReferenceEquals(runs[end].Link, link))
            {
                end++;
            }

            if (link is not null)
            {
                var linkLeft = runs[start].X;
                var linkRight = runs[end - 1].X + runs[end - 1].Width;
                items.Add(new PlacedLink(new Area(linkLeft, bounds.Y, linkRight - linkLeft, bounds.Height), link));
            }

            start = end;
        }
    }

    /// <summary>
    ///     Removes repeated diagnostics: the furniture of every page reports the same missing field. A diagnostic is the same
    ///     as another only when it has the same severity, code, message, and place (source and line), so the same problem in
    ///     two places is reported twice, once for each place, and the diagnostics of the furniture (which have no place) are
    ///     reported once.
    /// </summary>
    private static List<Diagnostic> RemoveDuplicates(List<Diagnostic> diagnostics)
    {
        var seen = new HashSet<(DiagnosticSeverity, string, string, string?, int?)>();
        return diagnostics.Where(d => seen.Add((d.Severity, d.Code, d.Message, d.Source, d.Line))).ToList();
    }
}
