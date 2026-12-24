using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The part of the theme binder that reads the styles of Markdown constructs beyond the basic blocks: the definition
///     list style (<c>styles.definitions</c>) and the footnote style (the <c>footnotes</c> section).
/// </summary>
/// <remarks>
///     The readers live in a file of their own so that each Markdown construct adds its reader here and the main file of
///     the binder stays as it is.
/// </remarks>
internal sealed partial class ThemeBinder
{
    /// <summary>
    ///     Reads the definition list style: the text style of the terms and the spacing of the list.
    /// </summary>
    /// <remarks>
    ///     The terms are the body text in bold unless <c>term</c> says otherwise, and a <c>term</c> map changes only the
    ///     keys it states, so a theme can make the terms italic without restating the font. The theme that is passed is
    ///     the one with the body style already read, which the terms follow.
    /// </remarks>
    /// <param name="map">The <c>definitions</c> map.</param>
    /// <param name="theme">The theme with the body and the earlier definition style applied.</param>
    /// <returns>The definition list style.</returns>
    private DefinitionStyle ReadDefinitions(YamlMap map, Theme theme)
    {
        CheckKeys(map, ThemeKeys.Definitions, "the style 'definitions'");
        var baseline = theme.Markdown.Definitions;

        // The terms start from what the theme has so far (its own style, or the body in bold) and take the keys that are given
        var term = baseline.Term;
        if (map.Find("term")?.Value is { } termNode && _binder.AsMap(termNode, "'term' of 'definitions'") is { } termMap)
        {
            term = ReadTermText(termMap, theme.GetDefinitionTerm());
        }

        return new DefinitionStyle(
            term,
            map.Find("indent") is { } indent ? Number(indent.Value, "'indent'", 0, 200) ?? baseline.Indent : baseline.Indent,
            map.Find("term-gap") is { } gap ? Number(gap.Value, "'term-gap'", 0, 200) ?? baseline.TermGap : baseline.TermGap,
            map.Find("item-spacing") is { } spacing ? Number(spacing.Value, "'item-spacing'", 0, 200) ?? baseline.ItemSpacing : baseline.ItemSpacing,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 1000) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 1000) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

    /// <summary>
    ///     Reads the text style of the terms of a definition list.
    /// </summary>
    /// <param name="map">The <c>term</c> map.</param>
    /// <param name="baseline">The style that every key the map leaves out keeps.</param>
    /// <returns>The text style of the terms.</returns>
    private TextStyle ReadTermText(YamlMap map, TextStyle baseline)
    {
        CheckKeys(map, ThemeKeys.DefinitionTerm, "the style 'definitions.term'");
        var text = ReadText(map, baseline, "definitions.term");
        return text with
        {
            Transform = ReadTransform(map, baseline.Transform),
            LetterSpacing = ReadLetterSpacing(map, text.Size, baseline.LetterSpacing),
            SmallCaps = ReadFontVariant(map) ?? baseline.SmallCaps,
            SmallCapsSize = ReadSmallCapsSize(map) ?? baseline.SmallCapsSize
        };
    }

    /// <summary>
    ///     Reads the <c>footnotes</c> section: the numbering, the number in the text, the notes, and the rule above them.
    /// </summary>
    /// <remarks>
    ///     Every key the section leaves out keeps the value the theme has so far. The text of the notes follows the body text
    ///     unless <c>text</c> says otherwise, so the theme passed in is the one with the body style already read.
    /// </remarks>
    /// <param name="root">The root map of the theme.</param>
    /// <param name="theme">The theme with the styles applied.</param>
    /// <returns>The footnote style.</returns>
    private FootnoteStyle ReadFootnotes(YamlMap root, Theme theme)
    {
        var baseline = theme.Markdown.Footnotes;
        if (root.Find("footnotes")?.Value is not { } node || _binder.AsMap(node, "'footnotes'") is not { } map)
        {
            return baseline;
        }

        CheckKeys(map, ThemeKeys.Footnotes, "'footnotes'");
        var numbering = baseline.Numbering;
        if (map.Find("numbering") is { } numberingEntry)
        {
            switch (_binder.AsText(numberingEntry.Value, "'numbering'"))
            {
                case "document":
                    numbering = FootnoteNumbering.Document;
                    break;
                case "part":
                    numbering = FootnoteNumbering.Part;
                    break;
                case null:
                    break;
                default:
                    _binder.Error(numberingEntry.Value, "'numbering' of 'footnotes' must be document or part.");
                    break;
            }
        }

        var text = baseline.Text;
        var indent = baseline.Indent;
        if (map.Find("text")?.Value is { } textNode && _binder.AsMap(textNode, "'text' of 'footnotes'") is { } textMap)
        {
            CheckKeys(textMap, ThemeKeys.FootnoteText, "'footnotes.text'");
            text = ReadFootnoteText(textMap, theme.GetFootnoteText());
            indent = textMap.Find("indent") is { } indentEntry ? Number(indentEntry.Value, "'indent'", 0, 200) ?? baseline.Indent : baseline.Indent;
        }

        return new FootnoteStyle(
            numbering,
            map.Find("reference")?.Value is { } referenceNode && _binder.AsMap(referenceNode, "'reference' of 'footnotes'") is { } referenceMap
                ? ReadFootnoteReference(referenceMap, baseline.Reference)
                : baseline.Reference,
            text,
            indent,
            map.Find("label")?.Value is { } labelNode && _binder.AsMap(labelNode, "'label' of 'footnotes'") is { } labelMap
                ? ReadFootnoteLabel(labelMap, baseline.Label)
                : baseline.Label,
            map.Find("rule")?.Value is { } ruleNode && _binder.AsMap(ruleNode, "'rule' of 'footnotes'") is { } ruleMap
                ? ReadFootnoteRule(ruleMap, baseline.Rule)
                : baseline.Rule,
            map.Find("gap") is { } gap ? Number(gap.Value, "'gap'", 0, 200) ?? baseline.Gap : baseline.Gap,
            map.Find("max-height") is { } maxHeight ? Number(maxHeight.Value, "'max-height'", 0.1, 0.9) ?? baseline.MaxHeight : baseline.MaxHeight);
    }

    /// <summary>
    ///     Reads the text style of the notes.
    /// </summary>
    /// <param name="map">The <c>text</c> map.</param>
    /// <param name="baseline">The style that every key the map leaves out keeps.</param>
    /// <returns>The text style of the notes.</returns>
    private TextStyle ReadFootnoteText(YamlMap map, TextStyle baseline)
    {
        var text = ReadText(map, baseline, "footnotes.text");
        return text with
        {
            Transform = ReadTransform(map, baseline.Transform),
            LetterSpacing = ReadLetterSpacing(map, text.Size, baseline.LetterSpacing),
            SmallCaps = ReadFontVariant(map) ?? baseline.SmallCaps,
            SmallCapsSize = ReadSmallCapsSize(map) ?? baseline.SmallCapsSize
        };
    }

    /// <summary>
    ///     Reads how the number of a footnote looks in the running text.
    /// </summary>
    /// <param name="map">The <c>reference</c> map.</param>
    /// <param name="baseline">The values that every key the map leaves out keeps.</param>
    /// <returns>The style of the number.</returns>
    private FootnoteReferenceStyle ReadFootnoteReference(YamlMap map, FootnoteReferenceStyle baseline)
    {
        CheckKeys(map, ThemeKeys.FootnoteReference, "'footnotes.reference'");
        return new FootnoteReferenceStyle(
            map.Find("scale") is { } scale ? Number(scale.Value, "'scale'", 0.3, 1.5) ?? baseline.Scale : baseline.Scale,
            map.Find("rise") is { } rise ? Number(rise.Value, "'rise'", -0.5, 1) ?? baseline.Rise : baseline.Rise,
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("bold") is { } bold ? _binder.AsBool(bold.Value, "'bold'") ?? baseline.Bold : baseline.Bold,
            map.Find("link") is { } link ? _binder.AsBool(link.Value, "'link'") ?? baseline.Link : baseline.Link);
    }

    /// <summary>
    ///     Reads how the number in front of a note looks.
    /// </summary>
    /// <param name="map">The <c>label</c> map.</param>
    /// <param name="baseline">The values that every key the map leaves out keeps.</param>
    /// <returns>The style of the label.</returns>
    private FootnoteLabelStyle ReadFootnoteLabel(YamlMap map, FootnoteLabelStyle baseline)
    {
        CheckKeys(map, ThemeKeys.FootnoteLabel, "'footnotes.label'");
        var format = baseline.Format;
        if (map.Find("format") is { } formatEntry && _binder.AsText(formatEntry.Value, "'format'") is { } written)
        {
            if (written.Contains("{n}", StringComparison.Ordinal))
            {
                format = written;
            }
            else
            {
                _binder.Error(formatEntry.Value, "'format' of 'footnotes.label' must contain {n}, which stands for the number.");
            }
        }

        return new FootnoteLabelStyle(
            format,
            map.Find("scale") is { } scale ? Number(scale.Value, "'scale'", 0.3, 1.5) ?? baseline.Scale : baseline.Scale,
            map.Find("rise") is { } rise ? Number(rise.Value, "'rise'", -0.5, 1) ?? baseline.Rise : baseline.Rise,
            map.Find("gap") is { } gap ? Number(gap.Value, "'gap'", 0, 100) ?? baseline.Gap : baseline.Gap);
    }

    /// <summary>
    ///     Reads how the rule above the notes of a page looks.
    /// </summary>
    /// <param name="map">The <c>rule</c> map.</param>
    /// <param name="baseline">The values that every key the map leaves out keeps.</param>
    /// <returns>The style of the rule.</returns>
    private FootnoteRuleStyle ReadFootnoteRule(YamlMap map, FootnoteRuleStyle baseline)
    {
        CheckKeys(map, ThemeKeys.FootnoteRule, "'footnotes.rule'");
        var length = baseline.Length;
        if (map.Find("length") is { } lengthEntry && lengthEntry.Value is YamlScalar lengthScalar && TryLength(lengthScalar, "'length' of 'footnotes.rule'", out var written))
        {
            if (written.Value >= 0 && (written.Unit != LengthUnit.Percent || written.Value <= 100))
            {
                length = written;
            }
            else
            {
                _binder.Error(lengthEntry.Value, "'length' of 'footnotes.rule' must not be negative, and a percentage must not be more than 100%.");
            }
        }
        else if (map.Find("length") is { Value: not YamlScalar } notScalar)
        {
            _binder.Error(notScalar.Value, "'length' of 'footnotes.rule' must be a length such as 6cm or 33%.");
        }

        return new FootnoteRuleStyle(
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("width") is { } width ? Number(width.Value, "'width'", 0, 20) ?? baseline.Width : baseline.Width,
            length,
            map.Find("space-before") is { } before ? Number(before.Value, "'space-before'", 0, 200) ?? baseline.SpaceBefore : baseline.SpaceBefore,
            map.Find("space-after") is { } after ? Number(after.Value, "'space-after'", 0, 200) ?? baseline.SpaceAfter : baseline.SpaceAfter);
    }

    /// <summary>
    ///     Reads how appendices are numbered: <c>heading-numbers.appendix</c>.
    /// </summary>
    /// <remarks>
    ///     <c>prefix</c> is the text before the letter on a level-1 appendix heading (it may be empty, so the heading shows
    ///     the letter alone) and <c>style</c> is <c>upper-alpha</c>, <c>lower-alpha</c>, or <c>decimal</c>. A style that is
    ///     none of them is reported with file and line and the baseline stays.
    /// </remarks>
    /// <param name="map">The <c>appendix</c> map.</param>
    /// <param name="baseline">The values that every key the map leaves out keeps.</param>
    /// <returns>The numbering of appendices.</returns>
    private AppendixNumbering ReadAppendixNumbering(YamlMap map, AppendixNumbering baseline)
    {
        CheckKeys(map, ThemeKeys.HeadingNumbersAppendix, "'heading-numbers.appendix'");
        var style = baseline.Style;
        if (map.Find("style") is { } styleEntry && _binder.AsText(styleEntry.Value, "'style'") is { } written)
        {
            switch (written)
            {
                case "upper-alpha":
                    style = AppendixNumberStyle.UpperAlpha;
                    break;
                case "lower-alpha":
                    style = AppendixNumberStyle.LowerAlpha;
                    break;
                case "decimal":
                    style = AppendixNumberStyle.Decimal;
                    break;
                default:
                    _binder.Error(styleEntry.Value, "'style' of 'heading-numbers.appendix' must be upper-alpha, lower-alpha, or decimal.");
                    break;
            }
        }

        return new AppendixNumbering(
            map.Find("prefix") is { } prefix ? _binder.AsText(prefix.Value, "'prefix'") ?? baseline.Prefix : baseline.Prefix,
            style);
    }

    /// <summary>
    ///     Reads the <c>cross-references</c> section: the prefixes of the kinds of labels, the separators, the page template,
    ///     and the look of a reference.
    /// </summary>
    /// <remarks>
    ///     Every key the section leaves out keeps the value the theme has so far. A prefix that gives a singular word and no
    ///     plural one uses the singular word for both (so a theme in another language is never half English).
    /// </remarks>
    /// <param name="root">The root map of the theme.</param>
    /// <param name="baseline">The style that every key the section leaves out keeps.</param>
    /// <returns>The cross-reference style.</returns>
    private CrossReferenceStyle ReadCrossReferences(YamlMap root, CrossReferenceStyle baseline)
    {
        if (root.Find("cross-references")?.Value is not { } node || _binder.AsMap(node, "'cross-references'") is not { } map)
        {
            return baseline;
        }

        CheckKeys(map, ThemeKeys.CrossReferences, "'cross-references'");
        var figure = baseline.Figure;
        var table = baseline.Table;
        var section = baseline.Section;
        var equation = baseline.Equation;
        var listing = baseline.Listing;
        var appendix = baseline.Appendix;
        if (map.Find("prefixes")?.Value is { } prefixesNode && _binder.AsMap(prefixesNode, "'prefixes' of 'cross-references'") is { } prefixes)
        {
            CheckKeys(prefixes, ThemeKeys.CrossReferencePrefixes, "'cross-references.prefixes'");
            figure = ReadReferencePrefix(prefixes, "fig", figure);
            table = ReadReferencePrefix(prefixes, "tbl", table);
            section = ReadReferencePrefix(prefixes, "sec", section);
            equation = ReadReferencePrefix(prefixes, "eq", equation);
            listing = ReadReferencePrefix(prefixes, "lst", listing);
            appendix = ReadReferencePrefix(prefixes, "app", appendix);
        }

        var page = baseline.Page;
        if (map.Find("page") is { } pageEntry && _binder.AsText(pageEntry.Value, "'page'") is { } written)
        {
            if (written.Contains("{reference}", StringComparison.Ordinal))
            {
                page = written;
            }
            else
            {
                _binder.Error(pageEntry.Value, "'page' of 'cross-references' must contain {reference}, which stands for the reference; {page} stands for the page.");
            }
        }

        return new CrossReferenceStyle(
            figure,
            table,
            section,
            equation,
            listing,
            appendix,
            map.Find("link") is { } link ? _binder.AsBool(link.Value, "'link'") ?? baseline.Link : baseline.Link,
            map.Find("ranges") is { } ranges ? _binder.AsBool(ranges.Value, "'ranges'") ?? baseline.Ranges : baseline.Ranges,
            map.Find("delimiter") is { } delimiter ? _binder.AsText(delimiter.Value, "'delimiter'") ?? baseline.Delimiter : baseline.Delimiter,
            map.Find("range-delimiter") is { } rangeDelimiter ? _binder.AsText(rangeDelimiter.Value, "'range-delimiter'") ?? baseline.RangeDelimiter : baseline.RangeDelimiter,
            page,
            map.Find("color") is { } color ? Color(color.Value, "'color'") ?? baseline.Color : baseline.Color,
            map.Find("underline") is { } underline ? _binder.AsBool(underline.Value, "'underline'") ?? baseline.Underline : baseline.Underline);
    }

    /// <summary>
    ///     Reads the prefix words of one kind of label.
    /// </summary>
    /// <param name="prefixes">The <c>prefixes</c> map.</param>
    /// <param name="key">The key of the kind (<c>fig</c>, <c>tbl</c>, <c>sec</c>, <c>eq</c>, <c>lst</c>, or <c>app</c>).</param>
    /// <param name="baseline">The words that a missing key keeps.</param>
    /// <returns>The prefix.</returns>
    private ReferencePrefix ReadReferencePrefix(YamlMap prefixes, string key, ReferencePrefix baseline)
    {
        if (prefixes.Find(key)?.Value is not { } node || _binder.AsMap(node, $"'{key}' of 'cross-references.prefixes'") is not { } map)
        {
            return baseline;
        }

        CheckKeys(map, ThemeKeys.CrossReferencePrefix, $"'cross-references.prefixes.{key}'");
        var singular = map.Find("singular") is { } singularEntry ? _binder.AsText(singularEntry.Value, "'singular'") : null;
        var plural = map.Find("plural") is { } pluralEntry ? _binder.AsText(pluralEntry.Value, "'plural'") : null;
        return new ReferencePrefix(singular ?? baseline.Singular, plural ?? singular ?? baseline.Plural);
    }
}
