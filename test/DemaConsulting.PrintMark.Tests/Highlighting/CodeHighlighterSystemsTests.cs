using DemaConsulting.PrintMark.Highlighting;

namespace DemaConsulting.PrintMark.Tests.Highlighting;

/// <summary>
///     Unit tests for the systems and hardware languages of <see cref="CodeHighlighter"/>: C, C++, and VHDL, their names,
///     and the plain-text names that <see cref="CodeHighlighter.IsKnown"/> accepts.
/// </summary>
public class CodeHighlighterSystemsTests
{
    /// <summary>
    ///     Tokenizes code and flattens the result to pairs of text and kind, dropping plain tokens that are only white space.
    /// </summary>
    private static List<(string Text, TokenKind Kind)> Kinds(string language, string code) =>
        CodeHighlighter.Tokenize(language, code)!
            .SelectMany(line => line)
            .Where(token => token.Kind != TokenKind.Plain || token.Text.Trim().Length > 0)
            .Select(token => (token.Text.Trim(), token.Kind))
            .ToList();

    /// <summary>
    ///     Proves that every name and extension of C, C++, and VHDL maps to its language, in any case and with a leading dot.
    /// </summary>
    [Theory]
    [InlineData("c", "c")]
    [InlineData("h", "c")]
    [InlineData(".C", "c")]
    [InlineData("cpp", "cpp")]
    [InlineData("c++", "cpp")]
    [InlineData("cc", "cpp")]
    [InlineData("cxx", "cpp")]
    [InlineData("hpp", "cpp")]
    [InlineData("hh", "cpp")]
    [InlineData("hxx", "cpp")]
    [InlineData("cplusplus", "cpp")]
    [InlineData("vhdl", "vhdl")]
    [InlineData("VHD", "vhdl")]
    [InlineData(" .vhd ", "vhdl")]
    public void CodeHighlighter_Canonical_CCppVhdlNames_MapToTheirLanguage(string name, string expected)
    {
        // Act
        var canonical = CodeHighlighter.Canonical(name);

        // Assert
        Assert.Equal(expected, canonical);
    }

    /// <summary>
    ///     Proves that <c>IsKnown</c> accepts the languages of the highlighter and the names for plain text, and refuses
    ///     any other name and a missing one.
    /// </summary>
    [Theory]
    [InlineData("cs", true)]
    [InlineData("VHDL", true)]
    [InlineData("c++", true)]
    [InlineData("text", true)]
    [InlineData(".TXT", true)]
    [InlineData("console", true)]
    [InlineData("plaintext", true)]
    [InlineData("shell-session", true)]
    [InlineData("log", true)]
    [InlineData("none", true)]
    [InlineData("klingon", false)]
    [InlineData("rust", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void CodeHighlighter_IsKnown_Names_AreKnownOrNot(string? name, bool expected)
    {
        // Act
        var known = CodeHighlighter.IsKnown(name);

        // Assert
        Assert.Equal(expected, known);
    }

    /// <summary>
    ///     Proves that C code is colored: keywords, types, numbers, strings, character literals, comments, and preprocessor
    ///     lines.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_C_FindsLexicalClasses()
    {
        // Arrange
        const string code = "#include <stdio.h>\n/* block */ // line\nstatic const int n = 0x1F;\nchar c = 'x'; char *s = \"a\\\"b\";\nwhile (n) return NULL;";

        // Act
        var kinds = Kinds("c", code);

        // Assert
        Assert.Contains(("#include <stdio.h>", TokenKind.Preprocessor), kinds);
        Assert.Contains(("/* block */", TokenKind.Comment), kinds);
        Assert.Contains(("// line", TokenKind.Comment), kinds);
        Assert.Contains(("static", TokenKind.Keyword), kinds);
        Assert.Contains(("const", TokenKind.Keyword), kinds);
        Assert.Contains(("int", TokenKind.Type), kinds);
        Assert.Contains(("char", TokenKind.Type), kinds);
        Assert.Contains(("0x1F", TokenKind.Number), kinds);
        Assert.Contains(("'x'", TokenKind.String), kinds);
        Assert.Contains(("\"a\\\"b\"", TokenKind.String), kinds);
        Assert.Contains(("while", TokenKind.Keyword), kinds);
        Assert.Contains(("return", TokenKind.Keyword), kinds);
        Assert.Contains(("NULL", TokenKind.Type), kinds);
    }

    /// <summary>
    ///     Proves that C++ code is colored: the keywords of the language, the types of the standard library, raw strings
    ///     that span lines, and preprocessor lines.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Cpp_FindsLexicalClasses()
    {
        // Arrange
        const string code = "#pragma once\ntemplate <typename T> class Box final : public Base {\n  std::vector<T> v; auto r = R\"(a\nb)\";\n  virtual void f() noexcept override;\n};";

        // Act
        var kinds = Kinds("cpp", code);

        // Assert
        Assert.Contains(("#pragma once", TokenKind.Preprocessor), kinds);
        Assert.Contains(("template", TokenKind.Keyword), kinds);
        Assert.Contains(("typename", TokenKind.Keyword), kinds);
        Assert.Contains(("class", TokenKind.Keyword), kinds);
        Assert.Contains(("final", TokenKind.Keyword), kinds);
        Assert.Contains(("public", TokenKind.Keyword), kinds);
        Assert.Contains(("std", TokenKind.Type), kinds);
        Assert.Contains(("vector", TokenKind.Type), kinds);
        Assert.Contains(("virtual", TokenKind.Keyword), kinds);
        Assert.Contains(("noexcept", TokenKind.Keyword), kinds);
        Assert.Contains(("override", TokenKind.Keyword), kinds);
        Assert.Contains(("R\"(a", TokenKind.String), kinds);
        Assert.Contains(("b)\"", TokenKind.String), kinds);
    }

    /// <summary>
    ///     Proves that VHDL code is colored in any case: reserved words, predefined types, comments, strings with a doubled
    ///     quote, and character literals, while the tick of an attribute or a qualified expression is not a character
    ///     literal.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Vhdl_FindsLexicalClassesAndSeparatesTicksFromCharacters()
    {
        // Arrange
        const string code = "LIBRARY ieee; -- the library\nentity E is port (clk : in STD_LOGIC; d : out bit_vector(3 downto 0));\nprocess (clk) begin\n  if clk'event and clk = '1' then s <= \"a\"\"b\"; end if;\n  q <= std_logic'('0');\nend process;";

        // Act
        var kinds = Kinds("vhdl", code);

        // Assert
        Assert.Contains(("LIBRARY", TokenKind.Keyword), kinds);
        Assert.Contains(("-- the library", TokenKind.Comment), kinds);
        Assert.Contains(("entity", TokenKind.Keyword), kinds);
        Assert.Contains(("port", TokenKind.Keyword), kinds);
        Assert.Contains(("STD_LOGIC", TokenKind.Type), kinds);
        Assert.Contains(("bit_vector", TokenKind.Type), kinds);
        Assert.Contains(("downto", TokenKind.Keyword), kinds);
        Assert.Contains(("0", TokenKind.Number), kinds);

        // Assert: 'event is an attribute (plain), '1' and '0' are character literals, and the doubled quote stays in its string
        Assert.DoesNotContain(kinds, token => token.Kind == TokenKind.String && token.Text.Contains("event", StringComparison.Ordinal));
        Assert.Contains(("'1'", TokenKind.String), kinds);
        Assert.Contains(("'0'", TokenKind.String), kinds);
        Assert.Contains(("\"a\"\"b\"", TokenKind.String), kinds);
    }
}
