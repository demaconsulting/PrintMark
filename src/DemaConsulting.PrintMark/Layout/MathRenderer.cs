using DemaConsulting.CanvasNet.Canvas;
using DemaConsulting.CanvasNet.MathMl;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     An equation as the layout places it: the drawing and its measures, or why it cannot be drawn.
/// </summary>
/// <param name="Drawing">The equation as paths and text, in the units of its natural size (pixels of 1/96 inch times <see cref="MathRenderer.Resolution"/>), or <see langword="null"/> when the equation cannot be drawn.</param>
/// <param name="Width">The width in points; 0 when there is no drawing.</param>
/// <param name="Ascent">The height in points above the baseline of the equation; 0 when there is no drawing.</param>
/// <param name="Descent">The height in points below the baseline of the equation; 0 when there is no drawing.</param>
/// <param name="Problems">What is wrong with the equation: every unsupported command, the syntax error, or the reason it cannot be drawn; empty when the equation was drawn exactly.</param>
internal sealed record RenderedMath(VectorDrawing? Drawing, double Width, double Ascent, double Descent, IReadOnlyList<string> Problems)
{
    /// <summary>
    ///     Gets a value that tells whether the equation was drawn: the layout writes the source text of an equation that was not.
    /// </summary>
    public bool IsDrawn => Drawing is not null;

    /// <summary>
    ///     Gets the height in points: the ascent and the descent.
    /// </summary>
    public double Height => Ascent + Descent;
}

/// <summary>
///     Draws TeX math with CanvasNet and hands it to the layout as vector graphics: the equation is laid out and measured by
///     <c>MathMlDocument.ParseTex</c> and <c>RenderSvg</c>, its SVG is translated into paths and text of the bundled math
///     font by the <see cref="SvgTranslator"/>, and the baseline that CanvasNet reports is kept so that an inline equation
///     can stand on the baseline of the text around it.
/// </summary>
/// <remarks>
///     <para>
///         <b>Size.</b> The equation is laid out at the font size of the text around it (points times 96/72 are the CSS
///         pixels of CanvasNet) at <see cref="Resolution"/> times the natural size, so that the whole-pixel baseline and
///         size that CanvasNet reports are fine enough to place the equation exactly (a quarter of a pixel, which is 0.19
///         point). The drawing keeps those units; the placement scales it to points.
///     </para>
///     <para>
///         <b>Problems.</b> A syntax error, an unsupported command or environment (CanvasNet draws an error marker and reports
///         it), a character that no font has, an equation that is longer or more deeply nested than the limits of this class
///         allow, and an SVG that the translator cannot draw exactly are never fatal and never silent: the result has no
///         drawing and names every problem, and the layout writes the TeX source in place of the equation and reports
///         <see cref="DiagnosticCodes.MathProblem"/>. Only the documented exceptions of CanvasNet are caught.
///     </para>
///     <para>
///         <b>Determinism and limits.</b> The same TeX, display mode, size, and color give the same drawing (CanvasNet does not
///         depend on the culture, the clock, or the machine fonts), and the result of each is kept, so that an equation that
///         is used many times, or in a layout that runs again for a reference that looks ahead, is drawn once. The limits of
///         the CanvasNet render are the lower ones of <see cref="Limits"/>. An instance belongs to one layout and is not
///         thread-safe.
///     </para>
/// </remarks>
internal sealed class MathRenderer
{
    /// <summary>
    ///     How many times finer than CSS pixels the equation is laid out; the drawing is in units of this fraction of a pixel.
    /// </summary>
    internal const int Resolution = 4;

    /// <summary>
    ///     How many points a CSS pixel of 1/96 inch is.
    /// </summary>
    internal const double PointsPerPixel = 0.75;

    /// <summary>
    ///     The longest TeX text of one equation in characters; a longer one is a problem, not a hang.
    /// </summary>
    internal const int MaxTexLength = 20_000;

    /// <summary>
    ///     The limits of the CanvasNet render, lower than its defaults: an equation of a document is a line or a block of
    ///     formulas, never a megabyte, and nesting beyond a few dozen levels is hostile.
    /// </summary>
    internal static readonly MathMlLimits Limits = new()
    {
        MaxTextSize = MaxTexLength,
        MaxElements = 20_000,
        MaxNestingDepth = 64,
        MaxTokenLength = 2_000,
        MaxLayoutWork = 2_000_000,
        MaxPaintedGlyphs = 20_000,
        MaxDiagnostics = 50,
        MaxTableCells = 2_000
    };

    /// <summary>
    ///     The most operations (paths and text runs) of one drawn equation.
    /// </summary>
    private const int MaxOperations = 50_000;

    /// <summary>
    ///     The fonts that the translator resolves the text of the equation with.
    /// </summary>
    private readonly FontLibrary _fonts;

    /// <summary>
    ///     The token of the compilation, which CanvasNet honors while it draws an equation.
    /// </summary>
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    ///     The equations drawn so far, by what decides the drawing.
    /// </summary>
    private readonly Dictionary<(string Tex, bool Display, double Size, Rgb Color), RenderedMath> _cache = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="MathRenderer"/> class.
    /// </summary>
    /// <param name="fonts">The fonts that the text of the equations is resolved with. Must not be null.</param>
    /// <param name="cancellationToken">The token of the compilation; a cancelled render throws and caches nothing.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fonts"/> is null.</exception>
    public MathRenderer(FontLibrary fonts, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fonts);

        _fonts = fonts;
        _cancellationToken = cancellationToken;
    }

    /// <summary>
    ///     Draws an equation, or reports why it cannot be drawn.
    /// </summary>
    /// <param name="tex">The TeX math text without the dollar signs. Must not be null.</param>
    /// <param name="display">Whether the equation is display math (larger operators and limits above and below) rather than inline math.</param>
    /// <param name="size">The font size of the text around the equation in points, more than 0.</param>
    /// <param name="color">The color of the equation.</param>
    /// <returns>The equation; it has no drawing, and says why, when it cannot be drawn. Never null.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tex"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="size"/> is not a finite number more than 0.</exception>
    public RenderedMath Render(string tex, bool display, double size, Rgb color)
    {
        ArgumentNullException.ThrowIfNull(tex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        if (!double.IsFinite(size))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "The font size must be a finite number.");
        }

        var key = (tex, display, size, color);
        if (_cache.TryGetValue(key, out var known))
        {
            return known;
        }

        var result = Draw(tex, display, size, color);
        _cache[key] = result;
        return result;
    }

    /// <summary>
    ///     Draws an equation without the cache.
    /// </summary>
    private RenderedMath Draw(string tex, bool display, double size, Rgb color)
    {
        if (tex.Trim().Length == 0)
        {
            return Failed("the equation is empty");
        }

        if (tex.Length > MaxTexLength)
        {
            return Failed($"the equation is too large ({tex.Length} characters; the limit is {MaxTexLength})");
        }

        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        MathMlSvgPicture picture;
        try
        {
            var mode = display ? MathMlDisplay.Block : MathMlDisplay.Inline;
            var document = MathMlDocument.ParseTex(tex, mode, new MathMlOpenOptions { SourceName = "TeX", Limits = Limits });
            picture = document.RenderSvg(new MathMlRenderOptions
            {
                FontSize = Math.Min(size * (1 / PointsPerPixel), 1000),
                Scale = Resolution,
                Display = mode,
                Color = new Rgba32(color.Red, color.Green, color.Blue, 255),
                Limits = Limits,
                WarningHandler = warning => AddProblem(problems, seen, warning.Message, warning.Location),
                UnsupportedFeatureHandler = feature => AddProblem(problems, seen, feature.Message, feature.Location)
            }, _cancellationToken);
        }
        catch (MathMlSyntaxException ex)
        {
            return Failed($"the TeX text has a syntax error: {ex.Message}");
        }
        catch (MathMlRenderException ex)
        {
            return Failed($"the equation is too large or too complex to draw: {ex.Message}");
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or ArgumentException or InvalidOperationException or IOException or OverflowException)
        {
            // The documented failures of CanvasNet that are not a syntax error: a text above the limit, a size beyond the
            // surface, an unsupported construct that was thrown (it is not asked for), or a value out of range
            return Failed($"the equation cannot be laid out: {ex.Message}");
        }

        if (problems.Count > 0)
        {
            return new RenderedMath(null, 0, 0, 0, problems);
        }

        if (!SvgTranslator.TryTranslate(picture.ToSvgText(), picture.Width, picture.Height, _fonts, MaxOperations, out var drawing, out var reason, cancellationToken: _cancellationToken))
        {
            return Failed($"the equation cannot be drawn as vector graphics: {reason}");
        }

        const double unit = PointsPerPixel / Resolution;
        return new RenderedMath(drawing with { Transparent = true }, picture.Width * unit, picture.Ascent * unit, picture.Descent * unit, []);
    }

    /// <summary>
    ///     Adds what CanvasNet reported as a problem: its message without the remark about the marker it draws (the equation is not
    ///     drawn at all) and with the column in the TeX text where it first happened; a command that is used many times is named
    ///     once.
    /// </summary>
    private static void AddProblem(List<string> problems, HashSet<string> seen, string message, MathMlLocation location)
    {
        var marker = message.IndexOf("; it is drawn", StringComparison.Ordinal);
        var text = marker > 0 ? message[..marker] : message;
        if (seen.Add(text))
        {
            problems.Add(location.IsKnown ? $"{text} (at column {location.Column})" : text);
        }
    }

    /// <summary>
    ///     Makes the result of an equation that cannot be drawn.
    /// </summary>
    private static RenderedMath Failed(string problem) => new(null, 0, 0, 0, [problem]);
}
