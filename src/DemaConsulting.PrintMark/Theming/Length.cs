using System.Globalization;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The unit of a <see cref="Length"/>.
/// </summary>
internal enum LengthUnit
{
    /// <summary>Points, 1/72 inch (the default when a number has no unit).</summary>
    Point,

    /// <summary>Millimeters.</summary>
    Millimeter,

    /// <summary>Centimeters.</summary>
    Centimeter,

    /// <summary>Inches.</summary>
    Inch,

    /// <summary>A percentage of a reference length (the width or height of the page or frame).</summary>
    Percent,

    /// <summary>Multiples of the font size; valid for spacing only.</summary>
    Em
}

/// <summary>
///     A length with its unit, as written in a theme (<c>0.625in</c>, <c>20mm</c>, <c>45%</c>, <c>14</c>).
/// </summary>
/// <remarks>
///     A frozen contract type: the unit is kept (not converted when read) so that a percentage can be resolved against
///     the reference that applies where it is used.
/// </remarks>
/// <param name="Value">The number.</param>
/// <param name="Unit">The unit.</param>
internal readonly record struct Length(double Value, LengthUnit Unit)
{
    /// <summary>
    ///     Gets a length of zero points.
    /// </summary>
    public static Length Zero { get; } = new(0, LengthUnit.Point);

    /// <summary>
    ///     Creates a length in points.
    /// </summary>
    /// <param name="points">The number of points.</param>
    /// <returns>The length.</returns>
    public static Length Points(double points) => new(points, LengthUnit.Point);

    /// <summary>
    ///     Parses a length such as <c>12</c>, <c>12pt</c>, <c>0.5in</c>, <c>10mm</c>, <c>2cm</c>, <c>45%</c>, or <c>1.5em</c>.
    /// </summary>
    /// <param name="text">The text; <see langword="null"/> is not a length.</param>
    /// <param name="length">Receives the length; zero when the text is not a length.</param>
    /// <returns><see langword="true"/> when the text is a length.</returns>
    public static bool TryParse(string? text, out Length length)
    {
        length = Zero;
        if (text is null)
        {
            return false;
        }

        var trimmed = text.Trim();
        var unit = LengthUnit.Point;
        string number = trimmed;
        foreach (var (suffix, candidate) in Suffixes)
        {
            if (trimmed.EndsWith(suffix, StringComparison.Ordinal))
            {
                unit = candidate;
                number = trimmed[..^suffix.Length].TrimEnd();
                break;
            }
        }

        if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            return false;
        }

        length = new Length(value, unit);
        return true;
    }

    /// <summary>
    ///     Converts the length to points.
    /// </summary>
    /// <param name="reference">The length that a percentage is of, in points.</param>
    /// <param name="fontSize">The font size that an <c>em</c> is of, in points.</param>
    /// <returns>The length in points.</returns>
    public double ToPoints(double reference, double fontSize = 11) =>
        Unit switch
        {
            LengthUnit.Millimeter => Value * 72 / 25.4,
            LengthUnit.Centimeter => Value * 72 / 2.54,
            LengthUnit.Inch => Value * 72,
            LengthUnit.Percent => Value * reference / 100,
            LengthUnit.Em => Value * fontSize,
            _ => Value
        };

    /// <summary>
    ///     The unit suffixes that <see cref="TryParse"/> recognizes, in the order they are tried; a text without one is points.
    /// </summary>
    private static readonly (string Suffix, LengthUnit Unit)[] Suffixes =
    [
        ("pt", LengthUnit.Point), ("mm", LengthUnit.Millimeter), ("cm", LengthUnit.Centimeter),
        ("in", LengthUnit.Inch), ("em", LengthUnit.Em), ("%", LengthUnit.Percent)
    ];
}
