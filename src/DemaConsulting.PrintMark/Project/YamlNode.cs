using System.Globalization;

namespace DemaConsulting.PrintMark.Project;

/// <summary>
///     A node of the YAML tree that <see cref="YamlReader"/> builds: a scalar, a sequence, or a map, each with the
///     place in the file where it starts, so that every later problem can name <c>file:line</c>.
/// </summary>
/// <remarks>
///     PrintMark converts the model of the YAML library into its own tree, so the shape of the data is limited to what
///     PrintMark accepts (no tags, merge keys, nulls, or duplicate keys, and an alias is replaced by the node it stands
///     for) and recursion over the tree is bounded by the depth cap of the reader.
/// </remarks>
internal abstract class YamlNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="YamlNode"/> class.
    /// </summary>
    /// <param name="source">The name of the file the node was read from.</param>
    /// <param name="line">The one-based line where the node starts.</param>
    /// <param name="column">The one-based column where the node starts.</param>
    protected YamlNode(string source, int line, int column)
    {
        Source = source;
        Line = line;
        Column = column;
    }

    /// <summary>
    ///     Gets the name of the file the node was read from.
    /// </summary>
    public string Source { get; }

    /// <summary>
    ///     Gets the one-based line where the node starts.
    /// </summary>
    public int Line { get; }

    /// <summary>
    ///     Gets the one-based column where the node starts.
    /// </summary>
    public int Column { get; }

    /// <summary>
    ///     Gets a word for the kind of node, for messages such as "must be text, not a list".
    /// </summary>
    public abstract string KindName { get; }
}

/// <summary>
///     A scalar: text, with the knowledge of whether it was written plain (unquoted), because only plain
///     <c>true</c>, <c>false</c>, numbers, and <c>none</c> have a meaning beyond text.
/// </summary>
internal sealed class YamlScalar : YamlNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="YamlScalar"/> class.
    /// </summary>
    /// <param name="source">The name of the file the node was read from.</param>
    /// <param name="line">The one-based line where the node starts.</param>
    /// <param name="column">The one-based column where the node starts.</param>
    /// <param name="value">The text of the scalar.</param>
    /// <param name="isPlain">Whether the scalar was written without quotes.</param>
    public YamlScalar(string source, int line, int column, string value, bool isPlain)
        : base(source, line, column)
    {
        Value = value;
        IsPlain = isPlain;
    }

    /// <summary>
    ///     Gets the text of the scalar.
    /// </summary>
    public string Value { get; }

    /// <summary>
    ///     Gets a value indicating whether the scalar was written without quotes.
    /// </summary>
    public bool IsPlain { get; }

    /// <summary>
    ///     Gets a value indicating whether the scalar is the plain keyword <c>none</c>: "this is deliberately empty".
    /// </summary>
    public bool IsNone => IsPlain && Value == "none";

    /// <summary>
    ///     Reads a plain scalar as a boolean of the YAML 1.2 Core schema: <c>true</c>, <c>True</c>, <c>TRUE</c>,
    ///     <c>false</c>, <c>False</c>, or <c>FALSE</c>. The booleans of YAML 1.1 (<c>yes</c>, <c>on</c>, <c>y</c>, and the
    ///     like) are text, and so is any quoted scalar.
    /// </summary>
    /// <param name="value">Receives the boolean.</param>
    /// <returns><see langword="true"/> when the scalar is a Core boolean.</returns>
    public bool TryGetBool(out bool value)
    {
        value = false;
        if (!IsPlain)
        {
            return false;
        }

        switch (Value)
        {
            case "true" or "True" or "TRUE":
                value = true;
                return true;
            case "false" or "False" or "FALSE":
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    ///     Reads the text of a plain scalar as a decimal integer of the YAML 1.2 Core schema: an optional sign and digits
    ///     (<c>[-+]?[0-9]+</c>), within the range of <see cref="int"/>. The octal and hexadecimal forms of the schema, and
    ///     any other spelling, are not numbers here.
    /// </summary>
    /// <param name="text">The text of the scalar.</param>
    /// <param name="value">Receives the integer.</param>
    /// <returns><see langword="true"/> when the text is a Core decimal integer.</returns>
    public static bool TryParseCoreInt(string text, out int value) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);

    /// <inheritdoc />
    public override string KindName => "text";
}

/// <summary>
///     A YAML sequence (list).
/// </summary>
internal sealed class YamlSequence : YamlNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="YamlSequence"/> class.
    /// </summary>
    /// <param name="source">The name of the file the node was read from.</param>
    /// <param name="line">The one-based line where the node starts.</param>
    /// <param name="column">The one-based column where the node starts.</param>
    /// <param name="items">The items in order.</param>
    public YamlSequence(string source, int line, int column, IReadOnlyList<YamlNode> items)
        : base(source, line, column)
    {
        Items = items;
    }

    /// <summary>
    ///     Gets the items in order.
    /// </summary>
    public IReadOnlyList<YamlNode> Items { get; }

    /// <inheritdoc />
    public override string KindName => "a list";
}

/// <summary>
///     One entry of a <see cref="YamlMap"/>: the key with its place, and the value.
/// </summary>
/// <param name="Key">The key text.</param>
/// <param name="Line">The one-based line of the key.</param>
/// <param name="Column">The one-based column of the key.</param>
/// <param name="Value">The value node.</param>
internal sealed record YamlEntry(string Key, int Line, int Column, YamlNode Value);

/// <summary>
///     A YAML map. Keys are unique, text, and kept in the order written.
/// </summary>
internal sealed class YamlMap : YamlNode
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="YamlMap"/> class.
    /// </summary>
    /// <param name="source">The name of the file the node was read from.</param>
    /// <param name="line">The one-based line where the node starts.</param>
    /// <param name="column">The one-based column where the node starts.</param>
    /// <param name="entries">The entries in order.</param>
    public YamlMap(string source, int line, int column, IReadOnlyList<YamlEntry> entries)
        : base(source, line, column)
    {
        Entries = entries;
    }

    /// <summary>
    ///     Gets the entries in the order written.
    /// </summary>
    public IReadOnlyList<YamlEntry> Entries { get; }

    /// <inheritdoc />
    public override string KindName => "a map";

    /// <summary>
    ///     Finds the entry with a key.
    /// </summary>
    /// <param name="key">The key to find.</param>
    /// <returns>The entry, or <see langword="null"/> when the map has no such key.</returns>
    public YamlEntry? Find(string key) =>
        Entries.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.Ordinal));
}
