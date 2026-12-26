namespace DemaConsulting.PrintMark.Theming;

/// <summary>
///     The place in a theme file where a style asks for a font, weight, or slant: the file, the line of the key, the
///     style (or span class), and the key.
/// </summary>
/// <param name="Source">The name of the theme file that holds the key.</param>
/// <param name="Line">The one-based line of the key in <paramref name="Source"/>.</param>
/// <param name="Subject">Names the style in a message, for example <c>style 'heading-1'</c> or <c>span class 'note'</c>.</param>
/// <param name="Key">The key that asks: <c>weight</c>, <c>bold</c>, <c>italic</c>, or <c>font</c>.</param>
internal sealed record FaceOrigin(string Source, int Line, string Subject, string Key)
{
    /// <summary>
    ///     The source name that the built-in theme is read under.
    /// </summary>
    private const string BuiltInSource = "built-in theme";

    /// <summary>
    ///     Writes the place as a message names it: <c>theme 'x.theme.yaml', style 'heading-1', key 'weight'</c>.
    /// </summary>
    /// <param name="derived">
    ///     <see langword="true"/> when the request is not the style itself but the strong or emphasized text in it, which
    ///     the style does not state.
    /// </param>
    /// <returns>The place.</returns>
    public string Describe(bool derived = false) =>
        (Source == BuiltInSource ? "the built-in theme" : $"theme '{Source}'")
        + $", {Subject}, key '{Key}'"
        + (derived ? ", for its strong or emphasized text" : string.Empty);
}

/// <summary>
///     A request for a face that a style of a theme makes: the font family, weight, and slant that the style asks for, and
///     where it asks.
/// </summary>
/// <param name="Family">
///     The font family as the theme names it, or <see langword="null"/> when the style does not name one and the family of
///     the surrounding text is used (a span class).
/// </param>
/// <param name="Weight">The weight that is asked for, or <see langword="null"/> when the style leaves it to the surrounding text.</param>
/// <param name="Italic">The slant that is asked for, or <see langword="null"/> when the style leaves it to the surrounding text.</param>
/// <param name="Origin">Where the style asks.</param>
internal sealed record FaceAsk(string? Family, int? Weight, bool? Italic, FaceOrigin Origin);

/// <summary>
///     The faces that the styles of a theme ask for, with the place in the theme file of each, in the order in which the
///     binder read them.
/// </summary>
/// <remarks>
///     The binder fills it while it reads the styles; the font library reads it when it reports a face that a family lacks
///     (<c>PM0052</c>), so that the message names the style that asked. Only theme styles are recorded: the text of a
///     picture takes its font from the picture and is never reported. Not safe for concurrent use while it is filled; it
///     is filled by one binder before layout starts.
/// </remarks>
internal sealed class FaceOrigins
{
    /// <summary>
    ///     The requests in the order in which they were read.
    /// </summary>
    private readonly List<FaceAsk> _asks = [];

    /// <summary>
    ///     The requests already held, so that a style that the binder reads again is held once.
    /// </summary>
    private readonly HashSet<FaceAsk> _known = [];

    /// <summary>
    ///     Gets the requests in the order in which they were read.
    /// </summary>
    public IReadOnlyList<FaceAsk> Asks => _asks;

    /// <summary>
    ///     Adds a request.
    /// </summary>
    /// <param name="ask">The request; one that is already held is ignored.</param>
    public void Add(FaceAsk ask)
    {
        ArgumentNullException.ThrowIfNull(ask);
        if (_known.Add(ask))
        {
            _asks.Add(ask);
        }
    }
}

/// <summary>
///     Finds the style of a theme that asked for a face, by the family, weight, and slant that the font library resolved.
/// </summary>
/// <remarks>
///     <para>
///         The answer is a function of the key alone (the first style in reading order that asked), so the same theme gives
///         the same place however the layout orders its requests.
///     </para>
///     <para>
///         A style is found in this order: a style that asks for exactly the family, weight, and slant; a span class that
///         asks for the weight or slant and leaves the family (or the other value) to the surrounding text; and the strong
///         or emphasized text of a style (the weight of strong text is at least bold, emphasis flips the slant), which is
///         reported as the style that the text is in, because the style does not state it.
///     </para>
/// </remarks>
internal sealed class FaceOriginIndex
{
    /// <summary>
    ///     The styles by the exact request, the first in reading order.
    /// </summary>
    private readonly Dictionary<(string Family, int Weight, bool Italic), FaceOrigin> _exact = new(KeyComparer.Instance);

    /// <summary>
    ///     The requests that a style does not state but its strong or emphasized text makes, the first in reading order.
    /// </summary>
    private readonly Dictionary<(string Family, int Weight, bool Italic), FaceOrigin> _derived = new(KeyComparer.Instance);

    /// <summary>
    ///     The requests that leave the family, weight, or slant open, in reading order.
    /// </summary>
    private readonly List<(string? Family, int? Weight, bool? Italic, FaceOrigin Origin)> _partial = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="FaceOriginIndex"/> class.
    /// </summary>
    /// <param name="asks">The requests in reading order.</param>
    /// <param name="resolveFamily">
    ///     Gives the family that the font library resolves a name to, or <see langword="null"/> for a name that is not a
    ///     usable family (the request is left out).
    /// </param>
    public FaceOriginIndex(IReadOnlyList<FaceAsk> asks, Func<string, string?> resolveFamily)
    {
        ArgumentNullException.ThrowIfNull(asks);
        ArgumentNullException.ThrowIfNull(resolveFamily);
        foreach (var ask in asks)
        {
            string? family = null;
            if (ask.Family is { } name)
            {
                family = resolveFamily(name);
                if (family is null)
                {
                    continue;
                }
            }

            if (family is { } known && ask.Weight is { } weight && ask.Italic is { } italic)
            {
                _exact.TryAdd((known, weight, italic), ask.Origin);
                _derived.TryAdd((known, FontWeight.Strong(weight), italic), ask.Origin);
                _derived.TryAdd((known, weight, !italic), ask.Origin);
                _derived.TryAdd((known, FontWeight.Strong(weight), !italic), ask.Origin);
            }
            else
            {
                _partial.Add((family, ask.Weight, ask.Italic, ask.Origin));
            }
        }
    }

    /// <summary>
    ///     Finds the style that asked for a face.
    /// </summary>
    /// <param name="family">The family that the library resolved.</param>
    /// <param name="weight">The weight that was asked for.</param>
    /// <param name="italic">The slant that was asked for.</param>
    /// <returns>The place and whether it is the strong or emphasized text of the style; <see langword="null"/> when no style is known.</returns>
    public (FaceOrigin Origin, bool Derived)? Find(string family, int weight, bool italic)
    {
        if (_exact.TryGetValue((family, weight, italic), out var exact))
        {
            return (exact, false);
        }

        foreach (var (partialFamily, partialWeight, partialItalic, origin) in _partial)
        {
            if ((partialFamily is null || string.Equals(partialFamily, family, StringComparison.OrdinalIgnoreCase))
                && (partialWeight is null || partialWeight == weight)
                && (partialItalic is null || partialItalic == italic))
            {
                return (origin, false);
            }
        }

        return _derived.TryGetValue((family, weight, italic), out var derived) ? (derived, true) : null;
    }

    /// <summary>
    ///     Compares the keys of a request, the family without regard to case.
    /// </summary>
    private sealed class KeyComparer : IEqualityComparer<(string Family, int Weight, bool Italic)>
    {
        /// <summary>
        ///     Gets the shared comparer.
        /// </summary>
        public static KeyComparer Instance { get; } = new();

        /// <inheritdoc />
        public bool Equals((string Family, int Weight, bool Italic) x, (string Family, int Weight, bool Italic) y) =>
            x.Weight == y.Weight && x.Italic == y.Italic && string.Equals(x.Family, y.Family, StringComparison.OrdinalIgnoreCase);

        /// <inheritdoc />
        public int GetHashCode((string Family, int Weight, bool Italic) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Family), obj.Weight, obj.Italic);
    }
}
