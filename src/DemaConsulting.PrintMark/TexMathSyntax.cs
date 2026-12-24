using DemaConsulting.PrintMark.Navigation;
using Markdig.Helpers;

namespace DemaConsulting.PrintMark;

/// <summary>
///     TeX math as Markdig's syntax tree holds it: the text between the dollar signs and how it was written.
/// </summary>
internal sealed class TexMathNode : Markdig.Syntax.Inlines.LeafInline
{
    /// <summary>
    ///     Gets or sets the TeX text between the dollar signs, trimmed.
    /// </summary>
    public string Tex { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets a value that tells whether the math was written with two dollar signs on each side.
    /// </summary>
    public bool Display { get; set; }

    /// <summary>
    ///     Gets or sets the math as typed, with its dollar signs and the attribute block of a labeled display equation.
    /// </summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>
    ///     Gets or sets the label of a display equation (<c>eq:energy</c> for <c>{#eq:energy}</c>), or <see langword="null"/>.
    /// </summary>
    public string? Label { get; set; }
}

/// <summary>
///     The rules that find TeX math between dollar signs in running text: the <c>tex_math_dollars</c> extension of Pandoc.
/// </summary>
/// <remarks>
///     <para>
///         <b>Inline math</b> is <c>$...$</c>. The opening dollar sign must have a character that is not white space
///         directly to its right; the closing one must have a character that is not white space directly to its left and
///         must not be followed by a digit, so that <c>costs $5 and $6</c> and <c>$20,000 and $30,000</c> stay text. The
///         first dollar sign after the opening one that is not escaped ends the math or, when it does not qualify as a
///         closing one, there is no math at all (as in Pandoc: nothing is looked for further on). A backslash escapes the
///         next character inside the math, so <c>\$</c> is a dollar sign of the equation; outside math, Markdown reads
///         <c>\$</c> as a plain dollar sign before this parser sees it.
///     </para>
///     <para>
///         <b>Display math</b> is <c>$$...$$</c>, with no rule about white space; it may span several lines of one
///         paragraph. A display equation may be followed (after blanks) by an attribute block that holds only an
///         identifier with the prefix <c>eq:</c> (<c>{#eq:energy}</c>), which numbers it.
///     </para>
///     <para>
///         A dollar sign that opens no math is text. Markdig's own mathematics extension is not used because its rules
///         differ (it reads a space after the opening sign and ignores a digit after the closing one). The class is
///         stateless and thread-safe.
///     </para>
/// </remarks>
internal static class TexMathSyntax
{
    /// <summary>
    ///     The prefix of the label of a numbered equation.
    /// </summary>
    internal const string LabelPrefix = "eq:";

    /// <summary>
    ///     Tries to read math that starts at a dollar sign.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of the opening dollar sign.</param>
    /// <param name="last">The index of the last character that belongs to the paragraph.</param>
    /// <param name="tex">Receives the TeX text between the dollar signs, trimmed.</param>
    /// <param name="display">Receives whether the math is display math.</param>
    /// <param name="label">Receives the label of a display equation (<c>eq:energy</c>), or <see langword="null"/>.</param>
    /// <param name="end">Receives the index after the math (and its attribute block).</param>
    /// <returns><see langword="true"/> when the dollar sign opens math.</returns>
    internal static bool TryRead(string text, int start, int last, out string tex, out bool display, out string? label, out int end)
    {
        tex = string.Empty;
        display = false;
        label = null;
        end = start;
        if (start < 0 || start > last || last >= text.Length || text[start] != '$')
        {
            return false;
        }

        return start < last && text[start + 1] == '$'
            ? TryReadDisplay(text, start, last, out tex, out display, out label, out end)
            : TryReadInline(text, start, last, out tex, out end);
    }

    /// <summary>
    ///     Tries to read <c>$...$</c>.
    /// </summary>
    private static bool TryReadInline(string text, int start, int last, out string tex, out int end)
    {
        tex = string.Empty;
        end = start;
        if (start + 1 > last || char.IsWhiteSpace(text[start + 1]))
        {
            return false;
        }

        var index = start + 1;
        while (index <= last)
        {
            var current = text[index];
            if (current == '\\')
            {
                // A backslash takes the character after it along
                index += 2;
                continue;
            }

            if (current == '$')
            {
                // The closing sign: not after white space, not before a digit; anything else means this is no math
                if (char.IsWhiteSpace(text[index - 1]) || (index + 1 <= last && char.IsAsciiDigit(text[index + 1])))
                {
                    return false;
                }

                tex = text.Substring(start + 1, index - start - 1);
                end = index + 1;
                return true;
            }

            index++;
        }

        return false;
    }

    /// <summary>
    ///     Tries to read <c>$$...$$</c> and the attribute block that follows it.
    /// </summary>
    private static bool TryReadDisplay(string text, int start, int last, out string tex, out bool display, out string? label, out int end)
    {
        tex = string.Empty;
        display = false;
        label = null;
        end = start;
        var index = start + 2;
        while (index <= last)
        {
            if (text[index] == '\\')
            {
                index += 2;
                continue;
            }

            if (text[index] == '$' && index + 1 <= last && text[index + 1] == '$')
            {
                // The equation needs a character of its own between the signs
                if (index == start + 2)
                {
                    return false;
                }

                tex = text.Substring(start + 2, index - start - 2).Trim();
                display = true;
                end = index + 2;
                TryReadLabel(text, last, ref end, out label);
                return true;
            }

            index++;
        }

        return false;
    }

    /// <summary>
    ///     Reads the attribute block after a display equation: blanks, then <c>{#eq:name}</c> and nothing else inside.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="last">The index of the last character of the paragraph.</param>
    /// <param name="end">The index after the equation; moved after the block when there is one.</param>
    /// <param name="label">Receives the label, or <see langword="null"/> when there is no block of that kind.</param>
    private static void TryReadLabel(string text, int last, ref int end, out string? label)
    {
        label = null;
        var index = end;
        while (index <= last && text[index] is ' ' or '\t')
        {
            index++;
        }

        if (index > last || text[index] != '{')
        {
            return;
        }

        var close = text.IndexOf('}', index, last - index + 1);
        if (close < 0)
        {
            return;
        }

        var inner = text.Substring(index + 1, close - index - 1);
        if (inner.Contains('\n', StringComparison.Ordinal)
            || !AnchorSlug.TryParseAttributes(inner, false, out var attributes)
            || attributes.Classes.Count > 0
            || attributes.Pairs.Count > 0
            || attributes.Id is not { } id
            || !IsLabel(id))
        {
            return;
        }

        label = id;
        end = close + 1;
    }

    /// <summary>
    ///     Tells whether an identifier is the label of an equation: <c>eq:</c> and a name of letters, digits, and the marks
    ///     that a cross-reference accepts inside a name.
    /// </summary>
    /// <param name="id">The identifier.</param>
    /// <returns><see langword="true"/> for <c>eq:energy</c>; <see langword="false"/> for another prefix or an empty name.</returns>
    internal static bool IsLabel(string id)
    {
        if (!id.StartsWith(LabelPrefix, StringComparison.Ordinal) || id.Length == LabelPrefix.Length)
        {
            return false;
        }

        var name = id.AsSpan(LabelPrefix.Length);
        return (char.IsLetterOrDigit(name[0]) || name[0] == '_')
            && !name.ContainsAnyExcept(LabelCharacters)
            && (char.IsLetterOrDigit(name[^1]) || name[^1] == '_');
    }

    /// <summary>
    ///     The characters of the name of a label, besides letters and digits.
    /// </summary>
    private static readonly System.Buffers.SearchValues<char> LabelCharacters =
        System.Buffers.SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-:.+/");
}

/// <summary>
///     Recognizes TeX math between dollar signs in running text by the rules of Pandoc (see <see cref="TexMathSyntax"/>).
/// </summary>
/// <remarks>
///     The parser reacts to the dollar sign and is placed before the emphasis parser, so the underscores and stars of an
///     equation (<c>$a_b*c$</c>) are never read as emphasis. Text inside a code span is never reached: the code span parser
///     takes the whole span at its opening backtick, which comes first. The parser holds no state and is thread-safe.
/// </remarks>
internal sealed class TexMathParser : Markdig.Parsers.InlineParser
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="TexMathParser"/> class, which reacts to the dollar sign.
    /// </summary>
    public TexMathParser()
    {
        OpeningCharacters = ['$'];
    }

    /// <summary>
    ///     Tries to read math at the dollar sign.
    /// </summary>
    /// <param name="processor">The inline processor. Must not be null.</param>
    /// <param name="slice">The text, positioned at the dollar sign; moved past the math when it was read.</param>
    /// <returns><see langword="true"/> when math was read.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="processor"/> is null.</exception>
    public override bool Match(Markdig.Parsers.InlineProcessor processor, ref StringSlice slice)
    {
        ArgumentNullException.ThrowIfNull(processor);

        var text = slice.Text;
        var start = slice.Start;
        if (text is null || !TexMathSyntax.TryRead(text, start, slice.End, out var tex, out var display, out var label, out var end))
        {
            return false;
        }

        var position = processor.GetSourcePosition(start, out var line, out var column);
        processor.Inline = new TexMathNode
        {
            Tex = tex.Trim(),
            Display = display,
            Label = label,
            Source = text.Substring(start, end - start),
            Line = line,
            Column = column,
            Span = new Markdig.Syntax.SourceSpan(position, processor.GetSourcePosition(end - 1))
        };
        slice.Start = end;
        return true;
    }
}
