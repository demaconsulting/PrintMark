package PrintMarkLibrary_CodeHighlighter {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def TokenKind {
        doc /* What a piece of code is, which decides its color. */
        enum Plain;
        enum Keyword;
        enum Type;
        enum String;
        enum Comment;
        enum Number;
        enum Preprocessor;
        enum Property;
        enum Tag;
        enum Variable;
        enum Punctuation;
    }

    attribute def CodeToken {
        doc /* A piece of one line of code and what it is; the text never contains a line feed. */
        attribute text : String;
        attribute kind : TokenKind;
    }

    part def CodeHighlighter {
        doc /* A small, dependency-free tokenizer that cuts code into tokens, line by line, for C#, PowerShell, JSON (and JSON Lines), YAML, XML, shell, TOML, INI, Markdown, Python, JavaScript, TypeScript, SQL, Dockerfile, diff, Groovy, nginx, C, C++, and VHDL. It is deliberately approximate, never fails, and never changes the text; the language is found by name or alias, an unknown language stays plain, and a name is known when it is a language or a name for plain text. */

        // One list of tokens for each line of the code
        attribute lines : CodeToken [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Highlighting/CodeHighlighter.cs",
                "src/DemaConsulting.PrintMark/Highlighting/CodeToken.cs",
                "src/DemaConsulting.PrintMark/Highlighting/ConfigScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/DiffScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/GenericScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/GenericScanner.Dialects.cs",
                "src/DemaConsulting.PrintMark/Highlighting/Languages.cs",
                "src/DemaConsulting.PrintMark/Highlighting/Languages.Scripting.cs",
                "src/DemaConsulting.PrintMark/Highlighting/Languages.Systems.cs",
                "src/DemaConsulting.PrintMark/Highlighting/MarkdownScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/XmlScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/YamlScanner.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Highlighting/CodeHighlighterLanguageTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Highlighting/CodeHighlighterSystemsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Highlighting/CodeHighlighterTests.cs");
            designFiles = ("docs/design/print-mark-library/code-highlighter.md");
            verificationFiles = ("docs/verification/print-mark-library/code-highlighter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/code-highlighter.yaml");
        }
    }
}
