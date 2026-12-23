using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The part of the theme binder that reads the styles of Markdown constructs beyond the basic blocks: the definition
///     list style (<c>styles.definitions</c>).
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
}
