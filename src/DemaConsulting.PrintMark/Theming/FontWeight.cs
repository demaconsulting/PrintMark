using System.Globalization;
using DemaConsulting.PrintMark.Project;

namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The vocabulary of font weights: the numbers of the CSS scale and the rules that derive one weight from another.
/// </summary>
/// <remarks>
///     A weight is an integer on the scale of the CSS <c>font-weight</c> property: 400 is regular, 700 is bold, 300 is
///     light, and 800 is extra-bold. The weight that a style asks for need not be a weight that the family has; the
///     font resolver picks the face that is nearest to it.
/// </remarks>
internal static class FontWeight
{
    /// <summary>
    ///     The weight of regular text: 400.
    /// </summary>
    public const int Regular = 400;

    /// <summary>
    ///     The weight of bold text: 700.
    /// </summary>
    public const int Bold = 700;

    /// <summary>
    ///     The lowest weight that counts as bold: 600 (semi-bold), where the nearest face of a family with only a regular
    ///     and a bold face is the bold one.
    /// </summary>
    public const int BoldThreshold = 600;

    /// <summary>
    ///     The lowest weight that a theme can state: 100 (thin).
    /// </summary>
    public const int Min = 100;

    /// <summary>
    ///     The highest weight that a theme can state: 900 (black).
    /// </summary>
    public const int Max = 900;

    /// <summary>
    ///     The weight keywords of a theme, with the weight of each: the names of the CSS and OpenType weight classes in
    ///     kebab case, and <c>normal</c> as another name of <c>regular</c>.
    /// </summary>
    private static readonly (string Name, int Weight)[] Keywords =
    [
        ("thin", 100), ("extra-light", 200), ("light", 300), ("regular", 400), ("normal", 400), ("medium", 500),
        ("semi-bold", 600), ("bold", 700), ("extra-bold", 800), ("black", 900)
    ];

    /// <summary>
    ///     The keywords of the weights in weight order, for messages and the keys of <c>fonts</c>: one name for each of the
    ///     nine weights (<c>regular</c> rather than <c>normal</c>).
    /// </summary>
    public static IReadOnlyList<(string Name, int Weight)> Names { get; } =
        Keywords.Where(keyword => keyword.Name != "normal").ToArray();

    /// <summary>
    ///     Turns a fractional weight, such as the number of an SVG <c>font-weight</c>, into the whole weight that the font
    ///     resolver is asked for, without changing the direction of the search of the CSS matching rules.
    /// </summary>
    /// <param name="weight">The weight.</param>
    /// <returns>
    ///     The weight rounded to the nearest whole number, but at least 501 for a weight above 500 and at most 399 for a
    ///     weight below 400, within 1 through 1000.
    /// </returns>
    /// <remarks>
    ///     CSS looks at heavier faces first for a weight above 500, at lighter faces first for a weight below 400, and at 500
    ///     and 400 first for the weights between. Rounding alone would move 500.1 to 500 and 399.6 to 400 and so change the
    ///     direction of the search.
    /// </remarks>
    public static int Quantize(double weight)
    {
        var rounded = Math.Round(weight, MidpointRounding.AwayFromZero);
        if (weight > 500)
        {
            rounded = Math.Max(501, rounded);
        }
        else if (weight < 400)
        {
            rounded = Math.Min(399, rounded);
        }

        return (int)Math.Clamp(rounded, 1, 1000);
    }

    /// <summary>
    ///     Reads a weight as a theme states it: a keyword, or a whole number from 100 to 900.
    /// </summary>
    /// <param name="text">The text of the value.</param>
    /// <param name="plain">Whether the value was written without quotes; only an unquoted value can be a number.</param>
    /// <param name="weight">Receives the weight; 0 when the text is not a weight.</param>
    /// <returns><see langword="true"/> when the text is a keyword or a whole number from <see cref="Min"/> to <see cref="Max"/>.</returns>
    public static bool TryParse(string text, bool plain, out int weight)
    {
        ArgumentNullException.ThrowIfNull(text);

        weight = 0;
        foreach (var (name, value) in Keywords)
        {
            if (string.Equals(text, name, StringComparison.Ordinal))
            {
                weight = value;
                return true;
            }
        }

        if (plain && YamlScalar.TryParseCoreInt(text, out var number) && number is >= Min and <= Max)
        {
            weight = number;
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Gets the name of a weight for messages: <c>Light</c> or <c>Extra-Bold</c> for a weight that has a keyword, else
    ///     the number.
    /// </summary>
    /// <param name="weight">The weight.</param>
    /// <returns>The capitalized keyword, or the number for any other weight.</returns>
    public static string NameOf(int weight)
    {
        foreach (var (name, value) in Names)
        {
            if (value == weight)
            {
                return string.Join('-', name.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
            }
        }

        return weight.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Gets the name of a face for messages: the weight keyword, followed by <c>Italic</c> for a slanted face
    ///     (<c>Light</c>, <c>Bold Italic</c>), just <c>Italic</c> for the regular italic, and <c>weight 350</c> for a weight
    ///     that has no keyword.
    /// </summary>
    /// <param name="weight">The weight of the face.</param>
    /// <param name="italic">Whether the face is italic.</param>
    /// <returns>The name of the face.</returns>
    public static string FaceName(int weight, bool italic)
    {
        var name = NameOf(weight);
        if (char.IsDigit(name[0]))
        {
            name = $"weight {name}";
            return italic ? $"{name} italic" : name;
        }

        if (!italic)
        {
            return name;
        }

        return weight == Regular ? "Italic" : $"{name} Italic";
    }

    /// <summary>
    ///     The face slots of a custom font family under <c>fonts</c>: for each of the nine weights a key named like the
    ///     weight keyword for the upright face and with <c>-italic</c> added for the italic one, except that the regular
    ///     weight is <c>regular</c> and <c>italic</c>. The four slots that a family always could have (<c>regular</c>,
    ///     <c>bold</c>, <c>italic</c>, <c>bold-italic</c>) come first.
    /// </summary>
    public static IReadOnlyList<(string Key, int Weight, bool Italic)> FaceSlots { get; } =
    [
        ("regular", Regular, false), ("bold", Bold, false), ("italic", Regular, true), ("bold-italic", Bold, true),
        .. Names
            .Where(name => name.Weight is not (Regular or Bold))
            .SelectMany(name => new[] { (name.Name, name.Weight, false), ($"{name.Name}-italic", name.Weight, true) })
    ];

    /// <summary>
    ///     Gets the weight that a switch to "bold" (strong text, a bold table header, a bold label) gives to text of a
    ///     weight: at least bold, and never lighter than the text already is.
    /// </summary>
    /// <param name="weight">The weight of the surrounding text.</param>
    /// <returns>The larger of <paramref name="weight"/> and <see cref="Bold"/>.</returns>
    public static int Strong(int weight) => Math.Max(weight, Bold);

    /// <summary>
    ///     Gets the weight class of a weight: <see cref="Bold"/> from <see cref="BoldThreshold"/> up, else
    ///     <see cref="Regular"/>. Text in a family that has only a regular and a bold face (inline code) takes the class of
    ///     the text around it, so that it never asks for a weight that its family cannot have.
    /// </summary>
    /// <param name="weight">The weight of the surrounding text.</param>
    /// <returns><see cref="Bold"/> or <see cref="Regular"/>.</returns>
    public static int Class(int weight) => weight >= BoldThreshold ? Bold : Regular;

    /// <summary>
    ///     Gets the weight that stands for the <c>bold</c> flag.
    /// </summary>
    /// <param name="bold"><see langword="true"/> for bold.</param>
    /// <returns><see cref="Bold"/> or <see cref="Regular"/>.</returns>
    public static int Of(bool bold) => bold ? Bold : Regular;
}
