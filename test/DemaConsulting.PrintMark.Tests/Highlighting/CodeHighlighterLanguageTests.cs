using DemaConsulting.PrintMark.Highlighting;

namespace DemaConsulting.PrintMark.Tests.Highlighting;

/// <summary>
///     Unit tests for the languages that <see cref="CodeHighlighter"/> knows besides C#, PowerShell, JSON, YAML, and XML:
///     shell, TOML, INI, Markdown, Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, and JSON Lines,
///     their names, the plain names, and the guarantees that hold for every language.
/// </summary>
public class CodeHighlighterLanguageTests
{
    /// <summary>
    ///     The languages by one of their names, for the tests that run over all of them.
    /// </summary>
    public static TheoryData<string> AllLanguages =>
    [
        "csharp", "powershell", "json", "yaml", "xml", "bash", "toml", "ini", "markdown", "python", "javascript",
        "typescript", "sql", "dockerfile", "diff", "groovy", "nginx", "jsonl", "c", "cpp", "vhdl"
    ];

    /// <summary>
    ///     Odd input that every language must survive: unterminated strings, comments, and fences, unbalanced brackets,
    ///     here-documents that never end, lone escapes and dollars, carriage returns, and empty text.
    /// </summary>
    private static readonly string[] OddInputs =
    [
        string.Empty,
        "\n",
        "\"open\n'x\n`y",
        "<<EOF\nnever closed\n",
        "cat <<-'END' > f\n\tbody\n\tEND\nafter",
        "```bash\nopen fence\n",
        "~~~\n```\n",
        "[[a\n{ b = [ 1,\n\"\"\"x\n",
        "$((\n${\n$(",
        "@@ -1,2 +1,2 @@\n+x\n--- y\n",
        "\\",
        "/* open",
        "<!-- open\n<a href=\"x",
        "x\r\ny\r\n",
        "FROM a AS\nRUN \\\n",
        "server { listen 80\n# c",
        "[x](y\n![z][\n**a\n_b\n`c",
        "---\nnot closed\n"
    ];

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
    ///     Proves that every documented new name and alias maps to its language, in any case, with a leading dot, and with
    ///     white space around it.
    /// </summary>
    [Theory]
    [InlineData("bash", "shell")]
    [InlineData("sh", "shell")]
    [InlineData("zsh", "shell")]
    [InlineData("shell", "shell")]
    [InlineData("ksh", "shell")]
    [InlineData("shellscript", "shell")]
    [InlineData("toml", "toml")]
    [InlineData("ini", "ini")]
    [InlineData("cfg", "ini")]
    [InlineData("properties", "ini")]
    [InlineData("editorconfig", "ini")]
    [InlineData("markdown", "markdown")]
    [InlineData("md", "markdown")]
    [InlineData("mdown", "markdown")]
    [InlineData("commonmark", "markdown")]
    [InlineData("gfm", "markdown")]
    [InlineData("python", "python")]
    [InlineData("py", "python")]
    [InlineData("python3", "python")]
    [InlineData("py3", "python")]
    [InlineData("javascript", "javascript")]
    [InlineData("js", "javascript")]
    [InlineData("jsx", "javascript")]
    [InlineData("mjs", "javascript")]
    [InlineData("cjs", "javascript")]
    [InlineData("node", "javascript")]
    [InlineData("typescript", "typescript")]
    [InlineData("ts", "typescript")]
    [InlineData("tsx", "typescript")]
    [InlineData("mts", "typescript")]
    [InlineData("cts", "typescript")]
    [InlineData("sql", "sql")]
    [InlineData("tsql", "sql")]
    [InlineData("mysql", "sql")]
    [InlineData("pgsql", "sql")]
    [InlineData("postgresql", "sql")]
    [InlineData("plsql", "sql")]
    [InlineData("sqlite", "sql")]
    [InlineData("dockerfile", "dockerfile")]
    [InlineData("docker", "dockerfile")]
    [InlineData("containerfile", "dockerfile")]
    [InlineData("diff", "diff")]
    [InlineData("patch", "diff")]
    [InlineData("udiff", "diff")]
    [InlineData("groovy", "groovy")]
    [InlineData("gradle", "groovy")]
    [InlineData("jenkinsfile", "groovy")]
    [InlineData("nginx", "nginx")]
    [InlineData("nginxconf", "nginx")]
    [InlineData("jsonl", "json")]
    [InlineData("ndjson", "json")]
    [InlineData("jsonlines", "json")]
    [InlineData("BASH", "shell")]
    [InlineData("Python", "python")]
    [InlineData(".sh", "shell")]
    [InlineData(".TOML", "toml")]
    [InlineData("  ts ", "typescript")]
    [InlineData(".Dockerfile", "dockerfile")]
    public void CodeHighlighter_Canonical_MapsNewAliases(string language, string expected)
    {
        // Act
        var canonical = CodeHighlighter.Canonical(language);

        // Assert
        Assert.Equal(expected, canonical);
    }

    /// <summary>
    ///     Proves that the names for plain text are not highlighted and not reported: they are the same as an unknown
    ///     language, so that nobody makes them a language by accident.
    /// </summary>
    [Theory]
    [InlineData("console")]
    [InlineData("shell-session")]
    [InlineData("terminal")]
    [InlineData("text")]
    [InlineData("txt")]
    [InlineData("plain")]
    [InlineData("output")]
    [InlineData("log")]
    [InlineData("Console")]
    [InlineData("klingon")]
    public void CodeHighlighter_Canonical_PlainNames_ReturnNull(string language)
    {
        // Act and assert
        Assert.Null(CodeHighlighter.Canonical(language));
        Assert.Null(CodeHighlighter.Tokenize(language, "echo hello $USER"));
    }

    /// <summary>
    ///     Proves that shell scripts get the kinds of their lexical classes: the shebang, comments, variables, options,
    ///     strings, keywords and commands where a command starts, and the body of a here-document.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Bash_FindsLexicalClasses()
    {
        // Arrange
        const string code = "#!/bin/bash\nset -e\necho \"hello $USER\" # greet\nif [ -f x ]; then\n  VAR=$(date)\nfi\n" +
            "y=${VAR:-x} 'a $b'\ncat <<EOF > out.txt\nbody $line\nEOF\ndocker run \\\n  --rm -it image\nls | grep foo\necho a#b done\n";

        // Act
        var kinds = Kinds("bash", code);

        // Assert
        Assert.Contains(("#!/bin/bash", TokenKind.Preprocessor), kinds);
        Assert.Contains(("set", TokenKind.Type), kinds);
        Assert.Contains(("-e", TokenKind.Property), kinds);
        Assert.Contains(("echo", TokenKind.Type), kinds);
        Assert.Contains(("\"hello $USER\"", TokenKind.String), kinds);
        Assert.Contains(("# greet", TokenKind.Comment), kinds);
        Assert.Contains(("if", TokenKind.Keyword), kinds);
        Assert.Contains(("then", TokenKind.Keyword), kinds);
        Assert.Contains(("fi", TokenKind.Keyword), kinds);
        Assert.Contains(("VAR", TokenKind.Variable), kinds);
        Assert.Contains(("date", TokenKind.Type), kinds);
        Assert.Contains(("${VAR:-x}", TokenKind.Variable), kinds);
        Assert.Contains(("'a $b'", TokenKind.String), kinds);
        Assert.Contains(("<<EOF", TokenKind.Preprocessor), kinds);
        Assert.Contains(("body $line", TokenKind.String), kinds);
        Assert.Contains(("EOF", TokenKind.Preprocessor), kinds);
        Assert.Contains(("--rm", TokenKind.Property), kinds);
        Assert.Contains(("-it", TokenKind.Property), kinds);
        Assert.Contains(("grep", TokenKind.Type), kinds);
        Assert.DoesNotContain(kinds, pair => pair.Kind == TokenKind.Comment && pair.Text.Contains("a#b", StringComparison.Ordinal));
        Assert.DoesNotContain(("done", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(("foo", TokenKind.Type), kinds);
    }

    /// <summary>
    ///     Proves that an indented here-document that ends with a tab-indented terminator and a quoted terminator are
    ///     colored as a body, and that the line after it is scanned as shell again.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Bash_HereDocumentBodyEndsAtItsTerminator()
    {
        // Arrange
        const string code = "cat <<-'END'\n\techo not a command\n\tEND\necho after";

        // Act
        var lines = CodeHighlighter.Tokenize("sh", code)!;

        // Assert
        Assert.Contains(lines[0], token => token is { Kind: TokenKind.Preprocessor, Text: "<<-'END'" });
        Assert.All(lines[1], token => Assert.Equal(TokenKind.String, token.Kind));
        Assert.Contains(lines[3], token => token is { Kind: TokenKind.Type, Text: "echo" });
    }

    /// <summary>
    ///     Proves that TOML tables, keys, strings, numbers, dates, constants, arrays, inline tables, and comments get their
    ///     kinds, and that a multi-line string colors every line it covers.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Toml_FindsLexicalClasses()
    {
        // Arrange
        const string code = "# config\ntitle = \"TOML Example\"\n[owner]\nname = 'Tom'\ndob = 1979-05-27T07:32:00-08:00\n[[products]]\n" +
            "sku = 0xDEADBEEF\nratio = 3.14e-2\nok = true\nports = [ 8000, 8001 ]\npoint = { x = 1, y = \"two\" }\nbio = \"\"\"\n" +
            "multi \"quoted\" line\n\"\"\"\nbig = 1_000\n\"quoted key\" = 1\na.b.c = false # end";

        // Act
        var kinds = Kinds("toml", code);
        var lines = CodeHighlighter.Tokenize("toml", code)!;

        // Assert
        Assert.Contains(("# config", TokenKind.Comment), kinds);
        Assert.Contains(("title", TokenKind.Property), kinds);
        Assert.Contains(("=", TokenKind.Punctuation), kinds);
        Assert.Contains(("\"TOML Example\"", TokenKind.String), kinds);
        Assert.Contains(("[owner]", TokenKind.Preprocessor), kinds);
        Assert.Contains(("'Tom'", TokenKind.String), kinds);
        Assert.Contains(("1979-05-27T07:32:00-08:00", TokenKind.Number), kinds);
        Assert.Contains(("[[products]]", TokenKind.Preprocessor), kinds);
        Assert.Contains(("0xDEADBEEF", TokenKind.Number), kinds);
        Assert.Contains(("3.14e-2", TokenKind.Number), kinds);
        Assert.Contains(("true", TokenKind.Keyword), kinds);
        Assert.Contains(("8000", TokenKind.Number), kinds);
        Assert.Contains(("x", TokenKind.Property), kinds);
        Assert.Contains(("\"two\"", TokenKind.String), kinds);
        Assert.Contains(("1_000", TokenKind.Number), kinds);
        Assert.Contains(("\"quoted key\"", TokenKind.Property), kinds);
        Assert.Contains(("a.b.c", TokenKind.Property), kinds);
        Assert.Contains(("false", TokenKind.Keyword), kinds);
        Assert.Contains(("# end", TokenKind.Comment), kinds);
        Assert.All(lines[12], token => Assert.Equal(TokenKind.String, token.Kind));
        Assert.All(lines[13], token => Assert.Equal(TokenKind.String, token.Kind));
        Assert.Equal(TokenKind.Property, lines[14][0].Kind);
    }

    /// <summary>
    ///     Proves that INI sections, keys with an equal sign or a colon, quoted values, constants, numbers, and both kinds of
    ///     comment get their kinds, and that a hash inside a value is not a comment.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Ini_FindsLexicalClasses()
    {
        // Arrange
        const string code = "; comment\n# other\n[section]\nkey = value\nname: \"quoted\" ; trailing\ncount=42\nflag = yes\nurl = http://x.y/z#frag\n";

        // Act
        var kinds = Kinds("ini", code);

        // Assert
        Assert.Contains(("; comment", TokenKind.Comment), kinds);
        Assert.Contains(("# other", TokenKind.Comment), kinds);
        Assert.Contains(("[section]", TokenKind.Preprocessor), kinds);
        Assert.Contains(("key", TokenKind.Property), kinds);
        Assert.Contains(("=", TokenKind.Punctuation), kinds);
        Assert.Contains(("name", TokenKind.Property), kinds);
        Assert.Contains(("\"quoted\"", TokenKind.String), kinds);
        Assert.Contains(("; trailing", TokenKind.Comment), kinds);
        Assert.Contains(("count", TokenKind.Property), kinds);
        Assert.Contains(("42", TokenKind.Number), kinds);
        Assert.Contains(("yes", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(kinds, pair => pair.Kind == TokenKind.Comment && pair.Text.Contains("#frag", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that Markdown headings, emphasis, code, links, lists, quotations, tables, comments, tags, front matter,
    ///     and reference definitions get their kinds, and that fenced code is colored by the language the fence names
    ///     (a string when the language is not known, also inside a fence that is inside a fence).
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Markdown_FindsLexicalClasses()
    {
        // Arrange
        const string code = "---\ntitle: Doc\n---\n# Heading\nSetext\n======\n" +
            "Some *emphasis*, **strong** and `code` with [link](http://x.y) and ![img](a.png).\n- item one\n1. numbered\n> quote\n" +
            "| a | b |\n| --- | --- |\n| 1 | `x` |\n<!-- note -->\n<div class=\"x\">\n" +
            "```csharp\nvar a = 1; // c\n```\n```text\nplain\n```\n````markdown\n```bash\necho hi\n```\n````\n" +
            "[ref]: http://x.y \"Title\"\n\n---\n";

        // Act
        var kinds = Kinds("md", code);

        // Assert
        Assert.Contains(("title", TokenKind.Property), kinds);
        Assert.Contains(("# Heading", TokenKind.Keyword), kinds);
        Assert.Contains(("Setext", TokenKind.Keyword), kinds);
        Assert.Contains(("======", TokenKind.Keyword), kinds);
        Assert.Contains(("*emphasis*", TokenKind.Type), kinds);
        Assert.Contains(("**strong**", TokenKind.Type), kinds);
        Assert.Contains(("`code`", TokenKind.String), kinds);
        Assert.Contains(("[link]", TokenKind.Property), kinds);
        Assert.Contains(("(http://x.y)", TokenKind.String), kinds);
        Assert.Contains(("![img]", TokenKind.Property), kinds);
        Assert.Contains(("(a.png)", TokenKind.String), kinds);
        Assert.Contains(("-", TokenKind.Punctuation), kinds);
        Assert.Contains(("1.", TokenKind.Punctuation), kinds);
        Assert.Contains((">", TokenKind.Punctuation), kinds);
        Assert.Contains(("|", TokenKind.Punctuation), kinds);
        Assert.Contains(("<!-- note -->", TokenKind.Comment), kinds);
        Assert.Contains(("<div class=\"x\">", TokenKind.Tag), kinds);
        Assert.Contains(("```csharp", TokenKind.Preprocessor), kinds);
        Assert.Contains(("var", TokenKind.Keyword), kinds);
        Assert.Contains(("// c", TokenKind.Comment), kinds);
        Assert.Contains(("plain", TokenKind.String), kinds);
        Assert.Contains(("````markdown", TokenKind.Preprocessor), kinds);
        Assert.Contains(("echo", TokenKind.Type), kinds);
        Assert.Contains(("[ref]:", TokenKind.Property), kinds);
        Assert.Contains(("http://x.y \"Title\"", TokenKind.String), kinds);
    }

    /// <summary>
    ///     Proves that a comment, a code span, and an emphasis in Markdown that start on a line and end on another or
    ///     never end are colored as far as they go and do not change the lines after them.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Markdown_MultilineCommentAndTrailingText()
    {
        // Arrange
        const string code = "a <!-- one\ntwo --> *b*\n* not emphasis *\nend";

        // Act
        var lines = CodeHighlighter.Tokenize("markdown", code)!;

        // Assert
        Assert.Equal(TokenKind.Comment, lines[0][^1].Kind);
        Assert.Equal(TokenKind.Comment, lines[1][0].Kind);
        Assert.Contains(lines[1], token => token is { Kind: TokenKind.Type, Text: "*b*" });
        Assert.DoesNotContain(lines[2], token => token.Kind == TokenKind.Type);
    }

    /// <summary>
    ///     Proves that Python keywords, decorators, class names, prefixed and triple-quoted strings (also over lines),
    ///     comments, and numbers with underscores and exponents get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Python_FindsLexicalClasses()
    {
        // Arrange
        const string code = "@decorator.name(1)\nclass Foo(Base):\n    \"\"\"Doc\n    string\"\"\"\n    def method(self, x=1_000):  # c\n" +
            "        s = f\"val {x}\"\n        r = rb'\\d+'\n        t = '''a\nb'''\n        return None if x else 1.5e-3\n";

        // Act
        var kinds = Kinds("py", code);
        var lines = CodeHighlighter.Tokenize("python", code)!;

        // Assert
        Assert.Contains(("@decorator.name", TokenKind.Preprocessor), kinds);
        Assert.Contains(("class", TokenKind.Keyword), kinds);
        Assert.Contains(("Foo", TokenKind.Type), kinds);
        Assert.Contains(("def", TokenKind.Keyword), kinds);
        Assert.Contains(("# c", TokenKind.Comment), kinds);
        Assert.Contains(("f\"val {x}\"", TokenKind.String), kinds);
        Assert.Contains(("rb'\\d+'", TokenKind.String), kinds);
        Assert.Contains(("1_000", TokenKind.Number), kinds);
        Assert.Contains(("1.5e-3", TokenKind.Number), kinds);
        Assert.Contains(("None", TokenKind.Keyword), kinds);
        Assert.Contains(("return", TokenKind.Keyword), kinds);
        Assert.Equal(TokenKind.String, lines[2][^1].Kind);
        Assert.Equal(TokenKind.String, lines[3][0].Kind);
        Assert.Equal(TokenKind.String, lines[7][^1].Kind);
        Assert.Equal(TokenKind.String, lines[8][0].Kind);
        Assert.DoesNotContain(("Base", TokenKind.Type), kinds);
    }

    /// <summary>
    ///     Proves that JavaScript keywords, arrow functions, template literals over several lines, comments, class names,
    ///     and the number forms get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_JavaScript_FindsLexicalClasses()
    {
        // Arrange
        const string code = "// comment\nconst add = (a, b) => a + b;\nfunction greet(name) { return `Hello ${name}\nsecond`; }\n" +
            "class Foo extends Bar { static #x = 0x1F; }\nlet n = 1_000n, s = 'it\\'s', u = undefined;\n/* block\n */\n";

        // Act
        var kinds = Kinds("js", code);
        var lines = CodeHighlighter.Tokenize("javascript", code)!;

        // Assert
        Assert.Contains(("// comment", TokenKind.Comment), kinds);
        Assert.Contains(("const", TokenKind.Keyword), kinds);
        Assert.Contains(("function", TokenKind.Keyword), kinds);
        Assert.Contains(("return", TokenKind.Keyword), kinds);
        Assert.Equal(TokenKind.String, lines[2][^1].Kind);
        Assert.Equal(TokenKind.String, lines[3][0].Kind);
        Assert.Contains(("class", TokenKind.Keyword), kinds);
        Assert.Contains(("Foo", TokenKind.Type), kinds);
        Assert.Contains(("extends", TokenKind.Keyword), kinds);
        Assert.Contains(("Bar", TokenKind.Type), kinds);
        Assert.Contains(("static", TokenKind.Keyword), kinds);
        Assert.Contains(("0x1F", TokenKind.Number), kinds);
        Assert.Contains(("1_000n", TokenKind.Number), kinds);
        Assert.Contains(("'it\\'s'", TokenKind.String), kinds);
        Assert.Contains(("undefined", TokenKind.Keyword), kinds);
        Assert.Equal(TokenKind.Comment, lines[6][0].Kind);
        Assert.Equal(TokenKind.Comment, lines[7][0].Kind);
    }

    /// <summary>
    ///     Proves that TypeScript interfaces, type aliases, enums, generics, primitive types, decorators, and modifiers get
    ///     their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_TypeScript_FindsLexicalClasses()
    {
        // Arrange
        const string code = "interface User<T> { id: number; name?: string }\ntype Id = string | number;\nenum Color { Red, Green }\n" +
            "@Component({ selector: 'app' })\nexport class A implements User<string> { private readonly x: boolean = true; }\n";

        // Act
        var kinds = Kinds("ts", code);

        // Assert
        Assert.Contains(("interface", TokenKind.Keyword), kinds);
        Assert.Contains(("User", TokenKind.Type), kinds);
        Assert.Contains(("number", TokenKind.Type), kinds);
        Assert.Contains(("string", TokenKind.Type), kinds);
        Assert.Contains(("type", TokenKind.Keyword), kinds);
        Assert.Contains(("Id", TokenKind.Type), kinds);
        Assert.Contains(("enum", TokenKind.Keyword), kinds);
        Assert.Contains(("Color", TokenKind.Type), kinds);
        Assert.Contains(("@Component", TokenKind.Preprocessor), kinds);
        Assert.Contains(("'app'", TokenKind.String), kinds);
        Assert.Contains(("export", TokenKind.Keyword), kinds);
        Assert.Contains(("implements", TokenKind.Keyword), kinds);
        Assert.Contains(("private", TokenKind.Keyword), kinds);
        Assert.Contains(("readonly", TokenKind.Keyword), kinds);
        Assert.Contains(("boolean", TokenKind.Type), kinds);
        Assert.Contains(("true", TokenKind.Keyword), kinds);
    }

    /// <summary>
    ///     Proves that SQL keywords in any case, functions and types, strings with a doubled quote, quoted identifiers,
    ///     both kinds of comment, and numbers get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Sql_FindsLexicalClasses()
    {
        // Arrange
        const string code = "-- list users\nSELECT u.id, count(*) AS total\nFROM \"users\" u\nwhere u.name = 'it''s' AND u.age >= 18\n" +
            "/* block\ncomment */\nGROUP BY u.id;\nselect varchar from `t`";

        // Act
        var kinds = Kinds("sql", code);
        var lines = CodeHighlighter.Tokenize("postgresql", code)!;

        // Assert
        Assert.Contains(("-- list users", TokenKind.Comment), kinds);
        Assert.Contains(("SELECT", TokenKind.Keyword), kinds);
        Assert.Contains(("count", TokenKind.Type), kinds);
        Assert.Contains(("AS", TokenKind.Keyword), kinds);
        Assert.Contains(("FROM", TokenKind.Keyword), kinds);
        Assert.Contains(("\"users\"", TokenKind.String), kinds);
        Assert.Contains(("where", TokenKind.Keyword), kinds);
        Assert.Contains(("'it''s'", TokenKind.String), kinds);
        Assert.Contains(("AND", TokenKind.Keyword), kinds);
        Assert.Contains(("18", TokenKind.Number), kinds);
        Assert.Equal(TokenKind.Comment, lines[4][0].Kind);
        Assert.Equal(TokenKind.Comment, lines[5][0].Kind);
        Assert.Contains(("GROUP", TokenKind.Keyword), kinds);
        Assert.Contains(("BY", TokenKind.Keyword), kinds);
        Assert.Contains(("varchar", TokenKind.Type), kinds);
        Assert.Contains(("`t`", TokenKind.String), kinds);
    }

    /// <summary>
    ///     Proves that Dockerfile instructions count only as the first word of a line, that <c>AS</c>, variables, flags,
    ///     strings, the JSON form, and comments get their kinds, and that a hash inside a line and an instruction word on a
    ///     continuation line are not colored as a comment or an instruction.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Dockerfile_FindsLexicalClasses()
    {
        // Arrange
        const string code = "# syntax=docker/dockerfile:1\n# a comment\nFROM node:20 AS build\nENV NODE_ENV=production PATH=\"$PATH:/x\"\n" +
            "RUN apt-get update && \\\n    apt-get install -y --no-install-recommends curl # not a comment\nCOPY --from=build /app /app\n" +
            "run echo ${HOME}\nCMD [\"node\", \"app.js\"]\nEXPOSE 8080/tcp\nARG VERSION\nRUN echo a \\\n    USER b\n";

        // Act
        var kinds = Kinds("dockerfile", code);

        // Assert
        Assert.Contains(("# syntax=docker/dockerfile:1", TokenKind.Preprocessor), kinds);
        Assert.Contains(("# a comment", TokenKind.Comment), kinds);
        Assert.Contains(("FROM", TokenKind.Keyword), kinds);
        Assert.Contains(("AS", TokenKind.Keyword), kinds);
        Assert.Contains(("ENV", TokenKind.Keyword), kinds);
        Assert.Contains(("NODE_ENV", TokenKind.Variable), kinds);
        Assert.Contains(("\"$PATH:/x\"", TokenKind.String), kinds);
        Assert.Contains(("RUN", TokenKind.Keyword), kinds);
        Assert.Contains(("-y", TokenKind.Property), kinds);
        Assert.Contains(("--no-install-recommends", TokenKind.Property), kinds);
        Assert.Contains(("COPY", TokenKind.Keyword), kinds);
        Assert.Contains(("--from", TokenKind.Property), kinds);
        Assert.Contains(("run", TokenKind.Keyword), kinds);
        Assert.Contains(("${HOME}", TokenKind.Variable), kinds);
        Assert.Contains(("[", TokenKind.Punctuation), kinds);
        Assert.Contains(("\"node\"", TokenKind.String), kinds);
        Assert.Contains(("8080", TokenKind.Number), kinds);
        Assert.Contains(("ARG", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(kinds, pair => pair.Kind == TokenKind.Comment && pair.Text.Contains("not a comment", StringComparison.Ordinal));
        Assert.DoesNotContain(("USER", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(("apt-get", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(("EXPOSE8080", TokenKind.Keyword), kinds);
    }

    /// <summary>
    ///     Proves that an instruction word in the middle of a line stays plain.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Dockerfile_KeywordInTheMiddleOfALine_StaysPlain()
    {
        // Act
        var kinds = Kinds("docker", "RUN echo FROM here");

        // Assert
        Assert.Contains(("RUN", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(("FROM", TokenKind.Keyword), kinds);
    }

    /// <summary>
    ///     Proves that the lines of a unified diff get the kinds of their parts: file headers, hunk headers, added and
    ///     removed lines (also a removed line that starts with two dashes), context, and the note about a missing final
    ///     line feed.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Diff_FindsLexicalClasses()
    {
        // Arrange
        const string code = "diff --git a/f.txt b/f.txt\nindex 83db48f..bf2a3c1 100644\n--- a/f.txt\n+++ b/f.txt\n@@ -1,2 +1,2 @@ section\n" +
            " context\n--- removed dashes\n+added\n\\ No newline at end of file\n+snippet line\n-snippet gone";

        // Act
        var kinds = Kinds("patch", code);

        // Assert
        Assert.Contains(("diff --git a/f.txt b/f.txt", TokenKind.Preprocessor), kinds);
        Assert.Contains(("index 83db48f..bf2a3c1 100644", TokenKind.Preprocessor), kinds);
        Assert.Contains(("--- a/f.txt", TokenKind.Preprocessor), kinds);
        Assert.Contains(("+++ b/f.txt", TokenKind.Preprocessor), kinds);
        Assert.Contains(("@@ -1,2 +1,2 @@ section", TokenKind.Property), kinds);
        Assert.Contains(("context", TokenKind.Plain), kinds);
        Assert.Contains(("--- removed dashes", TokenKind.Keyword), kinds);
        Assert.Contains(("+added", TokenKind.Tag), kinds);
        Assert.Contains(("\\ No newline at end of file", TokenKind.Comment), kinds);
        Assert.Contains(("+snippet line", TokenKind.Tag), kinds);
        Assert.Contains(("-snippet gone", TokenKind.Keyword), kinds);
    }

    /// <summary>
    ///     Proves that Groovy keywords, annotations, strings (also triple-quoted ones over lines), comments, and the words of
    ///     a Jenkins pipeline get their kinds.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Groovy_FindsLexicalClasses()
    {
        // Arrange
        const string code = "@Library('shared') _\npipeline {\n  agent any\n  stages {\n    stage('Build') {\n      steps { sh 'make' }\n    }\n  }\n}\n" +
            "def name = \"world ${x}\"\ndef s = '''multi\nline'''\n// comment\n/* block */\nclass Foo implements Bar { }\n";

        // Act
        var kinds = Kinds("jenkinsfile", code);
        var lines = CodeHighlighter.Tokenize("groovy", code)!;

        // Assert
        Assert.Contains(("@Library", TokenKind.Preprocessor), kinds);
        Assert.Contains(("pipeline", TokenKind.Type), kinds);
        Assert.Contains(("agent", TokenKind.Type), kinds);
        Assert.Contains(("stages", TokenKind.Type), kinds);
        Assert.Contains(("stage", TokenKind.Type), kinds);
        Assert.Contains(("steps", TokenKind.Type), kinds);
        Assert.Contains(("sh", TokenKind.Type), kinds);
        Assert.Contains(("'Build'", TokenKind.String), kinds);
        Assert.Contains(("def", TokenKind.Keyword), kinds);
        Assert.Contains(("\"world ${x}\"", TokenKind.String), kinds);
        Assert.Equal(TokenKind.String, lines[10][^1].Kind);
        Assert.Equal(TokenKind.String, lines[11][0].Kind);
        Assert.Contains(("// comment", TokenKind.Comment), kinds);
        Assert.Contains(("/* block */", TokenKind.Comment), kinds);
        Assert.Contains(("Foo", TokenKind.Type), kinds);
        Assert.Contains(("implements", TokenKind.Keyword), kinds);
        Assert.Contains(("Bar", TokenKind.Type), kinds);
    }

    /// <summary>
    ///     Proves that nginx block names, directives at the start of a statement, variables, sizes, constants, and
    ///     comments get their kinds, and that a word inside a statement is not a directive.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_Nginx_FindsLexicalClasses()
    {
        // Arrange
        const string code = "# main\nserver {\n    listen 80;\n    server_name example.com;\n    client_max_body_size 10m;\n    location / {\n" +
            "        proxy_pass http://backend;\n        proxy_set_header Host $host;\n        include mime.types;\n        gzip on;\n    }\n}\n";

        // Act
        var kinds = Kinds("nginx", code);

        // Assert
        Assert.Contains(("# main", TokenKind.Comment), kinds);
        Assert.Contains(("server", TokenKind.Type), kinds);
        Assert.Contains(("{", TokenKind.Punctuation), kinds);
        Assert.Contains(("listen", TokenKind.Keyword), kinds);
        Assert.Contains(("80", TokenKind.Number), kinds);
        Assert.Contains(("server_name", TokenKind.Keyword), kinds);
        Assert.Contains(("10m", TokenKind.Number), kinds);
        Assert.Contains(("location", TokenKind.Type), kinds);
        Assert.Contains(("proxy_pass", TokenKind.Keyword), kinds);
        Assert.Contains(("proxy_set_header", TokenKind.Keyword), kinds);
        Assert.Contains(("$host", TokenKind.Variable), kinds);
        Assert.Contains(("include", TokenKind.Keyword), kinds);
        Assert.Contains(("gzip", TokenKind.Keyword), kinds);
        Assert.Contains(("on", TokenKind.Keyword), kinds);
        Assert.Contains(("}", TokenKind.Punctuation), kinds);
        Assert.DoesNotContain(("Host", TokenKind.Keyword), kinds);
        Assert.DoesNotContain(("backend", TokenKind.Keyword), kinds);
    }

    /// <summary>
    ///     Proves that JSON Lines (one JSON value on each line) tell property names from values on every line.
    /// </summary>
    [Fact]
    public void CodeHighlighter_Tokenize_JsonLines_SeparatesPropertiesFromValuesOnEveryLine()
    {
        // Arrange
        const string code = "{\"id\": 1, \"name\": \"a\"}\n{\"id\": 2, \"name\": \"b\", \"ok\": true}\n[1, null]";

        // Act
        var lines = CodeHighlighter.Tokenize("ndjson", code)!;

        // Assert
        Assert.Equal(3, lines.Count);
        Assert.Contains(lines[0], token => token is { Kind: TokenKind.Property, Text: "\"id\"" });
        Assert.Contains(lines[0], token => token is { Kind: TokenKind.String, Text: "\"a\"" });
        Assert.Contains(lines[1], token => token is { Kind: TokenKind.Property, Text: "\"ok\"" });
        Assert.Contains(lines[1], token => token is { Kind: TokenKind.Keyword, Text: "true" });
        Assert.Contains(lines[1], token => token is { Kind: TokenKind.Number, Text: "2" });
        Assert.Contains(lines[2], token => token is { Kind: TokenKind.Keyword, Text: "null" });
    }

    /// <summary>
    ///     Proves for every language that the tokens of each line, joined, are exactly the text of that line, and that the
    ///     result has one list for each line, for odd input of every kind.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void CodeHighlighter_Tokenize_EveryLanguage_ReproducesEveryLineOfOddInput(string language)
    {
        // Act and assert
        foreach (var code in OddInputs)
        {
            var lines = CodeHighlighter.Tokenize(language, code)!;
            var expected = code.Split('\n');
            Assert.Equal(expected.Length, lines.Count);
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.Equal(expected[i], string.Concat(lines[i].Select(token => token.Text)));
            }
        }
    }

    /// <summary>
    ///     Proves for every language that the same code gives the same tokens every time.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void CodeHighlighter_Tokenize_SameInput_SameTokens(string language)
    {
        // Arrange
        const string Code = "#!/bin/sh\n# c\n[a]\nkey = \"v\" // x\nSELECT 1 FROM t; <<EOF\n- *a* `b`\n@@ -1 +1 @@\n+x\nEOF\n```bash\necho\n```\n";

        // Act
        var first = CodeHighlighter.Tokenize(language, Code)!;
        var second = CodeHighlighter.Tokenize(language, Code)!;

        // Assert
        Assert.Equal(first.Count, second.Count);
        for (var i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i], second[i]);
        }
    }
}
