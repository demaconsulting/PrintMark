namespace DemaConsulting.PrintMark;

/// <summary>
///     The paper sizes PrintMark can lay a document out on.
/// </summary>
/// <remarks>
///     Letter and A4 cover the common print targets of North America and the rest of the world; the exact page
///     dimensions in points are defined by the built-in theme. The enumeration is deliberately small: further sizes
///     are added when a theme can describe them.
/// </remarks>
public enum PageSize
{
    /// <summary>
    ///     US Letter, 8.5 by 11 inches (612 by 792 points).
    /// </summary>
    Letter = 0,

    /// <summary>
    ///     ISO A4, 210 by 297 millimeters.
    /// </summary>
    A4 = 1
}
