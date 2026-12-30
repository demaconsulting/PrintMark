using System.Collections.Frozen;
using System.Collections.Immutable;

namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     How a string literal is written: what opens it, what closes it, and how a closing quote can be part of it.
/// </summary>
/// <param name="Open">The text that opens the literal (for example <c>@"</c>).</param>
/// <param name="Close">The text that closes it.</param>
/// <param name="Escape">The escape character that protects the next character, or <c>\0</c> for none.</param>
/// <param name="Doubled">Whether a doubled closing text stands for the closing text itself.</param>
/// <param name="Multiline">Whether the literal may continue over several lines.</param>
internal sealed record StringRule(string Open, string Close, char Escape, bool Doubled, bool Multiline);

/// <summary>
///     The small differences between the languages of the generic scanner that no table can express.
/// </summary>
internal enum Dialect
{
    /// <summary>C-like syntax with directives, attributes, and declarations.</summary>
    CSharp,

    /// <summary>PowerShell: variables, operators and parameters that start with a dash, commands.</summary>
    PowerShell,

    /// <summary>JSON: a string followed by a colon is a property name.</summary>
    Json,

    /// <summary>No rules beyond the tables (SQL, C, and C++).</summary>
    Generic,

    /// <summary>Python: prefixed strings, decorators, and the name after <c>class</c>.</summary>
    Python,

    /// <summary>JavaScript, TypeScript, and Groovy: decorators and annotations, and the name after <c>class</c>.</summary>
    Decorated,

    /// <summary>Shell: variables, options, here-documents, a shebang, and commands at the start of a command.</summary>
    Shell,

    /// <summary>Dockerfile: an instruction only as the first word of a line, variables, and flags.</summary>
    Dockerfile,

    /// <summary>nginx: a directive at the start of a statement, variables, and block names.</summary>
    Nginx,

    /// <summary>VHDL: a character literal such as <c>'0'</c> is a string, and an attribute tick such as <c>clk'event</c> is not.</summary>
    Vhdl
}

/// <summary>
///     The definition of one language for the generic scanner: its words, comments, and literals.
/// </summary>
/// <param name="Dialect">The dialect.</param>
/// <param name="Keywords">The keywords.</param>
/// <param name="Types">The names that are always types (or commands).</param>
/// <param name="IgnoreCase">Whether keywords and types are matched without regard to case.</param>
/// <param name="LineComments">What starts a comment that runs to the end of the line.</param>
/// <param name="BlockComments">The pairs that open and close a block comment.</param>
/// <param name="Strings">The string literals, tried in order (longest opening first).</param>
/// <param name="Directive">The character that starts a directive line (<c>#</c>), or <see langword="null"/>.</param>
internal sealed record LanguageDefinition(
    Dialect Dialect,
    FrozenSet<string> Keywords,
    FrozenSet<string> Types,
    bool IgnoreCase,
    ImmutableArray<string> LineComments,
    ImmutableArray<(string Open, string Close)> BlockComments,
    ImmutableArray<StringRule> Strings,
    char? Directive);

/// <summary>
///     The definitions of the languages the generic scanner knows.
/// </summary>
internal static partial class Languages
{
    /// <summary>
    ///     Gets the definition of C#.
    /// </summary>
    public static LanguageDefinition CSharp { get; } = new(
        Dialect.CSharp,
        Words(
            "abstract as base break case catch checked class const continue default delegate do else enum event explicit " +
            "extern finally fixed for foreach goto if implicit in interface internal is lock namespace new operator out " +
            "override params private protected public readonly ref return sealed sizeof stackalloc static struct switch " +
            "this throw try typeof unchecked unsafe using virtual volatile while true false null var async await yield " +
            "record init required with when where get set value partial global from select group into orderby let " +
            "join on equals ascending descending nameof file scoped managed unmanaged and or not"),
        Words(
            "bool byte char decimal double float int long object sbyte short string uint ulong ushort void dynamic nint " +
            "nuint String Int32 Int64 Boolean Object Exception Task Guid DateTime TimeSpan Action Func List Dictionary"),
        false,
        ["//"],
        [("/*", "*/")],
        [
            new StringRule("$@\"", "\"", '\0', true, true),
            new StringRule("@$\"", "\"", '\0', true, true),
            new StringRule("\"\"\"", "\"\"\"", '\0', false, true),
            new StringRule("@\"", "\"", '\0', true, true),
            new StringRule("$\"", "\"", '\\', false, false),
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        '#');

    /// <summary>
    ///     Gets the definition of PowerShell.
    /// </summary>
    public static LanguageDefinition PowerShell { get; } = new(
        Dialect.PowerShell,
        Words(
            "begin break catch class clean continue data default do dynamicparam else elseif end enum exit filter finally " +
            "for foreach from function hidden if in param process return static switch throw trap try until using var " +
            "while workflow", true),
        Words("string int long bool double decimal byte char array hashtable object void datetime guid pscustomobject " +
            "switch scriptblock xml regex uri version securestring", true),
        true,
        ["#"],
        [("<#", "#>")],
        [
            new StringRule("@\"", "\"@", '\0', false, true),
            new StringRule("@'", "'@", '\0', false, true),
            new StringRule("\"", "\"", '`', false, true),
            new StringRule("'", "'", '\0', true, true)
        ],
        null);

    /// <summary>
    ///     Gets the definition of JSON.
    /// </summary>
    public static LanguageDefinition Json { get; } = new(
        Dialect.Json,
        Words("true false null"),
        Words(string.Empty),
        false,
        ["//"],
        [("/*", "*/")],
        [new StringRule("\"", "\"", '\\', false, false)],
        null);

    /// <summary>
    ///     Gets the PowerShell operators that are written with a leading dash.
    /// </summary>
    public static FrozenSet<string> PowerShellOperators { get; } = Words(
        "eq ne gt ge lt le like notlike match notmatch contains notcontains in notin replace split join and or xor not " +
        "is isnot as band bor bxor bnot shl shr ceq cne cgt cge clt cle clike cnotlike cmatch cnotmatch ccontains " +
        "creplace csplit f", true);

    /// <summary>
    ///     Gets the verbs whose <c>Verb-Noun</c> names are commands in PowerShell.
    /// </summary>
    public static FrozenSet<string> PowerShellVerbs { get; } = Words(
        "get set new remove add write read invoke test select where foreach import export out start stop copy move join " +
        "split resolve install update compare format convert convertto convertfrom clear enable disable find group " +
        "measure sort rename restart register unregister wait show send receive push pop tee trace use expand compress " +
        "publish save open close enter exit grant revoke", true);

    /// <summary>
    ///     Makes an immutable set of the words of a list.
    /// </summary>
    /// <param name="list">The words, separated by spaces.</param>
    /// <param name="ignoreCase">Whether the words are matched without regard to case.</param>
    /// <returns>The frozen set.</returns>
    private static FrozenSet<string> Words(string list, bool ignoreCase = false) =>
        list.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToFrozenSet(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
}
