using System.Globalization;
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
///         <c>styles</c> (heading, body, code, quote, list, rule, link, furniture, and custom styles),
///         <c>defaults.parts</c>, and <c>page-templates</c> (size, orientation, margins with mirror and gutter, style,
///         header and footer distances, header and footer slot sets). Ignored with a warning: template <c>layers</c>,
///         <c>background</c>, <c>content.valign</c> other than <c>top</c>, template-scoped <c>styles</c>,
///         <c>defaults.blank-template</c>, <c>letter-spacing</c>, <c>text-transform</c>, and <c>start: recto|verso</c>.
///     </para>
/// </remarks>
internal sealed class ThemeBinder
{
    private static readonly string[] TopKeys =
        ["printmark-theme", "extends", "name", "palette", "fonts", "typography", "heading-numbers", "styles", "defaults", "page-templates"];

    private static readonly string[] TextKeys = ["font", "size", "color", "line-height", "bold", "italic"];

    private static readonly string[] BlockKeys =
        [.. TextKeys, "space-before", "space-after", "align", "keep-with-next", "start", "letter-spacing", "text-transform"];

    private static readonly string[] TemplateKeys =
        ["inherits", "size", "orientation", "margins", "style", "header-distance", "footer-distance", "content", "header", "footer", "background", "styles", "layers"];

    private static readonly string[] SlotKeys = ["style", "rule", "all", "odd", "even", "first", "left", "center", "right"];

    private static readonly string[] HeadingNames = ["h1", "h2", "h3", "h4", "h5", "h6"];

    private readonly List<Diagnostic> _diagnostics;

    private readonly YamlBinder _binder;

    private readonly Dictionary<string, Rgb> _palette = new(StringComparer.Ordinal);

    private readonly Dictionary<string, FontSpec> _fonts = new(StringComparer.OrdinalIgnoreCase);

    private readonly Theme _baseline = BuiltInTheme.Create(PageSize.Letter);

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
    public static Theme Bind(YamlMap tree, List<Diagnostic> diagnostics) => new ThemeBinder(diagnostics).BindRoot(tree);

    private Theme BindRoot(YamlMap root)
    {
        _binder.CheckKeys(root, TopKeys, "the theme");
        ReadPalette(root);
        ReadFonts(root);
        var typography = ReadTypography(root);
        var numbering = ReadHeadingNumbers(root);

        var styles = root.Find("styles")?.Value is { } stylesNode ? _binder.AsMap(stylesNode, "'styles'") : null;
        var theme = _baseline with { Typography = typography, HeadingNumbers = numbering, NumberHeadings = numbering.Enabled, Fonts = new Dictionary<string, FontSpec>(_fonts, StringComparer.OrdinalIgnoreCase) };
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

    private Theme ReadStyles(Theme theme, YamlMap? styles)
    {
        if (styles is null)
        {
            return theme;
        }

        var headings = theme.Headings.ToArray();
        var custom = new Dictionary<string, BlockStyle>(StringComparer.Ordinal);
        var furnitureBase = new BlockStyle(theme.Furniture.Text, 0, 0, TextAlignment.Left);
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
                default:
                    var index = Array.IndexOf(HeadingNames, entry.Key);
                    if (index >= 0)
                    {
                        headings[index] = ReadBlock(map, headings[index], entry.Key);
                    }
                    else
                    {
                        custom[entry.Key] = ReadBlock(map, custom.TryGetValue(entry.Key, out var existing) ? existing : furnitureBase, entry.Key);
                    }

                    break;
            }
        }

        var furn = custom.TryGetValue("furn", out var furnStyle) ? furnStyle.Text : theme.Furniture.Text;
        return theme with
        {
            Headings = headings,
            Styles = custom,
            Furniture = theme.Furniture with { Text = furn }
        };
    }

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

    private BlockStyle ReadBlock(YamlMap map, BlockStyle baseline, string place)
    {
        _binder.CheckKeys(map, BlockKeys, $"the style '{place}'");
        foreach (var later in new[] { "letter-spacing", "text-transform" })
        {
            if (map.Find(later) is { } entry)
            {
                _binder.Later(entry.Value, $"The style key '{later}'");
            }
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
            ReadText(map, baseline.Text, place),
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter,
            alignment,
            startsPage,
            map.Find("keep-with-next") is { } keep ? _binder.AsBool(keep.Value, "'keep-with-next'") ?? baseline.KeepWithNext : baseline.KeepWithNext,
            startSide);
    }

    private TextAlignment ReportAlign(YamlNode node, TextAlignment fallback)
    {
        _binder.Error(node, "'align' must be left, center, right, or justify.");
        return fallback;
    }

    private CodeStyle ReadCode(YamlMap map, CodeStyle baseline)
    {
        _binder.CheckKeys(map, [.. TextKeys, "background", "padding", "space-before", "space-after"], "the style 'code'");
        return new CodeStyle(
            ReadText(map, baseline.Text, "code"),
            map.Find("background") is { } background ? Color(background.Value, "'background'") ?? baseline.Background : baseline.Background,
            map.Find("padding") is { } padding ? Number(padding.Value, "'padding'", 0, 100) ?? baseline.Padding : baseline.Padding,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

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

    private RuleStyle ReadRule(YamlMap map, RuleStyle baseline)
    {
        _binder.CheckKeys(map, ["color", "thickness", "space-before", "space-after"], "the style 'rule'");
        return new RuleStyle(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("thickness") is { } thickness ? Number(thickness.Value, "'thickness'", 0.1, 50) ?? baseline.Thickness : baseline.Thickness,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

    private LinkStyle ReadLink(YamlMap map, LinkStyle baseline)
    {
        _binder.CheckKeys(map, ["color", "underline"], "the style 'link'");
        return new LinkStyle(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("underline") is { } underline ? _binder.AsBool(underline.Value, "'underline'") ?? baseline.Underline : baseline.Underline);
    }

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

        _binder.CheckKeys(parts, ["content", "cover", "toc"], "'defaults.parts'");
        string Name(string key, string fallback) => parts.Find(key) is { } entry ? _binder.AsText(entry.Value, $"'{key}'") ?? fallback : fallback;
        return new ThemeDefaults(Name("content", result.ContentTemplate), Name("cover", result.CoverTemplate), Name("toc", result.TocTemplate), blankTemplate);
    }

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
            parent = _binder.AsText(inherits.Value, "'inherits'");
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
        return parentTree is null ? null : (YamlMap)ThemeLayers.Merge(parentTree, own);
    }

    private PageTemplate BindTemplate(string name, YamlMap map, Theme theme)
    {
        _binder.CheckKeys(map, TemplateKeys, $"the page template '{name}'");
        foreach (var later in new[] { "background", "styles", "layers" })
        {
            if (map.Find(later) is { } entry && entry.Value is not YamlScalar { IsNone: true })
            {
                _binder.Later(entry.Value, $"The page template key '{later}'");
            }
        }

        var geometry = ReadGeometry(map);
        var margins = ReadMargins(map, geometry);
        var style = map.Find("style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'style'") ?? "furn" : "furn";
        var headerDistance = Distance(map, "header-distance", geometry.Height, 36);
        var footerDistance = Distance(map, "footer-distance", geometry.Height, 36);

        var content = new ContentSpec(ContentValign.Top);
        if (map.Find("content") is { } contentEntry)
        {
            if (contentEntry.Value is YamlMap contentMap)
            {
                _binder.CheckKeys(contentMap, ["valign", "columns"], "'content'");
                if (contentMap.Find("valign") is { Value: YamlScalar { Value: not "top" } } valign)
                {
                    _binder.Later(valign.Value, "'content.valign'");
                }
            }
            else
            {
                _binder.Later(contentEntry.Value, "'content: none'");
            }
        }

        return new PageTemplate(
            name,
            geometry,
            margins,
            content,
            ReadSlotSet(map, "header", theme),
            ReadSlotSet(map, "footer", theme),
            style,
            headerDistance,
            footerDistance,
            []);
    }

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
            if (TryLength(single, "'margins'", out var length))
            {
                top = right = bottom = left = length;
            }
        }
        else if (_binder.AsMap(entry.Value, "'margins'") is { } marginMap)
        {
            _binder.CheckKeys(marginMap, ["top", "right", "bottom", "left", "gutter", "mirror"], "'margins'");
            Length Side(string key, Length fallback) =>
                marginMap.Find(key) is { Value: YamlScalar scalar } && TryLength(scalar, $"'{key}'", out var length) ? length : fallback;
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

    private double Distance(YamlMap map, string key, double pageHeight, double fallback) =>
        map.Find(key) is { } entry ? Points(entry.Value, $"'{key}'", pageHeight, 0, 1000) ?? fallback : fallback;

    private SlotSet? ReadSlotSet(YamlMap template, string key, Theme theme)
    {
        if (template.Find(key) is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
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

        // 'all' (or cells written directly on the set) is the base of 'odd' and 'even'; a row given for odd or even
        // is merged over it, so one cell can be changed without restating the others
        YamlNode all = new YamlMap(map.Source, map.Line, map.Column, [.. map.Entries.Where(e => e.Key is "left" or "center" or "right")]);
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
        return new SlotSet(style, ReadSlotRule(map), Row("odd"), Row("even"), first, suppressFirst);
    }

    private SlotRow? ReadRow(YamlMap map)
    {
        _binder.CheckKeys(map, ["left", "center", "right"], "a header or footer row");
        var row = new SlotRow(ReadCell(map, "left"), ReadCell(map, "center"), ReadCell(map, "right"));
        return row.Left is null && row.Center is null && row.Right is null ? null : row;
    }

    private SlotCell? ReadCell(YamlMap map, string key)
    {
        if (map.Find(key) is not { } entry || entry.Value is YamlScalar { IsNone: true })
        {
            return null;
        }

        string? style = null;
        var node = entry.Value;
        if (node is YamlMap cell)
        {
            _binder.CheckKeys(cell, ["text", "style", "box", "rule"], $"the cell '{key}'");
            foreach (var later in new[] { "box", "rule" })
            {
                if (cell.Find(later) is { } laterEntry)
                {
                    _binder.Later(laterEntry.Value, $"The cell key '{later}'");
                }
            }

            style = cell.Find("style") is { } styleEntry ? _binder.AsText(styleEntry.Value, "'style'") : null;
            if (cell.Find("text") is not { } text)
            {
                _binder.Error(cell, $"The cell '{key}' needs 'text'.");
                return null;
            }

            node = text.Value;
        }

        var lines = _binder.AsTextList(node, $"the cell '{key}'");
        return new SlotCell(lines, style);
    }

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

        _binder.CheckKeys(rule, ["style", "color", "thickness", "gap"], "'rule'");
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
        return new RuleSpec(style, color, thickness, Math.Min(gap, thickness * 0.8));
    }

    private static Rgb Grey => new(0x80, 0x80, 0x80);

    private static double DefaultThickness(RuleLineStyle style) => style == RuleLineStyle.Double ? 3 : 0.75;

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

    private bool TryLength(YamlScalar scalar, string what, out Length length)
    {
        if (Length.TryParse(scalar.Value, out length))
        {
            return true;
        }

        _binder.Error(scalar, $"{what} must be a length such as 12pt, 0.5in, 10mm, or 5%, not '{scalar.Value}'.");
        return false;
    }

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
