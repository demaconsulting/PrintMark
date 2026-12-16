using System.Globalization;
using System.Text;
using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     Types a merged theme tree: the second half of building a theme (see <see cref="ThemeLayers"/> for the first).
/// </summary>
/// <remarks>
///     <para>
///         The binder reads every key it knows, reports a wrong value as <see cref="DiagnosticCodes.ProjectFileProblem"/>
///         (Error), an unknown key as <see cref="DiagnosticCodes.UnknownKey"/> (Warning, with a suggestion), and a key
///         that a later release honors as <see cref="DiagnosticCodes.LaterFeature"/> (Warning, value ignored), so a
///         theme written for a later release still loads. A key that is missing or wrong keeps the value of the built-in
///         theme, so the binder always returns a usable <see cref="Theme"/>.
///     </para>
///     <para>
///         Honored in this release: <c>palette</c>, <c>fonts</c>, <c>typography</c>, <c>heading-numbers</c>,
///         <c>styles</c> (heading, body, code, quote, list, rule, link, furniture, and custom styles, with the
///         <c>text-transform</c> of the text styles and the <c>indent</c> of the table of contents levels),
///         <c>navigation</c> (bookmarks and the table of contents with page numbers on or off and a connector),
///         <c>constants</c> (fixed texts that fields read as <c>{theme.name}</c>),
///         <c>defaults.parts</c>, and <c>page-templates</c> (size, orientation, margins with mirror and gutter, style,
///         header and footer distances, header and footer slot sets with cell boxes, rules, and vertical alignment,
///         <c>content.valign</c> and
///         <c>content: none</c>, template-scoped <c>styles</c>, <c>background</c>, and <c>layers</c> of the kinds rect,
///         image, text, rule, and watermark). Ignored with a warning: <c>content.columns</c> and
///         <c>letter-spacing</c>.
///     </para>
/// </remarks>
internal sealed class ThemeBinder
{
    /// <summary>
    ///     The keys that the root of a theme file may have; any other key is reported as unknown.
    /// </summary>
    private static readonly string[] TopKeys =
        ["printmark-theme", "extends", "name", "palette", "fonts", "constants", "typography", "heading-numbers", "navigation", "signatories", "revisions", "styles", "defaults", "page-templates"];

    /// <summary>
    ///     The keys of a text style: font, size, color, line height, bold, and italic.
    /// </summary>
    private static readonly string[] TextKeys = ["font", "size", "color", "line-height", "bold", "italic"];

    /// <summary>
    ///     The keys of a block style: the text keys plus spacing, alignment, page-start, and letter keys.
    /// </summary>
    private static readonly string[] BlockKeys =
        [.. TextKeys, "space-before", "space-after", "align", "keep-with-next", "start", "letter-spacing", "text-transform"];

    /// <summary>
    ///     The keys of a page template; any other key is reported as unknown.
    /// </summary>
    private static readonly string[] TemplateKeys =
        ["inherits", "size", "orientation", "margins", "style", "header-distance", "footer-distance", "content", "header", "footer", "background", "styles", "layers"];

    /// <summary>
    ///     The keys of a header or footer: its style, rule, the vertical alignment of its cells, and the rows and cells.
    /// </summary>
    private static readonly string[] SlotKeys = ["style", "rule", "valign", "inset", "all", "odd", "even", "first", "left", "center", "right"];

    /// <summary>
    ///     The keys of a header or footer row: the three cells and the vertical alignment of the cells of the row.
    /// </summary>
    private static readonly string[] RowKeys = ["left", "center", "right", "valign"];

    /// <summary>
    ///     The keys of one cell of a header or footer row.
    /// </summary>
    private static readonly string[] CellKeys = ["text", "style", "box", "rule", "valign", "align"];

    /// <summary>
    ///     The word that makes a page template take the header or footer of the template it inherits, ignoring a
    ///     <c>none</c> that a lower theme layer wrote for the same template.
    /// </summary>
    private const string Inherit = "inherit";

    /// <summary>
    ///     The names of the six heading styles, in level order.
    /// </summary>
    private static readonly string[] HeadingNames = ["h1", "h2", "h3", "h4", "h5", "h6"];

    /// <summary>
    ///     The names of the table-of-contents styles: the title and one for each of the six levels.
    /// </summary>
    private static readonly string[] TocStyleNames = ["toc-title", "toc-1", "toc-2", "toc-3", "toc-4", "toc-5", "toc-6"];

    /// <summary>
    ///     Receives every problem found while the theme is read.
    /// </summary>
    private readonly List<Diagnostic> _diagnostics;

    /// <summary>
    ///     Reads typed values from the YAML tree and reports values of the wrong shape or an unknown key.
    /// </summary>
    private readonly YamlBinder _binder;

    /// <summary>
    ///     The colors of the <c>palette</c> section by name, for <c>$name</c> references.
    /// </summary>
    private readonly Dictionary<string, Rgb> _palette = new(StringComparer.Ordinal);

    /// <summary>
    ///     The custom font families the theme declares, by name without regard to case.
    /// </summary>
    private readonly Dictionary<string, FontSpec> _fonts = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     The built-in theme: every value that the theme file does not give comes from it.
    /// </summary>
    private readonly Theme _baseline = BuiltInTheme.Create(PageSize.Letter);

    /// <summary>
    ///     Initializes a new instance of the <see cref="ThemeBinder"/> class.
    /// </summary>
    /// <param name="diagnostics">Receives the problems.</param>
    private ThemeBinder(List<Diagnostic> diagnostics)
    {
        _diagnostics = diagnostics;
        _binder = new YamlBinder(diagnostics);
    }

    /// <summary>
    ///     Types a merged theme tree.
    /// </summary>
    /// <param name="tree">The merged tree.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <returns>The theme.</returns>
    public static Theme Bind(YamlMap tree, List<Diagnostic> diagnostics)
    {
        // A template that inherits another one binds the layers of its parent again, so a problem is found once per child
        var start = diagnostics.Count;
        var theme = new ThemeBinder(diagnostics).BindRoot(tree);
        var added = diagnostics.Skip(start).Distinct().ToList();
        diagnostics.RemoveRange(start, diagnostics.Count - start);
        diagnostics.AddRange(added);
        return theme;
    }

    /// <summary>
    ///     Binds the root of a theme file: reads each section over the built-in baseline and reports problems.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The bound theme.</returns>
    private Theme BindRoot(YamlMap root)
    {
        _binder.CheckKeys(root, TopKeys, "the theme");
        ReadPalette(root);
        ReadFonts(root);
        var constants = ReadConstants(root);
        var typography = ReadTypography(root);
        var numbering = ReadHeadingNumbers(root);
        var navigation = ReadNavigation(root);
        var signatories = ReadSignatories(root);
        var revisions = ReadRevisions(root);

        var styles = root.Find("styles")?.Value is { } stylesNode ? _binder.AsMap(stylesNode, "'styles'") : null;
        var theme = _baseline with { Typography = typography, HeadingNumbers = numbering, NumberHeadings = numbering.Enabled, Navigation = navigation, Signatories = signatories, Revisions = revisions, Constants = constants, Fonts = new Dictionary<string, FontSpec>(_fonts, StringComparer.OrdinalIgnoreCase) };
        theme = ReadStyles(theme, styles);
        if (typography.Justify)
        {
            theme = theme with { Body = theme.Body with { Alignment = TextAlignment.Justify } };
        }

        var defaults = ReadDefaults(root);
        var templates = ReadTemplates(root, out var pageSetup, out var furniture, theme);
        return theme with
        {
            Defaults = defaults,
            Templates = templates,
            Page = pageSetup ?? theme.Page,
            Furniture = furniture ?? theme.Furniture
        };
    }

    /// <summary>
    ///     Reads the <c>palette</c> section into the palette used by color references.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    private void ReadPalette(YamlMap root)
    {
        if (root.Find("palette")?.Value is not { } node || _binder.AsMap(node, "'palette'") is not { } map)
        {
            return;
        }

        foreach (var entry in map.Entries)
        {
            if (entry.Value is YamlScalar scalar && TryHex(scalar.Value, out var color))
            {
                _palette[entry.Key] = color;
            }
            else
            {
                _binder.Error(entry.Value, $"The palette color '{entry.Key}' must be written as #RRGGBB.");
            }
        }
    }

    /// <summary>
    ///     Reads the <c>fonts</c> section: the custom families and their font files.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    private void ReadFonts(YamlMap root)
    {
        if (root.Find("fonts")?.Value is not { } node || _binder.AsMap(node, "'fonts'") is not { } map)
        {
            return;
        }

        foreach (var family in map.Entries)
        {
            if (_binder.AsMap(family.Value, $"The font '{family.Key}'") is not { } faces)
            {
                continue;
            }

            _binder.CheckKeys(faces, ["regular", "bold", "italic", "bold-italic"], $"the font '{family.Key}'");
            string? Face(string key) => faces.Find(key) is { } entry ? _binder.AsText(entry.Value, $"'{key}' of the font '{family.Key}'") : null;
            var regular = Face("regular");
            if (regular is null)
            {
                if (faces.Find("regular") is null)
                {
                    _binder.Error(faces, $"The font '{family.Key}' needs a 'regular' face.");
                }

                continue;
            }

            _fonts[family.Key] = new FontSpec(family.Key, regular, Face("bold"), Face("italic"), Face("bold-italic"));
        }
    }

    /// <summary>
    ///     Reads the <c>constants</c> section: fixed texts that field templates read as <c>{theme.name}</c>.
    /// </summary>
    /// <remarks>
    ///     A scalar is the text of the constant (the plain word <c>none</c> is a deliberately empty constant); a nested map
    ///     or list is flattened to dotted names, the way the metadata paths of a document are written. Every name must
    ///     start with a letter or digit and consist of letters, digits, <c>-</c>, and <c>_</c>. A bad name is reported
    ///     and its entry is left out.
    /// </remarks>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The constants by dotted name; empty when there are none.</returns>
    private Dictionary<string, string> ReadConstants(YamlMap root)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.Find("constants")?.Value is not { } node
            || node is YamlScalar { IsNone: true }
            || _binder.AsMap(node, "'constants'") is not { } map)
        {
            return result;
        }

        FlattenConstants(map, string.Empty, result);
        return result;
    }

    /// <summary>
    ///     Flattens the entries of a map or list of constants into dotted names.
    /// </summary>
    /// <param name="node">The map or list.</param>
    /// <param name="prefix">The dotted name of the node with a trailing dot, or empty at the top.</param>
    /// <param name="result">Receives the constants.</param>
    private void FlattenConstants(YamlNode node, string prefix, Dictionary<string, string> result)
    {
        IEnumerable<(string Name, YamlNode Value)> children = node switch
        {
            YamlMap map => map.Entries.Select(entry => (entry.Key, entry.Value)),
            YamlSequence sequence => sequence.Items.Select((item, index) => (index.ToString(CultureInfo.InvariantCulture), item)),
            _ => []
        };

        foreach (var (name, value) in children)
        {
            if (!IsConstantName(name))
            {
                _binder.Error(value, $"The constant name '{name}' is not valid; use letters, digits, '-', and '_', starting with a letter or digit.");
                continue;
            }

            if (value is YamlScalar scalar)
            {
                result[prefix + name] = scalar.IsNone ? string.Empty : scalar.Value;
            }
            else
            {
                FlattenConstants(value, prefix + name + ".", result);
            }
        }
    }

    /// <summary>
    ///     Determines whether a name is valid for a theme constant.
    /// </summary>
    /// <param name="name">The name, one segment of a dotted name.</param>
    /// <returns><see langword="true"/> when the name is made of letters, digits, '-', and '_' and starts with a letter or digit.</returns>
    private static bool IsConstantName(string name) =>
        name.Length > 0
        && char.IsAsciiLetterOrDigit(name[0])
        && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>
    ///     Reads the typography switches: kerning, justification, widows, and orphans.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The typography.</returns>
    private Typography ReadTypography(YamlMap root)
    {
        var result = Typography.Default;
        if (root.Find("typography")?.Value is not { } node || _binder.AsMap(node, "'typography'") is not { } map)
        {
            return result;
        }

        _binder.CheckKeys(map, ["kerning", "justify", "widows", "orphans"], "'typography'");
        return new Typography(
            map.Find("kerning") is { } kerning ? _binder.AsBool(kerning.Value, "'kerning'") ?? result.Kerning : result.Kerning,
            map.Find("justify") is { } justify ? _binder.AsBool(justify.Value, "'justify'") ?? result.Justify : result.Justify,
            map.Find("widows") is { } widows ? _binder.AsInt(widows.Value, "'widows'", 1, 10) ?? result.Widows : result.Widows,
            map.Find("orphans") is { } orphans ? _binder.AsInt(orphans.Value, "'orphans'", 1, 10) ?? result.Orphans : result.Orphans);
    }

    /// <summary>
    ///     Reads how headings are numbered.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The numbering.</returns>
    private HeadingNumbering ReadHeadingNumbers(YamlMap root)
    {
        var result = HeadingNumbering.Default;
        if (root.Find("heading-numbers")?.Value is not { } node || _binder.AsMap(node, "'heading-numbers'") is not { } map)
        {
            return result;
        }

        _binder.CheckKeys(map, ["format", "depth", "enabled"], "'heading-numbers'");
        return new HeadingNumbering(
            map.Find("enabled") is { } enabled ? _binder.AsBool(enabled.Value, "'enabled'") ?? result.Enabled : result.Enabled,
            map.Find("format") is { } format ? _binder.AsText(format.Value, "'format'") ?? result.Format : result.Format,
            map.Find("depth") is { } depth ? _binder.AsInt(depth.Value, "'depth'", 1, 6) ?? result.Depth : result.Depth);
    }

    /// <summary>
    ///     Reads the navigation section: the outline (bookmarks) of the PDF file.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The navigation style.</returns>
    private NavigationStyle ReadNavigation(YamlMap root)
    {
        var result = NavigationStyle.Default;
        if (root.Find("navigation")?.Value is not { } node || _binder.AsMap(node, "'navigation'") is not { } map)
        {
            return result;
        }

        _binder.CheckKeys(map, ["bookmarks", "toc"], "'navigation'");
        var baseline = result.Bookmarks;
        if (map.Find("bookmarks")?.Value is { } bookmarksNode && _binder.AsMap(bookmarksNode, "'navigation.bookmarks'") is { } bookmarks)
        {
            _binder.CheckKeys(bookmarks, ["enabled", "depth", "open-depth"], "'navigation.bookmarks'");
            result = result with
            {
                Bookmarks = new BookmarkStyle(
                    bookmarks.Find("enabled") is { } enabled ? _binder.AsBool(enabled.Value, "'enabled'") ?? baseline.Enabled : baseline.Enabled,
                    bookmarks.Find("depth") is { } depth ? _binder.AsInt(depth.Value, "'depth'", 1, 6) ?? baseline.Depth : baseline.Depth,
                    bookmarks.Find("open-depth") is { } open ? _binder.AsInt(open.Value, "'open-depth'", 0, 6) ?? baseline.OpenDepth : baseline.OpenDepth)
            };
        }

        if (map.Find("toc")?.Value is { } tocNode && _binder.AsMap(tocNode, "'navigation.toc'") is { } toc)
        {
            _binder.CheckKeys(toc, ["depth", "leader", "indent", "page-gap", "title", "page-numbers", "connector"], "'navigation.toc'");
            var start = result.Toc;
            var leader = start.Leader;
            if (toc.Find("leader") is { } leaderEntry && _binder.AsText(leaderEntry.Value, "'leader'") is { } leaderText)
            {
                if (leaderText.Length == 1 && !char.IsControl(leaderText[0]))
                {
                    leader = leaderText;
                }
                else
                {
                    _binder.Error(leaderEntry.Value, "'leader' must be one printable character, such as '.' (a space for no leader).");
                }
            }

            result = result with
            {
                Toc = new TocStyle(
                    toc.Find("depth") is { } tocDepth ? _binder.AsInt(tocDepth.Value, "'depth'", 1, 6) ?? start.Depth : start.Depth,
                    leader,
                    toc.Find("indent") is { } indent ? Number(indent.Value, "'indent'", 0, 200) ?? start.Indent : start.Indent,
                    toc.Find("page-gap") is { } gap ? Number(gap.Value, "'page-gap'", 0, 200) ?? start.PageGap : start.PageGap,
                    toc.Find("title") is { } title ? _binder.AsText(title.Value, "'title'") ?? start.Title : start.Title,
                    toc.Find("page-numbers") is { } numbers ? _binder.AsBool(numbers.Value, "'page-numbers'") ?? start.PageNumbers : start.PageNumbers,
                    toc.Find("connector") is { } connector ? ReadTocConnector(connector.Value, start.Connector) : start.Connector)
            };
        }

        return result;
    }

    /// <summary>
    ///     The keys of the <c>connector</c> of the table of contents.
    /// </summary>
    private static readonly string[] ConnectorKeys = ["glyph", "color", "levels"];

    /// <summary>
    ///     Reads the <c>connector</c> of the table of contents: <c>none</c>, or a map with a glyph, a color, and the levels
    ///     that get the glyph.
    /// </summary>
    /// <remarks>
    ///     A map without a glyph, a glyph of more or fewer than one printable character, a color that is not one, an empty
    ///     list of levels, and a level outside 1 to 6 are each reported with file and line (every wrong member is reported),
    ///     and the connector that was in effect stays.
    /// </remarks>
    /// <param name="node">The value of the key.</param>
    /// <param name="fallback">The connector that is kept when the value is wrong.</param>
    /// <returns>The connector, or <see langword="null"/> for none.</returns>
    private TocConnector? ReadTocConnector(YamlNode node, TocConnector? fallback)
    {
        if (node is YamlScalar { IsNone: true })
        {
            return null;
        }

        if (_binder.AsMap(node, "'connector'") is not { } map)
        {
            return fallback;
        }

        _binder.CheckKeys(map, ConnectorKeys, "'navigation.toc.connector'");

        // Every member is checked before the fallback is chosen, so that a connector with several wrong members reports each
        var valid = true;
        var glyph = ReadConnectorGlyph(map);
        if (glyph is null)
        {
            valid = false;
        }

        var color = map.Find("color") is { } colorEntry ? Color(colorEntry.Value, "'color'") : null;
        if (map.Find("color") is not null && color is null)
        {
            valid = false;
        }

        IReadOnlyList<int> levels = TocConnector.DefaultLevels;
        if (map.Find("levels") is { } levelsEntry)
        {
            if (ReadConnectorLevels(levelsEntry.Value) is { } read)
            {
                levels = read;
            }
            else
            {
                valid = false;
            }
        }

        return valid ? new TocConnector(glyph!, color, levels) : fallback;
    }

    /// <summary>
    ///     Reads the glyph of a connector: one printable character.
    /// </summary>
    /// <param name="map">The map of the connector.</param>
    /// <returns>The glyph, or <see langword="null"/> after a problem was reported.</returns>
    private string? ReadConnectorGlyph(YamlMap map)
    {
        if (map.Find("glyph") is not { } glyphEntry)
        {
            _binder.Error(map, "'connector' needs a 'glyph' of one printable character, or the word none for no connector.");
            return null;
        }

        if (_binder.AsText(glyphEntry.Value, "'glyph'") is not { } glyph)
        {
            return null;
        }

        // One printable character: a surrogate pair is one character (one code point) too
        var characters = glyph.EnumerateRunes().ToList();
        if (characters.Count != 1 || Rune.IsControl(characters[0]) || Rune.IsWhiteSpace(characters[0]))
        {
            _binder.Error(glyphEntry.Value, "'glyph' must be one printable character, such as '└'.");
            return null;
        }

        return glyph;
    }

    /// <summary>
    ///     Reads the levels of a connector: the word <c>all</c>, one level, or a list of levels, each 1 through 6.
    /// </summary>
    /// <param name="node">The value of the key.</param>
    /// <returns>The levels in ascending order without duplicates, or <see langword="null"/> after a problem was reported.</returns>
    private List<int>? ReadConnectorLevels(YamlNode node)
    {
        if (node is YamlScalar { IsPlain: true, Value: "all" })
        {
            return [1, 2, 3, 4, 5, 6];
        }

        var items = node is YamlSequence sequence ? sequence.Items : [node];
        if (items.Count == 0)
        {
            _binder.Error(node, "'levels' needs at least one level from 1 to 6, a list of levels, or the word all.");
            return null;
        }

        // Every item is checked, so that each wrong level is reported
        var levels = new List<int>();
        var valid = true;
        foreach (var item in items)
        {
            if (_binder.AsInt(item, "A level of 'levels'", 1, Theme.HeadingLevels) is { } level)
            {
                levels.Add(level);
            }
            else
            {
                valid = false;
            }
        }

        return valid ? [.. levels.Distinct().Order()] : null;
    }

    /// <summary>
    ///     The keys of the <c>signatories</c> section.
    /// </summary>
    private static readonly string[] SignatoryKeys =
        ["title", "groups", "columns", "column-headers", "row-height", "group-heading-style", "empty-style", "line", "repeat-headings", "anchors", "signature-fields"];

    /// <summary>
    ///     Reads the <c>signatories</c> section: groups, columns, lines, anchors, and signature fields.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The signatory style.</returns>
    private SignatoryStyle ReadSignatories(YamlMap root)
    {
        var result = SignatoryStyle.Default;
        if (root.Find("signatories")?.Value is not { } node || _binder.AsMap(node, "'signatories'") is not { } map)
        {
            return result;
        }

        _binder.CheckKeys(map, SignatoryKeys, "'signatories'");
        var groups = map.Find("groups") is { } groupsEntry ? ReadSignatoryGroups(groupsEntry.Value) : null;
        var columns = map.Find("columns") is { } columnsEntry ? ReadColumns(columnsEntry.Value, "'signatories.columns'") : null;
        return result with
        {
            Title = map.Find("title") is { } title ? _binder.AsText(title.Value, "'title'") ?? result.Title : result.Title,
            Groups = groups ?? result.Groups,
            Columns = columns?.Select(column => new SignatoryColumn(column.Field, column.Header, column.Weight, column.Align)).ToArray() ?? result.Columns,
            ColumnHeaders = map.Find("column-headers") is { } headers ? _binder.AsBool(headers.Value, "'column-headers'") ?? result.ColumnHeaders : result.ColumnHeaders,
            RowHeight = map.Find("row-height") is { } height ? Number(height.Value, "'row-height'", 1, 400) ?? result.RowHeight : result.RowHeight,
            GroupHeadingStyle = map.Find("group-heading-style") is { } headingStyle ? _binder.AsText(headingStyle.Value, "'group-heading-style'") ?? result.GroupHeadingStyle : result.GroupHeadingStyle,
            EmptyStyle = map.Find("empty-style") is { } emptyStyle ? _binder.AsText(emptyStyle.Value, "'empty-style'") ?? result.EmptyStyle : result.EmptyStyle,
            Line = map.Find("line") is { } line ? ReadSignatoryLine(line.Value, result.Line) : result.Line,
            RepeatHeadings = map.Find("repeat-headings") is { } repeat ? _binder.AsBool(repeat.Value, "'repeat-headings'") ?? result.RepeatHeadings : result.RepeatHeadings,
            Anchors = map.Find("anchors") is { } anchors ? ReadAnchors(anchors.Value, result.Anchors) : result.Anchors,
            Fields = map.Find("signature-fields") is { } fields ? ReadSignatureFields(fields.Value, result.Fields) : result.Fields
        };
    }

    /// <summary>
    ///     Reads the list of signatory groups.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The groups, or <see langword="null"/> when the node is not a usable list.</returns>
    private List<SignatoryGroup>? ReadSignatoryGroups(YamlNode node)
    {
        if (_binder.AsSequence(node, "'signatories.groups'") is not { } sequence)
        {
            return null;
        }

        var groups = new List<SignatoryGroup>();
        foreach (var item in sequence.Items)
        {
            if (_binder.AsMap(item, "A signatory group") is not { } entry)
            {
                continue;
            }

            _binder.CheckKeys(entry, ["id", "key", "heading", "empty", "show-empty"], "a signatory group");
            var id = entry.Find("id") is { } idEntry ? _binder.AsText(idEntry.Value, "'id'") : null;
            if (string.IsNullOrWhiteSpace(id))
            {
                _binder.Error(entry, "A signatory group needs an 'id'.");
                continue;
            }

            if (groups.Any(group => group.Id == id))
            {
                _binder.Error(entry, $"The signatory group id '{id}' is used more than once.");
                continue;
            }

            var key = entry.Find("key") is { } keyEntry ? _binder.AsText(keyEntry.Value, "'key'") ?? id : id;
            var heading = entry.Find("heading") is { } headingEntry ? _binder.AsText(headingEntry.Value, "'heading'") ?? id : char.ToUpperInvariant(id[0]) + id[1..];
            var empty = entry.Find("empty") is { } emptyEntry ? _binder.AsText(emptyEntry.Value, "'empty'") ?? "N/A" : "N/A";
            var showEmpty = entry.Find("show-empty") is not { } showEntry || (_binder.AsBool(showEntry.Value, "'show-empty'") ?? true);
            groups.Add(new SignatoryGroup(id, key, heading, empty, showEmpty));
        }

        if (groups.Count == 0 && sequence.Items.Count > 0)
        {
            return null;
        }

        return groups;
    }

    /// <summary>
    ///     Reads a list of table columns (for signatories or revisions).
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <returns>The columns, or <see langword="null"/> when the node is not a usable list.</returns>
    private List<RevisionColumn>? ReadColumns(YamlNode node, string what)
    {
        if (_binder.AsSequence(node, what) is not { } sequence)
        {
            return null;
        }

        var columns = new List<RevisionColumn>();
        foreach (var item in sequence.Items)
        {
            if (_binder.AsMap(item, $"A column of {what}") is not { } entry)
            {
                continue;
            }

            _binder.CheckKeys(entry, ["field", "header", "width", "align"], $"a column of {what}");
            var field = entry.Find("field") is { } fieldEntry ? _binder.AsText(fieldEntry.Value, "'field'") : null;
            if (string.IsNullOrWhiteSpace(field))
            {
                _binder.Error(entry, $"A column of {what} needs a 'field'.");
                continue;
            }

            var header = entry.Find("header") is { } headerEntry ? _binder.AsText(headerEntry.Value, "'header'") ?? string.Empty : char.ToUpperInvariant(field[0]) + field[1..];
            var weight = entry.Find("width") is { } widthEntry ? ReadWeight(widthEntry.Value) ?? 1 : 1;
            var align = entry.Find("align") is { } alignEntry ? ReadAlign(alignEntry.Value) ?? TextAlignment.Left : TextAlignment.Left;
            columns.Add(new RevisionColumn(field, header, weight, align));
        }

        return columns.Count == 0 ? null : columns;
    }

    /// <summary>
    ///     Reads the relative width of a column.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The weight, or <see langword="null"/> after a problem was reported.</returns>
    private double? ReadWeight(YamlNode node)
    {
        if (node is YamlScalar { Value: { } text } scalar && text.EndsWith('%'))
        {
            return Number(new YamlScalar(scalar.Source, scalar.Line, scalar.Column, text[..^1], true), "'width'", 0.1, 1000);
        }

        return Number(node, "'width'", 0.1, 1000);
    }

    /// <summary>
    ///     Reads the line that signatures and dates are written on.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The line.</returns>
    private SignatoryLine ReadSignatoryLine(YamlNode node, SignatoryLine baseline)
    {
        if (_binder.AsMap(node, "'signatories.line'") is not { } map)
        {
            return baseline;
        }

        _binder.CheckKeys(map, ["color", "width", "inset", "bottom-gap"], "'signatories.line'");
        return new SignatoryLine(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("width") is { } width ? Number(width.Value, "'width'", 0.1, 20) ?? baseline.Width : baseline.Width,
            map.Find("inset") is { } inset ? Number(inset.Value, "'inset'", 0, 100) ?? baseline.Inset : baseline.Inset,
            map.Find("bottom-gap") is { } gap ? Number(gap.Value, "'bottom-gap'", 0, 100) ?? baseline.BottomGap : baseline.BottomGap);
    }

    /// <summary>
    ///     Reads the e-signature anchor settings.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The anchor style.</returns>
    private AnchorStyle ReadAnchors(YamlNode node, AnchorStyle baseline)
    {
        if (_binder.AsMap(node, "'signatories.anchors'") is not { } map)
        {
            return baseline;
        }

        _binder.CheckKeys(map, ["enabled", "signature", "date", "color", "size", "offset-x", "offset-y"], "'signatories.anchors'");
        var date = baseline.Date;
        if (map.Find("date") is { } dateEntry)
        {
            if (dateEntry.Value is YamlScalar { IsNone: true })
            {
                date = null;
            }
            else
            {
                date = _binder.AsText(dateEntry.Value, "'date'") ?? baseline.Date;
            }
        }

        return new AnchorStyle(
            map.Find("enabled") is { } enabled ? _binder.AsBool(enabled.Value, "'enabled'") ?? baseline.Enabled : baseline.Enabled,
            map.Find("signature") is { } signature ? _binder.AsText(signature.Value, "'signature'") ?? baseline.Signature : baseline.Signature,
            date,
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("size") is { } size ? Number(size.Value, "'size'", 0.5, 72) ?? baseline.Size : baseline.Size,
            map.Find("offset-x") is { } offsetX ? Number(offsetX.Value, "'offset-x'", -200, 200) ?? baseline.OffsetX : baseline.OffsetX,
            map.Find("offset-y") is { } offsetY ? Number(offsetY.Value, "'offset-y'", -200, 200) ?? baseline.OffsetY : baseline.OffsetY);
    }

    /// <summary>
    ///     Reads the PDF signature field settings.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The signature field style.</returns>
    private SignatureFieldStyle ReadSignatureFields(YamlNode node, SignatureFieldStyle baseline)
    {
        if (_binder.AsMap(node, "'signatories.signature-fields'") is not { } map)
        {
            return baseline;
        }

        _binder.CheckKeys(map, ["enabled", "name", "height"], "'signatories.signature-fields'");
        return new SignatureFieldStyle(
            map.Find("enabled") is { } enabled ? _binder.AsBool(enabled.Value, "'enabled'") ?? baseline.Enabled : baseline.Enabled,
            map.Find("name") is { } name ? _binder.AsText(name.Value, "'name'") ?? baseline.Name : baseline.Name,
            map.Find("height") is { } height ? Number(height.Value, "'height'", 1, 200) ?? baseline.Height : baseline.Height);
    }

    /// <summary>
    ///     Reads the <c>revisions</c> section: the columns and text of the revision history.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The revision style.</returns>
    private RevisionStyle ReadRevisions(YamlMap root)
    {
        var result = RevisionStyle.Default;
        if (root.Find("revisions")?.Value is not { } node || _binder.AsMap(node, "'revisions'") is not { } map)
        {
            return result;
        }

        _binder.CheckKeys(map, ["title", "key", "columns", "empty", "newest-first"], "'revisions'");
        var columns = map.Find("columns") is { } columnsEntry ? ReadColumns(columnsEntry.Value, "'revisions.columns'") : null;
        return result with
        {
            Title = map.Find("title") is { } title ? _binder.AsText(title.Value, "'title'") ?? result.Title : result.Title,
            Key = map.Find("key") is { } key ? _binder.AsText(key.Value, "'key'") ?? result.Key : result.Key,
            Columns = columns ?? result.Columns,
            Empty = map.Find("empty") is { } empty ? _binder.AsText(empty.Value, "'empty'") ?? result.Empty : result.Empty,
            NewestFirst = map.Find("newest-first") is { } newest ? _binder.AsBool(newest.Value, "'newest-first'") ?? result.NewestFirst : result.NewestFirst
        };
    }

    /// <summary>
    ///     Reads the <c>styles</c> section: headings, body, code, tables, and every other named style.
    /// </summary>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    /// <param name="styles">The <c>styles</c> map, or null.</param>
    /// <returns>The theme with the styles applied.</returns>
    private Theme ReadStyles(Theme theme, YamlMap? styles)
    {
        if (styles is null)
        {
            return theme;
        }

        var headings = theme.Headings.ToArray();
        var custom = new Dictionary<string, BlockStyle>(theme.Styles, StringComparer.Ordinal);
        var furnitureBase = new BlockStyle(theme.Furniture.Text, 0, 0, TextAlignment.Left);
        YamlMap? tableMap = null;
        YamlMap? captionMap = null;
        var tocMaps = new List<(string Name, YamlMap Map)>();
        foreach (var entry in styles.Entries)
        {
            if (entry.Value is YamlScalar { IsNone: true } || _binder.AsMap(entry.Value, $"The style '{entry.Key}'") is not { } map)
            {
                continue;
            }

            switch (entry.Key)
            {
                case "body":
                    theme = theme with { Body = ReadBlock(map, theme.Body, entry.Key) };
                    break;
                case "code":
                    theme = theme with { Code = ReadCode(map, theme.Code), InlineCode = theme.InlineCode with { Family = ReadText(map, theme.Code.Text, "code").Family } };
                    break;
                case "quote":
                    theme = theme with { Quote = ReadQuote(map, theme.Quote) };
                    break;
                case "list":
                    theme = theme with { List = ReadList(map, theme.List) };
                    break;
                case "rule":
                    theme = theme with { Rule = ReadRule(map, theme.Rule) };
                    break;
                case "link":
                    theme = theme with { Link = ReadLink(map, theme.Link) };
                    break;
                case "table":
                    tableMap = map;
                    break;
                case "caption":
                    captionMap = map;
                    break;
                case "admonitions":
                    theme = theme with { Admonitions = ReadAdmonitions(map, theme.Admonitions) };
                    break;
                case "figure":
                    theme = theme with { Figure = ReadFigure(map, theme.Figure) };
                    break;
                default:
                    var index = Array.IndexOf(HeadingNames, entry.Key);
                    if (index >= 0)
                    {
                        headings[index] = ReadBlock(map, headings[index], entry.Key);
                    }
                    else if (TocStyleNames.Contains(entry.Key))
                    {
                        // Read once the body and headings are final, because these styles follow them
                        tocMaps.Add((entry.Key, map));
                    }
                    else
                    {
                        custom[entry.Key] = ReadBlock(map, custom.TryGetValue(entry.Key, out var existing) ? existing : furnitureBase, entry.Key);
                    }

                    break;
            }
        }

        var furn = custom.TryGetValue("furn", out var furnStyle) ? furnStyle.Text : theme.Furniture.Text;

        // Tables and captions follow the body text unless they say otherwise, so they are read once the body is final
        var withTables = theme with { Headings = headings, Styles = custom };
        foreach (var (name, tocMap) in tocMaps)
        {
            custom[name] = ReadBlock(
                tocMap,
                custom.TryGetValue(name, out var existingToc) ? existingToc : withTables.DefaultTocStyle(name),
                name,
                name == "toc-title" ? null : ["indent"]);
        }

        // The theme keeps its own copy of the styles, so the table of contents styles are added to it afterwards
        withTables = withTables with { Styles = custom };

        if (tableMap is not null)
        {
            withTables = withTables with { Table = ReadTable(tableMap, withTables.EffectiveTable) };
        }

        if (captionMap is not null)
        {
            withTables = withTables with { Caption = ReadCaption(captionMap, withTables.EffectiveCaption) };
        }

        return withTables with
        {
            Furniture = theme.Furniture with { Text = furn }
        };
    }

    /// <summary>
    ///     The keys of a table style.
    /// </summary>
    private static readonly string[] TableKeys =
    [
        .. TextKeys,
        "header-fill", "header-color", "header-bold", "header-size", "stripe-fill", "border-color", "border-width",
        "outer-border-width", "outer-border-color", "header-rule-width", "header-rule-color", "borders", "padding", "width",
        "valign", "stripe-start", "space-before", "space-after", "repeat-header", "caption", "number", "label", "text-transform"
    ];

    /// <summary>
    ///     Reads a table style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The table style.</returns>
    private TableStyle ReadTable(YamlMap map, TableStyle baseline)
    {
        _binder.CheckKeys(map, TableKeys, "the style 'table'");

        Rgb? OptionalColor(string key, Rgb? fallback)
        {
            if (map.Find(key) is not { } entry)
            {
                return fallback;
            }

            // 'none' switches a fill off
            return entry.Value is YamlScalar { IsNone: true } ? null : Color(entry.Value, $"'{key}'") ?? fallback;
        }

        double Width(string key, double fallback, double max) =>
            map.Find(key) is { } entry ? Number(entry.Value, $"'{key}'", 0, max) ?? fallback : fallback;

        var borders = baseline.Borders;
        if (map.Find("borders") is { } bordersEntry)
        {
            switch (_binder.AsText(bordersEntry.Value, "'borders'"))
            {
                case "horizontal":
                    borders = TableBorders.Horizontal;
                    break;
                case "grid":
                    borders = TableBorders.Grid;
                    break;
                case "box":
                    borders = TableBorders.Box;
                    break;
                case "none":
                    borders = TableBorders.None;
                    break;
                case "vertical":
                    borders = TableBorders.Vertical;
                    break;
                case null:
                    break;
                default:
                    _binder.Error(bordersEntry.Value, "'borders' must be horizontal, grid, box, vertical, or none.");
                    break;
            }
        }

        var padVertical = baseline.PaddingVertical;
        var padHorizontal = baseline.PaddingHorizontal;
        var cellPadding = baseline.CellPadding;
        if (map.Find("padding") is { } paddingEntry && ReadPadding(paddingEntry.Value) is { } sides)
        {
            // Equal pairs of sides are the symmetric padding; only four different sides need a value of their own
            if (sides == new Insets(sides.Top, sides.Left, sides.Top, sides.Left))
            {
                (padVertical, padHorizontal, cellPadding) = (sides.Top, sides.Left, null);
            }
            else
            {
                cellPadding = sides;
            }
        }

        var fullWidth = baseline.FullWidth;
        var widthFraction = baseline.WidthFraction;
        if (map.Find("width") is { } widthEntry)
        {
            switch (_binder.AsText(widthEntry.Value, "'width'"))
            {
                case "full":
                    (fullWidth, widthFraction) = (true, null);
                    break;
                case "auto":
                    (fullWidth, widthFraction) = (false, null);
                    break;
                case null:
                    break;
                case var other:
                    if (Length.TryParse(other, out var share) && share.Unit == LengthUnit.Percent && share.Value > 0 && share.Value <= 100)
                    {
                        // A percentage is the share of the content width that a full width table takes; 100% is the full width
                        (fullWidth, widthFraction) = (true, share.Value >= 100 ? null : share.Value / 100);
                    }
                    else
                    {
                        _binder.Error(widthEntry.Value, "'width' must be full, auto, or a percentage of the content width greater than 0 and at most 100 (such as 80%).");
                    }

                    break;
            }
        }

        var stripeStart = baseline.StripeStart;
        if (map.Find("stripe-start") is { } stripeEntry)
        {
            switch (_binder.AsText(stripeEntry.Value, "'stripe-start'"))
            {
                case "even":
                    stripeStart = StripeStart.Even;
                    break;
                case "odd":
                    stripeStart = StripeStart.Odd;
                    break;
                case null:
                    break;
                default:
                    _binder.Error(stripeEntry.Value, "'stripe-start' must be even or odd.");
                    break;
            }
        }

        var valign = map.Find("valign") is { } valignEntry ? ReadValign(valignEntry.Value, baseline.CellValign) : baseline.CellValign;

        var position = baseline.CaptionPosition;
        if (map.Find("caption") is { } captionEntry)
        {
            position = ReadCaptionPosition(captionEntry.Value, position);
        }

        var label = baseline.Label;
        if (map.Find("label") is { } labelEntry && _binder.AsText(labelEntry.Value, "'label'") is { } labelText)
        {
            label = labelText;
        }

        var text = ReadText(map, baseline.Text, "table") with { Transform = ReadTransform(map, baseline.Text.Transform) };
        var headerColor = map.Find("header-color") is { } headerColorEntry ? Color(headerColorEntry.Value, "'header-color'") ?? baseline.HeaderColor : baseline.HeaderColor;
        var headerSize = map.Find("header-size") is { } headerSizeEntry ? Number(headerSizeEntry.Value, "'header-size'", 1, 400) ?? baseline.HeaderSize : baseline.HeaderSize;
        var borderColor = map.Find("border-color") is { } borderColorEntry ? Color(borderColorEntry.Value, "'border-color'") ?? baseline.BorderColor : baseline.BorderColor;
        var ruleColor = map.Find("header-rule-color") is { } ruleColorEntry ? Color(ruleColorEntry.Value, "'header-rule-color'") ?? baseline.HeaderRuleColor : baseline.HeaderRuleColor;
        var outerColor = map.Find("outer-border-color") is { } outerColorEntry ? Color(outerColorEntry.Value, "'outer-border-color'") ?? baseline.OuterBorderColor : baseline.OuterBorderColor;
        return baseline with
        {
            Text = text,
            HeaderFill = OptionalColor("header-fill", baseline.HeaderFill),
            HeaderColor = headerColor,
            HeaderBold = map.Find("header-bold") is { } bold ? _binder.AsBool(bold.Value, "'header-bold'") ?? baseline.HeaderBold : baseline.HeaderBold,
            HeaderSize = headerSize,
            StripeFill = OptionalColor("stripe-fill", baseline.StripeFill),
            BorderColor = borderColor,
            BorderWidth = Width("border-width", baseline.BorderWidth, 20),
            OuterBorderWidth = Width("outer-border-width", baseline.OuterBorderWidth, 20),
            HeaderRuleWidth = Width("header-rule-width", baseline.HeaderRuleWidth, 20),
            HeaderRuleColor = ruleColor,
            Borders = borders,
            PaddingVertical = padVertical,
            PaddingHorizontal = padHorizontal,
            CellPadding = cellPadding,
            FullWidth = fullWidth,
            WidthFraction = widthFraction,
            OuterBorderColor = outerColor,
            CellValign = valign,
            StripeStart = stripeStart,
            SpaceBefore = Width("space-before", baseline.SpaceBefore, 1000),
            SpaceAfter = Width("space-after", baseline.SpaceAfter, 1000),
            RepeatHeader = map.Find("repeat-header") is { } repeat ? _binder.AsBool(repeat.Value, "'repeat-header'") ?? baseline.RepeatHeader : baseline.RepeatHeader,
            CaptionPosition = position,
            Number = map.Find("number") is { } number ? _binder.AsBool(number.Value, "'number'") ?? baseline.Number : baseline.Number,
            Label = label
        };
    }

    /// <summary>
    ///     The keys of a figure style.
    /// </summary>
    private static readonly string[] FigureKeys =
    [
        "align", "max-height", "caption", "number", "label", "space-before", "space-after", "dpi", "max-pixel-width"
    ];

    /// <summary>
    ///     Reads a figure style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The figure style.</returns>
    private FigureStyle ReadFigure(YamlMap map, FigureStyle baseline)
    {
        _binder.CheckKeys(map, FigureKeys, "the style 'figure'");

        var align = baseline.Align;
        if (map.Find("align") is { } alignEntry)
        {
            switch (_binder.AsText(alignEntry.Value, "'align'"))
            {
                case "left":
                    align = TextAlignment.Left;
                    break;
                case "center":
                    align = TextAlignment.Center;
                    break;
                case "right":
                    align = TextAlignment.Right;
                    break;
                case null:
                    break;
                default:
                    _binder.Error(alignEntry.Value, "'align' of a figure must be left, center, or right.");
                    break;
            }
        }

        var maxHeight = baseline.MaxHeight;
        if (map.Find("max-height") is { } heightEntry && _binder.AsText(heightEntry.Value, "'max-height'") is { } heightText)
        {
            if (Length.TryParse(heightText, out var parsed) && parsed.Value > 0 && parsed.Unit != LengthUnit.Em
                && (parsed.Unit != LengthUnit.Percent || parsed.Value <= 100))
            {
                maxHeight = parsed;
            }
            else
            {
                _binder.Error(heightEntry.Value, "'max-height' must be a length greater than zero (such as 6in, 150mm, or 80%, at most 100%).");
            }
        }

        var position = baseline.CaptionPosition;
        if (map.Find("caption") is { } captionEntry)
        {
            position = ReadCaptionPosition(captionEntry.Value, position);
        }

        var label = baseline.Label;
        if (map.Find("label") is { } labelEntry && _binder.AsText(labelEntry.Value, "'label'") is { } labelText)
        {
            label = labelText;
        }

        return baseline with
        {
            Align = align,
            MaxHeight = maxHeight,
            CaptionPosition = position,
            Number = map.Find("number") is { } number ? _binder.AsBool(number.Value, "'number'") ?? baseline.Number : baseline.Number,
            Label = label,
            SpaceBefore = map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            SpaceAfter = map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter,
            Dpi = map.Find("dpi") is { } dpi ? Number(dpi.Value, "'dpi'", 36, 1200) ?? baseline.Dpi : baseline.Dpi,
            MaxPixelWidth = map.Find("max-pixel-width") is { } pixels
                ? (int)Math.Round(Number(pixels.Value, "'max-pixel-width'", 64, 8192) ?? baseline.MaxPixelWidth)
                : baseline.MaxPixelWidth
        };
    }

    /// <summary>
    ///     Reads a padding given as one value, as a vertical and a horizontal value, or as four values (top, right, bottom, left).
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The padding of each side, or <see langword="null"/> after a problem was reported.</returns>
    private Insets? ReadPadding(YamlNode node)
    {
        // One value for all sides, "vertical horizontal", or "top right bottom left", written as text ("3 5") or as a list of numbers
        string[] parts;
        if (node is YamlSequence sequence)
        {
            parts = sequence.Items.Select(item => item is YamlScalar scalar ? scalar.Value : string.Empty).ToArray();
        }
        else if (node is YamlScalar single)
        {
            parts = single.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        }
        else
        {
            _binder.Error(node, PaddingShape);
            return null;
        }

        var numbers = new List<double>();
        foreach (var part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value) || value < 0 || value > 100)
            {
                _binder.Error(node, "'padding' must be numbers from 0 to 100 points: one, two (vertical and horizontal), or four (top, right, bottom, left).");
                return null;
            }

            numbers.Add(value);
        }

        switch (numbers.Count)
        {
            case 1:
                return new Insets(numbers[0], numbers[0], numbers[0], numbers[0]);
            case 2:
                return new Insets(numbers[0], numbers[1], numbers[0], numbers[1]);
            case 4:
                return new Insets(numbers[0], numbers[1], numbers[2], numbers[3]);
            default:
                _binder.Error(node, PaddingShape);
                return null;
        }
    }

    /// <summary>
    ///     The message for a table padding that is not one, two, or four numbers.
    /// </summary>
    private const string PaddingShape = "'padding' must be one number, two (vertical and horizontal), or four (top, right, bottom, left), in points.";

    /// <summary>
    ///     Reads whether a caption is above or below its table or figure.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="fallback">The value used when the node is missing or invalid.</param>
    /// <returns>The position.</returns>
    private CaptionPosition ReadCaptionPosition(YamlNode node, CaptionPosition fallback)
    {
        switch (_binder.AsText(node, "'caption'"))
        {
            case "above":
                return CaptionPosition.Above;
            case "below":
                return CaptionPosition.Below;
            case null:
                return fallback;
            default:
                _binder.Error(node, "'caption' must be above or below.");
                return fallback;
        }
    }

    /// <summary>
    ///     Reads a caption style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The caption style.</returns>
    private CaptionStyle ReadCaption(YamlMap map, CaptionStyle baseline)
    {
        _binder.CheckKeys(map, [.. BlockKeys.Where(key => key is not ("start" or "keep-with-next" or "letter-spacing")), "label-bold"], "the style 'caption'");
        var block = ReadBlock(map, baseline.Block, "caption", ["label-bold"]);
        var labelBold = map.Find("label-bold") is { } bold ? _binder.AsBool(bold.Value, "'label-bold'") ?? baseline.LabelBold : baseline.LabelBold;
        return new CaptionStyle(block, labelBold, baseline.AlignGiven || map.Find("align") is not null);
    }

    /// <summary>
    ///     Reads a text style: font, size, color, line height, bold, and italic.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <param name="place">Names the style in messages.</param>
    /// <returns>The text style.</returns>
    private TextStyle ReadText(YamlMap map, TextStyle baseline, string place)
    {
        var family = baseline.Family;
        if (map.Find("font") is { } font && _binder.AsText(font.Value, $"'font' of '{place}'") is { } name)
        {
            family = CheckFamily(name, font.Value, baseline.Family);
        }

        return new TextStyle(
            family,
            map.Find("size") is { } size ? Number(size.Value, "'size'", 1, 400) ?? baseline.Size : baseline.Size,
            map.Find("bold") is { } bold ? _binder.AsBool(bold.Value, "'bold'") ?? baseline.Bold : baseline.Bold,
            map.Find("italic") is { } italic ? _binder.AsBool(italic.Value, "'italic'") ?? baseline.Italic : baseline.Italic,
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("line-height") is { } height ? Number(height.Value, "'line-height'", 0.5, 5) ?? baseline.LineHeight : baseline.LineHeight);
    }

    /// <summary>
    ///     Checks that a font family name is a bundled family or one the theme declares.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="node">The node to read.</param>
    /// <param name="fallback">The value used when the node is missing or invalid.</param>
    /// <returns>The family, or the fallback when it is not known.</returns>
    private string CheckFamily(string name, YamlNode node, string fallback)
    {
        if (_fonts.TryGetValue(name, out var custom))
        {
            return custom.Family;
        }

        var bundled = FontLibrary.BundledFamilies.FirstOrDefault(family => string.Equals(family, name, StringComparison.OrdinalIgnoreCase));
        if (bundled is not null)
        {
            return bundled;
        }

        _diagnostics.Add(new Diagnostic(
            DiagnosticSeverity.Error,
            DiagnosticCodes.FontProblem,
            $"The font family '{name}' is not bundled and not defined under 'fonts'; the bundled families are {string.Join(", ", FontLibrary.BundledFamilies)}.",
            node.Source,
            node.Line));
        return fallback;
    }

    /// <summary>
    ///     Reads a block style: a text style with spacing, alignment, and page-start behavior.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <param name="place">Names the style in messages.</param>
    /// <param name="extraKeys">Further keys this kind of block accepts.</param>
    /// <returns>The block style.</returns>
    private BlockStyle ReadBlock(YamlMap map, BlockStyle baseline, string place, string[]? extraKeys = null)
    {
        _binder.CheckKeys(map, extraKeys is null ? BlockKeys : [.. BlockKeys, .. extraKeys], $"the style '{place}'");
        if (map.Find("letter-spacing") is { } letterSpacing)
        {
            _binder.Later(letterSpacing.Value, "The style key 'letter-spacing'");
        }

        var alignment = baseline.Alignment;
        if (map.Find("align") is { } align)
        {
            alignment = _binder.AsText(align.Value, "'align'") switch
            {
                "left" => TextAlignment.Left,
                "center" => TextAlignment.Center,
                "right" => TextAlignment.Right,
                "justify" => TextAlignment.Justify,
                _ => ReportAlign(align.Value, baseline.Alignment)
            };
        }

        var startsPage = baseline.StartsPage;
        var startSide = baseline.StartSide;
        if (map.Find("start") is { } start)
        {
            switch (_binder.AsText(start.Value, "'start'"))
            {
                case "any":
                    startsPage = false;
                    startSide = null;
                    break;
                case "next":
                    startsPage = true;
                    startSide = null;
                    break;
                case "recto":
                    startsPage = true;
                    startSide = PageSide.Recto;
                    break;
                case "verso":
                    startsPage = true;
                    startSide = PageSide.Verso;
                    break;
                default:
                    _binder.Error(start.Value, "'start' must be any, next, recto, or verso.");
                    break;
            }
        }

        return new BlockStyle(
            ReadText(map, baseline.Text, place) with { Transform = ReadTransform(map, baseline.Text.Transform) },
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter,
            alignment,
            startsPage,
            map.Find("keep-with-next") is { } keep ? _binder.AsBool(keep.Value, "'keep-with-next'") ?? baseline.KeepWithNext : baseline.KeepWithNext,
            startSide,
            map.Find("indent") is { } indent && extraKeys?.Contains("indent") == true ? Number(indent.Value, "'indent'", 0, 400) ?? baseline.Indent : baseline.Indent);
    }

    /// <summary>
    ///     Reads the <c>text-transform</c> of a style: <c>none</c>, <c>uppercase</c>, or <c>lowercase</c>.
    /// </summary>
    /// <remarks>
    ///     Only styles whose key list names the key call this, so code, quote, list, rule, and link styles never see it
    ///     (they report it as an unknown key). A wrong value is reported with file and line and the inherited value stays.
    /// </remarks>
    /// <param name="map">The map of the style.</param>
    /// <param name="baseline">The transform that is kept when the key is missing or wrong.</param>
    /// <returns>The transform.</returns>
    private TextTransform ReadTransform(YamlMap map, TextTransform baseline)
    {
        if (map.Find("text-transform") is not { } entry)
        {
            return baseline;
        }

        switch (_binder.AsText(entry.Value, "'text-transform'"))
        {
            case "none":
                return TextTransform.None;
            case "uppercase":
                return TextTransform.Uppercase;
            case "lowercase":
                return TextTransform.Lowercase;
            case null:
                return baseline;
            default:
                _binder.Error(entry.Value, "'text-transform' must be none, uppercase, or lowercase.");
                return baseline;
        }
    }

    /// <summary>
    ///     Reads an alignment and reports a value that is not one.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="fallback">The value used when the node is missing or invalid.</param>
    /// <returns>The alignment.</returns>
    private TextAlignment ReportAlign(YamlNode node, TextAlignment fallback)
    {
        _binder.Error(node, "'align' must be left, center, right, or justify.");
        return fallback;
    }

    /// <summary>
    ///     Reads the code style: the text, the panel, and the token colors.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The code style.</returns>
    private CodeStyle ReadCode(YamlMap map, CodeStyle baseline)
    {
        _binder.CheckKeys(map, [.. TextKeys, "background", "padding", "space-before", "space-after", "tokens", "highlight", "line-number-color", "number", "label"], "the style 'code'");
        var tokens = map.Find("tokens") is { } tokenEntry && _binder.AsMap(tokenEntry.Value, "'tokens'") is { } tokenMap
            ? ReadTokens(tokenMap, baseline.EffectiveTokens)
            : baseline.Tokens;
        return new CodeStyle(
            ReadText(map, baseline.Text, "code"),
            map.Find("background") is { } background ? Color(background.Value, "'background'") ?? baseline.Background : baseline.Background,
            map.Find("padding") is { } padding ? Number(padding.Value, "'padding'", 0, 100) ?? baseline.Padding : baseline.Padding,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter,
            tokens,
            map.Find("highlight") is { } highlight ? Color(highlight.Value, "'highlight'") ?? baseline.HighlightFill : baseline.HighlightFill,
            map.Find("line-number-color") is { } numberColor ? Color(numberColor.Value, "'line-number-color'") ?? baseline.LineNumberColor : baseline.LineNumberColor,
            map.Find("number") is { } number ? _binder.AsBool(number.Value, "'number'") ?? baseline.Number : baseline.Number,
            map.Find("label") is { } label ? _binder.AsText(label.Value, "'label'") ?? baseline.Label : baseline.Label);
    }

    /// <summary>
    ///     The keys of the token colors of highlighted code.
    /// </summary>
    private static readonly string[] TokenKeys = ["keyword", "type", "string", "comment", "number", "preprocessor", "property", "tag", "variable", "punctuation"];

    /// <summary>
    ///     Reads the colors of the code tokens.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The token colors.</returns>
    private TokenColors ReadTokens(YamlMap map, TokenColors baseline)
    {
        _binder.CheckKeys(map, TokenKeys, "the style 'code' tokens");
        Rgb? Read(string key, Rgb? fallback) => map.Find(key) is { } entry ? Color(entry.Value, $"'{key}'") ?? fallback : fallback;
        return new TokenColors(
            Read("keyword", baseline.Keyword),
            Read("type", baseline.Type),
            Read("string", baseline.String),
            Read("comment", baseline.Comment),
            Read("number", baseline.Number),
            Read("preprocessor", baseline.Preprocessor),
            Read("property", baseline.Property),
            Read("tag", baseline.Tag),
            Read("variable", baseline.Variable),
            Read("punctuation", baseline.Punctuation));
    }

    /// <summary>
    ///     Reads the admonition styles over those the baseline has.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The admonition styles.</returns>
    private IReadOnlyDictionary<string, AdmonitionStyle> ReadAdmonitions(YamlMap map, IReadOnlyDictionary<string, AdmonitionStyle> baseline)
    {
        var result = new Dictionary<string, AdmonitionStyle>(baseline, StringComparer.Ordinal);
        foreach (var entry in map.Entries)
        {
            if (_binder.AsMap(entry.Value, $"The admonition '{entry.Key}'") is not { } style)
            {
                continue;
            }

            _binder.CheckKeys(style, ["fill", "border", "bar", "title", "title-color"], $"the admonition '{entry.Key}'");
            var name = entry.Key.ToLowerInvariant();
            var start = result.TryGetValue(name, out var existing) ? existing : AdmonitionStyle.Defaults["note"] with { Title = string.Empty };
            result[name] = new AdmonitionStyle(
                style.Find("fill") is { } fill ? Color(fill.Value, "'fill'") ?? start.Fill : start.Fill,
                style.Find("border") is { } border ? Color(border.Value, "'border'") ?? start.Border : start.Border,
                style.Find("bar") is { } bar ? Color(bar.Value, "'bar'") ?? start.Bar : start.Bar,
                style.Find("title") is { } title ? _binder.AsText(title.Value, "'title'") ?? start.Title : start.Title,
                style.Find("title-color") is { } titleColor ? Color(titleColor.Value, "'title-color'") ?? start.TitleColor : start.TitleColor);
        }

        return result;
    }

    /// <summary>
    ///     Reads the block quotation style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The quotation style.</returns>
    private QuoteStyle ReadQuote(YamlMap map, QuoteStyle baseline)
    {
        _binder.CheckKeys(map, ["color", "bar-color", "bar-width", "indent", "space-before", "space-after"], "the style 'quote'");
        return new QuoteStyle(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.TextColor : baseline.TextColor,
            map.Find("bar-color") is { } bar ? Color(bar.Value, "'bar-color'") ?? baseline.BarColor : baseline.BarColor,
            map.Find("bar-width") is { } width ? Number(width.Value, "'bar-width'", 0, 50) ?? baseline.BarWidth : baseline.BarWidth,
            map.Find("indent") is { } indent ? Number(indent.Value, "'indent'", 0, 200) ?? baseline.Indent : baseline.Indent,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

    /// <summary>
    ///     Reads the list style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The list style.</returns>
    private ListStyle ReadList(YamlMap map, ListStyle baseline)
    {
        _binder.CheckKeys(map, ["indent", "bullets", "item-spacing", "loose-item-spacing", "space-before", "space-after"], "the style 'list'");
        var bullets = baseline.Bullets;
        if (map.Find("bullets") is { } bulletsEntry)
        {
            var list = _binder.AsTextList(bulletsEntry.Value, "'bullets'");
            if (list.Count > 0)
            {
                bullets = list;
            }
        }

        return new ListStyle(
            map.Find("indent") is { } indent ? Number(indent.Value, "'indent'", 0, 200) ?? baseline.Indent : baseline.Indent,
            bullets,
            map.Find("item-spacing") is { } tight ? Number(tight.Value, "'item-spacing'", 0, 200) ?? baseline.TightItemSpacing : baseline.TightItemSpacing,
            map.Find("loose-item-spacing") is { } loose ? Number(loose.Value, "'loose-item-spacing'", 0, 200) ?? baseline.LooseItemSpacing : baseline.LooseItemSpacing,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

    /// <summary>
    ///     Reads the style of a horizontal rule.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The rule style.</returns>
    private RuleStyle ReadRule(YamlMap map, RuleStyle baseline)
    {
        _binder.CheckKeys(map, ["color", "thickness", "space-before", "space-after"], "the style 'rule'");
        return new RuleStyle(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("thickness") is { } thickness ? Number(thickness.Value, "'thickness'", 0.1, 50) ?? baseline.Thickness : baseline.Thickness,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

    /// <summary>
    ///     Reads the hyperlink style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The link style.</returns>
    private LinkStyle ReadLink(YamlMap map, LinkStyle baseline)
    {
        _binder.CheckKeys(map, ["color", "underline"], "the style 'link'");
        return new LinkStyle(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("underline") is { } underline ? _binder.AsBool(underline.Value, "'underline'") ?? baseline.Underline : baseline.Underline);
    }

    /// <summary>
    ///     Reads which page templates parts use when they name none.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The defaults.</returns>
    private ThemeDefaults ReadDefaults(YamlMap root)
    {
        var result = ThemeDefaults.Default;
        if (root.Find("defaults")?.Value is not { } node || _binder.AsMap(node, "'defaults'") is not { } map)
        {
            return result;
        }

        _binder.CheckKeys(map, ["parts", "blank-template"], "'defaults'");
        string? blankTemplate = map.Find("blank-template") is { } blank ? _binder.AsText(blank.Value, "'defaults.blank-template'") : null;

        if (map.Find("parts")?.Value is not { } partsNode || _binder.AsMap(partsNode, "'defaults.parts'") is not { } parts)
        {
            return result with { BlankTemplate = blankTemplate };
        }

        _binder.CheckKeys(parts, ["content", "cover", "back-cover", "toc"], "'defaults.parts'");
        string Name(string key, string fallback) => parts.Find(key) is { } entry ? _binder.AsText(entry.Value, $"'{key}'") ?? fallback : fallback;
        return new ThemeDefaults(Name("content", result.ContentTemplate), Name("cover", result.CoverTemplate), Name("toc", result.TocTemplate), blankTemplate, Name("back-cover", result.BackCoverTemplate));
    }

    /// <summary>
    ///     Reads the <c>page-templates</c> section: resolves inheritance and binds each template.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <param name="page">Receives the page setup of the default template.</param>
    /// <param name="furniture">Receives the furniture of the default template.</param>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    /// <returns>The templates by name.</returns>
    private Dictionary<string, PageTemplate> ReadTemplates(YamlMap root, out PageSetup? page, out PageFurniture? furniture, Theme theme)
    {
        page = null;
        furniture = null;
        var result = new Dictionary<string, PageTemplate>(StringComparer.Ordinal);
        if (root.Find("page-templates")?.Value is not { } node || _binder.AsMap(node, "'page-templates'") is not { } map)
        {
            return result;
        }

        var trees = map.Entries.Where(entry => entry.Value is YamlMap).ToDictionary(entry => entry.Key, entry => (YamlMap)entry.Value, StringComparer.Ordinal);
        foreach (var entry in map.Entries.Where(entry => entry.Value is not YamlMap))
        {
            _binder.Error(entry.Value, $"The page template '{entry.Key}' must be a map.");
        }

        foreach (var name in trees.Keys)
        {
            var effective = Effective(name, trees, []);
            if (effective is not null)
            {
                result[name] = BindTemplate(name, effective, theme);
            }
        }

        if (result.TryGetValue("default", out var main))
        {
            var frame = main.Margins.Frame(main.Geometry, PageSide.Recto);
            page = new PageSetup(
                main.Geometry.Width,
                main.Geometry.Height,
                new Insets(frame.Y, main.Geometry.Width - frame.X - frame.Width, main.Geometry.Height - frame.Y - frame.Height, frame.X));
            furniture = theme.Furniture with { HeaderDistance = main.HeaderDistance, FooterDistance = main.FooterDistance };
        }

        return result;
    }

    /// <summary>
    ///     Resolves <c>inherits</c>: the tree of a template is the merge of its parent's tree and its own keys.
    /// </summary>
    private YamlMap? Effective(string name, Dictionary<string, YamlMap> trees, List<string> chain)
    {
        var own = trees[name];
        if (chain.Contains(name, StringComparer.Ordinal))
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Error,
                DiagnosticCodes.ThemeCycle,
                $"The page template '{name}' inherits itself: {string.Join(" -> ", chain)} -> {name}.",
                own.Source,
                own.Line));
            return null;
        }

        string? parent = name == "default" ? null : "default";
        if (own.Find("inherits") is { } inherits)
        {
            // A value of the wrong shape is reported by AsText and is not a parent: the template keeps the baseline it
            // has without 'inherits' (the default template), instead of losing every inherited value
            parent = _binder.AsText(inherits.Value, "'inherits'") ?? parent;
        }

        if (parent is null || (name == "default" && parent == "default"))
        {
            return own;
        }

        if (!trees.ContainsKey(parent))
        {
            _diagnostics.Add(new Diagnostic(
                DiagnosticSeverity.Error,
                DiagnosticCodes.UnknownTemplate,
                $"The page template '{name}' inherits '{parent}', which is not defined; the templates are {string.Join(", ", trees.Keys.OrderBy(k => k, StringComparer.Ordinal))}.",
                own.Source,
                own.Line));
            return own;
        }

        var parentTree = Effective(parent, trees, [.. chain, name]);
        return parentTree is null ? null : (YamlMap)ThemeLayers.MergeTemplate(parentTree, WithoutInherit(own, parentTree));
    }

    /// <summary>
    ///     Drops the <c>header</c> and <c>footer</c> of a template that say <c>inherit</c> and that the parent can supply, so
    ///     that the merge with the parent leaves the header or footer of the parent in place instead of the <c>none</c> that a
    ///     lower theme layer (the built-in <c>cover</c> and <c>toc</c> templates) wrote for the same template name. An
    ///     <c>inherit</c> whose parent has no such slot (none written, or <c>none</c>) stays, so that the binding of the slot
    ///     reports it as an error at the entry.
    /// </summary>
    /// <param name="own">The own keys of the template.</param>
    /// <param name="parentTree">The effective keys of the parent template.</param>
    /// <returns>The same map when no header or footer is resolved, otherwise a copy without the resolved entries.</returns>
    private static YamlMap WithoutInherit(YamlMap own, YamlMap parentTree)
    {
        bool Resolved(YamlEntry entry) =>
            IsInheritEntry(entry)
            && parentTree.Find(entry.Key) is { } supplier
            && supplier.Value is not (YamlScalar { IsNone: true } or YamlScalar { Value: Inherit });

        return own.Entries.Any(Resolved)
            ? new YamlMap(own.Source, own.Line, own.Column, [.. own.Entries.Where(entry => !Resolved(entry))])
            : own;
    }

    /// <summary>
    ///     Tells whether an entry is a <c>header</c> or <c>footer</c> whose value is the word <c>inherit</c>.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <returns><see langword="true"/> for <c>header: inherit</c> and <c>footer: inherit</c>.</returns>
    private static bool IsInheritEntry(YamlEntry entry) =>
        entry.Key is "header" or "footer" && entry.Value is YamlScalar { Value: Inherit };

    /// <summary>
    ///     Binds one page template: geometry, margins, content, header, footer, background, and layers.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    /// <returns>The template.</returns>
    private PageTemplate BindTemplate(string name, YamlMap map, Theme theme)
    {
        _binder.CheckKeys(map, TemplateKeys, $"the page template '{name}'");

        var geometry = ReadGeometry(map);
        var margins = ReadMargins(map, geometry);
        var style = map.Find("style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'style'") ?? "furn" : "furn";
        var headerDistance = Distance(map, "header-distance", geometry.Height, 36);
        var footerDistance = Distance(map, "footer-distance", geometry.Height, 36);

        // Styles of the template apply to the content of pages of this template; the layers see them too
        Theme? scoped = null;
        if (map.Find("styles") is { Value: not YamlScalar { IsNone: true } } stylesEntry && _binder.AsMap(stylesEntry.Value, "'styles'") is { } stylesMap)
        {
            scoped = ReadStyles(theme, stylesMap);
        }

        var layerTheme = scoped ?? theme;
        var layers = new List<Layer>();
        ReadBackground(map, layers);
        ReadLayers(map, name, layers, layerTheme);

        return new PageTemplate(
            name,
            geometry,
            margins,
            ReadContent(map),
            ReadSlotSet(map, "header", theme),
            ReadSlotSet(map, "footer", theme),
            style,
            headerDistance,
            footerDistance,
            layers,
            scoped);
    }

    /// <summary>
    ///     Reads how flowing content is placed in the frame of a template.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The content placement.</returns>
    private ContentSpec ReadContent(YamlMap map)
    {
        var content = new ContentSpec(ContentValign.Top);
        if (map.Find("content") is not { } contentEntry)
        {
            return content;
        }

        if (contentEntry.Value is YamlScalar { IsNone: true })
        {
            return new ContentSpec(ContentValign.Top, true);
        }

        if (_binder.AsMap(contentEntry.Value, "'content'") is not { } contentMap)
        {
            return content;
        }

        _binder.CheckKeys(contentMap, ["valign", "columns"], "'content'");
        if (contentMap.Find("columns") is { } columns)
        {
            _binder.Later(columns.Value, "'content.columns' (PrintMark has no multi-column flow)");
        }

        if (contentMap.Find("valign") is { } valign)
        {
            content = content with { Valign = ReadValign(valign.Value, ContentValign.Top) };
        }

        return content;
    }

    /// <summary>
    ///     Reads a vertical alignment.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="fallback">The value used when the node is missing or invalid.</param>
    /// <returns>The alignment.</returns>
    private ContentValign ReadValign(YamlNode node, ContentValign fallback)
    {
        switch (_binder.AsText(node, "'valign'"))
        {
            case "top":
                return ContentValign.Top;
            case "middle":
                return ContentValign.Middle;
            case "bottom":
                return ContentValign.Bottom;
            case null:
                return fallback;
            default:
                _binder.Error(node, "'valign' must be top, middle, or bottom.");
                return fallback;
        }
    }

    /// <summary>
    ///     The keys that every kind of layer has.
    /// </summary>
    private static readonly string[] LayerCommonKeys = ["id", "kind", "box", "z", "on", "when", "enabled", "opacity"];

    /// <summary>
    ///     The kinds of layers that a template may have.
    /// </summary>
    private static readonly string[] LayerKinds = ["rect", "image", "text", "rule", "watermark", "signatories"];

    /// <summary>
    ///     The names of the nine anchor points of a box.
    /// </summary>
    private static readonly string[] AnchorNames =
        ["top-left", "top", "top-right", "left", "center", "right", "bottom-left", "bottom", "bottom-right"];

    /// <summary>
    ///     Reads the <c>background</c> of a template as its first layer.
    /// </summary>
    /// <param name="template">The template map.</param>
    /// <param name="layers">The list that receives the layers.</param>
    private void ReadBackground(YamlMap template, List<Layer> layers)
    {
        if (template.Find("background") is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return;
        }

        if (_binder.AsMap(entry.Value, "'background'") is not { } map)
        {
            return;
        }

        _binder.CheckKeys(map, ["color", "image", "fit", "focus", "opacity"], "'background'");
        var page = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var opacity = map.Find("opacity") is { } opacityEntry ? Number(opacityEntry.Value, "'opacity'", 0, 1) ?? 1 : 1;
        if (map.Find("color") is { } colorEntry && Color(colorEntry.Value, "'color'") is { } color)
        {
            layers.Add(new RectLayer("background", LayerZ.Under, null, null, opacity, page, color, null, 0, 0));
        }

        if (map.Find("image") is { } imageEntry && _binder.AsText(imageEntry.Value, "'image'") is { } source)
        {
            var (fx, fy) = ReadFocus(map);
            layers.Add(new ImageLayer("background", LayerZ.Under, null, null, opacity, page, source, ReadFit(map), fx, fy, 0));
        }
    }

    /// <summary>
    ///     Reads how an image fills its box.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The fit.</returns>
    private ImageFit ReadFit(YamlMap map)
    {
        if (map.Find("fit") is not { } fit)
        {
            return ImageFit.Cover;
        }

        switch (_binder.AsText(fit.Value, "'fit'"))
        {
            case "cover":
                return ImageFit.Cover;
            case "contain":
                return ImageFit.Contain;
            case "stretch":
                return ImageFit.Stretch;
            default:
                _binder.Error(fit.Value, "'fit' must be cover, contain, or stretch.");
                return ImageFit.Cover;
        }
    }

    /// <summary>
    ///     Makes the box of a layer that gives none: the page for a watermark centered, otherwise the whole page.
    /// </summary>
    /// <param name="watermark">Whether the layer is a watermark.</param>
    /// <returns>The box.</returns>
    private static Box DefaultBox(bool watermark) =>
        watermark
            ? new AnchorBox(BoxReference.Page, Anchor.Center, Length.Zero, Length.Zero, null, null)
            : new EdgeBox(BoxReference.Page, null, null, null, null, null, null);

    /// <summary>
    ///     Reads which part of an overflowing image stays visible.
    /// </summary>
    /// <param name="map">The image layer map.</param>
    /// <returns>The horizontal and vertical focus.</returns>
    private (double X, double Y) ReadFocus(YamlMap map)
    {
        if (map.Find("focus") is not { } entry || _binder.AsMap(entry.Value, "'focus'") is not { } focus)
        {
            return (0.5, 0.5);
        }

        _binder.CheckKeys(focus, ["x", "y"], "'focus'");
        return (FocusAxis(focus, "x"), FocusAxis(focus, "y"));
    }

    /// <summary>
    ///     Reads the focus along one axis, from 0 to 1.
    /// </summary>
    /// <param name="focus">The focus.</param>
    /// <param name="key">The key to read.</param>
    /// <returns>The focus.</returns>
    private double FocusAxis(YamlMap focus, string key)
    {
        if (focus.Find(key) is not { } entry)
        {
            return 0.5;
        }

        if (entry.Value is YamlScalar scalar && TryLength(scalar, $"'{key}'", out var length) && length.Unit == LengthUnit.Percent)
        {
            return Math.Clamp(length.Value / 100, 0, 1);
        }

        _binder.Error(entry.Value, $"The focus '{key}' must be a percentage such as 50%.");
        return 0.5;
    }

    /// <summary>
    ///     Reads the <c>layers</c> list of a template.
    /// </summary>
    /// <param name="template">The template map.</param>
    /// <param name="templateName">The name of the template.</param>
    /// <param name="layers">The list that receives the layers.</param>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    private void ReadLayers(YamlMap template, string templateName, List<Layer> layers, Theme theme)
    {
        if (template.Find("layers") is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return;
        }

        if (_binder.AsSequence(entry.Value, "'layers'") is not { } sequence)
        {
            return;
        }

        foreach (var item in sequence.Items)
        {
            if (_binder.AsMap(item, $"A layer of the page template '{templateName}'") is { } map && ReadLayer(map, theme) is { } layer)
            {
                layers.Add(layer);
            }
        }
    }

    /// <summary>
    ///     Reads one layer and dispatches on its kind.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    /// <returns>The layer, or <see langword="null"/> when it is unusable.</returns>
    private Layer? ReadLayer(YamlMap map, Theme theme)
    {
        if (map.Find("enabled") is { } enabled && _binder.AsBool(enabled.Value, "'enabled'") == false)
        {
            return null;
        }

        var kind = map.Find("kind") is { } kindEntry ? _binder.AsText(kindEntry.Value, "'kind'") : null;
        if (kind is null || !LayerKinds.Contains(kind))
        {
            _binder.Error(map.Find("kind")?.Value ?? map, kind is null
                ? $"A layer needs a 'kind': {string.Join(", ", LayerKinds)}."
                : $"The layer kind '{kind}' is not known; the kinds are {string.Join(", ", LayerKinds)}.");
            return null;
        }

        string[] own = kind switch
        {
            "rect" => ["fill", "stroke", "radius"],
            "image" => ["src", "fit", "focus", "rotate"],
            "text" => ["text", "style", "align", "valign", "gap", "background", "padding", "rotate", "artifact", "radius"],
            "rule" => ["style", "color", "thickness", "gap"],
            "signatories" => ["groups", "columns", "title", "title-style", "anchors", "padding", "border"],
            _ => ["src", "fit", "focus", "text", "style", "align", "valign", "gap", "background", "padding", "rotate", "artifact", "radius"]
        };
        _binder.CheckKeys(map, [.. LayerCommonKeys, .. own], $"a '{kind}' layer");

        var id = map.Find("id") is { } idEntry ? _binder.AsText(idEntry.Value, "'id'") : null;
        var z = LayerZ.Under;
        if (map.Find("z") is { } zEntry)
        {
            switch (_binder.AsText(zEntry.Value, "'z'"))
            {
                case "under":
                    break;
                case "over":
                    z = LayerZ.Over;
                    break;
                default:
                    _binder.Error(zEntry.Value, "'z' must be under or over.");
                    break;
            }
        }

        PageSide? on = null;
        if (map.Find("on") is { } onEntry)
        {
            switch (_binder.AsText(onEntry.Value, "'on'"))
            {
                case "all":
                    break;
                case "recto":
                    on = PageSide.Recto;
                    break;
                case "verso":
                    on = PageSide.Verso;
                    break;
                default:
                    _binder.Error(onEntry.Value, "'on' must be all, recto, or verso.");
                    break;
            }
        }

        var when = map.Find("when") is { } whenEntry ? _binder.AsText(whenEntry.Value, "'when'") : null;
        var isWatermark = kind == "watermark";
        var opacity = isWatermark ? 0.15 : 1;
        if (map.Find("opacity") is { } opacityEntry)
        {
            opacity = Number(opacityEntry.Value, "'opacity'", 0, 1) ?? opacity;
        }

        var box = DefaultBox(isWatermark);
        if (map.Find("box") is { } boxEntry)
        {
            box = ReadBox(boxEntry.Value);
        }

        switch (kind)
        {
            case "rect":
                var stroke = ReadStroke(map, out var strokeWidth);
                var fill = map.Find("fill") is { } fillEntry ? Color(fillEntry.Value, "'fill'") : null;
                if (fill is null && stroke is null)
                {
                    _binder.Error(map, "A 'rect' layer needs a 'fill' or a 'stroke'.");
                    return null;
                }

                return new RectLayer(id, z, on, when, opacity, box, fill, stroke, strokeWidth, ReadRadius(map));
            case "rule":
                return new LineLayer(id, z, on, when, opacity, box, ReadRuleSpec(map) ?? new RuleSpec(RuleLineStyle.Single, Grey, 0.75, 0.25));
            case "image":
                return ReadImage(map, id, z, on, when, opacity, box);
            case "signatories":
                return ReadSignatoriesLayer(map, id, z, on, when, opacity, box);
            default:
                if (isWatermark && map.Find("src") is not null)
                {
                    return ReadImage(map, id, z, on, when, opacity, box);
                }

                return ReadTextLayer(map, theme, id, z, on, when, opacity, box, isWatermark);
        }
    }

    /// <summary>
    ///     Reads a layer that shows the signatory blocks.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="id">The identifier of the layer.</param>
    /// <param name="z">Under or over the content.</param>
    /// <param name="on">The side restriction.</param>
    /// <param name="when">The condition field.</param>
    /// <param name="opacity">The opacity.</param>
    /// <param name="box">The box of the layer.</param>
    /// <returns>The layer.</returns>
    private SignatoriesLayer ReadSignatoriesLayer(YamlMap map, string? id, LayerZ z, PageSide? on, string? when, double opacity, Box box)
    {
        var groups = map.Find("groups") is { } groupsEntry ? _binder.AsTextList(groupsEntry.Value, "'groups'") : null;
        var columns = map.Find("columns") is { } columnsEntry ? _binder.AsTextList(columnsEntry.Value, "'columns'") : null;
        var title = map.Find("title") is { } titleEntry ? _binder.AsText(titleEntry.Value, "'title'") : null;
        var titleStyle = map.Find("title-style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'title-style'") : null;
        bool? anchors = map.Find("anchors") is { } anchorsEntry ? _binder.AsBool(anchorsEntry.Value, "'anchors'") : null;
        var padding = map.Find("padding") is { } paddingEntry ? ReadInsets(paddingEntry.Value, "'padding'") : new Insets(0, 0, 0, 0);
        Rgb? borderColor = null;
        var borderWidth = 0.75;
        if (map.Find("border") is { } borderEntry && borderEntry.Value is not YamlScalar { IsNone: true } && _binder.AsMap(borderEntry.Value, "'border'") is { } border)
        {
            _binder.CheckKeys(border, ["color", "width"], "'border'");
            borderColor = border.Find("color") is { } colorEntry ? Color(colorEntry.Value, "'color'") ?? Grey : Grey;
            borderWidth = border.Find("width") is { } widthEntry ? Points(widthEntry.Value, "'width'", 0, 0, 100) ?? borderWidth : borderWidth;
        }

        return new SignatoriesLayer(id, z, on, when, opacity, box, groups, columns, title, titleStyle, anchors, padding, borderColor, borderWidth);
    }

    /// <summary>
    ///     Reads an image layer.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="id">The identifier of the layer.</param>
    /// <param name="z">Under or over the content.</param>
    /// <param name="on">The side restriction.</param>
    /// <param name="when">The condition field.</param>
    /// <param name="opacity">The opacity.</param>
    /// <param name="box">The box of the layer.</param>
    /// <returns>The layer, or <see langword="null"/> when it is unusable.</returns>
    private Layer? ReadImage(YamlMap map, string? id, LayerZ z, PageSide? on, string? when, double opacity, Box box)
    {
        if (map.Find("src") is not { } src)
        {
            _binder.Error(map, "An 'image' layer needs 'src'.");
            return null;
        }

        if (_binder.AsText(src.Value, "'src'") is not { } source)
        {
            return null;
        }

        var (fx, fy) = ReadFocus(map);
        var rotate = map.Find("rotate") is { } rotateEntry ? Number(rotateEntry.Value, "'rotate'", -360, 360) ?? 0 : 0;
        return new ImageLayer(id, z, on, when, opacity, box, source, ReadFit(map), fx, fy, rotate);
    }

    /// <summary>
    ///     Reads a text or watermark layer.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    /// <param name="id">The identifier of the layer.</param>
    /// <param name="z">Under or over the content.</param>
    /// <param name="on">The side restriction.</param>
    /// <param name="when">The condition field.</param>
    /// <param name="opacity">The opacity.</param>
    /// <param name="box">The box of the layer.</param>
    /// <param name="isWatermark">Whether the layer is a watermark.</param>
    /// <returns>The layer, or <see langword="null"/> when it is unusable.</returns>
    private Layer? ReadTextLayer(YamlMap map, Theme theme, string? id, LayerZ z, PageSide? on, string? when, double opacity, Box box, bool isWatermark)
    {
        if (map.Find("text") is not { } textEntry)
        {
            _binder.Error(map, "A 'text' layer needs 'text'.");
            return null;
        }

        var layerStyle = map.Find("style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'style'") : null;
        var entries = new List<TextEntry>();
        var items = textEntry.Value is YamlSequence sequence ? sequence.Items : [textEntry.Value];
        foreach (var item in items)
        {
            if (item is YamlScalar scalar)
            {
                entries.Add(new TextEntry(layerStyle, scalar.Value, null));
            }
            else if (_binder.AsMap(item, "An entry of 'text'") is { } entryMap)
            {
                _binder.CheckKeys(entryMap, ["text", "style", "align"], "an entry of 'text'");
                if (entryMap.Find("text") is not { } entryText || _binder.AsText(entryText.Value, "'text'") is not { } text)
                {
                    _binder.Error(entryMap, "An entry of 'text' needs 'text'.");
                    continue;
                }

                var style = entryMap.Find("style") is { } entryStyle ? _binder.AsText(entryStyle.Value, "'style'") : layerStyle;
                var align = entryMap.Find("align") is { } entryAlign ? ReadAlign(entryAlign.Value) : null;
                entries.Add(new TextEntry(style, text, align));
            }
        }

        var unknownStyle = entries.Select(e => e.Style).FirstOrDefault(s => s is not null && theme.FindText(s) is null);
        if (unknownStyle is not null)
        {
            _binder.Error(textEntry.Value, $"The style '{unknownStyle}' is not defined under 'styles'.");
            return null;
        }

        if (entries.Count == 0)
        {
            _binder.Error(textEntry.Value, "A 'text' layer needs at least one text.");
            return null;
        }

        var align0 = map.Find("align") is { } alignEntry ? ReadAlign(alignEntry.Value) ?? TextAlignment.Left : TextAlignment.Left;
        var valign = map.Find("valign") is { } valignEntry ? ReadValign(valignEntry.Value, ContentValign.Top) : ContentValign.Top;
        var gap = map.Find("gap") is { } gapEntry ? Points(gapEntry.Value, "'gap'", 0, 0, 1000) ?? 0 : 0;
        var background = map.Find("background") is { } backgroundEntry ? Color(backgroundEntry.Value, "'background'") : null;
        var padding = map.Find("padding") is { } paddingEntry ? ReadInsets(paddingEntry.Value, "'padding'") : new Insets(0, 0, 0, 0);
        double rotate = isWatermark ? 45 : 0;
        if (map.Find("rotate") is { } rotateEntry)
        {
            rotate = Number(rotateEntry.Value, "'rotate'", -360, 360) ?? rotate;
        }

        var artifact = isWatermark;
        if (map.Find("artifact") is { } artifactEntry)
        {
            artifact = _binder.AsBool(artifactEntry.Value, "'artifact'") ?? artifact;
        }

        return new TextLayer(id, z, on, when, opacity, box, entries, align0, valign, gap, background, padding, rotate, artifact, ReadRadius(map));
    }

    /// <summary>
    ///     Reads a text alignment.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The alignment, or <see langword="null"/> after a problem was reported.</returns>
    private TextAlignment? ReadAlign(YamlNode node)
    {
        switch (_binder.AsText(node, "'align'"))
        {
            case "left":
                return TextAlignment.Left;
            case "center":
                return TextAlignment.Center;
            case "right":
                return TextAlignment.Right;
            case null:
                return null;
            default:
                _binder.Error(node, "'align' of a layer must be left, center, or right.");
                return null;
        }
    }

    /// <summary>
    ///     Reads a corner radius in points.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The radius in points.</returns>
    private double ReadRadius(YamlMap map) =>
        map.Find("radius") is { } entry ? Points(entry.Value, "'radius'", 0, 0, 1000) ?? 0 : 0;

    /// <summary>
    ///     Reads the outline color and width of a rectangle layer.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="width">Receives the outline width in points.</param>
    /// <returns>The color, or <see langword="null"/> for no outline.</returns>
    private Rgb? ReadStroke(YamlMap map, out double width)
    {
        width = 0.75;
        if (map.Find("stroke") is not { } entry || entry.Value is YamlScalar { IsNone: true } || _binder.AsMap(entry.Value, "'stroke'") is not { } stroke)
        {
            return null;
        }

        _binder.CheckKeys(stroke, ["color", "width"], "'stroke'");
        if (stroke.Find("width") is { } widthEntry)
        {
            width = Points(widthEntry.Value, "'width'", 0, 0, 100) ?? width;
        }

        return stroke.Find("color") is { } colorEntry ? Color(colorEntry.Value, "'color'") : Grey;
    }

    /// <summary>
    ///     Reads the look of a line or rule.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The rule, or <see langword="null"/> for none.</returns>
    private RuleSpec? ReadRuleSpec(YamlMap map)
    {
        // The keys of a rule layer sit on the layer itself; the slot rule reader takes them from a 'rule' map
        var entries = map.Entries.Where(e => e.Key is "style" or "color" or "thickness" or "gap").ToList();
        var holder = new YamlMap(map.Source, map.Line, map.Column, [new YamlEntry("rule", map.Line, map.Column, new YamlMap(map.Source, map.Line, map.Column, entries))]);
        return ReadSlotRule(holder);
    }

    /// <summary>
    ///     Reads insets given as one, two, or four lengths.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <returns>The insets.</returns>
    private Insets ReadInsets(YamlNode node, string what)
    {
        var values = new List<double>();
        var items = node is YamlSequence sequence ? sequence.Items : [node];
        foreach (var item in items)
        {
            if (Points(item, what, 0, 0, 1000) is { } points)
            {
                values.Add(points);
            }
        }

        return values.Count switch
        {
            1 => new Insets(values[0], values[0], values[0], values[0]),
            2 => new Insets(values[0], values[1], values[0], values[1]),
            4 => new Insets(values[0], values[1], values[2], values[3]),
            _ => ReportInsets(node, what)
        };
    }

    /// <summary>
    ///     Reports insets of the wrong shape and gives zero insets.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <returns>Zero insets.</returns>
    private Insets ReportInsets(YamlNode node, string what)
    {
        _binder.Error(node, $"{what} must be one length, two lengths (vertical, horizontal), or four (top, right, bottom, left).");
        return new Insets(0, 0, 0, 0);
    }

    /// <summary>
    ///     Reads the box of a layer: an edge box or an anchored box.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The box.</returns>
    private Box ReadBox(YamlNode node)
    {
        var whole = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        if (_binder.AsMap(node, "'box'") is not { } map)
        {
            return whole;
        }

        _binder.CheckKeys(map, ["of", "left", "right", "top", "bottom", "width", "height", "inset", "anchor", "x", "y"], "'box'");
        var of = BoxReference.Page;
        if (map.Find("of") is { } ofEntry)
        {
            switch (_binder.AsText(ofEntry.Value, "'of'"))
            {
                case "page":
                    break;
                case "content":
                    of = BoxReference.Content;
                    break;
                default:
                    _binder.Error(ofEntry.Value, "'of' must be page or content.");
                    break;
            }
        }

        Length? Size(string key) => map.Find(key) is { Value: YamlScalar scalar } && TryLength(scalar, $"'{key}'", out var length)
            ? NotNegative(scalar, key, length)
            : OtherThanScalar(map, key);
        Length? Offset(string key) => map.Find(key) is { Value: YamlScalar scalar } && TryLength(scalar, $"'{key}'", out var length)
            ? length
            : OtherThanScalar(map, key);

        var width = Size("width");
        var height = Size("height");
        if (map.Find("anchor") is { } anchorEntry)
        {
            if (new[] { "left", "right", "top", "bottom", "inset" }.Any(key => map.Find(key) is not null))
            {
                _binder.Error(map, "A box has either edges (left, right, top, bottom, inset) or an anchor with x and y, not both.");
            }

            var name = _binder.AsText(anchorEntry.Value, "'anchor'") ?? "top-left";
            var index = Array.IndexOf(AnchorNames, name);
            if (index < 0)
            {
                _binder.Error(anchorEntry.Value, $"The anchor '{name}' is not known; the anchors are {string.Join(", ", AnchorNames)}.");
                index = 0;
            }

            return new AnchorBox(of, (Anchor)index, Offset("x") ?? Length.Zero, Offset("y") ?? Length.Zero, width, height);
        }

        if (map.Find("x") is not null || map.Find("y") is not null)
        {
            _binder.Error(map, "'x' and 'y' belong to a box with an 'anchor'.");
        }

        Length? left = Offset("left"), right = Offset("right"), top = Offset("top"), bottom = Offset("bottom");
        if (map.Find("inset") is { } insetEntry)
        {
            var inset = ReadLengthList(insetEntry.Value, "'inset'");
            if (inset.Count is 1 or 2 or 4)
            {
                var (t, r, b, l) = inset.Count switch
                {
                    1 => (inset[0], inset[0], inset[0], inset[0]),
                    2 => (inset[0], inset[1], inset[0], inset[1]),
                    _ => (inset[0], inset[1], inset[2], inset[3])
                };
                left ??= l;
                right ??= r;
                top ??= t;
                bottom ??= b;
            }
            else
            {
                _binder.Error(insetEntry.Value, "'inset' must be one length, two (vertical, horizontal), or four (top, right, bottom, left).");
            }
        }

        if (new[] { left, right, width }.Count(v => v is not null) == 3)
        {
            _binder.Error(map, "A box takes at most two of left, right, and width.");
        }

        if (new[] { top, bottom, height }.Count(v => v is not null) == 3)
        {
            _binder.Error(map, "A box takes at most two of top, bottom, and height.");
        }

        return new EdgeBox(of, left, right, top, bottom, width, height);
    }

    /// <summary>
    ///     Checks that a length is not negative.
    /// </summary>
    /// <param name="scalar">The scalar that holds the value.</param>
    /// <param name="key">The key to read.</param>
    /// <param name="length">The length that was read.</param>
    /// <returns>The length, or <see langword="null"/> after a problem was reported.</returns>
    private Length? NotNegative(YamlScalar scalar, string key, Length length)
    {
        if (length.Value < 0)
        {
            _binder.Error(scalar, $"'{key}' must not be negative.");
            return Length.Zero;
        }

        return length;
    }

    /// <summary>
    ///     Reports a key that must be a scalar and is not.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="key">The key to read.</param>
    /// <returns>The length, or <see langword="null"/> after a problem was reported.</returns>
    private Length? OtherThanScalar(YamlMap map, string key)
    {
        if (map.Find(key) is { } entry && entry.Value is not YamlScalar)
        {
            _binder.Error(entry.Value, $"'{key}' must be a length such as 12pt, 0.5in, 10mm, or 5%.");
        }

        return null;
    }

    /// <summary>
    ///     Reads a list of lengths.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <returns>The lengths.</returns>
    private List<Length> ReadLengthList(YamlNode node, string what)
    {
        var result = new List<Length>();
        foreach (var item in node is YamlSequence sequence ? sequence.Items : [node])
        {
            if (item is YamlScalar scalar && TryLength(scalar, what, out var length))
            {
                result.Add(length);
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads the page size and orientation of a template.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The geometry.</returns>
    private PageGeometry ReadGeometry(YamlMap map)
    {
        double width = 612, height = 792;
        if (map.Find("size") is { } size)
        {
            if (size.Value is YamlScalar scalar)
            {
                switch (scalar.Value)
                {
                    case "letter":
                        break;
                    case "a4":
                        (width, height) = (595.28, 841.89);
                        break;
                    case "a5":
                        (width, height) = (419.53, 595.28);
                        break;
                    default:
                        _binder.Error(scalar, "'size' must be letter, a4, a5, or a map with 'width' and 'height'.");
                        break;
                }
            }
            else if (_binder.AsMap(size.Value, "'size'") is { } sizeMap)
            {
                _binder.CheckKeys(sizeMap, ["width", "height"], "'size'");
                width = sizeMap.Find("width") is { } w ? Points(w.Value, "'width'", 0, 20, 5000) ?? width : width;
                height = sizeMap.Find("height") is { } h ? Points(h.Value, "'height'", 0, 20, 5000) ?? height : height;
            }
        }

        if (map.Find("orientation") is { } orientation)
        {
            switch (_binder.AsText(orientation.Value, "'orientation'"))
            {
                case "portrait":
                    if (width > height)
                    {
                        (width, height) = (height, width);
                    }

                    break;
                case "landscape":
                    if (width < height)
                    {
                        (width, height) = (height, width);
                    }

                    break;
                default:
                    _binder.Error(orientation.Value, "'orientation' must be portrait or landscape.");
                    break;
            }
        }

        return new PageGeometry(width, height);
    }

    /// <summary>
    ///     Reads the margins of a template; a value that is negative or leaves too little room for content is reported and not used.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="geometry">The page size.</param>
    /// <returns>The margins.</returns>
    private Margins ReadMargins(YamlMap map, PageGeometry geometry)
    {
        var all = Length.Points(72);
        Length top = all, right = all, bottom = all, left = all, gutter = Length.Zero;
        var mirror = false;
        if (map.Find("margins") is not { } entry)
        {
            return new Margins(top, right, bottom, left, gutter, mirror);
        }

        if (entry.Value is YamlScalar single)
        {
            if (TryMargin(single, "'margins'", out var length))
            {
                top = right = bottom = left = length;
            }
        }
        else if (_binder.AsMap(entry.Value, "'margins'") is { } marginMap)
        {
            _binder.CheckKeys(marginMap, ["top", "right", "bottom", "left", "gutter", "mirror"], "'margins'");
            Length Side(string key, Length fallback) =>
                marginMap.Find(key) is { Value: YamlScalar scalar } && TryMargin(scalar, $"'{key}'", out var length) ? length : fallback;
            top = Side("top", top);
            right = Side("right", right);
            bottom = Side("bottom", bottom);
            left = Side("left", left);
            gutter = Side("gutter", gutter);
            mirror = marginMap.Find("mirror") is { } mirrorEntry && (_binder.AsBool(mirrorEntry.Value, "'mirror'") ?? false);
        }

        var result = new Margins(top, right, bottom, left, gutter, mirror);
        var frame = result.Frame(geometry, PageSide.Recto);
        if (frame.Width < 36 || frame.Height < 36)
        {
            _binder.Error(entry.Value, "The margins leave less than half an inch for content.");
            return new Margins(all, all, all, all, Length.Zero, false);
        }

        return result;
    }

    /// <summary>
    ///     Reads the distance of a header or footer from the page edge.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="key">The key to read.</param>
    /// <param name="pageHeight">The height of the page in points.</param>
    /// <param name="fallback">The value used when the node is missing or invalid.</param>
    /// <returns>The distance in points.</returns>
    private double Distance(YamlMap map, string key, double pageHeight, double fallback) =>
        map.Find(key) is { } entry ? Points(entry.Value, $"'{key}'", pageHeight, 0, 1000) ?? fallback : fallback;

    /// <summary>
    ///     Reads the header or footer of a template.
    /// </summary>
    /// <param name="template">The template map.</param>
    /// <param name="key">The key to read.</param>
    /// <param name="theme">The theme being built, for its styles and fonts.</param>
    /// <returns>The header or footer, or <see langword="null"/> for none.</returns>
    private SlotSet? ReadSlotSet(YamlMap template, string key, Theme theme)
    {
        if (template.Find(key) is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return null;
        }

        if (entry.Value is YamlScalar { Value: Inherit })
        {
            // A resolved 'inherit' is removed before the templates merge; one that is left has no parent slot to take it from
            _binder.Error(entry.Value, $"'{key}: {Inherit}' needs a template that inherits one with a {key}; this template has no parent that supplies it (the default template has none, and a parent with '{key}: none' supplies none).");
            return null;
        }

        if (_binder.AsMap(entry.Value, $"'{key}'") is not { } map)
        {
            return null;
        }

        _binder.CheckKeys(map, SlotKeys, $"'{key}'");
        string? style = map.Find("style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'style'") : null;
        if (style is not null && !theme.Styles.ContainsKey(style) && style != "furn")
        {
            _binder.Error(map.Find("style")!.Value, $"The style '{style}' is not defined under 'styles'.");
            style = null;
        }

        var inset = map.Find("inset") is { } insetEntry ? ReadSlotInset(insetEntry.Value) : null;

        // 'all' (or cells written directly on the set) is the base of 'odd' and 'even'; a row given for odd or even
        // is merged over it, so one cell can be changed without restating the others. A 'valign' written on the set
        // itself joins the base as the vertical alignment of every cell that sets none
        YamlNode all = new YamlMap(map.Source, map.Line, map.Column, [.. map.Entries.Where(e => e.Key is "left" or "center" or "right" or "valign")]);
        if (map.Find("all") is { } allEntry)
        {
            all = ThemeLayers.Merge(all, allEntry.Value);
        }

        SlotRow? Row(string name)
        {
            var node = map.Find(name) is { } specific ? ThemeLayers.Merge(all, specific.Value) : all;
            return node is YamlMap rowMap ? ReadRow(rowMap) : null;
        }

        var suppressFirst = map.Find("first") is { Value: YamlScalar { IsNone: true } };
        var first = map.Find("first") is { Value: YamlMap } ? Row("first") : null;
        return new SlotSet(style, ReadSlotRule(map), Row("odd"), Row("even"), first, suppressFirst, inset);
    }

    /// <summary>
    ///     Reads the inset of a header or footer: one length for both sides, or a map with <c>left</c> and <c>right</c>.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The inset, or <see langword="null"/> after a problem was reported.</returns>
    private SlotInset? ReadSlotInset(YamlNode node)
    {
        if (node is YamlMap map)
        {
            _binder.CheckKeys(map, ["left", "right"], "'inset'");
            var left = map.Find("left") is { } leftEntry ? AbsolutePoints(leftEntry.Value, "'inset' left", -InsetLimit, InsetLimit) ?? 0 : 0;
            var right = map.Find("right") is { } rightEntry ? AbsolutePoints(rightEntry.Value, "'inset' right", -InsetLimit, InsetLimit) ?? 0 : 0;
            return new SlotInset(left, right);
        }

        return AbsolutePoints(node, "'inset'", -InsetLimit, InsetLimit) is { } both ? new SlotInset(both, both) : null;
    }

    /// <summary>
    ///     The largest distance in points that a header or footer inset or a rule offset may have.
    /// </summary>
    private const double InsetLimit = 200;

    /// <summary>
    ///     Reads a length in an absolute unit (points, millimeters, centimeters, or inches) and converts it to points;
    ///     a percentage or an <c>em</c> has no reference in a header or footer and is reported.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="min">The least accepted value in points.</param>
    /// <param name="max">The largest accepted value in points.</param>
    /// <returns>The length in points, or <see langword="null"/> after a problem was reported.</returns>
    private double? AbsolutePoints(YamlNode node, string what, double min, double max)
    {
        if (node is YamlScalar scalar && Length.TryParse(scalar.Value, out var length) && length.Unit is LengthUnit.Percent or LengthUnit.Em)
        {
            _binder.Error(node, $"{what} must be an absolute length such as 6pt, 0.1in, or 2mm, not '{scalar.Value}'.");
            return null;
        }

        return Points(node, what, 0, min, max);
    }

    /// <summary>
    ///     Reads a row of three cells.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The row, or <see langword="null"/> when there is none.</returns>
    private SlotRow? ReadRow(YamlMap map)
    {
        _binder.CheckKeys(map, RowKeys, "a header or footer row");
        ContentValign? valign = map.Find("valign") is { } valignEntry ? ReadValign(valignEntry.Value, ContentValign.Top) : null;
        var row = new SlotRow(ReadCell(map, "left"), ReadCell(map, "center"), ReadCell(map, "right"), valign);
        return row.Left is null && row.Center is null && row.Right is null ? null : row;
    }

    /// <summary>
    ///     Reads one cell of a row.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="key">The key to read.</param>
    /// <returns>The cell, or <see langword="null"/> when there is none.</returns>
    private SlotCell? ReadCell(YamlMap map, string key)
    {
        if (map.Find(key) is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return null;
        }

        string? style = null;
        CellBox? box = null;
        RuleSpec? rule = null;
        ContentValign? valign = null;
        TextAlignment? align = null;
        var node = entry.Value;
        if (node is YamlMap cell)
        {
            _binder.CheckKeys(cell, CellKeys, $"the cell '{key}'");
            if (cell.Find("valign") is { } valignEntry)
            {
                valign = ReadValign(valignEntry.Value, ContentValign.Top);
            }

            if (cell.Find("align") is { } alignEntry)
            {
                align = ReadCellAlign(alignEntry.Value);
            }
            if (cell.Find("box") is { } boxEntry && boxEntry.Value is not YamlScalar { IsNone: true })
            {
                box = ReadCellBox(boxEntry.Value);
            }

            rule = ReadSlotRule(cell);
            style = cell.Find("style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'style'") : null;
            if (cell.Find("text") is not { } text)
            {
                _binder.Error(cell, $"The cell '{key}' needs 'text'.");
                return null;
            }

            node = text.Value;
        }

        var lines = _binder.AsTextList(node, $"the cell '{key}'");
        return new SlotCell(lines, style, box, rule, valign, align);
    }

    /// <summary>
    ///     Reads the alignment of the text of a header or footer cell: left, center, or right.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The alignment, or <see langword="null"/> after a problem was reported.</returns>
    private TextAlignment? ReadCellAlign(YamlNode node)
    {
        switch (_binder.AsText(node, "'align'"))
        {
            case "left":
                return TextAlignment.Left;
            case "center":
                return TextAlignment.Center;
            case "right":
                return TextAlignment.Right;
            case null:
                return null;
            default:
                _binder.Error(node, "'align' of a header or footer cell must be left, center, or right.");
                return null;
        }
    }

    /// <summary>
    ///     Reads the badge box behind the text of a cell.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The box, or <see langword="null"/> for none.</returns>
    private CellBox? ReadCellBox(YamlNode node)
    {
        if (_binder.AsMap(node, "'box'") is not { } map)
        {
            return null;
        }

        _binder.CheckKeys(map, ["background", "padding", "min-width", "width", "height", "radius"], "the box of a cell");
        var background = map.Find("background") is { } backgroundEntry ? Color(backgroundEntry.Value, "'background'") : null;
        var padding = map.Find("padding") is { } paddingEntry ? ReadInsets(paddingEntry.Value, "'padding'") : new Insets(0, 0, 0, 0);
        var minWidth = map.Find("min-width") is { } minEntry ? Points(minEntry.Value, "'min-width'", 0, 0, 2000) ?? 0 : 0;
        double? width = map.Find("width") is { } widthEntry ? Points(widthEntry.Value, "'width'", 0, 0, 2000) : null;
        double? height = map.Find("height") is { } heightEntry ? Points(heightEntry.Value, "'height'", 0, 0, 2000) : null;
        return new CellBox(background, padding, minWidth, width, height, ReadRadius(map));
    }

    /// <summary>
    ///     Reads the rule on the content side of a header or footer.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <returns>The rule, or <see langword="null"/> for none.</returns>
    private RuleSpec? ReadSlotRule(YamlMap map)
    {
        if (map.Find("rule") is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return null;
        }

        if (_binder.AsMap(entry.Value, "'rule'") is not { } rule)
        {
            return null;
        }

        _binder.CheckKeys(rule, ["style", "color", "thickness", "gap", "offset"], "'rule'");
        var style = RuleLineStyle.Single;
        if (rule.Find("style") is { } styleEntry)
        {
            switch (_binder.AsText(styleEntry.Value, "'style'"))
            {
                case "single":
                    break;
                case "double":
                    style = RuleLineStyle.Double;
                    break;
                case "none":
                    return null;
                default:
                    _binder.Error(styleEntry.Value, "The rule 'style' must be single, double, or none.");
                    break;
            }
        }

        var color = rule.Find("color") is { } colorEntry ? Color(colorEntry.Value, "'color'") ?? Grey : Grey;
        var thickness = rule.Find("thickness") is { } thicknessEntry
            ? Points(thicknessEntry.Value, "'thickness'", 0, 0.1, 50) ?? DefaultThickness(style)
            : DefaultThickness(style);
        var gap = rule.Find("gap") is { } gapEntry ? Points(gapEntry.Value, "'gap'", 0, 0, 50) ?? thickness / 3 : thickness / 3;
        double? offset = rule.Find("offset") is { } offsetEntry ? AbsolutePoints(offsetEntry.Value, "'offset'", 0, InsetLimit) : null;
        return new RuleSpec(style, color, thickness, Math.Min(gap, thickness * 0.8), offset);
    }

    /// <summary>
    ///     Gets the color of a rule that gives none.
    /// </summary>
    private static Rgb Grey => new(0x80, 0x80, 0x80);

    /// <summary>
    ///     Gets the thickness of a rule that gives none.
    /// </summary>
    /// <param name="style">The style.</param>
    private static double DefaultThickness(RuleLineStyle style) => style == RuleLineStyle.Double ? 3 : 0.75;

    /// <summary>
    ///     Reads a number in a range.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="min">The least accepted value.</param>
    /// <param name="max">The largest accepted value.</param>
    /// <returns>The number, or <see langword="null"/> after a problem was reported.</returns>
    private double? Number(YamlNode node, string what, double min, double max)
    {
        if (node is YamlScalar scalar
            && double.TryParse(scalar.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && value >= min && value <= max)
        {
            return value;
        }

        _binder.Error(node, $"{what} must be a number from {min.ToString(CultureInfo.InvariantCulture)} to {max.ToString(CultureInfo.InvariantCulture)}.");
        return null;
    }

    /// <summary>
    ///     Reads a length and converts it to points.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="reference">The length that a percentage is of, in points.</param>
    /// <param name="min">The least accepted value.</param>
    /// <param name="max">The largest accepted value.</param>
    /// <returns>The length in points, or <see langword="null"/> after a problem was reported.</returns>
    private double? Points(YamlNode node, string what, double reference, double min, double max)
    {
        if (node is YamlScalar scalar && TryLength(scalar, what, out var length))
        {
            var points = length.ToPoints(reference);
            if (points >= min && points <= max)
            {
                return points;
            }

            _binder.Error(node, $"{what} must be from {min.ToString(CultureInfo.InvariantCulture)}pt to {max.ToString(CultureInfo.InvariantCulture)}pt.");
            return null;
        }

        if (node is not YamlScalar)
        {
            _binder.Error(node, $"{what} must be a length such as 12pt, 0.5in, 10mm, or 5%.");
        }

        return null;
    }

    /// <summary>
    ///     Reads a margin: a length that is not negative, because a negative margin would grow the content frame beyond
    ///     the page edge. A negative value is reported and refused, so the caller keeps the value it had.
    /// </summary>
    /// <param name="scalar">The scalar that holds the length.</param>
    /// <param name="what">What is being read, for messages.</param>
    /// <param name="length">Receives the length; zero when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the scalar is a margin that can be used.</returns>
    private bool TryMargin(YamlScalar scalar, string what, out Length length)
    {
        if (!TryLength(scalar, what, out length))
        {
            return false;
        }

        if (length.Value < 0)
        {
            _binder.Error(scalar, $"{what} must not be negative, not '{scalar.Value}'; the margin was kept as it was.");
            length = Length.Zero;
            return false;
        }

        return true;
    }

    /// <summary>
    ///     Reads a length such as <c>12pt</c>, <c>0.5in</c>, <c>10mm</c>, or <c>5%</c> from a scalar and reports a text that is not one.
    /// </summary>
    /// <param name="scalar">The scalar that holds the length.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="length">Receives the length; zero when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the scalar is a length.</returns>
    private bool TryLength(YamlScalar scalar, string what, out Length length)
    {
        if (Length.TryParse(scalar.Value, out length))
        {
            return true;
        }

        _binder.Error(scalar, $"{what} must be a length such as 12pt, 0.5in, 10mm, or 5%, not '{scalar.Value}'.");
        return false;
    }

    /// <summary>
    ///     Reads a color: <c>#RRGGBB</c> or a <c>$name</c> of the palette; anything else is reported.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <returns>The color, or <see langword="null"/> after a problem was reported.</returns>
    private Rgb? Color(YamlNode node, string what)
    {
        if (node is not YamlScalar scalar)
        {
            _binder.Error(node, $"{what} must be a color (#RRGGBB or $palette-name).");
            return null;
        }

        if (scalar.Value.StartsWith('$'))
        {
            if (_palette.TryGetValue(scalar.Value[1..], out var named))
            {
                return named;
            }

            _binder.Error(node, $"{what} names the palette color '{scalar.Value}', which is not defined under 'palette'.");
            return null;
        }

        if (TryHex(scalar.Value, out var color))
        {
            return color;
        }

        _binder.Error(node, $"{what} must be a color (#RRGGBB or $palette-name), not '{scalar.Value}'.");
        return null;
    }

    /// <summary>
    ///     Parses a hexadecimal color without letting the format exception out.
    /// </summary>
    /// <param name="text">The text, such as <c>#1A2B3C</c>.</param>
    /// <param name="color">Receives the color; the default color when the result is <see langword="false"/>.</param>
    /// <returns><see langword="true"/> when the text is a color.</returns>
    private static bool TryHex(string text, out Rgb color)
    {
        try
        {
            color = Rgb.FromHex(text);
            return true;
        }
        catch (FormatException)
        {
            color = default;
            return false;
        }
    }
}
