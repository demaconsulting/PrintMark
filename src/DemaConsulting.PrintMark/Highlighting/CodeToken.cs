namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     What a piece of code is, which decides its color.
/// </summary>
internal enum TokenKind
{
    /// <summary>Text with no special meaning; drawn in the code text color.</summary>
    Plain,

    /// <summary>A keyword of the language.</summary>
    Keyword,

    /// <summary>A type name or a command.</summary>
    Type,

    /// <summary>A string or character literal.</summary>
    String,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A preprocessor directive, an attribute, or an anchor.</summary>
    Preprocessor,

    /// <summary>A property name: a key of JSON or YAML, an attribute name of XML.</summary>
    Property,

    /// <summary>An element name of XML.</summary>
    Tag,

    /// <summary>A variable (PowerShell).</summary>
    Variable,

    /// <summary>Punctuation and operators.</summary>
    Punctuation
}

/// <summary>
///     A piece of one line of code and what it is.
/// </summary>
/// <param name="Text">The text of the piece; never contains a line feed.</param>
/// <param name="Kind">What the piece is.</param>
internal sealed record CodeToken(string Text, TokenKind Kind);
