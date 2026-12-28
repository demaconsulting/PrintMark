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
///         <c>text-transform</c>, <c>letter-spacing</c>, <c>font-variant</c>, and <c>small-caps-size</c> of the text styles, the
///         <c>keep-space-at-top</c> of the block styles, the <c>indent</c> of the table of contents
///         levels, the <c>inline-code</c> size and color, the <c>line-height</c> of lists, and the character styles of
///         <c>spans</c> that <c>[text]{.class}</c> names),
///         <c>navigation</c> (bookmarks and the table of contents with page numbers on or off, a glyph or drawn connector, a leader
///         with its spacing, and a number gap),
///         <c>constants</c> (fixed texts that fields read as <c>{theme.name}</c>),
///         <c>defaults.parts</c>, and <c>page-templates</c> (size, orientation, margins with mirror and gutter, style,
///         header and footer distances, header and footer slot sets with cell boxes, rules (with the gap to the content),
///         and vertical alignment,
///         <c>content.valign</c> and
///         <c>content: none</c>, template-scoped <c>styles</c>, <c>background</c>, and <c>layers</c> of the kinds rect,
///         image, text, rule, and watermark). Ignored with a warning: <c>content.columns</c>.
///     </para>
/// </remarks>
internal sealed partial class ThemeBinder
{
    /// <summary>
    ///     The word that makes a page template take the header or footer of the template it inherits, ignoring a
    ///     <c>none</c> that a lower theme layer wrote for the same template.
    /// </summary>
    private const string Inherit = "inherit";

    /// <summary>
    ///     Receives every problem found while the theme is read.
    /// </summary>
    private readonly List<Diagnostic> _diagnostics;

    /// <summary>
    ///     Receives the faces that the styles ask for, with the place of the key in the theme file (for <c>PM0052</c>), or
    ///     <see langword="null"/> when the caller keeps none.
    /// </summary>
    private readonly FaceOrigins? _origins;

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
    ///     The texts of the theme that may name span classes but are read before the classes are: the signatory titles and
    ///     group texts, checked against <c>styles.spans</c> once the styles are read.
    /// </summary>
    private readonly List<(YamlNode Node, string Text)> _pendingSpanTexts = [];

    /// <summary>
    ///     The nodes of the layer-relative edges (<c>top: {below: id}</c>, <c>bottom: {above: id}</c>) of the boxes that were
    ///     read, by box (compared by reference), so that the references can be checked with their line once the layers of a
    ///     template are known.
    /// </summary>
    private readonly Dictionary<Box, (YamlNode? Top, YamlNode? Bottom)> _edgeNodes = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Initializes a new instance of the <see cref="ThemeBinder"/> class.
    /// </summary>
    /// <param name="diagnostics">Receives the problems.</param>
    /// <param name="origins">Receives the faces that the styles ask for and where, or <see langword="null"/> to keep none.</param>
    private ThemeBinder(List<Diagnostic> diagnostics, FaceOrigins? origins)
    {
        _diagnostics = diagnostics;
        _origins = origins;
        _binder = new YamlBinder(diagnostics) { OncePerNode = true };
    }

    /// <summary>
    ///     Reports every key of a map that the key table does not list for its place.
    /// </summary>
    /// <remarks>
    ///     Every check of the binder goes through here, so that the table of <see cref="ThemeKeys"/> is the only list of
    ///     the keys that a theme file accepts.
    /// </remarks>
    /// <param name="map">The map to check.</param>
    /// <param name="keys">The keys that are valid at the place of the map.</param>
    /// <param name="place">Names the place in the message.</param>
    private void CheckKeys(YamlMap map, ThemeKeySet keys, string place) =>
        _binder.CheckKeys(map, keys.Keys, place);

    /// <summary>
    ///     Types a merged theme tree.
    /// </summary>
    /// <param name="tree">The merged tree.</param>
    /// <param name="diagnostics">Receives the problems found.</param>
    /// <param name="origins">
    ///     Receives each face that a style asks for with the place of its key, so that the report of a face that a family
    ///     lacks can name the style; <see langword="null"/> (the default) keeps none.
    /// </param>
    /// <returns>The theme.</returns>
    public static Theme Bind(YamlMap tree, List<Diagnostic> diagnostics, FaceOrigins? origins = null)
    {
        // A template that inherits another one binds the layers of its parent again; the binder reports a problem of one
        // node of the tree once, so the repeat is dropped while two problems that merely look alike (two texts on one line
        // that use the same undefined class) are both reported, each at its own node.
        return new ThemeBinder(diagnostics, origins).BindRoot(tree) with { TemplateOrigins = CollectTemplateOrigins(tree) };
    }

    /// <summary>
    ///     Records the file and line of every text of the tree that has a brace (a field, or a malformed one such as a lone
    ///     closing brace, which is reported too), so that a report about a field of a template can name the theme file and
    ///     line that wrote it.
    /// </summary>
    /// <param name="tree">The merged tree, whose nodes keep the file and line they were read from.</param>
    /// <returns>The index of the texts with a field.</returns>
    private static TemplateOrigins CollectTemplateOrigins(YamlMap tree)
    {
        var origins = new TemplateOrigins();
        var pending = new Stack<YamlNode>();
        pending.Push(tree);
        while (pending.Count > 0)
        {
            switch (pending.Pop())
            {
                case YamlScalar scalar when scalar.Value.AsSpan().IndexOfAny('{', '}') >= 0:
                    origins.Add(scalar.Value, scalar.Source, scalar.Line);
                    break;
                case YamlSequence sequence:
                    foreach (var item in sequence.Items.Reverse())
                    {
                        pending.Push(item);
                    }

                    break;
                case YamlMap map:
                    foreach (var entry in map.Entries.Reverse())
                    {
                        pending.Push(entry.Value);
                    }

                    break;
            }
        }

        return origins;
    }

    /// <summary>
    ///     Binds the root of a theme file: reads each section over the built-in baseline and reports problems.
    /// </summary>
    /// <param name="root">The root map of the theme.</param>
    /// <returns>The bound theme.</returns>
    private Theme BindRoot(YamlMap root)
    {
        CheckKeys(root, ThemeKeys.Root, "the theme");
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
        theme = theme with { Markdown = theme.Markdown with { Footnotes = ReadFootnotes(root, theme), CrossReferences = ReadCrossReferences(root, theme.Markdown.CrossReferences) } };
        foreach (var (node, text) in _pendingSpanTexts)
        {
            CheckSpanClasses(text, node, theme.Spans);
        }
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

            CheckKeys(faces, ThemeKeys.Fonts, $"the font '{family.Key}'");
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

            // The files of the other weights (light, extra-bold-italic, and so on), in the order of the slots
            var others = new List<FontFileSpec>();
            foreach (var (key, weight, italic) in FontWeight.FaceSlots.Where(slot => slot.Key is not ("regular" or "bold" or "italic" or "bold-italic")))
            {
                if (Face(key) is { } path)
                {
                    others.Add(new FontFileSpec(path, weight, italic));
                }
            }

            _fonts[family.Key] = new FontSpec(family.Key, regular, Face("bold"), Face("italic"), Face("bold-italic"), others.Count == 0 ? null : others);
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

        CheckKeys(map, ThemeKeys.Typography, "'typography'");
        return new Typography(
            map.Find("kerning") is { } kerning ? _binder.AsBool(kerning.Value, "'kerning'") ?? result.Kerning : result.Kerning,
            map.Find("justify") is { } justify ? _binder.AsBool(justify.Value, "'justify'") ?? result.Justify : result.Justify,
            map.Find("widows") is { } widows ? _binder.AsInt(widows.Value, "'widows'", 1, 10) ?? result.Widows : result.Widows,
            map.Find("orphans") is { } orphans ? _binder.AsInt(orphans.Value, "'orphans'", 1, 10) ?? result.Orphans : result.Orphans,
            map.Find("script-scale") is { } scale ? Number(scale.Value, "'script-scale'", 0.3, 1) ?? result.ScriptScale : result.ScriptScale,
            map.Find("superscript-rise") is { } rise ? Number(rise.Value, "'superscript-rise'", 0, 1) ?? result.SuperscriptRise : result.SuperscriptRise,
            map.Find("subscript-drop") is { } drop ? Number(drop.Value, "'subscript-drop'", 0, 1) ?? result.SubscriptDrop : result.SubscriptDrop,
            map.Find("break-tokens") is { } breakTokens ? _binder.AsBool(breakTokens.Value, "'break-tokens'") ?? result.BreakTokens : result.BreakTokens,
            map.Find("fallback-fonts") is { } fallback ? ReadFallbackFonts(fallback.Value) ?? result.FallbackFonts : result.FallbackFonts);
    }

    /// <summary>
    ///     Reads <c>fallback-fonts</c> of the typography: the families of the <c>fonts</c> section that draw the characters
    ///     none of the bundled fonts has, as a list of names, a single name, or <c>none</c> for no fallback fonts.
    /// </summary>
    /// <remarks>
    ///     <see cref="ReadFonts"/> runs first, so a name is checked against the families that the theme defines (ignoring
    ///     case). An unknown name is reported with the key and the name and left out, a repeated name is left out, and the
    ///     order of the rest is kept (the first font that has a character draws it).
    /// </remarks>
    /// <param name="node">The value of the key.</param>
    /// <returns>The family names as the theme defines them, in order; <see langword="null"/> after a problem with the shape of the value was reported.</returns>
    private IReadOnlyList<string>? ReadFallbackFonts(YamlNode node)
    {
        const string What = "'fallback-fonts' of 'typography'";
        if (node is YamlScalar { IsNone: true })
        {
            return [];
        }

        var items = node is YamlSequence sequence ? sequence.Items : [node];
        var names = new List<string>();
        foreach (var item in items)
        {
            if (item is not YamlScalar { IsNone: false } scalar || string.IsNullOrWhiteSpace(scalar.Value))
            {
                _binder.Error(item, $"{What} must be the name of a font or a list of names of fonts that the theme defines under 'fonts'.");
                return null;
            }

            if (!_fonts.TryGetValue(scalar.Value.Trim(), out var font))
            {
                _binder.Error(scalar, $"{What} names the font '{scalar.Value.Trim()}', which the theme does not define under 'fonts'.");
            }
            else if (!names.Contains(font.Family, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(font.Family);
            }
        }

        return names;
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

        CheckKeys(map, ThemeKeys.HeadingNumbers, "'heading-numbers'");
        return new HeadingNumbering(
            map.Find("enabled") is { } enabled ? _binder.AsBool(enabled.Value, "'enabled'") ?? result.Enabled : result.Enabled,
            map.Find("format") is { } format ? _binder.AsText(format.Value, "'format'") ?? result.Format : result.Format,
            map.Find("depth") is { } depth ? _binder.AsInt(depth.Value, "'depth'", 1, 6) ?? result.Depth : result.Depth,
            map.Find("gap") is { } gap ? ReadLevelGaps(gap.Value, "'gap' of 'heading-numbers'") ?? result.Gap : result.Gap)
        {
            Appendix = map.Find("appendix")?.Value is { } appendixNode && _binder.AsMap(appendixNode, "'appendix' of 'heading-numbers'") is { } appendixMap
                ? ReadAppendixNumbering(appendixMap, result.Appendix)
                : result.Appendix,
            Suffix = map.Find("suffix") is { } suffix ? ReadLevelSuffixes(suffix.Value) ?? result.Suffix : result.Suffix
        };
    }

    /// <summary>
    ///     Reads the text after the number of each level: a list of at most six texts, one for each level.
    /// </summary>
    /// <remarks>
    ///     A text, a map, an entry that is not text, and a list of more than six are each reported with file and line;
    ///     the whole key is then ignored. A list shorter than the depth gives no text for the levels it does not name.
    /// </remarks>
    /// <param name="node">The value of the key.</param>
    /// <returns>The texts, or <see langword="null"/> after a problem was reported.</returns>
    private LevelSuffixes? ReadLevelSuffixes(YamlNode node)
    {
        if (node is not YamlSequence sequence)
        {
            _binder.Error(node, "'suffix' of 'heading-numbers' must be a list of text, one for each level.");
            return null;
        }

        if (sequence.Items.Count > LevelSuffixes.MaxLevels)
        {
            _binder.Error(node, $"'suffix' of 'heading-numbers' must have at most {LevelSuffixes.MaxLevels} entries, one for each level.");
            return null;
        }

        var values = new List<string>();
        var valid = true;
        foreach (var item in sequence.Items)
        {
            if (_binder.AsText(item, "An entry of 'suffix' of 'heading-numbers'") is { } text)
            {
                values.Add(text);
            }
            else
            {
                valid = false;
            }
        }

        return valid ? new LevelSuffixes(values) : null;
    }

    /// <summary>
    ///     Reads a distance per level: one absolute length, or a list of one to six of them (a level beyond the list
    ///     takes the last one).
    /// </summary>
    /// <remarks>
    ///     A percentage or an <c>em</c>, a negative length, a length beyond 200 points, an empty list, and a list of more
    ///     than six are each reported with file and line (every wrong member of a list is reported).
    /// </remarks>
    /// <param name="node">The value of the key.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <returns>The distances, or <see langword="null"/> after a problem was reported.</returns>
    private LevelGaps? ReadLevelGaps(YamlNode node, string what)
    {
        var items = node is YamlSequence sequence ? sequence.Items : [node];
        if (items.Count is < 1 or > 6)
        {
            _binder.Error(node, $"{what} must be one length or a list of one to six lengths, one for each level.");
            return null;
        }

        var values = new List<double>();
        var valid = true;
        foreach (var item in items)
        {
            if (AbsolutePoints(item, what, 0, MaxLevelGap) is { } points)
            {
                values.Add(points);
            }
            else
            {
                valid = false;
            }
        }

        return valid ? new LevelGaps(values) : null;
    }

    /// <summary>
    ///     The largest distance in points that a number gap may have.
    /// </summary>
    private const double MaxLevelGap = 200;

    /// <summary>
    ///     The least letter spacing in points.
    /// </summary>
    private const double MinLetterSpacing = -5;

    /// <summary>
    ///     The largest letter spacing in points.
    /// </summary>
    private const double MaxLetterSpacing = 50;

    /// <summary>
    ///     Reads the <c>letter-spacing</c> of a style: a number of points, or a length in points, millimeters, centimeters,
    ///     inches, or <c>em</c> (the font size of the style that states it).
    /// </summary>
    /// <remarks>
    ///     A percentage, a text that is not a length, and a value outside -5pt to 50pt are reported with file and line, and
    ///     the inherited value stays.
    /// </remarks>
    /// <param name="map">The map of the style.</param>
    /// <param name="fontSize">The font size of the style in points, which an <c>em</c> is of.</param>
    /// <param name="baseline">The spacing that is kept when the key is missing or wrong.</param>
    /// <returns>The letter spacing in points.</returns>
    private double ReadLetterSpacing(YamlMap map, double fontSize, double baseline)
    {
        if (map.Find("letter-spacing") is not { } entry)
        {
            return baseline;
        }

        if (entry.Value is YamlScalar scalar && Length.TryParse(scalar.Value, out var length) && length.Unit != LengthUnit.Percent)
        {
            var points = length.ToPoints(0, fontSize);
            if (points >= MinLetterSpacing && points <= MaxLetterSpacing)
            {
                return points;
            }

            _binder.Error(entry.Value, $"'letter-spacing' must be from -5pt to 50pt, not '{scalar.Value}'.");
            return baseline;
        }

        _binder.Error(entry.Value, "'letter-spacing' must be a number of points or a length such as 0.5pt, 0.08em, or 0.2mm (not a percentage).");
        return baseline;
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

        CheckKeys(map, ThemeKeys.Navigation, "'navigation'");
        var baseline = result.Bookmarks;
        if (map.Find("bookmarks")?.Value is { } bookmarksNode && _binder.AsMap(bookmarksNode, "'navigation.bookmarks'") is { } bookmarks)
        {
            CheckKeys(bookmarks, ThemeKeys.Bookmarks, "'navigation.bookmarks'");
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
            CheckKeys(toc, ThemeKeys.Toc, "'navigation.toc'");
            var start = result.Toc;
            var (leader, leaderSpacing) = toc.Find("leader") is { } leaderEntry
                ? ReadTocLeader(leaderEntry.Value, start.Leader, start.LeaderSpacing)
                : (start.Leader, start.LeaderSpacing);

            result = result with
            {
                Toc = new TocStyle(
                    toc.Find("depth") is { } tocDepth ? _binder.AsInt(tocDepth.Value, "'depth'", 1, 6) ?? start.Depth : start.Depth,
                    leader,
                    toc.Find("indent") is { } indent ? Number(indent.Value, "'indent'", 0, 200) ?? start.Indent : start.Indent,
                    toc.Find("page-gap") is { } gap ? Number(gap.Value, "'page-gap'", 0, 200) ?? start.PageGap : start.PageGap,
                    toc.Find("title") is { } title ? _binder.AsText(title.Value, "'title'") ?? start.Title : start.Title,
                    toc.Find("page-numbers") is { } numbers ? _binder.AsBool(numbers.Value, "'page-numbers'") ?? start.PageNumbers : start.PageNumbers,
                    toc.Find("connector") is { } connector ? ReadTocConnector(connector.Value, start.Connector) : start.Connector,
                    toc.Find("number-gap") is { } numberGap ? ReadLevelGaps(numberGap.Value, "'number-gap'") ?? start.NumberGap : start.NumberGap,
                    leaderSpacing)
            };
        }

        return result;
    }

    /// <summary>
    ///     The largest <c>spacing</c> of a table of contents leader in points.
    /// </summary>
    private const double MaxLeaderSpacing = 50;

    /// <summary>
    ///     Reads the <c>leader</c> of the table of contents: one printable character (a space for none), or a map with a
    ///     <c>glyph</c> and a <c>spacing</c>.
    /// </summary>
    /// <remarks>
    ///     The scalar form changes the glyph only and keeps the spacing in effect. The map form states the whole leader: a
    ///     map without a glyph uses <c>.</c>, and a map without a spacing uses the default (the glyph plus one space). A
    ///     wrong glyph or spacing is reported with file and line and the value in effect stays.
    /// </remarks>
    /// <param name="node">The value of the key.</param>
    /// <param name="glyphInEffect">The glyph that stays when the value is wrong.</param>
    /// <param name="spacingInEffect">The spacing that stays when the value is wrong or the form is the scalar one.</param>
    /// <returns>The glyph and the spacing in points, or <see langword="null"/> for the default spacing.</returns>
    private (string Glyph, double? Spacing) ReadTocLeader(YamlNode node, string glyphInEffect, double? spacingInEffect)
    {
        if (node is not YamlMap map)
        {
            return (ReadLeaderGlyph(node) ?? glyphInEffect, spacingInEffect);
        }

        CheckKeys(map, ThemeKeys.TocLeader, "'navigation.toc.leader'");
        var glyph = map.Find("glyph") is { } glyphEntry ? ReadLeaderGlyph(glyphEntry.Value) ?? glyphInEffect : ".";
        var spacing = map.Find("spacing") is { } spacingEntry
            ? AbsolutePoints(spacingEntry.Value, "'spacing'", 0, MaxLeaderSpacing) ?? spacingInEffect
            : null;
        return (glyph, spacing);
    }

    /// <summary>
    ///     Reads one leader character.
    /// </summary>
    /// <param name="node">The value to read.</param>
    /// <returns>The character, or <see langword="null"/> after a problem was reported.</returns>
    private string? ReadLeaderGlyph(YamlNode node)
    {
        if (_binder.AsText(node, "'leader'") is not { } text)
        {
            return null;
        }

        if (text == " " || IsOnePrintableCharacter(text))
        {
            return text;
        }

        _binder.Error(node, "'leader' must be one printable character, such as '.' (a space for no leader).");
        return null;
    }

    /// <summary>
    ///     Tells whether a text is exactly one printable character: one Unicode scalar value (a surrogate pair is one, a lone
    ///     surrogate is none), which is not a control or format character, not white space of any kind, and not unassigned
    ///     or reserved for private use.
    /// </summary>
    /// <param name="text">The text to test.</param>
    /// <returns><see langword="true"/> for one printable character.</returns>
    private static bool IsOnePrintableCharacter(string text)
    {
        if (text.Length == 0 || !Rune.TryGetRuneAt(text, 0, out var rune) || rune.Utf16SequenceLength != text.Length)
        {
            return false;
        }

        return !Rune.IsControl(rune)
            && !Rune.IsWhiteSpace(rune)
            && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Format or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned or UnicodeCategory.Surrogate);
    }

    /// <summary>
    ///     Reads the <c>connector</c> of the table of contents: <c>none</c>, or a map with a style (<c>glyph</c> or
    ///     <c>line</c>), the glyph or the width and length of the hairline, a color, and the levels that get the connector.
    /// </summary>
    /// <remarks>
    ///     A map of the glyph style without a glyph, a glyph of more or fewer than one printable character, a glyph with
    ///     the line style, a width or length with the glyph style, a width outside 0.1pt to 5pt, a length outside 1pt to
    ///     100pt (or not an absolute length), a style that is neither <c>glyph</c> nor <c>line</c>, a color that is not
    ///     one, an empty list of levels, and a level outside 1 to 6 are each reported with file and line (every wrong
    ///     member is reported), and the connector that was in effect stays.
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

        CheckKeys(map, ThemeKeys.TocConnector, "'navigation.toc.connector'");

        // Every member is checked before the fallback is chosen, so that a connector with several wrong members reports each
        var valid = true;
        var style = ReadConnectorStyle(map);
        if (style is null)
        {
            valid = false;
        }

        var line = style == TocConnectorStyle.Line;
        string? glyph = string.Empty;
        if (!line)
        {
            glyph = ReadConnectorGlyph(map, style is not null);
            if (glyph is null && style is not null)
            {
                valid = false;
            }
        }
        else if (map.Find("glyph") is { } glyphEntry)
        {
            _binder.Error(glyphEntry.Value, "A drawn connector (style: line) has no 'glyph'; use the 'width' and 'length' of the hairline.");
            valid = false;
        }

        var width = TocConnector.DefaultWidth;
        double? length = null;
        if (line)
        {
            if (map.Find("width") is { } widthEntry)
            {
                if (AbsolutePoints(widthEntry.Value, "'width'", MinConnectorWidth, MaxConnectorWidth) is { } readWidth)
                {
                    width = readWidth;
                }
                else
                {
                    valid = false;
                }
            }

            if (map.Find("length") is { } lengthEntry)
            {
                length = AbsolutePoints(lengthEntry.Value, "'length'", MinConnectorLength, MaxConnectorLength);
                valid &= length is not null;
            }
        }
        else
        {
            foreach (var key in new[] { "width", "length" })
            {
                if (map.Find(key) is { } stray)
                {
                    _binder.Error(stray.Value, $"'{key}' is only for a connector with style: line.");
                    valid = false;
                }
            }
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

        if (!valid)
        {
            return fallback;
        }

        return new TocConnector(glyph!, color, levels, line ? TocConnectorStyle.Line : TocConnectorStyle.Glyph, width, length);
    }

    /// <summary>
    ///     The least thickness of a drawn connector in points.
    /// </summary>
    private const double MinConnectorWidth = 0.1;

    /// <summary>
    ///     The largest thickness of a drawn connector in points.
    /// </summary>
    private const double MaxConnectorWidth = 5;

    /// <summary>
    ///     The least length of a drawn connector in points.
    /// </summary>
    private const double MinConnectorLength = 1;

    /// <summary>
    ///     The largest length of a drawn connector in points.
    /// </summary>
    private const double MaxConnectorLength = 100;

    /// <summary>
    ///     Reads the <c>style</c> of a connector: <c>glyph</c> (the default) or <c>line</c>.
    /// </summary>
    /// <param name="map">The map of the connector.</param>
    /// <returns>The style, or <see langword="null"/> after a problem was reported.</returns>
    private TocConnectorStyle? ReadConnectorStyle(YamlMap map)
    {
        if (map.Find("style") is not { } entry)
        {
            return TocConnectorStyle.Glyph;
        }

        switch (_binder.AsText(entry.Value, "'style'"))
        {
            case null:
                return null;
            case "glyph":
                return TocConnectorStyle.Glyph;
            case "line":
                return TocConnectorStyle.Line;
            default:
                _binder.Error(entry.Value, "'style' of a connector must be glyph or line.");
                return null;
        }
    }

    /// <summary>
    ///     Reads the glyph of a connector: one printable character.
    /// </summary>
    /// <param name="map">The map of the connector.</param>
    /// <param name="report">Whether a missing glyph is reported (it is not when the style was wrong, which was reported).</param>
    /// <returns>The glyph, or <see langword="null"/> after a problem was reported.</returns>
    private string? ReadConnectorGlyph(YamlMap map, bool report)
    {
        if (map.Find("glyph") is not { } glyphEntry)
        {
            if (report)
            {
                _binder.Error(map, "'connector' needs a 'glyph' of one printable character, 'style: line' for a drawn connector, or the word none for no connector.");
            }

            return null;
        }

        if (_binder.AsText(glyphEntry.Value, "'glyph'") is not { } glyph)
        {
            return null;
        }

        // One printable character: a surrogate pair is one character (one code point) too
        if (!IsOnePrintableCharacter(glyph))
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
    ///     The most row templates that one signer block may have.
    /// </summary>
    internal const int MaxSignatoryRows = 8;

    /// <summary>
    ///     The largest <c>signer-gap</c> in points.
    /// </summary>
    private const double MaxSignerGap = 200;

    /// <summary>
    ///     The largest inset of the empty text in points.
    /// </summary>
    private const double MaxEmptyTextInset = 400;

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

        CheckKeys(map, ThemeKeys.Signatories, "'signatories'");
        if (map.Find("title") is { Value: YamlScalar titleNode })
        {
            _pendingSpanTexts.Add((titleNode, titleNode.Value));
        }
        var groups = map.Find("groups") is { } groupsEntry ? ReadSignatoryGroups(groupsEntry.Value) : null;
        var columns = map.Find("columns") is { } columnsEntry ? ReadColumns(columnsEntry.Value, "'signatories.columns'") : null;
        var rows = map.Find("rows") is { } rowsEntry ? ReadSignatoryRows(rowsEntry.Value, "'signatories.rows'", true) : null;
        var emptyRows = map.Find("empty-rows") is { } emptyRowsEntry ? ReadSignatoryRows(emptyRowsEntry.Value, "'signatories.empty-rows'", true) : null;
        return result with
        {
            Title = map.Find("title") is { } title ? _binder.AsText(title.Value, "'title'") ?? result.Title : result.Title,
            Groups = groups ?? result.Groups,
            Columns = columns?.Select(column => new SignatoryColumn(column.Field, column.Header, column.Weight, column.Align)).ToArray() ?? result.Columns,
            ColumnHeaders = map.Find("column-headers") is { } headers ? _binder.AsBool(headers.Value, "'column-headers'") ?? result.ColumnHeaders : result.ColumnHeaders,
            RowHeight = map.Find("row-height") is { } height ? Number(height.Value, "'row-height'", 1, 400) ?? result.RowHeight : result.RowHeight,
            GroupHeadingStyle = map.Find("group-heading-style") is { } headingStyle ? _binder.AsText(headingStyle.Value, "'group-heading-style'") ?? result.GroupHeadingStyle : result.GroupHeadingStyle,
            GroupHeadings = map.Find("group-headings") is { } groupHeadings ? _binder.AsBool(groupHeadings.Value, "'group-headings'") ?? result.GroupHeadings : result.GroupHeadings,
            EmptyStyle = map.Find("empty-style") is { } emptyStyle ? _binder.AsText(emptyStyle.Value, "'empty-style'") ?? result.EmptyStyle : result.EmptyStyle,
            Line = map.Find("line") is { } line ? ReadSignatoryLine(line.Value, result.Line) : result.Line,
            RepeatHeadings = map.Find("repeat-headings") is { } repeat ? _binder.AsBool(repeat.Value, "'repeat-headings'") ?? result.RepeatHeadings : result.RepeatHeadings,
            Anchors = map.Find("anchors") is { } anchors ? ReadAnchors(anchors.Value, result.Anchors) : result.Anchors,
            Fields = map.Find("signature-fields") is { } fields ? ReadSignatureFields(fields.Value, result.Fields) : result.Fields,
            Layout = map.Find("layout") is { } layout ? ReadSignatoryLayout(layout.Value) ?? result.Layout : result.Layout,
            Rows = rows ?? result.Rows,
            EmptyRows = emptyRows ?? result.EmptyRows,
            RowStyle = map.Find("row-style") is { } rowStyle ? _binder.AsText(rowStyle.Value, "'row-style'") ?? result.RowStyle : result.RowStyle,
            SignerGap = map.Find("signer-gap") is { } signerGap ? AbsolutePoints(signerGap.Value, "'signer-gap'", 0, MaxSignerGap) ?? result.SignerGap : result.SignerGap,
            RowGap = map.Find("row-gap") is { } rowGap ? AbsolutePoints(rowGap.Value, "'row-gap'", 0, MaxSignerGap) ?? result.RowGap : result.RowGap,
            EmptyText = map.Find("empty-text") is { } emptyText ? ReadEmptyText(emptyText.Value, result.EmptyText) : result.EmptyText,
            ContinuedMarker = map.Find("continued-marker") is { } marker ? ReadContinuedMarker(marker.Value) ?? result.ContinuedMarker : result.ContinuedMarker,
            ContinuationTemplate = map.Find("continuation-template") is { } continuation ? _binder.AsText(continuation.Value, "'continuation-template'") ?? result.ContinuationTemplate : result.ContinuationTemplate
        };
    }

    /// <summary>
    ///     Reads the <c>continued-marker</c> of the signatories: the text that marks a heading that continues on a later page,
    ///     where the empty text (and the keyword <c>none</c>) turns the marker off.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The marker (possibly empty), or <see langword="null"/> after a problem was reported.</returns>
    private string? ReadContinuedMarker(YamlNode node)
    {
        if (node is YamlScalar { IsNone: true })
        {
            return string.Empty;
        }

        return _binder.AsText(node, "'continued-marker'");
    }

    /// <summary>
    ///     Reads the <c>layout</c> of the signatory blocks: <c>table</c> or <c>stacked</c>.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The layout, or <see langword="null"/> after a problem was reported.</returns>
    private SignatoryLayout? ReadSignatoryLayout(YamlNode node)
    {
        switch (_binder.AsText(node, "'layout'"))
        {
            case "table":
                return SignatoryLayout.Table;
            case "stacked":
                return SignatoryLayout.Stacked;
            case null:
                return null;
            default:
                _binder.Error(node, "'layout' of the signatories must be table or stacked.");
                return null;
        }
    }

    /// <summary>
    ///     Reads the row templates of the stacked layout: a list of one to eight texts, each of which may hold fields, line
    ///     tokens (<c>{signature-line:44ch}</c>), and character styles.
    /// </summary>
    /// <remarks>
    ///     A list that is empty or longer than eight rows, a row that is not text or is empty, and a line token with a length
    ///     that is not valid are each reported with file and line. A span class a row names is checked against the classes of
    ///     the theme once the styles are read (theme-level rows) or at once (layers, whose theme is known).
    /// </remarks>
    /// <param name="node">The node to read.</param>
    /// <param name="what">Names the value in messages.</param>
    /// <param name="deferSpans">Whether the span classes are checked once the styles are read.</param>
    /// <param name="spans">The classes to check against at once, when <paramref name="deferSpans"/> is false.</param>
    /// <returns>The row templates, or <see langword="null"/> after a problem was reported.</returns>
    private List<string>? ReadSignatoryRows(YamlNode node, string what, bool deferSpans, IReadOnlyDictionary<string, SpanStyle>? spans = null)
    {
        if (_binder.AsSequence(node, what) is not { } sequence)
        {
            return null;
        }

        if (sequence.Items.Count is < 1 or > MaxSignatoryRows)
        {
            _binder.Error(node, $"{what} must list one to {MaxSignatoryRows} row templates.");
            return null;
        }

        var rows = new List<string>();
        var valid = true;
        foreach (var item in sequence.Items)
        {
            if (item is not YamlScalar { IsNone: false } scalar || string.IsNullOrWhiteSpace(scalar.Value))
            {
                _binder.Error(item, $"Every row of {what} must be a text such as \"{{name}}\" or \"{{signature-line:44ch}} {{date-line:16ch}}\".");
                valid = false;
                continue;
            }

            valid &= CheckLineTokens(scalar);
            if (deferSpans)
            {
                _pendingSpanTexts.Add((scalar, scalar.Value));
            }
            else if (spans is not null)
            {
                CheckSpanClasses(scalar.Value, scalar, spans);
            }

            rows.Add(scalar.Value);
        }

        return valid ? rows : null;
    }

    /// <summary>
    ///     Reports every line token of a row template whose length is not valid.
    /// </summary>
    /// <param name="scalar">The row template.</param>
    /// <returns><see langword="true"/> when every line token is valid.</returns>
    private bool CheckLineTokens(YamlScalar scalar)
    {
        var valid = true;
        var text = scalar.Value;
        var index = 0;
        while (index < text.Length)
        {
            if (text[index] == '{' && index + 1 < text.Length && (text[index + 1] == '{' || text[index + 1] == '?'))
            {
                // A doubled brace is literal, and the opener of a conditional group holds text and fields like any other part
                index += 2;
            }
            else if (text[index] == '{')
            {
                var end = text.IndexOf('}', index + 1);
                if (end < 0)
                {
                    break;
                }

                if (SignatoryLineToken.TryParse(text.Substring(index + 1, end - index - 1), out _, out var problem) && problem is not null)
                {
                    _binder.Error(scalar, problem);
                    valid = false;
                }

                index = end + 1;
            }
            else
            {
                index++;
            }
        }

        return valid;
    }

    /// <summary>
    ///     Reads the <c>empty-text</c> placement of the signatories: alignment, inset, and the columns that bound the area.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The empty text placement.</returns>
    private SignatoryEmptyText ReadEmptyText(YamlNode node, SignatoryEmptyText baseline)
    {
        if (_binder.AsMap(node, "'signatories.empty-text'") is not { } map)
        {
            return baseline;
        }

        CheckKeys(map, ThemeKeys.EmptyText, "'signatories.empty-text'");
        var align = baseline.Align;
        if (map.Find("align") is { } alignEntry)
        {
            align = ReadAlign(alignEntry.Value, "'empty-text'") ?? align;
        }

        var left = baseline.InsetLeft;
        var right = baseline.InsetRight;
        if (map.Find("inset") is { } insetEntry)
        {
            if (insetEntry.Value is YamlMap insetMap)
            {
                CheckKeys(insetMap, ThemeKeys.EmptyTextInset, "'inset' of 'signatories.empty-text'");
                left = insetMap.Find("left") is { } leftEntry ? AbsolutePoints(leftEntry.Value, "'inset' left", 0, MaxEmptyTextInset) ?? left : 0;
                right = insetMap.Find("right") is { } rightEntry ? AbsolutePoints(rightEntry.Value, "'inset' right", 0, MaxEmptyTextInset) ?? right : 0;
            }
            else if (AbsolutePoints(insetEntry.Value, "'inset' of 'signatories.empty-text'", 0, MaxEmptyTextInset) is { } both)
            {
                left = both;
                right = both;
            }
        }

        var columns = baseline.Columns;
        if (map.Find("columns") is { } columnsEntry)
        {
            var names = _binder.AsTextList(columnsEntry.Value, "'columns' of 'signatories.empty-text'");
            if (names is { Count: 2 } && names.All(name => name.Length > 0))
            {
                columns = names;
            }
            else if (names is not null)
            {
                _binder.Error(columnsEntry.Value, "'columns' of 'signatories.empty-text' must name the first and the last column of the area: two field names such as [name, role].");
            }
        }

        return new SignatoryEmptyText(align, left, right, columns);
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

            CheckKeys(entry, ThemeKeys.SignatoryGroup, "a signatory group");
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
            if (entry.Find("heading") is { Value: YamlScalar headingNode })
            {
                _pendingSpanTexts.Add((headingNode, headingNode.Value));
            }

            if (entry.Find("empty") is { Value: YamlScalar emptyNode })
            {
                _pendingSpanTexts.Add((emptyNode, emptyNode.Value));
            }
            var showEmpty = entry.Find("show-empty") is not { } showEntry || (_binder.AsBool(showEntry.Value, "'show-empty'") ?? true);
            var showHeading = entry.Find("show-heading") is { } showHeadingEntry ? _binder.AsBool(showHeadingEntry.Value, "'show-heading'") : null;
            groups.Add(new SignatoryGroup(id, key, heading, empty, showEmpty, showHeading));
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

            CheckKeys(entry, ThemeKeys.Columns, $"a column of {what}");
            var field = entry.Find("field") is { } fieldEntry ? _binder.AsText(fieldEntry.Value, "'field'") : null;
            if (string.IsNullOrWhiteSpace(field))
            {
                _binder.Error(entry, $"A column of {what} needs a 'field'.");
                continue;
            }

            var header = entry.Find("header") is { } headerEntry ? _binder.AsText(headerEntry.Value, "'header'") ?? string.Empty : char.ToUpperInvariant(field[0]) + field[1..];
            var weight = entry.Find("width") is { } widthEntry ? ReadWeight(widthEntry.Value) ?? 1 : 1;
            var align = entry.Find("align") is { } alignEntry ? ReadAlign(alignEntry.Value) : null;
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

        CheckKeys(map, ThemeKeys.SignatoryLine, "'signatories.line'");
        return new SignatoryLine(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("width") is { } width ? Number(width.Value, "'width'", 0.1, 20) ?? baseline.Width : baseline.Width,
            map.Find("inset") is { } inset ? Number(inset.Value, "'inset'", 0, 100) ?? baseline.Inset : baseline.Inset,
            map.Find("bottom-gap") is { } gap ? Number(gap.Value, "'bottom-gap'", 0, 100) ?? baseline.BottomGap : baseline.BottomGap,
            map.Find("style") is { } style ? ReadSignatoryLineStyle(style.Value) ?? baseline.Style : baseline.Style,
            map.Find("length") is { } length ? AbsolutePoints(length.Value, "'length' of 'signatories.line'", 1, SignatoryLineToken.MaxPoints) ?? baseline.Length : baseline.Length,
            map.Find("drop") is { } drop ? AbsolutePoints(drop.Value, "'drop' of 'signatories.line'", 0, 20) ?? baseline.Drop : baseline.Drop);
    }

    /// <summary>
    ///     Reads the <c>style</c> of the signature and date lines of the stacked layout: <c>rule</c> or <c>underscore</c>.
    /// </summary>
    /// <param name="node">The node to read.</param>
    /// <returns>The style, or <see langword="null"/> after a problem was reported.</returns>
    private SignatoryLineStyle? ReadSignatoryLineStyle(YamlNode node)
    {
        switch (_binder.AsText(node, "'style'"))
        {
            case "rule":
                return SignatoryLineStyle.Rule;
            case "underscore":
                return SignatoryLineStyle.Underscore;
            case null:
                return null;
            default:
                _binder.Error(node, "'style' of 'signatories.line' must be rule or underscore.");
                return null;
        }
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

        CheckKeys(map, ThemeKeys.Anchors, "'signatories.anchors'");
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

        CheckKeys(map, ThemeKeys.SignatureFields, "'signatories.signature-fields'");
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

        CheckKeys(map, ThemeKeys.Revisions, "'revisions'");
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
        YamlMap? inlineCodeMap = null;
        YamlMap? definitionsMap = null;
        var tocMaps = new List<(string Name, YamlMap Map)>();
        var titleMaps = new List<(string Name, YamlMap Map)>();
        foreach (var entry in styles.Entries)
        {
            if (entry.Value is YamlScalar { IsNone: true } || _binder.AsMap(entry.Value, $"The style '{entry.Key}'") is not { } map)
            {
                continue;
            }

            switch (entry.Key)
            {
                case ThemeKeys.StyleBody:
                    theme = theme with { Body = ReadBlock(map, theme.Body, entry.Key) };
                    break;
                case ThemeKeys.StyleCode:
                    theme = theme with { Code = ReadCode(map, theme.Code), InlineCode = theme.InlineCode with { Family = ReadText(map, theme.Code.Text, "code").Family } };
                    break;
                case ThemeKeys.StyleQuote:
                    theme = theme with { Quote = ReadQuote(map, theme.Quote) };
                    break;
                case ThemeKeys.StyleList:
                    theme = theme with { List = ReadList(map, theme.List) };
                    break;
                case ThemeKeys.StyleRule:
                    theme = theme with { Rule = ReadRule(map, theme.Rule) };
                    break;
                case ThemeKeys.StyleLink:
                    theme = theme with { Link = ReadLink(map, theme.Link) };
                    break;
                case ThemeKeys.StyleTable:
                    tableMap = map;
                    break;
                case ThemeKeys.StyleCaption:
                    captionMap = map;
                    break;
                case ThemeKeys.StyleAdmonitions:
                    theme = theme with { Admonitions = ReadAdmonitions(map, theme.Admonitions) };
                    break;
                case ThemeKeys.StyleInlineCode:
                    // Read after the loop, so that it wins over the family of 'code' whatever the order of the keys
                    inlineCodeMap = map;
                    break;
                case ThemeKeys.StyleSpans:
                    theme = theme with { Spans = ReadSpans(map, theme.Spans) };
                    break;
                case ThemeKeys.StyleFigure:
                    theme = theme with { Figure = ReadFigure(map, theme.Figure) };
                    break;
                case ThemeKeys.StyleDefinitions:
                    // Read after the loop: the terms follow the body text unless they say otherwise
                    definitionsMap = map;
                    break;
                default:
                    var index = ThemeKeys.HeadingNames.IndexOf(entry.Key);
                    if (index >= 0)
                    {
                        headings[index] = ReadBlock(map, headings[index], entry.Key);
                    }
                    else if (ThemeKeys.TocStyleNames.Contains(entry.Key))
                    {
                        // Read once the body and headings are final, because these styles follow them
                        tocMaps.Add((entry.Key, map));
                    }
                    else if (ThemeKeys.TitleStyleNames.Contains(entry.Key))
                    {
                        // Read after the table of contents styles, because these follow h1, toc-title, or each other
                        titleMaps.Add((entry.Key, map));
                    }
                    else
                    {
                        custom[entry.Key] = ReadBlock(map, custom.TryGetValue(entry.Key, out var existing) ? existing : furnitureBase, entry.Key);
                    }

                    break;
            }
        }

        var furn = custom.TryGetValue("furn", out var furnStyle) ? furnStyle.Text : theme.Furniture.Text;

        if (inlineCodeMap is not null)
        {
            theme = theme with { InlineCode = ReadInlineCode(inlineCodeMap, theme.InlineCode) };
        }

        // Tables and captions follow the body text unless they say otherwise, so they are read once the body is final
        var withTables = theme with { Headings = headings, Styles = custom };
        foreach (var (name, tocMap) in tocMaps)
        {
            custom[name] = ReadBlock(
                tocMap,
                custom.TryGetValue(name, out var existingToc) ? existingToc : withTables.DefaultTocStyle(name),
                name,
                name == ThemeKeys.StyleTocTitle ? null : ThemeKeys.TocBlock);
        }

        // The theme keeps its own copy of the styles, so the table of contents styles are added to it afterwards
        withTables = withTables with { Styles = custom };

        // The titles of the other generated parts start from the style they fall back to, which is final by now; each
        // one is added before the next is read, so that a per-list title starts from the effective list-title
        foreach (var name in ThemeKeys.TitleStyleNames)
        {
            foreach (var (titleName, titleMap) in titleMaps.Where(item => item.Name == name))
            {
                custom[titleName] = ReadBlock(titleMap, custom.TryGetValue(titleName, out var existingTitle) ? existingTitle : withTables.DefaultTitleStyle(titleName), titleName);
                withTables = withTables with { Styles = custom };
            }
        }

        if (tableMap is not null)
        {
            withTables = withTables with { Table = ReadTable(tableMap, withTables.EffectiveTable) };
        }

        if (captionMap is not null)
        {
            withTables = withTables with { Caption = ReadCaption(captionMap, withTables.EffectiveCaption) };
        }

        if (definitionsMap is not null)
        {
            withTables = withTables with { Markdown = withTables.Markdown with { Definitions = ReadDefinitions(definitionsMap, withTables) } };
        }

        return withTables with
        {
            Furniture = theme.Furniture with { Text = furn }
        };
    }

    /// <summary>
    ///     Reads a table style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The table style.</returns>
    private TableStyle ReadTable(YamlMap map, TableStyle baseline)
    {
        CheckKeys(map, ThemeKeys.Table, "the style 'table'");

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

        var text = ReadText(map, baseline.Text, "table");
        text = text with
        {
            Transform = ReadTransform(map, baseline.Text.Transform),
            LetterSpacing = ReadLetterSpacing(map, text.Size, baseline.Text.LetterSpacing),
            SmallCaps = ReadFontVariant(map) ?? baseline.Text.SmallCaps,
            SmallCapsSize = ReadSmallCapsSize(map) ?? baseline.Text.SmallCapsSize
        };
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
            HeaderAlign = map.Find("header-align") is { } headerAlignEntry ? ReadAlign(headerAlignEntry.Value, "the style 'table'", "header-align") ?? baseline.HeaderAlign : baseline.HeaderAlign,
            Align = map.Find("align") is { } alignEntry ? ReadAlign(alignEntry.Value, "the style 'table'") ?? baseline.Align : baseline.Align,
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
            Label = label,
            BreakTokens = map.Find("break-tokens") is { } breakTokens ? _binder.AsBool(breakTokens.Value, "'break-tokens'") ?? baseline.BreakTokens : baseline.BreakTokens
        };
    }

    /// <summary>
    ///     Reads a figure style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The figure style.</returns>
    private FigureStyle ReadFigure(YamlMap map, FigureStyle baseline)
    {
        CheckKeys(map, ThemeKeys.Figure, "the style 'figure'");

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
        CheckKeys(map, ThemeKeys.Caption, "the style 'caption'");
        var block = ReadBlock(map, baseline.Block, ThemeKeys.StyleCaption, ThemeKeys.CaptionBlock);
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

        var weight = ReadFontWeight(map, $"'{place}'") ?? baseline.Weight;
        var italic = map.Find("italic") is { } italicEntry ? _binder.AsBool(italicEntry.Value, "'italic'") ?? baseline.Italic : baseline.Italic;
        RecordFaceAsk(map, $"style '{place}'", family, weight, italic, ["weight", "bold", "italic", "font"]);
        return new TextStyle(
            family,
            map.Find("size") is { } size ? Number(size.Value, "'size'", 1, 400) ?? baseline.Size : baseline.Size,
            weight,
            italic,
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("line-height") is { } height ? Number(height.Value, "'line-height'", 0.5, 5) ?? baseline.LineHeight : baseline.LineHeight);
    }

    /// <summary>
    ///     Notes the face that a style asks for, with the place of the key that asks, so that a face that the family lacks
    ///     can be reported with the style that asked for it (<c>PM0052</c>).
    /// </summary>
    /// <remarks>
    ///     A style that has none of the keys asks for nothing of its own (it keeps what it inherits, and the style that
    ///     stated that is the one that asked). The key that is named is the first of <paramref name="keys"/> that the style
    ///     has.
    /// </remarks>
    /// <param name="map">The map that holds the style.</param>
    /// <param name="subject">Names the style in a message.</param>
    /// <param name="family">The font family of the style, or <see langword="null"/> for the family of the surrounding text.</param>
    /// <param name="weight">The weight of the style, or <see langword="null"/> for the weight of the surrounding text.</param>
    /// <param name="italic">The slant of the style, or <see langword="null"/> for the slant of the surrounding text.</param>
    /// <param name="keys">The keys that ask for a face, the most telling first.</param>
    private void RecordFaceAsk(YamlMap map, string subject, string? family, int? weight, bool? italic, string[] keys)
    {
        if (_origins is null)
        {
            return;
        }

        foreach (var key in keys)
        {
            if (map.Find(key) is { } entry)
            {
                _origins.Add(new FaceAsk(family, weight, italic, new FaceOrigin(entry.Value.Source, entry.Line, subject, key)));
                return;
            }
        }
    }

    /// <summary>
    ///     Reads the weight of a style from its <c>weight</c> and <c>bold</c> keys.
    /// </summary>
    /// <remarks>
    ///     <c>weight</c> is a keyword or a whole number from 100 to 900; <c>bold: true</c> is 700 and <c>bold: false</c> is
    ///     400. When a style states both, <c>weight</c> wins; if they disagree (<c>bold: true</c> with a weight below 600,
    ///     <c>bold: false</c> with 600 or more) that is a PM0012 warning, so that the contradiction is seen and not guessed.
    ///     A value that is not a weight is a PM0012 error and does not count (the other key still does).
    /// </remarks>
    /// <param name="map">The map that holds the style.</param>
    /// <param name="what">Names the style in messages, quoted as it reads in a sentence.</param>
    /// <returns>The weight; <see langword="null"/> when neither key gives one (the inherited weight stays).</returns>
    private int? ReadFontWeight(YamlMap map, string what)
    {
        var weight = map.Find("weight") is { } weightEntry ? ReadWeightValue(weightEntry.Value, what) : null;
        var bold = map.Find("bold") is { } boldEntry && _binder.AsBool(boldEntry.Value, "'bold'") is { } isBold ? isBold : (bool?)null;
        if (weight is { } stated && bold is { } flag && flag != (stated >= FontWeight.BoldThreshold))
        {
            _binder.Report(
                DiagnosticSeverity.Warning,
                DiagnosticCodes.ProjectFileProblem,
                map.Find("weight")!.Value,
                $"'bold: {(flag ? "true" : "false")}' and 'weight: {FontWeight.NameOf(stated).ToLowerInvariant()}' of {what} disagree; 'weight' is used.");
        }

        return weight ?? (bold is { } only ? FontWeight.Of(only) : null);
    }

    /// <summary>
    ///     Reads the value of a <c>weight</c> key.
    /// </summary>
    /// <param name="node">The value.</param>
    /// <param name="what">Names the style in messages.</param>
    /// <returns>The weight, or <see langword="null"/> after a problem was reported.</returns>
    private int? ReadWeightValue(YamlNode node, string what)
    {
        if (node is YamlScalar scalar && FontWeight.TryParse(scalar.Value, scalar.IsPlain, out var weight))
        {
            return weight;
        }

        _binder.Error(
            node,
            $"'weight' of {what} must be a whole number from {FontWeight.Min} to {FontWeight.Max} or one of {string.Join(", ", FontWeight.Names.Select(name => name.Name))} (or normal).");
        return null;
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

        _binder.Report(
            DiagnosticSeverity.Error,
            DiagnosticCodes.FontProblem,
            node,
            $"The font family '{name}' is not bundled and not defined under 'fonts'; the bundled families are {string.Join(", ", FontLibrary.BundledFamilies)}.");
        return fallback;
    }

    /// <summary>
    ///     Reads a block style: a text style with spacing, alignment, and page-start behavior.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <param name="place">Names the style in messages.</param>
    /// <param name="keys">The keys that this kind of block accepts; the keys of a block style unless the caller gives others.</param>
    /// <returns>The block style.</returns>
    private BlockStyle ReadBlock(YamlMap map, BlockStyle baseline, string place, ThemeKeySet? keys = null)
    {
        keys ??= ThemeKeys.Block;
        CheckKeys(map, keys, $"the style '{place}'");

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

        var text = ReadText(map, baseline.Text, place);
        text = text with
        {
            Transform = ReadTransform(map, baseline.Text.Transform),
            LetterSpacing = ReadLetterSpacing(map, text.Size, baseline.Text.LetterSpacing),
            SmallCaps = ReadFontVariant(map) ?? baseline.Text.SmallCaps,
            SmallCapsSize = ReadSmallCapsSize(map) ?? baseline.Text.SmallCapsSize
        };
        return new BlockStyle(
            text,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter,
            alignment,
            startsPage,
            map.Find("keep-with-next") is { } keep ? _binder.AsBool(keep.Value, "'keep-with-next'") ?? baseline.KeepWithNext : baseline.KeepWithNext,
            startSide,
            map.Find("indent") is { } indent && keys.Keys.Contains("indent") ? Number(indent.Value, "'indent'", 0, 400) ?? baseline.Indent : baseline.Indent,
            place != ThemeKeys.StyleCaption && map.Find("keep-space-at-top") is { } keepSpace ? _binder.AsBool(keepSpace.Value, "'keep-space-at-top'") ?? baseline.KeepSpaceAtTop : baseline.KeepSpaceAtTop);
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
    ///     Reads the <c>font-variant</c> of a style: <c>normal</c> or <c>small-caps</c>.
    /// </summary>
    /// <remarks>
    ///     Only styles whose key list names the key call this (the same styles as <c>text-transform</c>). A wrong value is
    ///     reported with file and line and the inherited value stays.
    /// </remarks>
    /// <param name="map">The map of the style.</param>
    /// <returns>Whether small capitals are on, or <see langword="null"/> when the key is missing or wrong.</returns>
    private bool? ReadFontVariant(YamlMap map)
    {
        if (map.Find("font-variant") is not { } entry)
        {
            return null;
        }

        switch (_binder.AsText(entry.Value, "'font-variant'"))
        {
            case "normal":
                return false;
            case "small-caps":
                return true;
            case null:
                return null;
            default:
                _binder.Error(entry.Value, "'font-variant' must be normal or small-caps.");
                return null;
        }
    }

    /// <summary>
    ///     Reads the <c>small-caps-size</c> of a style: a percentage from 50% to 100% or the same in <c>em</c>.
    /// </summary>
    /// <remarks>
    ///     An absolute length (a fixed size means nothing for text of varying size), a text that is not a length, and a value
    ///     outside 50% to 100% are reported with file and line and the inherited value stays.
    /// </remarks>
    /// <param name="map">The map of the style.</param>
    /// <returns>The size as a multiple of the size of the text, or <see langword="null"/> when the key is missing or wrong.</returns>
    private double? ReadSmallCapsSize(YamlMap map)
    {
        if (map.Find("small-caps-size") is not { } entry)
        {
            return null;
        }

        if (entry.Value is YamlScalar scalar && Length.TryParse(scalar.Value, out var length) && length.Unit is LengthUnit.Percent or LengthUnit.Em)
        {
            var multiple = length.Unit == LengthUnit.Percent ? length.Value / 100 : length.Value;
            if (multiple >= MinSmallCapsSize && multiple <= 1)
            {
                return multiple;
            }

            _binder.Error(entry.Value, $"'small-caps-size' must be from 50% to 100% (0.5em to 1em), not '{scalar.Value}'.");
            return null;
        }

        _binder.Error(entry.Value, "'small-caps-size' must be a percentage such as 80% or a size in em such as 0.8em (an absolute size has no meaning for text of varying size).");
        return null;
    }

    /// <summary>
    ///     The least size of small capitals as a multiple of the size of the text.
    /// </summary>
    private const double MinSmallCapsSize = 0.5;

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
        CheckKeys(map, ThemeKeys.Code, "the style 'code'");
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
    ///     Reads the colors of the code tokens.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The token colors.</returns>
    private TokenColors ReadTokens(YamlMap map, TokenColors baseline)
    {
        CheckKeys(map, ThemeKeys.CodeTokens, "the style 'code' tokens");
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

            CheckKeys(style, ThemeKeys.Admonition, $"the admonition '{entry.Key}'");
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
        CheckKeys(map, ThemeKeys.Quote, "the style 'quote'");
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
        CheckKeys(map, ThemeKeys.List, "the style 'list'");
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
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter,
            map.Find("line-height") is { } lineHeight ? Number(lineHeight.Value, "'line-height'", 0.5, 5) ?? baseline.LineHeight : baseline.LineHeight)
        {
            TaskUnchecked = map.Find("task-unchecked") is { } unchecked_ ? _binder.AsText(unchecked_.Value, "'task-unchecked'") ?? baseline.TaskUnchecked : baseline.TaskUnchecked,
            TaskChecked = map.Find("task-checked") is { } checked_ ? _binder.AsText(checked_.Value, "'task-checked'") ?? baseline.TaskChecked : baseline.TaskChecked,
            TaskColor = map.Find("task-color") is { } taskColor ? Color(taskColor.Value, "'task-color'") ?? baseline.TaskColor : baseline.TaskColor
        };
    }

    /// <summary>
    ///     Reads the style of code inside running text: family, absolute size or scale, color, and background.
    /// </summary>
    /// <remarks>
    ///     The <c>size</c> (points, independent of the surrounding text) and the <c>scale</c> (a multiple of the surrounding
    ///     size) exclude each other: stating both is reported with file and line and both are ignored. The family is that of
    ///     the <c>code</c> style unless <c>font</c> states one.
    /// </remarks>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The inline code style.</returns>
    private InlineCodeStyle ReadInlineCode(YamlMap map, InlineCodeStyle baseline)
    {
        CheckKeys(map, ThemeKeys.InlineCode, "the style 'inline-code'");
        var family = baseline.Family;
        if (map.Find("font") is { } font && _binder.AsText(font.Value, "'font' of 'inline-code'") is { } name)
        {
            family = CheckFamily(name, font.Value, baseline.Family);
        }

        var size = baseline.Size;
        var scale = baseline.SizeScale;
        if (map.Find("size") is not null && map.Find("scale") is { } scaleEntry)
        {
            _binder.Error(scaleEntry.Value, "'size' and 'scale' of 'inline-code' exclude each other; state one of them (the size, in points, does not follow the surrounding text).");
        }
        else if (map.Find("size") is { } onlySize)
        {
            size = Number(onlySize.Value, "'size' of 'inline-code'", 1, 400) ?? baseline.Size;
        }
        else if (map.Find("scale") is { } onlyScale && Number(onlyScale.Value, "'scale' of 'inline-code'", 0.3, 3) is { } given)
        {
            // A scale takes the place of an absolute size that a lower layer stated
            scale = given;
            size = null;
        }

        var color = map.Find("color") is { } colorEntry ? Color(colorEntry.Value, "'color'") ?? baseline.Color : baseline.Color;
        var background = baseline.Background;
        if (map.Find("background") is { } backgroundEntry)
        {
            // 'none' switches the panel off
            background = backgroundEntry.Value is YamlScalar { IsNone: true } ? null : Color(backgroundEntry.Value, "'background'") ?? baseline.Background;
        }

        return new InlineCodeStyle(
            family,
            scale,
            background,
            size,
            color,
            map.Find("break-tokens") is { } breakTokens ? _binder.AsBool(breakTokens.Value, "'break-tokens' of 'inline-code'") ?? baseline.BreakTokens : baseline.BreakTokens);
    }

    /// <summary>
    ///     Reads the character styles of <c>styles.spans</c>: one map for each class.
    /// </summary>
    /// <remarks>
    ///     A class that a lower theme layer or the theme states already keeps its values for every key that the map does not
    ///     state, so a template can change one value of a class. A class name that is not a letter followed by letters,
    ///     digits, underscores, and hyphens is reported with file and line and left out; a class whose value is <c>none</c>
    ///     is removed.
    /// </remarks>
    /// <param name="map">The <c>spans</c> map.</param>
    /// <param name="baseline">The classes that the theme has so far.</param>
    /// <returns>The classes by name.</returns>
    private IReadOnlyDictionary<string, SpanStyle> ReadSpans(YamlMap map, IReadOnlyDictionary<string, SpanStyle> baseline)
    {
        var result = new Dictionary<string, SpanStyle>(baseline, StringComparer.Ordinal);
        foreach (var entry in map.Entries)
        {
            if (!FieldTemplate.IsClassName(entry.Key))
            {
                _binder.Error(entry.Value, $"The span class name '{entry.Key}' must be a letter followed by letters, digits, underscores, and hyphens.");
                continue;
            }

            if (entry.Value is YamlScalar { IsNone: true })
            {
                result.Remove(entry.Key);
                continue;
            }

            if (_binder.AsMap(entry.Value, $"The span class '{entry.Key}'") is { } styleMap)
            {
                result[entry.Key] = ReadSpan(styleMap, result.TryGetValue(entry.Key, out var existing) ? existing : new SpanStyle(), entry.Key);
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads one character style.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the map leaves out keeps.</param>
    /// <param name="name">The class name, for messages.</param>
    /// <returns>The character style.</returns>
    private SpanStyle ReadSpan(YamlMap map, SpanStyle baseline, string name)
    {
        CheckKeys(map, ThemeKeys.Span, $"the span class '{name}'");
        var family = baseline.Family;
        if (map.Find("font") is { } font && _binder.AsText(font.Value, $"'font' of the span class '{name}'") is { } fontName
            && CheckFamily(fontName, font.Value, string.Empty) is { Length: > 0 } checkedFamily)
        {
            family = checkedFamily;
        }

        var background = baseline.Background;
        var clearBackground = baseline.ClearBackground;
        if (map.Find("background") is { } backgroundEntry)
        {
            // 'none' clears the panel of the surrounding text; a color states a panel of the span
            if (backgroundEntry.Value is YamlScalar { IsNone: true })
            {
                background = null;
                clearBackground = true;
            }
            else if (Color(backgroundEntry.Value, "'background'") is { } panel)
            {
                background = panel;
                clearBackground = false;
            }
        }

        var transform = baseline.Transform;
        if (map.Find("text-transform") is not null)
        {
            var before = _diagnostics.Count;
            var read = ReadTransform(map, TextTransform.None);
            transform = _diagnostics.Count > before ? baseline.Transform : read;
        }

        var spanWeight = ReadFontWeight(map, $"the span class '{name}'") ?? baseline.Weight;
        var spanItalic = map.Find("italic") is { } italic ? _binder.AsBool(italic.Value, "'italic'") ?? baseline.Italic : baseline.Italic;
        RecordFaceAsk(map, $"span class '{name}'", family, spanWeight, spanItalic, ["weight", "bold", "italic"]);
        return new SpanStyle(
            family,
            map.Find("size") is { } size ? ReadSpanLength(size.Value, "size", name, false) ?? baseline.Size : baseline.Size,
            spanWeight,
            spanItalic,
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            background,
            transform,
            map.Find("letter-spacing") is { } spacing ? ReadSpanLength(spacing.Value, "letter-spacing", name, true) ?? baseline.LetterSpacing : baseline.LetterSpacing,
            clearBackground,
            map.Find("font-variant") is not null ? ReadFontVariant(map) ?? baseline.SmallCaps : baseline.SmallCaps,
            map.Find("small-caps-size") is not null ? ReadSmallCapsSize(map) ?? baseline.SmallCapsSize : baseline.SmallCapsSize);
    }

    /// <summary>
    ///     Reads the <c>size</c> or the <c>letter-spacing</c> of a character style: a number of points, a length in an
    ///     absolute unit, or a multiple of a reference that layout knows (<c>em</c>, or <c>%</c> for the size).
    /// </summary>
    /// <remarks>
    ///     The size is a multiple of the surrounding size and the letter spacing a multiple of the size of the span, because
    ///     the surrounding size is only known when the text is laid out. A value outside its range is reported with file and
    ///     line and the inherited value stays.
    /// </remarks>
    /// <param name="node">The node to read.</param>
    /// <param name="key">The key, <c>size</c> or <c>letter-spacing</c>.</param>
    /// <param name="name">The class name, for messages.</param>
    /// <param name="spacing">Whether the value is a letter spacing (otherwise a size).</param>
    /// <returns>The length, or <see langword="null"/> after a problem was reported.</returns>
    private SizeSpec? ReadSpanLength(YamlNode node, string key, string name, bool spacing)
    {
        var expected = spacing
            ? "a number of points or a length such as 0.5pt or 0.08em (not a percentage), from -5pt to 50pt or -0.5em to 5em"
            : "a number of points from 1 to 400, or a relative size such as 85%, 0.85em, from 10% to 1000%";
        if (node is YamlScalar scalar && Length.TryParse(scalar.Value, out var length) && (length.Unit != LengthUnit.Percent || !spacing))
        {
            if (length.Unit is LengthUnit.Em or LengthUnit.Percent)
            {
                var multiple = length.Unit == LengthUnit.Percent ? length.Value / 100 : length.Value;
                if (spacing ? multiple >= -0.5 && multiple <= 5 : multiple >= 0.1 && multiple <= 10)
                {
                    return new SizeSpec(multiple, true);
                }
            }
            else
            {
                var points = length.ToPoints(0);
                if (spacing ? points >= MinLetterSpacing && points <= MaxLetterSpacing : points >= 1 && points <= 400)
                {
                    return new SizeSpec(points, false);
                }
            }
        }

        _binder.Error(node, $"'{key}' of the span class '{name}' must be {expected}.");
        return null;
    }

    /// <summary>
    ///     Reports every class that a text names with <c>[text]{.class}</c> and the theme does not define.
    /// </summary>
    /// <param name="template">The text as written.</param>
    /// <param name="node">The node the text came from, which names the file and line of the report.</param>
    /// <param name="spans">The classes the theme defines.</param>
    private void CheckSpanClasses(string template, YamlNode node, IReadOnlyDictionary<string, SpanStyle> spans)
    {
        var unknown = FieldTemplate.SplitSpans(template)
            .Select(piece => piece.Class)
            .Where(name => name is not null && !spans.ContainsKey(name))
            .Distinct();
        foreach (var className in unknown)
        {
            _binder.Error(node, $"The span class '{className}' is not defined under 'styles.spans'; define it there or remove '{{.{className}}}'.");
        }
    }

    /// <summary>
    ///     Reports the undefined span classes of a text node: one text, or every text of a list.
    /// </summary>
    /// <param name="node">The scalar or list of texts.</param>
    /// <param name="spans">The classes the theme defines.</param>
    private void CheckSpanClasses(YamlNode node, IReadOnlyDictionary<string, SpanStyle> spans)
    {
        switch (node)
        {
            case YamlScalar scalar:
                CheckSpanClasses(scalar.Value, scalar, spans);
                break;
            case YamlSequence sequence:
                foreach (var item in sequence.Items.OfType<YamlScalar>())
                {
                    CheckSpanClasses(item.Value, item, spans);
                }

                break;
        }
    }

    /// <summary>
    ///     Reads the style of a horizontal rule.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="baseline">The values that anything the file leaves out keeps.</param>
    /// <returns>The rule style.</returns>
    private RuleStyle ReadRule(YamlMap map, RuleStyle baseline)
    {
        CheckKeys(map, ThemeKeys.Rule, "the style 'rule'");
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
        CheckKeys(map, ThemeKeys.Link, "the style 'link'");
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

        CheckKeys(map, ThemeKeys.Defaults, "'defaults'");
        string? blankTemplate = map.Find("blank-template") is { } blank ? _binder.AsText(blank.Value, "'defaults.blank-template'") : null;

        if (map.Find("parts")?.Value is not { } partsNode || _binder.AsMap(partsNode, "'defaults.parts'") is not { } parts)
        {
            return result with { BlankTemplate = blankTemplate };
        }

        CheckKeys(parts, ThemeKeys.DefaultsParts, "'defaults.parts'");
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
            _binder.Report(
                DiagnosticSeverity.Error,
                DiagnosticCodes.ThemeCycle,
                own,
                $"The page template '{name}' inherits itself: {string.Join(" -> ", chain)} -> {name}.");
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
            _binder.Report(
                DiagnosticSeverity.Error,
                DiagnosticCodes.UnknownTemplate,
                own,
                $"The page template '{name}' inherits '{parent}', which is not defined; the templates are {string.Join(", ", trees.Keys.OrderBy(k => k, StringComparer.Ordinal))}.");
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
        CheckKeys(map, ThemeKeys.Template, $"the page template '{name}'");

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
            ReadSlotSet(map, "header", layerTheme),
            ReadSlotSet(map, "footer", layerTheme),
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

        CheckKeys(contentMap, ThemeKeys.Content, "'content'");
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

        CheckKeys(map, ThemeKeys.Background, "'background'");
        var page = new EdgeBox(BoxReference.Page, null, null, null, null, null, null);
        var opacity = map.Find("opacity") is { } opacityEntry ? Number(opacityEntry.Value, "'opacity'", 0, 1) ?? 1 : 1;
        if (map.Find("color") is { } colorEntry && Color(colorEntry.Value, "'color'") is { } color)
        {
            layers.Add(new RectLayer("background", LayerZ.Under, null, null, opacity, page, color, null, 0, 0));
        }

        if (map.Find("image") is { } imageEntry && _binder.AsText(imageEntry.Value, "'image'") is { } source)
        {
            var (fx, fy) = ReadFocus(map, ThemeKeys.BackgroundFocus);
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
    /// <param name="map">The map that holds the focus: the background or an image layer.</param>
    /// <param name="keys">The keys that the focus has at this place.</param>
    /// <returns>The horizontal and vertical focus.</returns>
    private (double X, double Y) ReadFocus(YamlMap map, ThemeKeySet keys)
    {
        if (map.Find("focus") is not { } entry || _binder.AsMap(entry.Value, "'focus'") is not { } focus)
        {
            return (0.5, 0.5);
        }

        CheckKeys(focus, keys, "'focus'");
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

        CheckLayerEdges(templateName, layers);
    }

    /// <summary>
    ///     Checks the layer-relative edges of the layers of a template: every layer that is named must exist exactly once
    ///     (a layer that is disabled does not), no layer may be placed against itself, and the references must not form a
    ///     cycle. Each problem is an error at the edge that was written.
    /// </summary>
    /// <param name="templateName">The name of the template, for the message.</param>
    /// <param name="layers">The effective layers of the template, after inheritance.</param>
    private void CheckLayerEdges(string templateName, List<Layer> layers)
    {
        // The references of each layer: the id it names, and the node of the edge that names it
        var references = new List<(Layer Layer, string Target, YamlNode Node)>();
        foreach (var layer in layers)
        {
            if (layer.Box is not EdgeBox box || !_edgeNodes.TryGetValue(box, out var nodes))
            {
                continue;
            }

            if (box.TopEdge is { } top && nodes.Top is { } topNode)
            {
                references.Add((layer, top.Layer, topNode));
            }

            if (box.BottomEdge is { } bottom && nodes.Bottom is { } bottomNode)
            {
                references.Add((layer, bottom.Layer, bottomNode));
            }
        }

        if (references.Count == 0)
        {
            return;
        }

        var ids = layers.Where(layer => layer.Id is not null).GroupBy(layer => layer.Id!, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        var known = string.Join(", ", ids.Keys.Order(StringComparer.Ordinal));
        var graph = new Dictionary<Layer, List<(Layer Target, YamlNode Node)>>(ReferenceEqualityComparer.Instance);
        foreach (var (layer, target, node) in references)
        {
            var name = layer.Id is null ? "A layer" : $"The layer '{layer.Id}'";
            if (!ids.TryGetValue(target, out var found))
            {
                _binder.Error(node, $"{name} of the page template '{templateName}' is placed against the layer '{target}', which is not a layer of the template (or it is disabled); the layers with an id are {(known.Length == 0 ? "none" : known)}.");
            }
            else if (found.Count > 1)
            {
                _binder.Error(node, $"{name} of the page template '{templateName}' is placed against the layer '{target}', but {found.Count} layers have that id; give each layer its own id.");
            }
            else if (ReferenceEquals(found[0], layer))
            {
                _binder.Error(node, $"{name} of the page template '{templateName}' is placed against itself.");
            }
            else
            {
                if (!graph.TryGetValue(layer, out var edges))
                {
                    edges = [];
                    graph[layer] = edges;
                }

                edges.Add((found[0], node));
            }
        }

        // A cycle: depth-first, in the order of the layers, so that the message is the same every time
        var state = new Dictionary<Layer, int>(ReferenceEqualityComparer.Instance);
        var path = new List<Layer>();
        foreach (var layer in layers)
        {
            FindLayerCycle(layer, graph, state, path, templateName);
        }
    }

    /// <summary>
    ///     Visits a layer and the layers it is placed against, and reports the first cycle that is found from it.
    /// </summary>
    /// <param name="layer">The layer to visit.</param>
    /// <param name="graph">What each layer is placed against.</param>
    /// <param name="state">The visit state of each layer: 1 while it is on the path, 2 when it is done.</param>
    /// <param name="path">The layers on the path from the start.</param>
    /// <param name="templateName">The name of the template, for the message.</param>
    private void FindLayerCycle(Layer layer, Dictionary<Layer, List<(Layer Target, YamlNode Node)>> graph, Dictionary<Layer, int> state, List<Layer> path, string templateName)
    {
        if (state.ContainsKey(layer) || !graph.TryGetValue(layer, out var targets))
        {
            return;
        }

        state[layer] = 1;
        path.Add(layer);
        foreach (var (target, node) in targets)
        {
            if (state.TryGetValue(target, out var targetState))
            {
                if (targetState == 1)
                {
                    var from = path.FindIndex(item => ReferenceEquals(item, target));
                    var names = path.Skip(from).Select(item => item.Id).Append(target.Id);
                    _binder.Error(node, $"The layers of the page template '{templateName}' are placed against each other in a circle: {string.Join(" -> ", names)}.");
                }

                continue;
            }

            FindLayerCycle(target, graph, state, path, templateName);
        }

        path.RemoveAt(path.Count - 1);
        state[layer] = 2;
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
        if (kind is null || !ThemeKeys.LayerKinds.Contains(kind))
        {
            _binder.Error(map.Find("kind")?.Value ?? map, kind is null
                ? $"A layer needs a 'kind': {string.Join(", ", ThemeKeys.LayerKinds)}."
                : $"The layer kind '{kind}' is not known; the kinds are {string.Join(", ", ThemeKeys.LayerKinds)}.");
            return null;
        }

        CheckKeys(map, ThemeKeys.Layer(kind), $"a '{kind}' layer");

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
                return ReadSignatoriesLayer(map, theme, id, z, on, when, opacity, box);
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
    /// <param name="theme">The theme of the layer, whose spans the title may name.</param>
    /// <param name="id">The identifier of the layer.</param>
    /// <param name="z">Under or over the content.</param>
    /// <param name="on">The side restriction.</param>
    /// <param name="when">The condition field.</param>
    /// <param name="opacity">The opacity.</param>
    /// <param name="box">The box of the layer.</param>
    /// <returns>The layer.</returns>
    private SignatoriesLayer ReadSignatoriesLayer(YamlMap map, Theme theme, string? id, LayerZ z, PageSide? on, string? when, double opacity, Box box)
    {
        var groups = map.Find("groups") is { } groupsEntry ? _binder.AsTextList(groupsEntry.Value, "'groups'") : null;
        var columns = map.Find("columns") is { } columnsEntry ? _binder.AsTextList(columnsEntry.Value, "'columns'") : null;
        var title = map.Find("title") is { } titleEntry ? _binder.AsText(titleEntry.Value, "'title'") : null;
        if (map.Find("title") is { Value: YamlScalar titleNode })
        {
            CheckSpanClasses(titleNode.Value, titleNode, theme.Spans);
        }
        var titleStyle = map.Find("title-style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'title-style'") : null;
        bool? anchors = map.Find("anchors") is { } anchorsEntry ? _binder.AsBool(anchorsEntry.Value, "'anchors'") : null;
        var layout = map.Find("layout") is { } layoutEntry ? ReadSignatoryLayout(layoutEntry.Value) : null;
        var rows = map.Find("rows") is { } rowsEntry ? ReadSignatoryRows(rowsEntry.Value, "'rows'", false, theme.Spans) : null;
        var emptyRows = map.Find("empty-rows") is { } emptyRowsEntry ? ReadSignatoryRows(emptyRowsEntry.Value, "'empty-rows'", false, theme.Spans) : null;
        var continuationTemplate = map.Find("continuation-template") is { } templateEntry ? _binder.AsText(templateEntry.Value, "'continuation-template'") : null;
        var continuationTitle = map.Find("continuation-title") is { } continuationEntry ? _binder.AsText(continuationEntry.Value, "'continuation-title'") : null;
        if (map.Find("continuation-title") is { Value: YamlScalar continuationNode })
        {
            CheckSpanClasses(continuationNode.Value, continuationNode, theme.Spans);
        }
        var padding = map.Find("padding") is { } paddingEntry ? ReadInsets(paddingEntry.Value, "'padding'") : new Insets(0, 0, 0, 0);
        Rgb? borderColor = null;
        var borderWidth = 0.75;
        if (map.Find("border") is { } borderEntry && borderEntry.Value is not YamlScalar { IsNone: true } && _binder.AsMap(borderEntry.Value, "'border'") is { } border)
        {
            CheckKeys(border, ThemeKeys.LayerBorder, "'border'");
            borderColor = border.Find("color") is { } colorEntry ? Color(colorEntry.Value, "'color'") ?? Grey : Grey;
            borderWidth = border.Find("width") is { } widthEntry ? Points(widthEntry.Value, "'width'", 0, 0, 100) ?? borderWidth : borderWidth;
        }

        // The border of the rows of a continuation page: absent inherits the border of the layer, none turns it off, a map is its own
        ContinuationBorder? continuationBorder = null;
        if (map.Find("continuation-border") is { } continuationBorderEntry)
        {
            if (continuationBorderEntry.Value is YamlScalar { IsNone: true })
            {
                continuationBorder = new ContinuationBorder(null, 0);
            }
            else if (_binder.AsMap(continuationBorderEntry.Value, "'continuation-border'") is { } own)
            {
                CheckKeys(own, ThemeKeys.LayerBorder, "'continuation-border'");
                var ownColor = own.Find("color") is { } ownColorEntry ? Color(ownColorEntry.Value, "'color'") ?? Grey : Grey;
                var ownWidth = own.Find("width") is { } ownWidthEntry ? Points(ownWidthEntry.Value, "'width'", 0, 0, 100) ?? 0.75 : 0.75;
                continuationBorder = new ContinuationBorder(ownColor, ownWidth);
            }
        }

        var position = ContinuationTitlePosition.Inside;
        if (map.Find("continuation-title-position") is { } positionEntry)
        {
            switch (_binder.AsText(positionEntry.Value, "'continuation-title-position'"))
            {
                case "inside":
                    break;
                case "above":
                    position = ContinuationTitlePosition.Above;
                    break;
                case null:
                    break;
                default:
                    _binder.Error(positionEntry.Value, "'continuation-title-position' of a signatories layer must be inside or above.");
                    break;
            }
        }

        return new SignatoriesLayer(id, z, on, when, opacity, box, groups, columns, title, titleStyle, anchors, padding, borderColor, borderWidth, layout, rows, continuationTemplate, continuationTitle, continuationBorder, position, emptyRows);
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

        var (fx, fy) = ReadFocus(map, ThemeKeys.LayerFocus);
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
                CheckSpanClasses(scalar.Value, scalar, theme.Spans);
                entries.Add(new TextEntry(layerStyle, scalar.Value, null));
            }
            else if (_binder.AsMap(item, "An entry of 'text'") is { } entryMap)
            {
                CheckKeys(entryMap, ThemeKeys.LayerTextEntry, "an entry of 'text'");
                if (entryMap.Find("text") is not { } entryText || _binder.AsText(entryText.Value, "'text'") is not { } text)
                {
                    _binder.Error(entryMap, "An entry of 'text' needs 'text'.");
                    continue;
                }

                CheckSpanClasses(text, entryText.Value, theme.Spans);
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
    /// <param name="owner">What the alignment belongs to, named in the message of a wrong value.</param>
    /// <param name="key">The key that holds the alignment (<c>align</c>, or <c>header-align</c> of a table style), named in the messages.</param>
    /// <returns>The alignment, or <see langword="null"/> after a problem was reported.</returns>
    private TextAlignment? ReadAlign(YamlNode node, string owner = "a layer", string key = "align")
    {
        switch (_binder.AsText(node, $"'{key}'"))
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
                _binder.Error(node, $"'{key}' of {owner} must be left, center, or right.");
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

        CheckKeys(stroke, ThemeKeys.LayerStroke, "'stroke'");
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

        CheckKeys(map, ThemeKeys.LayerBox, "'box'");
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
            : OtherThanScalar(map, key, key is "top" or "bottom");

        // 'height: auto' is no height; with both a top and a bottom it makes the box fit its content (see EdgeBox.FitHeight)
        var fitHeight = map.Find("height") is { Value: YamlScalar { Value: "auto" } };
        var width = Size("width");
        var height = fitHeight ? null : Size("height");
        var minHeight = Size("min-height");
        var maxHeight = Size("max-height");
        if (minHeight is { } least && maxHeight is { } most && SameMeasure(least, most) && least.Value > most.Value)
        {
            _binder.Error(map.Find("min-height")!.Value, "'min-height' must not be larger than 'max-height'.");
        }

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

            return new AnchorBox(of, (Anchor)index, Offset("x") ?? Length.Zero, Offset("y") ?? Length.Zero, width, height) { MinHeight = minHeight, MaxHeight = maxHeight };
        }

        if (map.Find("x") is not null || map.Find("y") is not null)
        {
            _binder.Error(map, "'x' and 'y' belong to a box with an 'anchor'.");
        }

        var topEdge = Edge(map, "top", "below", ThemeKeys.LayerBoxTop, "above");
        var bottomEdge = Edge(map, "bottom", "above", ThemeKeys.LayerBoxBottom, "below");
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
                top ??= topEdge.Edge is null ? t : null;
                bottom ??= bottomEdge.Edge is null ? b : null;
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

        var verticals = new[] { top is not null || topEdge.Edge is not null, bottom is not null || bottomEdge.Edge is not null, height is not null };
        if (verticals.Count(v => v) == 3)
        {
            _binder.Error(map, "A box takes at most two of top, bottom, and height.");
        }

        var box = new EdgeBox(of, left, right, top, bottom, width, height)
        {
            MinHeight = minHeight,
            MaxHeight = maxHeight,
            TopEdge = topEdge.Edge,
            BottomEdge = bottomEdge.Edge,
            FitHeight = fitHeight && verticals[0] && verticals[1]
        };
        if (topEdge.Node is not null || bottomEdge.Node is not null)
        {
            _edgeNodes[box] = (topEdge.Node, bottomEdge.Node);
        }

        return box;
    }

    /// <summary>
    ///     Tells whether two lengths can be compared without a reference (the same unit, or both absolute).
    /// </summary>
    /// <param name="a">The first length.</param>
    /// <param name="b">The second length.</param>
    /// <returns><see langword="true"/> when the lengths are comparable by value in points.</returns>
    private static bool SameMeasure(Length a, Length b) =>
        a.Unit == b.Unit || (a.Unit is not (LengthUnit.Percent or LengthUnit.Em) && b.Unit is not (LengthUnit.Percent or LengthUnit.Em));

    /// <summary>
    ///     Reads the <c>top</c> or <c>bottom</c> of a box when it is written as a map that places the edge against another
    ///     layer (<c>{below: id, gap: 6pt}</c> or <c>{above: id, gap: 6pt}</c>).
    /// </summary>
    /// <param name="box">The map of the box.</param>
    /// <param name="key">The key of the edge: <c>top</c> or <c>bottom</c>.</param>
    /// <param name="relation">The key that names the other layer: <c>below</c> for a top, <c>above</c> for a bottom.</param>
    /// <param name="keys">The keys of the map.</param>
    /// <param name="wrong">The relation of the other edge, which is a mistake here.</param>
    /// <returns>The edge and the node that was read, or nothing when the edge is not written as a map or is unusable.</returns>
    private (LayerEdge? Edge, YamlNode? Node) Edge(YamlMap box, string key, string relation, ThemeKeySet keys, string wrong)
    {
        if (box.Find(key) is not { Value: YamlMap map })
        {
            return (null, null);
        }

        if (map.Find(wrong) is not null)
        {
            _binder.Error(map, $"The '{key}' of a box is placed {relation} another layer: write '{relation}', not '{wrong}'.");
            return (null, null);
        }

        CheckKeys(map, keys, $"'{key}'");
        if (map.Find(relation) is not { } target || _binder.AsText(target.Value, $"'{relation}'") is not { Length: > 0 } layer)
        {
            if (map.Find(relation) is null)
            {
                _binder.Error(map, $"The '{key}' of a box that is written as a map needs '{relation}', the id of the layer it is placed {relation}.");
            }

            return (null, null);
        }

        var gap = Length.Zero;
        if (map.Find("gap") is { } gapEntry)
        {
            gap = gapEntry.Value is YamlScalar gapScalar && TryLength(gapScalar, "'gap'", out var length)
                ? NotNegative(gapScalar, "gap", length) ?? Length.Zero
                : OtherThanScalar(map, "gap") ?? Length.Zero;
        }

        return (new LayerEdge(layer, gap), map);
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
    /// <param name="mapAllowed">Whether a map is a valid value (it is read elsewhere), so that it is not reported here.</param>
    /// <returns>The length, or <see langword="null"/> after a problem was reported.</returns>
    private Length? OtherThanScalar(YamlMap map, string key, bool mapAllowed = false)
    {
        if (map.Find(key) is { } entry && entry.Value is not YamlScalar && !(mapAllowed && entry.Value is YamlMap))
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
                CheckKeys(sizeMap, ThemeKeys.Size, "'size'");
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
            CheckKeys(marginMap, ThemeKeys.Margins, "'margins'");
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
    /// <param name="theme">The theme the slot is drawn with: the template's own styles over the theme being built, for the styles and span classes the slot names.</param>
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

        CheckKeys(map, ThemeKeys.Slot, $"'{key}'");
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
            return node is YamlMap rowMap ? ReadRow(rowMap, theme) : null;
        }

        var suppressFirst = map.Find("first") is { Value: YamlScalar { IsNone: true } };
        var first = map.Find("first") is { Value: YamlMap } ? Row("first") : null;
        return new SlotSet(style, ReadSlotRule(map, allowContentGap: true), Row("odd"), Row("even"), first, suppressFirst, inset);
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
            CheckKeys(map, ThemeKeys.SlotInset, "'inset'");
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
    /// <param name="theme">The theme whose spans the text may name.</param>
    /// <returns>The row, or <see langword="null"/> when there is none.</returns>
    private SlotRow? ReadRow(YamlMap map, Theme theme)
    {
        CheckKeys(map, ThemeKeys.Row, "a header or footer row");
        ContentValign? valign = map.Find("valign") is { } valignEntry ? ReadValign(valignEntry.Value, ContentValign.Top) : null;
        var row = new SlotRow(ReadCell(map, "left", theme), ReadCell(map, "center", theme), ReadCell(map, "right", theme), valign);
        return row.Left is null && row.Center is null && row.Right is null ? null : row;
    }

    /// <summary>
    ///     Reads one cell of a row.
    /// </summary>
    /// <param name="map">The map that holds the settings.</param>
    /// <param name="key">The key to read.</param>
    /// <param name="theme">The theme whose spans the text may name.</param>
    /// <returns>The cell, or <see langword="null"/> when there is none.</returns>
    private SlotCell? ReadCell(YamlMap map, string key, Theme theme)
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
            CheckKeys(cell, ThemeKeys.Cell, $"the cell '{key}'");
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
        CheckSpanClasses(node, theme.Spans);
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

        CheckKeys(map, ThemeKeys.CellBox, "the box of a cell");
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
    /// <param name="allowContentGap">
    ///     Whether the rule may state <c>content-gap</c>: only the rule of a header or footer separates a row from the
    ///     body, so the rule of a cell or of a rule layer reports the key as unknown.
    /// </param>
    /// <returns>The rule, or <see langword="null"/> for none.</returns>
    private RuleSpec? ReadSlotRule(YamlMap map, bool allowContentGap = false)
    {
        if (map.Find("rule") is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return null;
        }

        if (_binder.AsMap(entry.Value, "'rule'") is not { } rule)
        {
            return null;
        }

        CheckKeys(rule, allowContentGap ? ThemeKeys.SlotRule : ThemeKeys.CellRule, "'rule'");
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
        double? contentGap = allowContentGap && rule.Find("content-gap") is { } contentGapEntry ? AbsolutePoints(contentGapEntry.Value, "'content-gap'", 0, InsetLimit) : null;
        return new RuleSpec(style, color, thickness, Math.Min(gap, thickness * 0.8), offset, contentGap);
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
