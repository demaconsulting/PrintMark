using System.Globalization;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The parsing of the values of SVG attributes for <see cref="SvgTranslator"/>: numbers, colors, transforms, lists, and
///     the declarations of a <c>style</c> attribute.
/// </summary>
/// <remarks>
///     Every method throws <see cref="SvgUnsupportedException"/> for a value that it cannot read exactly, which makes the
///     whole picture fall back to pixels; a value is never guessed at.
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The named colors of CSS (all 148, with both spellings of the gray names), by lower-case name.
    /// </summary>
    private static readonly Dictionary<string, Rgb> NamedColors = CreateNamedColors();

    /// <summary>
    ///     Builds the table of the named colors of CSS.
    /// </summary>
    /// <returns>The colors by lower-case name.</returns>
    private static Dictionary<string, Rgb> CreateNamedColors()
    {
        (string Name, int Value)[] table =
        [
            ("aliceblue", 0xF0F8FF),
            ("antiquewhite", 0xFAEBD7),
            ("aqua", 0x00FFFF),
            ("aquamarine", 0x7FFFD4),
            ("azure", 0xF0FFFF),
            ("beige", 0xF5F5DC),
            ("bisque", 0xFFE4C4),
            ("black", 0x000000),
            ("blanchedalmond", 0xFFEBCD),
            ("blue", 0x0000FF),
            ("blueviolet", 0x8A2BE2),
            ("brown", 0xA52A2A),
            ("burlywood", 0xDEB887),
            ("cadetblue", 0x5F9EA0),
            ("chartreuse", 0x7FFF00),
            ("chocolate", 0xD2691E),
            ("coral", 0xFF7F50),
            ("cornflowerblue", 0x6495ED),
            ("cornsilk", 0xFFF8DC),
            ("crimson", 0xDC143C),
            ("cyan", 0x00FFFF),
            ("darkblue", 0x00008B),
            ("darkcyan", 0x008B8B),
            ("darkgoldenrod", 0xB8860B),
            ("darkgray", 0xA9A9A9),
            ("darkgreen", 0x006400),
            ("darkgrey", 0xA9A9A9),
            ("darkkhaki", 0xBDB76B),
            ("darkmagenta", 0x8B008B),
            ("darkolivegreen", 0x556B2F),
            ("darkorange", 0xFF8C00),
            ("darkorchid", 0x9932CC),
            ("darkred", 0x8B0000),
            ("darksalmon", 0xE9967A),
            ("darkseagreen", 0x8FBC8F),
            ("darkslateblue", 0x483D8B),
            ("darkslategray", 0x2F4F4F),
            ("darkslategrey", 0x2F4F4F),
            ("darkturquoise", 0x00CED1),
            ("darkviolet", 0x9400D3),
            ("deeppink", 0xFF1493),
            ("deepskyblue", 0x00BFFF),
            ("dimgray", 0x696969),
            ("dimgrey", 0x696969),
            ("dodgerblue", 0x1E90FF),
            ("firebrick", 0xB22222),
            ("floralwhite", 0xFFFAF0),
            ("forestgreen", 0x228B22),
            ("fuchsia", 0xFF00FF),
            ("gainsboro", 0xDCDCDC),
            ("ghostwhite", 0xF8F8FF),
            ("gold", 0xFFD700),
            ("goldenrod", 0xDAA520),
            ("gray", 0x808080),
            ("green", 0x008000),
            ("greenyellow", 0xADFF2F),
            ("grey", 0x808080),
            ("honeydew", 0xF0FFF0),
            ("hotpink", 0xFF69B4),
            ("indianred", 0xCD5C5C),
            ("indigo", 0x4B0082),
            ("ivory", 0xFFFFF0),
            ("khaki", 0xF0E68C),
            ("lavender", 0xE6E6FA),
            ("lavenderblush", 0xFFF0F5),
            ("lawngreen", 0x7CFC00),
            ("lemonchiffon", 0xFFFACD),
            ("lightblue", 0xADD8E6),
            ("lightcoral", 0xF08080),
            ("lightcyan", 0xE0FFFF),
            ("lightgoldenrodyellow", 0xFAFAD2),
            ("lightgray", 0xD3D3D3),
            ("lightgreen", 0x90EE90),
            ("lightgrey", 0xD3D3D3),
            ("lightpink", 0xFFB6C1),
            ("lightsalmon", 0xFFA07A),
            ("lightseagreen", 0x20B2AA),
            ("lightskyblue", 0x87CEFA),
            ("lightslategray", 0x778899),
            ("lightslategrey", 0x778899),
            ("lightsteelblue", 0xB0C4DE),
            ("lightyellow", 0xFFFFE0),
            ("lime", 0x00FF00),
            ("limegreen", 0x32CD32),
            ("linen", 0xFAF0E6),
            ("magenta", 0xFF00FF),
            ("maroon", 0x800000),
            ("mediumaquamarine", 0x66CDAA),
            ("mediumblue", 0x0000CD),
            ("mediumorchid", 0xBA55D3),
            ("mediumpurple", 0x9370DB),
            ("mediumseagreen", 0x3CB371),
            ("mediumslateblue", 0x7B68EE),
            ("mediumspringgreen", 0x00FA9A),
            ("mediumturquoise", 0x48D1CC),
            ("mediumvioletred", 0xC71585),
            ("midnightblue", 0x191970),
            ("mintcream", 0xF5FFFA),
            ("mistyrose", 0xFFE4E1),
            ("moccasin", 0xFFE4B5),
            ("navajowhite", 0xFFDEAD),
            ("navy", 0x000080),
            ("oldlace", 0xFDF5E6),
            ("olive", 0x808000),
            ("olivedrab", 0x6B8E23),
            ("orange", 0xFFA500),
            ("orangered", 0xFF4500),
            ("orchid", 0xDA70D6),
            ("palegoldenrod", 0xEEE8AA),
            ("palegreen", 0x98FB98),
            ("paleturquoise", 0xAFEEEE),
            ("palevioletred", 0xDB7093),
            ("papayawhip", 0xFFEFD5),
            ("peachpuff", 0xFFDAB9),
            ("peru", 0xCD853F),
            ("pink", 0xFFC0CB),
            ("plum", 0xDDA0DD),
            ("powderblue", 0xB0E0E6),
            ("purple", 0x800080),
            ("rebeccapurple", 0x663399),
            ("red", 0xFF0000),
            ("rosybrown", 0xBC8F8F),
            ("royalblue", 0x4169E1),
            ("saddlebrown", 0x8B4513),
            ("salmon", 0xFA8072),
            ("sandybrown", 0xF4A460),
            ("seagreen", 0x2E8B57),
            ("seashell", 0xFFF5EE),
            ("sienna", 0xA0522D),
            ("silver", 0xC0C0C0),
            ("skyblue", 0x87CEEB),
            ("slateblue", 0x6A5ACD),
            ("slategray", 0x708090),
            ("slategrey", 0x708090),
            ("snow", 0xFFFAFA),
            ("springgreen", 0x00FF7F),
            ("steelblue", 0x4682B4),
            ("tan", 0xD2B48C),
            ("teal", 0x008080),
            ("thistle", 0xD8BFD8),
            ("tomato", 0xFF6347),
            ("turquoise", 0x40E0D0),
            ("violet", 0xEE82EE),
            ("wheat", 0xF5DEB3),
            ("white", 0xFFFFFF),
            ("whitesmoke", 0xF5F5F5),
            ("yellow", 0xFFFF00),
            ("yellowgreen", 0x9ACD32)
        ];

        var colors = new Dictionary<string, Rgb>(table.Length, StringComparer.Ordinal);
        foreach (var (name, value) in table)
        {
            colors[name] = new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }

        return colors;
    }

    /// <summary>
    ///     An affine transform with the layout of an SVG <c>matrix(a b c d e f)</c>: <c>x' = a x + c y + e</c> and
    ///     <c>y' = b x + d y + f</c>.
    /// </summary>
    /// <param name="A">The first element.</param>
    /// <param name="B">The second element.</param>
    /// <param name="C">The third element.</param>
    /// <param name="D">The fourth element.</param>
    /// <param name="E">The fifth element (the x translation).</param>
    /// <param name="F">The sixth element (the y translation).</param>
    private readonly record struct Matrix(double A, double B, double C, double D, double E, double F)
    {
        /// <summary>
        ///     Gets the transform that changes nothing.
        /// </summary>
        public static Matrix Identity => new(1, 0, 0, 1, 0, 0);

        /// <summary>
        ///     Combines this transform with one that is applied to the points first.
        /// </summary>
        /// <param name="inner">The transform of the child, applied before this one.</param>
        /// <returns>The transform that applies <paramref name="inner"/> and then this transform.</returns>
        public Matrix Then(Matrix inner) => new(
            (A * inner.A) + (C * inner.B),
            (B * inner.A) + (D * inner.B),
            (A * inner.C) + (C * inner.D),
            (B * inner.C) + (D * inner.D),
            (A * inner.E) + (C * inner.F) + E,
            (B * inner.E) + (D * inner.F) + F);

        /// <summary>
        ///     Gets the determinant, whose square root is the factor by which areas (and, for a similarity, lengths) change.
        /// </summary>
        public double Determinant => (A * D) - (B * C);

        /// <summary>
        ///     Determines whether the transform keeps angles and scales both axes alike (rotation, uniform scale, translation, and
        ///     mirroring), so that a line width scaled by one factor is exact.
        /// </summary>
        /// <returns><see langword="true"/> for a similarity transform.</returns>
        public bool IsSimilarity()
        {
            var scaleX = Math.Sqrt((A * A) + (B * B));
            var scaleY = Math.Sqrt((C * C) + (D * D));
            var tolerance = 1e-6 * Math.Max(Math.Max(scaleX, scaleY), 1e-300);
            return Math.Abs(scaleX - scaleY) <= tolerance && Math.Abs((A * C) + (B * D)) <= tolerance * Math.Max(scaleX, 1e-300);
        }

        /// <summary>
        ///     Gets the factor that lengths are scaled by (exact only for a similarity transform).
        /// </summary>
        public double LengthScale => Math.Sqrt(Math.Abs(Determinant));

        /// <summary>
        ///     Gets a value indicating whether the transform squashes the plane to a line or a point (it has no inverse), which
        ///     SVG draws nothing under.
        /// </summary>
        public bool IsSingular => Math.Abs(Determinant) <= 1e-12 * Math.Max((A * A) + (B * B) + (C * C) + (D * D), 1e-300);
    }

    /// <summary>
    ///     Parses a number, accepting an exponent and no unit.
    /// </summary>
    /// <param name="text">The text of the number.</param>
    /// <param name="what">What the number is, for the reason.</param>
    /// <returns>The finite value.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the text is not a finite number.</exception>
    private static double ParseNumber(string text, string what) => ParseNumber(text.AsSpan(), what);

    /// <summary>
    ///     Parses one number from a slice of text without copying it.
    /// </summary>
    /// <param name="text">The text of the number; white space around it is ignored.</param>
    /// <param name="what">What the number is, for the reason.</param>
    /// <returns>The finite value.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the text is not a finite number.</exception>
    private static double ParseNumber(ReadOnlySpan<char> text, string what)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
        {
            throw new SvgUnsupportedException($"the {what} '{Shorten(text.ToString())}' is not a number");
        }

        return value;
    }

    /// <summary>
    ///     Parses a length in user units: a number, optionally with the unit <c>px</c>.
    /// </summary>
    /// <param name="text">The text of the length.</param>
    /// <param name="what">What the length is, for the reason.</param>
    /// <returns>The value in user units.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the length has another unit (a percentage, <c>em</c>, <c>mm</c>) or is not a number.</exception>
    private static double ParseLength(string text, string what)
    {
        var trimmed = text.Trim();
        if (trimmed.EndsWith("px", StringComparison.Ordinal))
        {
            trimmed = trimmed[..^2];
        }

        return ParseNumber(trimmed, what);
    }

    /// <summary>
    ///     Reads a number attribute of a shape, or a default when it is absent.
    /// </summary>
    /// <param name="props">The attributes and style properties of the element.</param>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="fallback">The value when the attribute is absent.</param>
    /// <returns>The length in user units.</returns>
    private static double Length(Dictionary<string, string> props, string name, double fallback) =>
        props.TryGetValue(name, out var text) ? ParseLength(text, $"attribute '{name}'") : fallback;

    /// <summary>
    ///     The characters that separate the numbers of a list.
    /// </summary>
    private static readonly char[] ListSeparators = [' ', ',', '\t', '\r', '\n'];

    /// <summary>
    ///     The most numbers that any list of numbers of an SVG may have, whatever the caller asks for: no syntax of the subset
    ///     (a <c>viewBox</c>, the arguments of a transform function, a dash array) has more, so a longer list is not read.
    /// </summary>
    private const int MaxListNumbers = 128;

    /// <summary>
    ///     Splits a list of numbers separated by white space and/or commas, reading it one number at a time without copying
    ///     the text of a number, and refusing a list that is longer than the syntax allows before it is read further.
    /// </summary>
    /// <param name="text">The text of the list.</param>
    /// <param name="what">What the list is, for the reason.</param>
    /// <param name="limit">The most numbers that the list may have: the count that its syntax allows, at most <see cref="MaxListNumbers"/>. There is no default, so that a caller always states the bound of its syntax.</param>
    /// <returns>The numbers in order.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="limit"/> is less than 1 or more than <see cref="MaxListNumbers"/> (a programming error, not a property of the SVG).</exception>
    /// <exception cref="SvgUnsupportedException">Thrown when an entry is not a number or the list has more than <paramref name="limit"/> numbers.</exception>
    private static List<double> ParseNumberList(ReadOnlySpan<char> text, string what, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxListNumbers);
        var values = new List<double>(Math.Min(limit, 8));
        foreach (var range in text.SplitAny(ListSeparators))
        {
            var token = text[range];
            if (token.IsEmpty)
            {
                continue;
            }

            if (values.Count >= limit)
            {
                throw new SvgUnsupportedException($"the {what} list has more than {limit} numbers");
            }

            values.Add(ParseNumber(token, what));
        }

        return values;
    }

    /// <summary>
    ///     Parses a paint: <c>none</c>, a color, or an alpha-carrying color.
    /// </summary>
    /// <param name="text">The value of <c>fill</c> or <c>stroke</c>.</param>
    /// <param name="alpha">Receives the opacity that the color itself carries (1 unless it has an alpha part).</param>
    /// <returns>The color, or <see langword="null"/> for no paint.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a paint server (<c>url(...)</c>), <c>currentColor</c> (which the caller resolves with the <c>color</c> property), or a color that is not understood.</exception>
    private static Rgb? ParsePaint(string text, out double alpha)
    {
        alpha = 1;
        var value = text.Trim();
        var lower = value.ToLowerInvariant();
        if (lower is "none" or "transparent")
        {
            return null;
        }

        if (lower.StartsWith("url(", StringComparison.Ordinal))
        {
            throw new SvgUnsupportedException("the SVG paints with a gradient, pattern, or other paint server");
        }

        if (value.StartsWith('#'))
        {
            return ParseHexColor(value[1..], out alpha);
        }

        if (lower.StartsWith("rgb", StringComparison.Ordinal))
        {
            return ParseFunctionColor(lower, out alpha);
        }

        if (NamedColors.TryGetValue(lower, out var named))
        {
            return named;
        }

        throw new SvgUnsupportedException($"the color '{Shorten(text)}' is not understood");
    }

    /// <summary>
    ///     Parses the digits of a hexadecimal color of 3, 4, 6, or 8 digits.
    /// </summary>
    /// <param name="digits">The digits without the number sign.</param>
    /// <param name="alpha">Receives the opacity of a 4 or 8 digit color.</param>
    /// <returns>The color.</returns>
    private static Rgb ParseHexColor(string digits, out double alpha)
    {
        alpha = 1;
        if (digits.Length is not (3 or 4 or 6 or 8) || !digits.All(Uri.IsHexDigit))
        {
            throw new SvgUnsupportedException($"the color '#{Shorten(digits)}' is not understood");
        }

        var wide = digits.Length >= 6;
        int Part(int index) => wide
            ? Convert.ToInt32(digits.Substring(index * 2, 2), 16)
            : Convert.ToInt32(new string(digits[index], 2), 16);

        if (digits.Length is 4 or 8)
        {
            alpha = Part(3) / 255.0;
        }

        return new Rgb((byte)Part(0), (byte)Part(1), (byte)Part(2));
    }

    /// <summary>
    ///     Parses <c>rgb(...)</c> and <c>rgba(...)</c> with three numbers or percentages and an optional opacity.
    /// </summary>
    /// <param name="text">The lower-case text of the color.</param>
    /// <param name="alpha">Receives the opacity of the color.</param>
    /// <returns>The color.</returns>
    private static Rgb ParseFunctionColor(string text, out double alpha)
    {
        alpha = 1;
        var open = text.IndexOf('(', StringComparison.Ordinal);
        var close = text.LastIndexOf(')');
        if (open < 0 || close <= open)
        {
            throw new SvgUnsupportedException($"the color '{Shorten(text)}' is not understood");
        }

        var parts = text[(open + 1)..close].Split([' ', ',', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is not (3 or 4))
        {
            throw new SvgUnsupportedException($"the color '{Shorten(text)}' is not understood");
        }

        static byte Channel(string part)
        {
            var percent = part.EndsWith('%');
            var number = ParseNumber(percent ? part[..^1] : part, "color component");
            return (byte)Math.Round(Math.Clamp(percent ? number * 255 / 100 : number, 0, 255));
        }

        if (parts.Length == 4)
        {
            var percent = parts[3].EndsWith('%');
            var number = ParseNumber(percent ? parts[3][..^1] : parts[3], "color opacity");
            alpha = Math.Clamp(percent ? number / 100 : number, 0, 1);
        }

        return new Rgb(Channel(parts[0]), Channel(parts[1]), Channel(parts[2]));
    }

    /// <summary>
    ///     Parses an opacity value: a number or a percentage, limited to 0 through 1.
    /// </summary>
    /// <param name="text">The value.</param>
    /// <returns>The opacity.</returns>
    private static double ParseOpacity(string text)
    {
        var trimmed = text.Trim();
        return trimmed.EndsWith('%')
            ? Math.Clamp(ParseNumber(trimmed[..^1], "opacity") / 100, 0, 1)
            : Math.Clamp(ParseNumber(trimmed, "opacity"), 0, 1);
    }

    /// <summary>
    ///     Parses a <c>transform</c> attribute: <c>matrix</c>, <c>translate</c>, <c>scale</c>, <c>rotate</c>, <c>skewX</c>, and <c>skewY</c>, in order.
    /// </summary>
    /// <param name="text">The value of the attribute.</param>
    /// <returns>The combined transform; the first function in the text is the outermost.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the text is not a list of those functions with the right number of arguments.</exception>
    private static Matrix ParseTransform(string text)
    {
        var result = Matrix.Identity;
        var position = 0;
        while (true)
        {
            while (position < text.Length && (char.IsWhiteSpace(text[position]) || text[position] == ','))
            {
                position++;
            }

            if (position >= text.Length)
            {
                return result;
            }

            var open = text.IndexOf('(', position);
            var close = open < 0 ? -1 : text.IndexOf(')', open);
            if (open < 0 || close < 0)
            {
                throw new SvgUnsupportedException($"the transform '{Shorten(text)}' is not understood");
            }

            var name = text[position..open].Trim();
            var args = ParseNumberList(text.AsSpan(open + 1, close - open - 1), "transform argument", TransformArgumentLimit(name, text));
            result = result.Then(TransformFunction(name, args, text));
            position = close + 1;
        }
    }

    /// <summary>
    ///     Gets the most arguments that a transform function takes.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="text">The whole attribute, for the reason.</param>
    /// <returns>The count: 6 for <c>matrix</c>, 3 for <c>rotate</c>, 2 for <c>translate</c> and <c>scale</c>, and 1 for <c>skewX</c> and <c>skewY</c>.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a function that is not one of those.</exception>
    private static int TransformArgumentLimit(string name, string text) =>
        name switch
        {
            "matrix" => 6,
            "rotate" => 3,
            "translate" or "scale" => 2,
            "skewX" or "skewY" => 1,
            _ => throw new SvgUnsupportedException($"the transform '{Shorten(text)}' is not understood")
        };

    /// <summary>
    ///     Builds the matrix of one transform function.
    /// </summary>
    /// <param name="name">The name of the function.</param>
    /// <param name="args">The arguments.</param>
    /// <param name="text">The whole attribute, for the reason.</param>
    /// <returns>The matrix.</returns>
    private static Matrix TransformFunction(string name, List<double> args, string text)
    {
        var count = args.Count;
        switch (name)
        {
            case "matrix" when count == 6:
                return new Matrix(args[0], args[1], args[2], args[3], args[4], args[5]);
            case "translate" when count is 1 or 2:
                return new Matrix(1, 0, 0, 1, args[0], count == 2 ? args[1] : 0);
            case "scale" when count is 1 or 2:
                return new Matrix(args[0], 0, 0, count == 2 ? args[1] : args[0], 0, 0);
            case "rotate" when count is 1 or 3:
                var radians = args[0] * Math.PI / 180;
                var (sin, cos) = Math.SinCos(radians);
                var rotation = new Matrix(cos, sin, -sin, cos, 0, 0);
                return count == 1
                    ? rotation
                    : new Matrix(1, 0, 0, 1, args[1], args[2]).Then(rotation).Then(new Matrix(1, 0, 0, 1, -args[1], -args[2]));
            case "skewX" when count == 1:
                return new Matrix(1, 0, Math.Tan(args[0] * Math.PI / 180), 1, 0, 0);
            case "skewY" when count == 1:
                return new Matrix(1, Math.Tan(args[0] * Math.PI / 180), 0, 1, 0, 0);
            default:
                throw new SvgUnsupportedException($"the transform '{Shorten(text)}' is not understood");
        }
    }

    /// <summary>
    ///     Reads the declarations of a <c>style</c> attribute (<c>name: value; name: value</c>).
    /// </summary>
    /// <param name="text">The value of the attribute.</param>
    /// <returns>The declarations in order; a value keeps its inner text, trimmed, and says whether it was marked <c>!important</c>.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a declaration without a name or colon, and for a value with an exclamation mark that is not the trailing <c>!important</c>.</exception>
    private static List<(string Name, string Value, bool Important)> ParseStyleAttribute(string text)
    {
        var declarations = new List<(string, string, bool)>();
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = part.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                if (part.Trim().Length > 0)
                {
                    throw new SvgUnsupportedException($"the style '{Shorten(text)}' is not understood");
                }

                continue;
            }

            var value = StripImportant(part[(colon + 1)..].Trim(), out var important);
            if (value.Contains('!', StringComparison.Ordinal))
            {
                throw new SvgUnsupportedException($"the style '{Shorten(text)}' is not understood");
            }

            declarations.Add((part[..colon].Trim().ToLowerInvariant(), value, important));
        }

        return declarations;
    }

    /// <summary>
    ///     Removes a trailing <c>!important</c> (with any white space around the exclamation mark and any letter case) from the
    ///     value of a declaration.
    /// </summary>
    /// <param name="value">The value, trimmed.</param>
    /// <param name="important">Receives whether the value was marked important.</param>
    /// <returns>The value without the marker.</returns>
    private static string StripImportant(string value, out bool important)
    {
        var bang = value.LastIndexOf('!');
        important = bang >= 0 && value[(bang + 1)..].Trim().Equals("important", StringComparison.OrdinalIgnoreCase);
        return important ? value[..bang].TrimEnd() : value;
    }

    /// <summary>
    ///     Shortens a value for a message.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, cut to 40 characters.</returns>
    private static string Shorten(string text) => text.Length <= 40 ? text : text[..40] + "...";
}
