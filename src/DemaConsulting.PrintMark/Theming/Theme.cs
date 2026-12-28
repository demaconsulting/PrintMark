using System.Collections.Frozen;
using System.Globalization;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     A color as red, green, and blue components, the way themes and PDF content both describe color.
/// </summary>
/// <remarks>
///     The type exists (rather than a hex string) so that themes are typed end to end: layout and rendering never
///     parse text, and the built-in theme can be checked for readable contrast.
/// </remarks>
/// <param name="Red">Red component, 0 through 255.</param>
/// <param name="Green">Green component, 0 through 255.</param>
/// <param name="Blue">Blue component, 0 through 255.</param>
internal readonly record struct Rgb(byte Red, byte Green, byte Blue)
{
    /// <summary>
    ///     Gets white, the paper color against which text contrast is judged.
    /// </summary>
    public static Rgb White { get; } = new(255, 255, 255);

    /// <summary>
    ///     Parses a color written as <c>#RRGGBB</c>.
    /// </summary>
    /// <param name="hex">The color text: a number sign followed by exactly six hexadecimal digits.</param>
    /// <returns>The parsed color.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="hex"/> is null.</exception>
    /// <exception cref="FormatException">Thrown when <paramref name="hex"/> is not in the <c>#RRGGBB</c> form.</exception>
    public static Rgb FromHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);

        // Accept only the one canonical form so that a theme file cannot hide a typo behind a lenient parser
        if (hex.Length != 7 || hex[0] != '#'
            || !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            throw new FormatException($"'{hex}' is not a color in the form #RRGGBB.");
        }

        return new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
    }

    /// <summary>
    ///     Computes the WCAG contrast ratio between two colors, a number from 1 (identical) to 21 (black on white).
    /// </summary>
    /// <remarks>
    ///     Accessible text needs a ratio of at least 4.5; the built-in theme is checked against that figure.
    /// </remarks>
    /// <param name="first">One color.</param>
    /// <param name="second">The other color; the order does not matter.</param>
    /// <returns>The contrast ratio, at least 1.</returns>
    public static double ContrastRatio(Rgb first, Rgb second)
    {
        var a = first.RelativeLuminance();
        var b = second.RelativeLuminance();
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>
    ///     Computes the WCAG relative luminance of the color.
    /// </summary>
    /// <returns>The luminance, from 0 (black) to 1 (white).</returns>
    private double RelativeLuminance() =>
        (0.2126 * Linear(Red)) + (0.7152 * Linear(Green)) + (0.0722 * Linear(Blue));

    /// <summary>
    ///     Converts an sRGB component to linear light, the first step of the luminance formula.
    /// </summary>
    /// <param name="component">The component, 0 through 255.</param>
    /// <returns>The linear value, 0 through 1.</returns>
    private static double Linear(byte component)
    {
        var s = component / 255.0;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}

/// <summary>
///     How lines of text are placed between the left and right edges of their area.
/// </summary>
internal enum TextAlignment
{
    /// <summary>Lines start at the left edge and end ragged.</summary>
    Left,

    /// <summary>Lines are centered.</summary>
    Center,

    /// <summary>Lines end at the right edge and start ragged.</summary>
    Right,

    /// <summary>Lines are stretched to fill the width, except the last line of a paragraph.</summary>
    Justify
}

/// <summary>
///     The four margins of a page, in points (1/72 inch).
/// </summary>
/// <param name="Top">Space above the content area.</param>
/// <param name="Right">Space right of the content area.</param>
/// <param name="Bottom">Space below the content area.</param>
/// <param name="Left">Space left of the content area.</param>
internal sealed record Insets(double Top, double Right, double Bottom, double Left);

/// <summary>
///     The size of a page and the margins that bound its content area, in points.
/// </summary>
/// <param name="Width">Page width.</param>
/// <param name="Height">Page height.</param>
/// <param name="Margins">The margins around the content area.</param>
internal sealed record PageSetup(double Width, double Height, Insets Margins)
{
    /// <summary>
    ///     Gets the width available to content: the page width minus the left and right margins.
    /// </summary>
    public double ContentWidth => Width - Margins.Left - Margins.Right;

    /// <summary>
    ///     Gets the height available to content: the page height minus the top and bottom margins.
    /// </summary>
    public double ContentHeight => Height - Margins.Top - Margins.Bottom;
}

/// <summary>
///     How the letters of a text are changed before it is measured and drawn (the <c>text-transform</c> style key).
/// </summary>
internal enum TextTransform
{
    /// <summary>The text is drawn as written.</summary>
    None,

    /// <summary>Every letter is drawn as a capital.</summary>
    Uppercase,

    /// <summary>Every letter is drawn in lower case.</summary>
    Lowercase
}

/// <summary>
///     Applies a <see cref="TextTransform"/> to text.
/// </summary>
/// <remarks>
///     One place does the change so that headings, contents, table cells, captions, and page furniture all follow the
///     same rule. The invariant culture is used so that the result never depends on the machine, which keeps the output
///     identical for identical input; for the bundled fonts the change keeps the number of characters.
/// </remarks>
internal static class TextTransforms
{
    /// <summary>
    ///     Changes the letters of a text as the transform says.
    /// </summary>
    /// <param name="text">The text. Must not be null.</param>
    /// <param name="transform">The transform.</param>
    /// <returns>The text unchanged for <see cref="TextTransform.None"/>, else the changed text.</returns>
    public static string Apply(string text, TextTransform transform) => transform switch
    {
        TextTransform.Uppercase => text.ToUpperInvariant(),
        TextTransform.Lowercase => text.ToLowerInvariant(),
        _ => text
    };
}

/// <summary>
///     How a run of text looks: typeface, size, weight, slant, color, and line spacing.
/// </summary>
/// <param name="Family">
///     Name of the font family, for example <c>Liberation Sans</c>. Layout resolves it (with <paramref name="Weight"/>
///     and <paramref name="Italic"/>) to one of the available font faces.
/// </param>
/// <param name="Size">Font size in points.</param>
/// <param name="Weight">
///     The weight on the scale of the CSS <c>font-weight</c> property (400 regular, 700 bold); layout draws the face of
///     the family whose weight is nearest to it.
/// </param>
/// <param name="Italic"><see langword="true"/> for the italic face of the family.</param>
/// <param name="Color">Text color.</param>
/// <param name="LineHeight">Distance between baselines as a multiple of <paramref name="Size"/>.</param>
/// <param name="Transform">How the letters are changed before the text is measured and drawn; none by default.</param>
/// <param name="LetterSpacing">
///     Extra space in points added after every character of the text (<c>letter-spacing</c>; negative is tighter); 0 by
///     default, which draws and measures the text as the font says.
/// </param>
/// <param name="SmallCaps">
///     Whether every lower case letter of the text (after the transform) is drawn as a capital of <paramref name="SmallCapsSize"/>
///     times the size (<c>font-variant: small-caps</c>); <see langword="false"/> by default.
/// </param>
/// <param name="SmallCapsSize">The size of the capitals that stand for lower case letters, as a multiple of <paramref name="Size"/>; 0.8 by default.</param>
internal sealed record TextStyle(string Family, double Size, int Weight, bool Italic, Rgb Color, double LineHeight, TextTransform Transform = TextTransform.None, double LetterSpacing = 0, bool SmallCaps = false, double SmallCapsSize = TextStyle.DefaultSmallCapsSize)
{
    /// <summary>
    ///     Gets a value indicating whether the text counts as bold: its weight is at least semi-bold (600).
    /// </summary>
    public bool Bold => Weight >= FontWeight.BoldThreshold;

    /// <summary>
    ///     The size of the capitals that stand for lower case letters when the theme gives none: 80 percent.
    /// </summary>
    public const double DefaultSmallCapsSize = 0.8;
}

/// <summary>
///     How a text block (a paragraph or heading) looks: its text style, the space around it, and its alignment.
/// </summary>
/// <param name="Text">The text style of the block.</param>
/// <param name="SpaceBefore">Space above the block in points; collapses with the space below the previous block.</param>
/// <param name="SpaceAfter">Space below the block in points.</param>
/// <param name="Alignment">How the lines of the block are placed.</param>
/// <param name="StartsPage">Whether a block of this style (a heading) always starts a new page (<c>start: next</c>).</param>
/// <param name="KeepWithNext">
///     Whether a block of this style stays on the page of the block after it; <see langword="null"/> for the default
///     of the block kind (headings stay with the next block, paragraphs do not).
/// </param>
/// <param name="StartSide">
///     The side of the page that a block of this style must start on (<c>start: recto</c> or <c>verso</c>), or
///     <see langword="null"/> for no requirement; a blank page is inserted when needed.
/// </param>
/// <param name="Indent">
///     The offset of the entries of a table of contents level from the left edge of the content, in points; only the
///     <c>toc-1</c> to <c>toc-6</c> styles carry it, and <see langword="null"/> means the step of the level.
/// </param>
/// <param name="KeepSpaceAtTop">
///     Whether the <paramref name="SpaceBefore"/> of a block of this style is kept when its first line is the first line
///     of a page (<c>keep-space-at-top</c>); by default the space is dropped there.
/// </param>
internal sealed record BlockStyle(
    TextStyle Text,
    double SpaceBefore,
    double SpaceAfter,
    TextAlignment Alignment,
    bool StartsPage = false,
    bool? KeepWithNext = null,
    PageSide? StartSide = null,
    double? Indent = null,
    bool KeepSpaceAtTop = false);

/// <summary>
///     How a code block looks.
/// </summary>
/// <param name="Text">The text style of the code (normally a fixed-pitch family).</param>
/// <param name="Background">Color of the panel behind the code.</param>
/// <param name="Padding">Space between the panel edge and the code in points.</param>
/// <param name="SpaceBefore">Space above the panel in points.</param>
/// <param name="SpaceAfter">Space below the panel in points.</param>
/// <param name="Tokens">The colors of highlighted code, or <see langword="null"/> for the default palette (see <see cref="EffectiveTokens"/>).</param>
/// <param name="HighlightFill">Background of highlighted lines; <see langword="null"/> for the default.</param>
/// <param name="LineNumberColor">Color of line numbers; <see langword="null"/> for the default.</param>
/// <param name="Number">Whether captions of code blocks are numbered.</param>
/// <param name="Label">The label before a numbered caption; <c>{n}</c> is replaced by the number.</param>
internal sealed record CodeStyle(
    TextStyle Text,
    Rgb Background,
    double Padding,
    double SpaceBefore,
    double SpaceAfter,
    TokenColors? Tokens = null,
    Rgb? HighlightFill = null,
    Rgb? LineNumberColor = null,
    bool Number = true,
    string Label = CodeStyle.DefaultLabel)
{
    /// <summary>
    ///     The label of a code caption when the theme gives none.
    /// </summary>
    public const string DefaultLabel = "Listing {n}: ";

    /// <summary>
    ///     Gets the token colors in effect.
    /// </summary>
    public TokenColors EffectiveTokens => Tokens ?? TokenColors.Default;

    /// <summary>
    ///     Gets the background of highlighted lines in effect.
    /// </summary>
    public Rgb EffectiveHighlight => HighlightFill ?? Rgb.FromHex("#FFF3B8");

    /// <summary>
    ///     Gets the color of line numbers in effect.
    /// </summary>
    public Rgb EffectiveLineNumberColor => LineNumberColor ?? Rgb.FromHex("#5F6672");
}

/// <summary>
///     The colors of the kinds of token in highlighted code; a <see langword="null"/> color means the code text color.
/// </summary>
/// <param name="Keyword">Keywords.</param>
/// <param name="Type">Types and commands.</param>
/// <param name="String">Strings and characters.</param>
/// <param name="Comment">Comments.</param>
/// <param name="Number">Numbers.</param>
/// <param name="Preprocessor">Directives, attributes, anchors.</param>
/// <param name="Property">Property names and attribute names.</param>
/// <param name="Tag">Element names.</param>
/// <param name="Variable">Variables.</param>
/// <param name="Punctuation">Punctuation and operators.</param>
internal sealed record TokenColors(
    Rgb? Keyword,
    Rgb? Type,
    Rgb? String,
    Rgb? Comment,
    Rgb? Number,
    Rgb? Preprocessor,
    Rgb? Property,
    Rgb? Tag,
    Rgb? Variable,
    Rgb? Punctuation)
{
    /// <summary>
    ///     Gets the default palette: readable on the light code panel (all colors clear 4.5:1 against it).
    /// </summary>
    public static TokenColors Default { get; } = new(
        Rgb.FromHex("#B3262E"),
        Rgb.FromHex("#6639BA"),
        Rgb.FromHex("#0A3069"),
        Rgb.FromHex("#57606A"),
        Rgb.FromHex("#0550AE"),
        Rgb.FromHex("#953800"),
        Rgb.FromHex("#0550AE"),
        Rgb.FromHex("#116329"),
        Rgb.FromHex("#953800"),
        null);

    /// <summary>
    ///     Gets the color of a kind of token.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The color, or <see langword="null"/> for the code text color.</returns>
    public Rgb? Get(Highlighting.TokenKind kind) => kind switch
    {
        Highlighting.TokenKind.Keyword => Keyword,
        Highlighting.TokenKind.Type => Type,
        Highlighting.TokenKind.String => String,
        Highlighting.TokenKind.Comment => Comment,
        Highlighting.TokenKind.Number => Number,
        Highlighting.TokenKind.Preprocessor => Preprocessor,
        Highlighting.TokenKind.Property => Property,
        Highlighting.TokenKind.Tag => Tag,
        Highlighting.TokenKind.Variable => Variable,
        Highlighting.TokenKind.Punctuation => Punctuation,
        _ => null
    };
}

/// <summary>
///     How an admonition box (a note, warning, or similar fenced div) looks.
/// </summary>
/// <param name="Fill">Background of the box.</param>
/// <param name="Border">Color of the thin border around the box.</param>
/// <param name="Bar">Color of the thick bar along the left side.</param>
/// <param name="Title">The title line; empty for a box without one.</param>
/// <param name="TitleColor">Color of the title.</param>
internal sealed record AdmonitionStyle(Rgb Fill, Rgb Border, Rgb Bar, string Title, Rgb TitleColor)
{
    /// <summary>
    ///     Gets the styles a theme has when it says nothing about admonitions, by name.
    /// </summary>
    public static IReadOnlyDictionary<string, AdmonitionStyle> Defaults { get; } = new Dictionary<string, AdmonitionStyle>(StringComparer.Ordinal)
    {
        ["note"] = new(Rgb.FromHex("#EFF6FF"), Rgb.FromHex("#BFDBFE"), Rgb.FromHex("#2563EB"), "Note", Rgb.FromHex("#1E40AF")),
        ["tip"] = new(Rgb.FromHex("#ECFDF5"), Rgb.FromHex("#A7F3D0"), Rgb.FromHex("#059669"), "Tip", Rgb.FromHex("#065F46")),
        ["important"] = new(Rgb.FromHex("#F5F3FF"), Rgb.FromHex("#DDD6FE"), Rgb.FromHex("#7C3AED"), "Important", Rgb.FromHex("#5B21B6")),
        ["warning"] = new(Rgb.FromHex("#FFFBEB"), Rgb.FromHex("#FDE68A"), Rgb.FromHex("#D97706"), "Warning", Rgb.FromHex("#92400E")),
        ["caution"] = new(Rgb.FromHex("#FEF2F2"), Rgb.FromHex("#FECACA"), Rgb.FromHex("#DC2626"), "Caution", Rgb.FromHex("#991B1B"))
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the names that stand for another name (<c>info</c> for <c>note</c>).
    /// </summary>
    public static IReadOnlyDictionary<string, string> Aliases { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["info"] = "note",
        ["hint"] = "tip",
        ["danger"] = "caution",
        ["error"] = "caution",
        ["attention"] = "important"
    }.ToFrozenDictionary(StringComparer.Ordinal);
}

/// <summary>
///     How code inside running text looks.
/// </summary>
/// <param name="Family">Name of the font family for inline code.</param>
/// <param name="SizeScale">Size of inline code as a multiple of the size of the surrounding text.</param>
/// <param name="Background">Color of a panel behind inline code, or <see langword="null"/> for none.</param>
/// <param name="Size">
///     Size of inline code in points, independent of the surrounding text, or <see langword="null"/> to scale the size of
///     the surrounding text by <paramref name="SizeScale"/>.
/// </param>
/// <param name="Color">Color of inline code, or <see langword="null"/> for the color of the surrounding text.</param>
/// <param name="BreakTokens">
///     Whether a long unbroken word of inline code (an identifier, a path) may break at its natural points when it is wider
///     than a line (a long word breaks after <c>_ . / \ - :</c> and at camelCase boundaries); on by default.
/// </param>
internal sealed record InlineCodeStyle(string Family, double SizeScale, Rgb? Background, double? Size = null, Rgb? Color = null, bool BreakTokens = true);

/// <summary>
///     A length that is either absolute or relative to a reference that layout knows only when the text is laid out: the
///     size of a span is relative to the surrounding text, and the letter spacing of a span to the size of the span itself.
/// </summary>
/// <param name="Value">The number: points when <paramref name="Relative"/> is <see langword="false"/>, otherwise a multiple of the reference.</param>
/// <param name="Relative"><see langword="true"/> for a multiple of the reference (<c>1.2em</c> or <c>120%</c>).</param>
internal readonly record struct SizeSpec(double Value, bool Relative)
{
    /// <summary>
    ///     Resolves the length against its reference.
    /// </summary>
    /// <param name="reference">The reference in points: the surrounding size, or the size of the span.</param>
    /// <returns>The length in points.</returns>
    public double Resolve(double reference) => Relative ? Value * reference : Value;
}

/// <summary>
///     A character style: what a span <c>[text]{.class}</c> changes of the text it covers. Every value is optional, and a
///     value that is not stated is inherited from the surrounding text.
/// </summary>
/// <param name="Family">Name of the font family, or <see langword="null"/> for the family of the surrounding text.</param>
/// <param name="Size">The font size, absolute or a multiple of the surrounding size, or <see langword="null"/> for the surrounding size.</param>
/// <param name="Weight">The weight (100 to 900) that replaces the weight of the surrounding text; <see langword="null"/> keeps it.</param>
/// <param name="Italic"><see langword="true"/> or <see langword="false"/> to force the slant; <see langword="null"/> keeps it.</param>
/// <param name="Color">Text color, or <see langword="null"/> to keep it.</param>
/// <param name="Background">Color of a panel behind the text, or <see langword="null"/> to keep the panel of the surrounding text.</param>
/// <param name="Transform">How the letters are changed, or <see langword="null"/> to keep the transform of the surrounding text.</param>
/// <param name="LetterSpacing">The extra space after every character, absolute or a multiple of the size of the span, or <see langword="null"/> to keep it.</param>
/// <param name="ClearBackground">
///     <see langword="true"/> when the class states <c>background: none</c>: the text of the span has no panel even when
///     the surrounding text has one. This is distinct from a <see langword="null"/> <paramref name="Background"/> that
///     only means the class says nothing about the panel; a color and a clear never hold at once.
/// </param>
/// <param name="SmallCaps"><see langword="true"/> or <see langword="false"/> to force small capitals; <see langword="null"/> keeps them.</param>
/// <param name="SmallCapsSize">The size of the small capitals as a multiple of the size of the span, or <see langword="null"/> to keep it.</param>
internal sealed record SpanStyle(
    string? Family = null,
    SizeSpec? Size = null,
    int? Weight = null,
    bool? Italic = null,
    Rgb? Color = null,
    Rgb? Background = null,
    TextTransform? Transform = null,
    SizeSpec? LetterSpacing = null,
    bool ClearBackground = false,
    bool? SmallCaps = null,
    double? SmallCapsSize = null);

/// <summary>
///     How hyperlinks look.
/// </summary>
/// <param name="Color">Color of link text.</param>
/// <param name="Underline">Whether link text is underlined.</param>
internal sealed record LinkStyle(Rgb Color, bool Underline);

/// <summary>
///     How block quotations look.
/// </summary>
/// <param name="TextColor">Color of quoted text.</param>
/// <param name="BarColor">Color of the vertical bar along the left side of the quotation.</param>
/// <param name="BarWidth">Width of the bar in points.</param>
/// <param name="Indent">How far the quoted content is indented from the left edge per level, in points.</param>
/// <param name="SpaceBefore">Space above the quotation in points.</param>
/// <param name="SpaceAfter">Space below the quotation in points.</param>
internal sealed record QuoteStyle(
    Rgb TextColor,
    Rgb BarColor,
    double BarWidth,
    double Indent,
    double SpaceBefore,
    double SpaceAfter);

/// <summary>
///     How bulleted and numbered lists look.
/// </summary>
/// <param name="Indent">How far item content is indented from the list edge per nesting level, in points.</param>
/// <param name="Bullets">
///     The bullet characters by nesting level; a deeper level than listed reuses the list from the start. Never empty.
///     The style keeps its own read-only copy, so a later change to the supplied collection does not reach the style.
/// </param>
/// <param name="TightItemSpacing">Space between items of a tight list in points.</param>
/// <param name="LooseItemSpacing">Space between items of a loose list in points.</param>
/// <param name="SpaceBefore">Space above an outermost list in points.</param>
/// <param name="SpaceAfter">Space below an outermost list in points.</param>
/// <param name="LineHeight">
///     Line height of the paragraphs in list items as a multiple of their font size, or <see langword="null"/> for the
///     line height of the body style.
/// </param>
/// <param name="TaskUnchecked">The box that marks a task that is not done (<c>- [ ]</c>); drawn with the fallback fonts.</param>
/// <param name="TaskChecked">The box that marks a task that is done (<c>- [x]</c>); drawn with the fallback fonts.</param>
/// <param name="TaskColor">The color of the boxes of tasks, or <see langword="null"/> for the color of the text.</param>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="Bullets"/> is null.</exception>
/// <exception cref="ArgumentException">Thrown when <paramref name="Bullets"/> is empty or contains null.</exception>
internal sealed record ListStyle(
    double Indent,
    IReadOnlyList<string> Bullets,
    double TightItemSpacing,
    double LooseItemSpacing,
    double SpaceBefore,
    double SpaceAfter,
    double? LineHeight = null,
    string TaskUnchecked = ListStyle.DefaultTaskUnchecked,
    string TaskChecked = ListStyle.DefaultTaskChecked,
    Rgb? TaskColor = null)
{
    /// <summary>
    ///     The default box of a task that is not done: the ballot box.
    /// </summary>
    public const string DefaultTaskUnchecked = "\u2610";

    /// <summary>
    ///     The default box of a task that is done: the ballot box with a check mark.
    /// </summary>
    public const string DefaultTaskChecked = "\u2611";

    /// <summary>
    ///     The bullet field; assigned from the constructor parameter and from <c>with</c> expressions, always as a
    ///     private read-only snapshot.
    /// </summary>
    private readonly IReadOnlyList<string> _bullets = ThemeCollections.Snapshot(Bullets, nameof(Bullets), 1);

    /// <summary>
    ///     Gets the bullet characters by nesting level: a private, read-only copy of the collection that was supplied.
    /// </summary>
    public IReadOnlyList<string> Bullets
    {
        get => _bullets;
        init => _bullets = ThemeCollections.Snapshot(value, nameof(Bullets), 1);
    }

    /// <summary>
    ///     Determines whether another list style has the same values, comparing the bullets by content.
    /// </summary>
    /// <param name="other">The style to compare with.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(ListStyle? other) =>
        other is not null
        && Bullets.SequenceEqual(other.Bullets)
        && (Indent, TightItemSpacing, LooseItemSpacing, SpaceBefore, SpaceAfter, LineHeight).Equals(
            (other.Indent, other.TightItemSpacing, other.LooseItemSpacing, other.SpaceBefore, other.SpaceAfter, other.LineHeight))
        && (TaskUnchecked, TaskChecked, TaskColor).Equals((other.TaskUnchecked, other.TaskChecked, other.TaskColor));

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(ListStyle?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Indent);
        foreach (var bullet in Bullets)
        {
            hash.Add(bullet);
        }

        hash.Add(TightItemSpacing);
        hash.Add(LooseItemSpacing);
        hash.Add(SpaceBefore);
        hash.Add(SpaceAfter);
        hash.Add(LineHeight);
        hash.Add(TaskUnchecked);
        hash.Add(TaskChecked);
        hash.Add(TaskColor);
        return hash.ToHashCode();
    }
}

/// <summary>
///     Makes the read-only copies that keep list-valued theme properties immutable.
/// </summary>
internal static class ThemeCollections
{
    /// <summary>
    ///     Copies a collection into a read-only snapshot that nothing outside the theme can change.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The collection to copy.</param>
    /// <param name="name">The property name for exception messages.</param>
    /// <param name="minCount">The smallest acceptable number of elements.</param>
    /// <param name="maxCount">The largest acceptable number of elements.</param>
    /// <returns>A read-only list with its own copy of the elements.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the count is not acceptable or an element is null.
    /// </exception>
    public static IReadOnlyList<T> Snapshot<T>(
        IReadOnlyList<T>? source,
        string name,
        int minCount,
        int maxCount = int.MaxValue)
        where T : class
    {
        if (source is null)
        {
            throw new ArgumentNullException(name);
        }

        // Copy first so that the checks and the stored list see the same elements even if the caller changes theirs
        var copy = source.ToArray();
        if (copy.Length < minCount || copy.Length > maxCount)
        {
            var need = minCount == maxCount ? $"exactly {minCount}" : $"at least {minCount}";
            throw new ArgumentException($"{name} needs {need} element(s) but has {copy.Length}.", name);
        }

        if (Array.IndexOf(copy, null) >= 0)
        {
            throw new ArgumentException($"{name} must not contain null.", name);
        }

        return Array.AsReadOnly(copy);
    }

    /// <summary>
    ///     Copies an optional collection into a read-only snapshot, or keeps the absence of a collection.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="source">The collection to copy, or <see langword="null"/>.</param>
    /// <param name="name">The property name for exception messages.</param>
    /// <returns>A read-only list with its own copy of the elements, or <see langword="null"/> when there is no collection.</returns>
    /// <exception cref="ArgumentException">Thrown when an element is null.</exception>
    public static IReadOnlyList<T>? SnapshotOrNull<T>(IReadOnlyList<T>? source, string name)
        where T : class =>
        source is null ? null : Snapshot(source, name, 0);

    /// <summary>
    ///     Copies a dictionary into an immutable snapshot that nothing outside the theme can change. The key comparison
    ///     of a supplied <see cref="Dictionary{TKey, TValue}"/> or frozen dictionary is kept; any other source uses the
    ///     ordinal comparison.
    /// </summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="source">The dictionary to copy.</param>
    /// <param name="name">The property name for exception messages.</param>
    /// <returns>An immutable dictionary with its own copy of the entries.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    public static IReadOnlyDictionary<string, TValue> SnapshotMap<TValue>(IReadOnlyDictionary<string, TValue>? source, string name)
    {
        if (source is null)
        {
            throw new ArgumentNullException(name);
        }

        IEqualityComparer<string> comparer = source switch
        {
            Dictionary<string, TValue> dictionary => dictionary.Comparer,
            FrozenDictionary<string, TValue> frozen => frozen.Comparer,
            _ => StringComparer.Ordinal
        };
        return source.ToFrozenDictionary(comparer);
    }

    /// <summary>
    ///     Normalizes a length in points so that two values that differ only by floating-point noise compare equal and hash
    ///     alike: the value in millionths of a point, rounded to a whole number.
    /// </summary>
    /// <param name="value">The length in points.</param>
    /// <returns>The normalized length.</returns>
    public static long Normalize(double value) => (long)Math.Round(value * 1_000_000, MidpointRounding.AwayFromZero);

    /// <summary>
    ///     Gets a hash code of the entries of a dictionary that does not depend on the order of the entries.
    /// </summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="entries">The dictionary.</param>
    /// <returns>The hash code of the keys and values.</returns>
    public static int HashEntries<TValue>(IReadOnlyDictionary<string, TValue> entries)
    {
        var sum = 0;
        foreach (var pair in entries)
        {
            sum = unchecked(sum + HashCode.Combine(pair.Key, pair.Value));
        }

        return HashCode.Combine(entries.Count, sum);
    }
}

/// <summary>
///     How a horizontal rule looks.
/// </summary>
/// <param name="Color">Color of the line.</param>
/// <param name="Thickness">Thickness of the line in points.</param>
/// <param name="SpaceBefore">Space above the rule in points.</param>
/// <param name="SpaceAfter">Space below the rule in points.</param>
internal sealed record RuleStyle(Rgb Color, double Thickness, double SpaceBefore, double SpaceAfter);

/// <summary>
///     A line of text repeated on every page (a header or footer).
/// </summary>
/// <param name="Template">
///     The text, which may contain the fields <c>{title}</c> (the document title), <c>{page}</c> (the page number),
///     and <c>{pages}</c> (the page count).
/// </param>
/// <param name="Alignment">How the line is placed between the side margins.</param>
internal sealed record RunningText(string Template, TextAlignment Alignment);

/// <summary>
///     The page furniture: running header and footer and where they sit.
/// </summary>
/// <param name="Header">The header, or <see langword="null"/> for none.</param>
/// <param name="Footer">The footer, or <see langword="null"/> for none.</param>
/// <param name="Text">The text style of header and footer.</param>
/// <param name="HeaderDistance">Distance from the top edge of the page to the header text in points.</param>
/// <param name="FooterDistance">Distance from the bottom edge of the page to the footer text in points.</param>
internal sealed record PageFurniture(
    RunningText? Header,
    RunningText? Footer,
    TextStyle Text,
    double HeaderDistance,
    double FooterDistance);

/// <summary>
///     Every presentation choice that layout and rendering need to turn a document into pages: page geometry,
///     typefaces, sizes, spacing, and colors.
/// </summary>
/// <remarks>
///     <para>
///         The theme is a plain, immutable value: nothing in it depends on the document, so one theme can serve any
///         number of compilations, and a variant is made with a <c>with</c> expression that leaves the original
///         unchanged. This is also the shape from which variants are layered (built-in default, project theme,
///         per-document overrides).
///     </para>
///     <para>
///         The immutability is deep: the list-valued properties (the heading styles here, the bullets of the list
///         style) are copied into private read-only snapshots when a value is created or changed with <c>with</c>,
///         so no collection that a caller still holds can change a theme afterwards. Two themes are equal when all
///         their values are equal, the lists compared by content.
///     </para>
///     <para>
///         All lengths are in points (1/72 inch). The theme holds no behavior beyond reading its values.
///     </para>
/// </remarks>
/// <param name="Page">Page size and margins.</param>
/// <param name="Body">Style of ordinary paragraphs (and the base of list and quote text).</param>
/// <param name="Headings">
///     Styles of heading levels 1 through 6, in that order; exactly six entries. The theme keeps its own read-only
///     copy.
/// </param>
/// <param name="Code">Style of code blocks.</param>
/// <param name="InlineCode">Style of code inside running text.</param>
/// <param name="Link">Style of hyperlinks.</param>
/// <param name="Quote">Style of block quotations.</param>
/// <param name="List">Style of lists.</param>
/// <param name="Rule">Style of horizontal rules.</param>
/// <param name="Furniture">Running header and footer.</param>
/// <param name="NumberHeadings"><see langword="true"/> to prefix headings with their section numbers.</param>
/// <exception cref="ArgumentNullException">Thrown when <paramref name="Headings"/> is null.</exception>
/// <exception cref="ArgumentException">
///     Thrown when <paramref name="Headings"/> does not have exactly six entries or contains null.
/// </exception>
internal sealed record Theme(
    PageSetup Page,
    BlockStyle Body,
    IReadOnlyList<BlockStyle> Headings,
    CodeStyle Code,
    InlineCodeStyle InlineCode,
    LinkStyle Link,
    QuoteStyle Quote,
    ListStyle List,
    RuleStyle Rule,
    PageFurniture Furniture,
    bool NumberHeadings)
{
    /// <summary>
    ///     The number of heading levels (1 through 6) that Markdown defines and that a theme must style.
    /// </summary>
    public const int HeadingLevels = 6;

    /// <summary>
    ///     Gets the typographic switches (kerning, justification, widow and orphan lines).
    /// </summary>
    public Typography Typography { get; init; } = Typography.Default;

    /// <summary>
    ///     Gets how headings are numbered; <see cref="NumberHeadings"/> is the same switch as
    ///     <see cref="HeadingNumbering.Enabled"/> for the layouts that were written before the theme had the format.
    /// </summary>
    public HeadingNumbering HeadingNumbers { get; init; } = HeadingNumbering.Default;

    /// <summary>
    ///     Gets the custom font families by name; empty when the theme uses the bundled fonts only. The theme keeps its
    ///     own read-only copy of the dictionary that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyDictionary<string, FontSpec> Fonts
    {
        get;
        init => field = ThemeCollections.SnapshotMap(value, nameof(Fonts));
    } = FrozenDictionary<string, FontSpec>.Empty;

    /// <summary>
    ///     Gets the theme constants by name (without the <c>theme.</c> prefix): fixed texts that header and footer cells,
    ///     layers, and other field templates read as <c>{theme.name}</c>. Constants come only from the theme layers and
    ///     never from the document metadata; empty when the theme defines none. The theme keeps its own read-only copy
    ///     of the dictionary that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyDictionary<string, string> Constants
    {
        get;
        init => field = ThemeCollections.SnapshotMap(value, nameof(Constants));
    } = FrozenDictionary<string, string>.Empty;

    /// <summary>
    ///     Gets the named styles that are not one of the built-in kinds (<c>furn</c> and any custom name). The theme
    ///     keeps its own read-only copy of the dictionary that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyDictionary<string, BlockStyle> Styles
    {
        get;
        init => field = ThemeCollections.SnapshotMap(value, nameof(Styles));
    } = FrozenDictionary<string, BlockStyle>.Empty;

    /// <summary>
    ///     Gets the page templates by name; empty for a theme that is described by <see cref="Page"/> and
    ///     <see cref="Furniture"/> alone. The theme keeps its own read-only copy of the dictionary that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyDictionary<string, PageTemplate> Templates
    {
        get;
        init => field = ThemeCollections.SnapshotMap(value, nameof(Templates));
    } = FrozenDictionary<string, PageTemplate>.Empty;

    /// <summary>
    ///     Gets the places in the theme files of the field templates the theme was read from, so that a report about a field
    ///     can name the theme file and line of the template that reads it. It is derived from the files and is not part of
    ///     what makes two themes equal.
    /// </summary>
    public TemplateOrigins TemplateOrigins { get; init; } = TemplateOrigins.None;

    /// <summary>
    ///     Gets the templates that parts use when they name none.
    /// </summary>
    public ThemeDefaults Defaults { get; init; } = ThemeDefaults.Default;

    /// <summary>
    ///     Gets the table style the theme sets, or <see langword="null"/> when it sets none (see <see cref="EffectiveTable"/>).
    /// </summary>
    public TableStyle? Table { get; init; }

    /// <summary>
    ///     Gets the caption style the theme sets, or <see langword="null"/> when it sets none (see <see cref="EffectiveCaption"/>).
    /// </summary>
    public CaptionStyle? Caption { get; init; }

    /// <summary>
    ///     Gets the figure style: alignment, size limit, caption, and the resolution of drawn pictures.
    /// </summary>
    public FigureStyle Figure { get; init; } = FigureStyle.Default;

    /// <summary>
    ///     Gets the navigation style: the outline (bookmarks) of the PDF file.
    /// </summary>
    public NavigationStyle Navigation { get; init; } = NavigationStyle.Default;

    /// <summary>
    ///     Gets the signatory style: the groups, columns, lines, and anchors of the blocks that list who signs the document.
    /// </summary>
    public SignatoryStyle Signatories { get; init; } = SignatoryStyle.Default;

    /// <summary>
    ///     Gets the revision style: the columns and text of the revision history part.
    /// </summary>
    public RevisionStyle Revisions { get; init; } = RevisionStyle.Default;

    /// <summary>
    ///     Gets the styles of the Markdown constructs beyond the basic blocks (definition lists).
    /// </summary>
    public MarkdownStyle Markdown { get; init; } = MarkdownStyle.Default;

    /// <summary>
    ///     Gets the text style of the terms of a definition list: the one the theme sets, or the body text in bold.
    /// </summary>
    /// <returns>The text style of the terms.</returns>
    public TextStyle GetDefinitionTerm() => Markdown.Definitions.Term ?? Body.Text with { Weight = FontWeight.Strong(Body.Text.Weight) };

    /// <summary>
    ///     Gets the text style of the notes at the bottom of a page: the one the theme sets, or the body text smaller.
    /// </summary>
    /// <returns>The text style of the notes.</returns>
    public TextStyle GetFootnoteText() =>
        Markdown.Footnotes.Text ?? Body.Text with { Size = Body.Text.Size * FootnoteStyle.DefaultTextScale };

    /// <summary>
    ///     Gets the admonition styles by name (<c>note</c>, <c>warning</c>, and any the theme adds). The theme keeps its
    ///     own read-only copy of the dictionary that was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyDictionary<string, AdmonitionStyle> Admonitions
    {
        get;
        init => field = ThemeCollections.SnapshotMap(value, nameof(Admonitions));
    } = AdmonitionStyle.Defaults;

    /// <summary>
    ///     Gets the character styles by class name (<c>styles.spans</c>): what a span <c>[text]{.class}</c> changes of the
    ///     text it covers. Empty when the theme defines none. The theme keeps its own read-only copy of the dictionary that
    ///     was supplied.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when the value that is set is null.</exception>
    public IReadOnlyDictionary<string, SpanStyle> Spans
    {
        get;
        init => field = ThemeCollections.SnapshotMap(value, nameof(Spans));
    } = FrozenDictionary<string, SpanStyle>.Empty;

    /// <summary>
    ///     Finds the style of an admonition and its title.
    /// </summary>
    /// <param name="kind">The lower-case name of the admonition.</param>
    /// <param name="style">Receives the style; the one of <c>note</c> for a name that no style has.</param>
    /// <returns>The title to print: the one of the style, or the capitalized name for a name that no style has.</returns>
    public string FindAdmonition(string kind, out AdmonitionStyle style)
    {
        var name = AdmonitionStyle.Aliases.TryGetValue(kind, out var alias) ? alias : kind;
        if (Admonitions.TryGetValue(name, out var found))
        {
            style = found;
            return found.Title;
        }

        style = Admonitions.TryGetValue("note", out var note) ? note : AdmonitionStyle.Defaults["note"];
        var words = kind.Split('-', StringSplitOptions.RemoveEmptyEntries).Select(word => char.ToUpperInvariant(word[0]) + word[1..]);
        return string.Join(' ', words);
    }

    /// <summary>
    ///     Gets the table style in effect: the one of the theme, or the default that follows the body text.
    /// </summary>
    public TableStyle EffectiveTable => Table ?? TableStyle.For(Body.Text);

    /// <summary>
    ///     Gets the caption style in effect: the one of the theme, or the default that follows the body text.
    /// </summary>
    public CaptionStyle EffectiveCaption => Caption ?? CaptionStyle.For(Body.Text);

    /// <summary>
    ///     Gets the style of the title of a table of contents or list: the <c>toc-title</c> style, or the level-1 heading
    ///     style without numbering room, start rule, and with room below.
    /// </summary>
    public BlockStyle TocTitleStyle => Styles.TryGetValue("toc-title", out var style) ? style : DefaultTocTitle();

    /// <summary>
    ///     Gets the style of the title of a generated part, by the name of its style: the style the theme gives that name,
    ///     or the style it falls back to (see <see cref="DefaultTitleStyle"/>). The title stays a level-1 heading in the
    ///     structure; only its look differs.
    /// </summary>
    /// <param name="name">
    ///     The style name: <c>revisions-title</c>, <c>signatories-title</c>, <c>list-title</c>,
    ///     <c>list-of-figures-title</c>, or <c>list-of-tables-title</c>; any other name (including <c>toc-title</c>) gives
    ///     <see cref="TocTitleStyle"/>.
    /// </param>
    /// <returns>The block style.</returns>
    public BlockStyle GetTitleStyle(string name) =>
        Styles.TryGetValue(name, out var style) ? style : DefaultTitleStyle(name);

    /// <summary>
    ///     Gets the style that a title style starts from when the theme names it, and that applies when it does not: the
    ///     level-1 heading style for <c>revisions-title</c> and <c>signatories-title</c>; the effective <c>list-title</c>
    ///     for <c>list-of-figures-title</c> and <c>list-of-tables-title</c>; the effective <c>toc-title</c> for
    ///     <c>list-title</c> (the lists have always been drawn with the style of the contents title, so a theme that sets
    ///     only <c>toc-title</c> keeps its lists unchanged) and for any other name.
    /// </summary>
    /// <param name="name">The style name; see <see cref="GetTitleStyle"/>.</param>
    /// <returns>The block style.</returns>
    public BlockStyle DefaultTitleStyle(string name) => name switch
    {
        ThemeKeys.StyleRevisionsTitle or ThemeKeys.StyleSignatoriesTitle => GetHeading(1),
        ThemeKeys.StyleListOfFiguresTitle or ThemeKeys.StyleListOfTablesTitle => GetTitleStyle(ThemeKeys.StyleListTitle),
        _ => TocTitleStyle
    };

    /// <summary>
    ///     Gets the style of the entries of one level of a table of contents: the <c>toc-N</c> style, or the body style
    ///     (level 1 in bold with some room above).
    /// </summary>
    /// <param name="level">The level of the heading, 1 through 6.</param>
    /// <returns>The block style.</returns>
    public BlockStyle GetTocEntryStyle(int level)
    {
        level = Math.Clamp(level, 1, HeadingLevels);
        return Styles.TryGetValue("toc-" + level.ToString(CultureInfo.InvariantCulture), out var style) ? style : DefaultTocEntry(level);
    }

    /// <summary>
    ///     Gets the style that a <c>toc-N</c> or <c>toc-title</c> style starts from when the theme names it.
    /// </summary>
    /// <param name="name">The style name, <c>toc-title</c> or <c>toc-1</c> to <c>toc-6</c>.</param>
    /// <returns>The block style.</returns>
    public BlockStyle DefaultTocStyle(string name)
    {
        if (name == "toc-title")
        {
            return DefaultTocTitle();
        }

        var level = name.Length > 4 && char.IsDigit(name[4]) ? name[4] - '0' : 1;
        return DefaultTocEntry(level);
    }

    /// <summary>
    ///     Makes the default style of the title of a table of contents: the level-1 heading style without a page start,
    ///     with room below, kept with the next block.
    /// </summary>
    /// <returns>The block style.</returns>
    private BlockStyle DefaultTocTitle() =>
        GetHeading(1) with { SpaceAfter = 12, StartsPage = false, StartSide = null, KeepWithNext = true };

    /// <summary>
    ///     Makes the default style of an entry of one level of a table of contents: the body text, bold with room above
    ///     for level 1.
    /// </summary>
    /// <param name="level">The level of the heading, 1 through 6.</param>
    /// <returns>The block style.</returns>
    private BlockStyle DefaultTocEntry(int level) =>
        new(Body.Text with { Weight = level == 1 ? FontWeight.Strong(Body.Text.Weight) : Body.Text.Weight }, level == 1 ? 6 : 0, 0, TextAlignment.Left);

    /// <summary>
    ///     The heading field; assigned from the constructor parameter and from <c>with</c> expressions, always as a
    ///     private read-only snapshot of exactly <see cref="HeadingLevels"/> entries.
    /// </summary>
    private readonly IReadOnlyList<BlockStyle> _headings =
        ThemeCollections.Snapshot(Headings, nameof(Headings), HeadingLevels, HeadingLevels);

    /// <summary>
    ///     Gets the styles of heading levels 1 through 6: a private, read-only copy of the collection that was supplied.
    /// </summary>
    public IReadOnlyList<BlockStyle> Headings
    {
        get => _headings;
        init => _headings = ThemeCollections.Snapshot(value, nameof(Headings), HeadingLevels, HeadingLevels);
    }

    /// <summary>
    ///     Finds the text style of a style name: a custom style, <c>furn</c>, <c>body</c>, <c>h1</c> to <c>h6</c>, or <c>code</c>.
    /// </summary>
    /// <param name="name">The style name.</param>
    /// <returns>The text style, or <see langword="null"/> when the name is not defined.</returns>
    public TextStyle? FindText(string name)
    {
        if (Styles.TryGetValue(name, out var custom))
        {
            return custom.Text;
        }

        return name switch
        {
            "furn" => Furniture.Text,
            "body" => Body.Text,
            "code" => Code.Text,
            ['h', >= '1' and <= '6'] => Headings[name[1] - '1'].Text,
            _ => null
        };
    }

    /// <summary>
    ///     Gets the style for one heading level.
    /// </summary>
    /// <param name="level">The heading level, 1 (most important) through 6.</param>
    /// <returns>The block style of the heading level.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="level"/> is not between 1 and <see cref="HeadingLevels"/>.
    /// </exception>
    public BlockStyle GetHeading(int level)
    {
        // Levels are one-based in Markdown but the list is zero-based; reject anything that would index outside it
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, HeadingLevels);

        return Headings[level - 1];
    }

    /// <summary>
    ///     Determines whether another theme has the same values, comparing the heading styles by content.
    /// </summary>
    /// <param name="other">The theme to compare with.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(Theme? other) =>
        other is not null
        && Page == other.Page
        && Body == other.Body
        && Headings.SequenceEqual(other.Headings)
        && Code == other.Code
        && InlineCode == other.InlineCode
        && Link == other.Link
        && Quote == other.Quote
        && List == other.List
        && Rule == other.Rule
        && Furniture == other.Furniture
        && NumberHeadings == other.NumberHeadings
        && Typography == other.Typography
        && HeadingNumbers == other.HeadingNumbers
        && Defaults == other.Defaults
        && Table == other.Table
        && Caption == other.Caption
        && Figure == other.Figure
        && Navigation == other.Navigation
        && Signatories.Equals(other.Signatories)
        && Revisions.Equals(other.Revisions)
        && Markdown == other.Markdown
        && SameEntries(Fonts, other.Fonts)
        && SameEntries(Constants, other.Constants)
        && SameEntries(Styles, other.Styles)
        && SameEntries(Admonitions, other.Admonitions)
        && SameEntries(Spans, other.Spans)
        && SameEntries(Templates, other.Templates);

    /// <summary>
    ///     Compares two dictionaries by their entries.
    /// </summary>
    private static bool SameEntries<T>(IReadOnlyDictionary<string, T> first, IReadOnlyDictionary<string, T> second) =>
        first.Count == second.Count
        && first.All(pair => second.TryGetValue(pair.Key, out var value) && EqualityComparer<T>.Default.Equals(pair.Value, value));

    /// <summary>
    ///     Gets a hash code that is consistent with <see cref="Equals(Theme?)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Page);
        hash.Add(Body);
        foreach (var heading in Headings)
        {
            hash.Add(heading);
        }

        hash.Add(Code);
        hash.Add(InlineCode);
        hash.Add(Link);
        hash.Add(Quote);
        hash.Add(List);
        hash.Add(Rule);
        hash.Add(Furniture);
        hash.Add(NumberHeadings);
        hash.Add(Typography);
        hash.Add(HeadingNumbers);
        hash.Add(Defaults);
        hash.Add(Table);
        hash.Add(Caption);
        hash.Add(Figure);
        hash.Add(Navigation);
        hash.Add(Signatories);
        hash.Add(Revisions);
        hash.Add(Markdown);
        hash.Add(ThemeCollections.HashEntries(Templates));
        hash.Add(ThemeCollections.HashEntries(Admonitions));
        hash.Add(ThemeCollections.HashEntries(Spans));
        hash.Add(ThemeCollections.HashEntries(Constants));
        hash.Add(ThemeCollections.HashEntries(Fonts));
        hash.Add(ThemeCollections.HashEntries(Styles));
        return hash.ToHashCode();
    }
}

/// <summary>
///     Where the field templates of a theme were written: the file and line of each text of the theme that has a field
///     (<c>{...}</c>), by the text as it was written, the first place in the layered files winning.
/// </summary>
/// <remarks>
///     The index is derived from the files, so any two indexes are equal (it is not part of what makes two themes equal,
///     like a cache). A text that is written in several places has the place of the first, which is only a hint for the
///     message of a report.
/// </remarks>
internal sealed class TemplateOrigins
{
    /// <summary>
    ///     The index of a theme that was not read from files: it knows no template and is never added to.
    /// </summary>
    public static readonly TemplateOrigins None = new();

    /// <summary>
    ///     The places by template text.
    /// </summary>
    private readonly Dictionary<string, SourcePlace> _places = new(StringComparer.Ordinal);

    /// <summary>
    ///     Records the place of a template; the first place of a text is kept.
    /// </summary>
    /// <param name="template">The template as it was written.</param>
    /// <param name="file">The name of the file.</param>
    /// <param name="line">The one-based line.</param>
    public void Add(string template, string file, int line) => _places.TryAdd(template, new SourcePlace(file, line));

    /// <summary>
    ///     Finds the place of a template.
    /// </summary>
    /// <param name="template">The template as it was written.</param>
    /// <param name="place">Receives the place.</param>
    /// <returns><see langword="true"/> when the theme files have the text.</returns>
    public bool TryGet(string template, out SourcePlace place) => _places.TryGetValue(template, out place!);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TemplateOrigins;

    /// <inheritdoc />
    public override int GetHashCode() => 0;
}
