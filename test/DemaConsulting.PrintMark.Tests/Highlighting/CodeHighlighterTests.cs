using DemaConsulting.PrintMark.Highlighting;

namespace DemaConsulting.PrintMark.Tests.Highlighting;

/// <summary>
///     Unit tests for <see cref="CodeHighlighter"/>: the language names it knows, the tokens it finds in each language,
///     and the guarantee that the text is never changed.
/// </summary>
public class CodeHighlighterTests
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
    ///     Proves that the aliases of each language map to its name, and that unknown or missing languages are plain.
    /// </summary>
    [Theory]
    [InlineData("cs", "csharp")]
    [InlineData("C#", "csharp")]
    [InlineData("csharp", "csharp")]
    [InlineData("ps1", "powershell")]
    [InlineData("pwsh", "powershell")]
    [InlineData("yml", "yaml")]
    [InlineData("JSON", "json")]
    [InlineData("csproj", "xml")]
    [InlineData("xml", "xml")]
    [InlineData(".cs", "csharp")]
    [InlineData("  YAML ", "yaml")]
    [InlineData("svg", "xml")]
    [InlineData("jsonc", "json")]
    [InlineData("text", null)]
    [InlineData("klingon", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void CodeHighlighter_Canonical_MapsAliases(string? language, string? expected) =>
        Assert.Equal(expected, CodeHighlighter.Canonical(language));

    /// <summary>
    ///     Proves that an unknown language yields no tokens, so the code stays plain.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_UnknownLanguage_ReturnsNull() =>
        Assert.Null(CodeHighlighter.Tokenize("text", "anything"));

    /// <summary>
    ///     Proves that missing code is rejected and that an empty text is one empty line.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_NullText_ThrowsArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => CodeHighlighter.Tokenize("cs", null!));
        Assert.Empty(Assert.Single(CodeHighlighter.Tokenize("cs", string.Empty)!));
    }

    /// <summary>
    ///     Proves that the result has one list of tokens for each line, an empty list for an empty line, and no token with
    ///     a line feed in it.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Lines_OneListPerLineAndNoLineFeedInTokens()
    {
        // Act
        var lines = CodeHighlighter.Tokenize("json", "{\n\n  \"a\": 1\n}")!;

        // Assert
        Assert.Equal(4, lines.Count);
        Assert.Empty(lines[1]);
        Assert.DoesNotContain(lines.SelectMany(line => line), token => token.Text.Contains('\n', StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that C# keywords, types, strings, comments, numbers, directives, and attributes get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_CSharp_FindsLexicalClasses()
    {
        // Arrange
        const string code = "#region Demo\n[Fact]\npublic static int Add(int a) // sum\n{ return a + 42; }\nvar s = $\"x{a}\"; var v = @\"a\"\"b\";";

        // Act
        var kinds = Kinds("csharp", code);

        // Assert
        Assert.Contains(("#region Demo", TokenKind.Preprocessor), kinds);
        Assert.Contains(("[Fact]", TokenKind.Preprocessor), kinds);
        Assert.Contains(("public", TokenKind.Keyword), kinds);
        Assert.Contains(("static", TokenKind.Keyword), kinds);
        Assert.Contains(("int", TokenKind.Type), kinds);
        Assert.Contains(("// sum", TokenKind.Comment), kinds);
        Assert.Contains(("return", TokenKind.Keyword), kinds);
        Assert.Contains(("42", TokenKind.Number), kinds);
        Assert.Contains(("$\"x{a}\"", TokenKind.String), kinds);
        Assert.Contains(("@\"a\"\"b\"", TokenKind.String), kinds);
    }

    /// <summary>
    ///     Proves that a block comment and a verbatim string that span lines color every line they cover.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_MultilineConstructs_ColorEachLine()
    {
        // Act
        var lines = CodeHighlighter.Tokenize("cs", "/* one\ntwo */ int x;\nvar t = @\"a\nb\";")!;

        // Assert
        Assert.Equal(TokenKind.Comment, lines[0][0].Kind);
        Assert.Equal("two */", lines[1][0].Text.Trim());
        Assert.Equal(TokenKind.Comment, lines[1][0].Kind);
        Assert.Equal(TokenKind.String, lines[2][^1].Kind);
        Assert.Equal(TokenKind.String, lines[3][0].Kind);
    }

    /// <summary>
    ///     Proves that PowerShell variables, parameters, operators, commands, comments, and strings get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_PowerShell_FindsLexicalClasses()
    {
        // Act
        var kinds = Kinds("ps1", "Get-ChildItem -Path $env:TEMP | Where-Object { $_ -eq 'a' } # done\n[string]$x = \"b $y\"");

        // Assert
        Assert.Contains(("Get-ChildItem", TokenKind.Type), kinds);
        Assert.Contains(("-Path", TokenKind.Property), kinds);
        Assert.Contains(("$env:TEMP", TokenKind.Variable), kinds);
        Assert.Contains(("Where-Object", TokenKind.Type), kinds);
        Assert.Contains(("-eq", TokenKind.Keyword), kinds);
        Assert.Contains(("'a'", TokenKind.String), kinds);
        Assert.Contains(("# done", TokenKind.Comment), kinds);
        Assert.Contains(("string", TokenKind.Type), kinds);
        Assert.Contains(("\"b $y\"", TokenKind.String), kinds);
    }

    /// <summary>
    ///     Proves that JSON property names differ from string values, and that constants and numbers are found.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Json_SeparatesPropertiesFromValues()
    {
        // Act
        var kinds = Kinds("json", "{ \"a\": \"b\", \"n\": -1.5e3, \"ok\": true, \"z\": null }");

        // Assert
        Assert.Contains(("\"a\"", TokenKind.Property), kinds);
        Assert.Contains(("\"b\"", TokenKind.String), kinds);
        Assert.Contains(("1.5e3", TokenKind.Number), kinds);
        Assert.Contains(("true", TokenKind.Keyword), kinds);
        Assert.Contains(("null", TokenKind.Keyword), kinds);
    }

    /// <summary>
    ///     Proves that YAML keys, values, comments, anchors, and block scalars get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Yaml_FindsKeysValuesAndBlocks()
    {
        // Arrange
        const string code = "# c\nname: \"x\"\nn: 12\nok: true\nbase: &a v\ntext: |\n  line one\nnext: 1";

        // Act
        var lines = CodeHighlighter.Tokenize("yaml", code)!;
        var kinds = Kinds("yaml", code);

        // Assert
        Assert.Contains(("# c", TokenKind.Comment), kinds);
        Assert.Contains(("name", TokenKind.Property), kinds);
        Assert.Contains(("\"x\"", TokenKind.String), kinds);
        Assert.Contains(("12", TokenKind.Number), kinds);
        Assert.Contains(("true", TokenKind.Keyword), kinds);
        Assert.Contains(("&a", TokenKind.Preprocessor), kinds);
        Assert.Equal(TokenKind.String, lines[6][^1].Kind);
        Assert.Equal(TokenKind.Property, lines[7][0].Kind);
    }

    /// <summary>
    ///     Proves that XML elements, attributes, values, comments, and CDATA get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Xml_FindsMarkup()
    {
        // Act
        var kinds = Kinds("xml", "<?xml version=\"1.0\"?>\n<!-- c -->\n<A b=\"c\"><![CDATA[x]]></A>");

        // Assert
        Assert.Contains(("<?xml version=\"1.0\"?>", TokenKind.Preprocessor), kinds);
        Assert.Contains(("<!-- c -->", TokenKind.Comment), kinds);
        Assert.Contains(("A", TokenKind.Tag), kinds);
        Assert.Contains(("b", TokenKind.Property), kinds);
        Assert.Contains(("\"c\"", TokenKind.String), kinds);
        Assert.Contains(("<![CDATA[x]]>", TokenKind.String), kinds);
    }

    /// <summary>
    ///     Proves for every language that the tokens of each line, joined, are exactly the text of that line, including
    ///     odd input such as unterminated strings and unbalanced markup.
    /// </summary>
    [Theory]
    [InlineData("cs", "class A { string s = \"open\n  int x = 1; /* never closed")]
    [InlineData("ps1", "$a = @'\nhere\n'@\n<# open\n")]
    [InlineData("json", "{ \"a\": [1, 2,\n \"b")]
    [InlineData("yaml", "a: [1\n  - b: 'x\n\n   c: |\n")]
    [InlineData("xml", "<a b=\"1\n<!-- x\n</")]
    [InlineData("cs", "")]
    [InlineData("yaml", "x: 1\n")]
    public void CodeHighlighter_Tokenize_AnyInput_ReproducesEveryLine(string language, string code)
    {
        // Act
        var lines = CodeHighlighter.Tokenize(language, code)!;

        // Assert
        var expected = code.Split('\n');
        Assert.Equal(expected.Length, lines.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], string.Concat(lines[i].Select(token => token.Text)));
        }
    }
}
