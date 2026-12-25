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
