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
    ///     The named colors that are understood (the CSS basic colors and a few common ones), by lower-case name.
    /// </summary>
    private static readonly Dictionary<string, Rgb> NamedColors = new(StringComparer.Ordinal)
    {
        ["black"] = new Rgb(0, 0, 0),
        ["white"] = new Rgb(255, 255, 255),
        ["red"] = new Rgb(255, 0, 0),
        ["green"] = new Rgb(0, 128, 0),
        ["blue"] = new Rgb(0, 0, 255),
        ["yellow"] = new Rgb(255, 255, 0),
        ["orange"] = new Rgb(255, 165, 0),
        ["purple"] = new Rgb(128, 0, 128),
        ["gray"] = new Rgb(128, 128, 128),
        ["grey"] = new Rgb(128, 128, 128),
        ["silver"] = new Rgb(192, 192, 192),
        ["lightgray"] = new Rgb(211, 211, 211),
        ["lightgrey"] = new Rgb(211, 211, 211),
        ["darkgray"] = new Rgb(169, 169, 169),
        ["darkgrey"] = new Rgb(169, 169, 169),
        ["lime"] = new Rgb(0, 255, 0),
        ["aqua"] = new Rgb(0, 255, 255),
        ["cyan"] = new Rgb(0, 255, 255),
        ["fuchsia"] = new Rgb(255, 0, 255),
        ["magenta"] = new Rgb(255, 0, 255),
        ["maroon"] = new Rgb(128, 0, 0),
        ["navy"] = new Rgb(0, 0, 128),
        ["olive"] = new Rgb(128, 128, 0),
        ["teal"] = new Rgb(0, 128, 128),
        ["pink"] = new Rgb(255, 192, 203),
        ["brown"] = new Rgb(165, 42, 42),
        ["gold"] = new Rgb(255, 215, 0),
        ["violet"] = new Rgb(238, 130, 238),
        ["indigo"] = new Rgb(75, 0, 130)
    };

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
    }

    /// <summary>
    ///     Parses a number, accepting an exponent and no unit.
    /// </summary>
    /// <param name="text">The text of the number.</param>
    /// <param name="what">What the number is, for the reason.</param>
    /// <returns>The finite value.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown when the text is not a finite number.</exception>
    private static double ParseNumber(string text, string what)
    {
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
        {
            throw new SvgUnsupportedException($"the {what} '{Shorten(text)}' is not a number");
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
    ///     Splits a list of numbers separated by white space and/or commas.
    /// </summary>
    /// <param name="text">The text of the list.</param>
    /// <param name="what">What the list is, for the reason.</param>
    /// <returns>The numbers in order.</returns>
    private static List<double> ParseNumberList(string text, string what)
    {
        var values = new List<double>();
        foreach (var part in text.Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            values.Add(ParseNumber(part, what));
        }

        return values;
    }

    /// <summary>
    ///     Parses a paint: <c>none</c>, a color, or an alpha-carrying color.
    /// </summary>
    /// <param name="text">The value of <c>fill</c> or <c>stroke</c>.</param>
    /// <param name="alpha">Receives the opacity that the color itself carries (1 unless it has an alpha part).</param>
    /// <returns>The color, or <see langword="null"/> for no paint.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a paint server (<c>url(...)</c>), <c>currentColor</c>, or a color that is not understood.</exception>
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
            var args = ParseNumberList(text[(open + 1)..close], "transform argument");
            result = result.Then(TransformFunction(name, args, text));
            position = close + 1;
        }
    }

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
    /// <returns>The declarations in order; a value keeps its inner text, trimmed.</returns>
    private static List<(string Name, string Value)> ParseStyleAttribute(string text)
    {
        var declarations = new List<(string, string)>();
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

            declarations.Add((part[..colon].Trim().ToLowerInvariant(), part[(colon + 1)..].Replace("!important", string.Empty, StringComparison.Ordinal).Trim()));
        }

        return declarations;
    }

    /// <summary>
    ///     Shortens a value for a message.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text, cut to 40 characters.</returns>
    private static string Shorten(string text) => text.Length <= 40 ? text : text[..40] + "...";
}
