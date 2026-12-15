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
        doc /* A small, dependency-free tokenizer that cuts code into tokens, line by line, for C#, PowerShell, JSON, YAML, and XML. It is deliberately approximate, never fails, and never changes the text; the language is found by name or alias, and an unknown language stays plain. */

        // One list of tokens for each line of the code
        attribute lines : CodeToken [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Highlighting/CodeHighlighter.cs",
                "src/DemaConsulting.PrintMark/Highlighting/CodeToken.cs",
                "src/DemaConsulting.PrintMark/Highlighting/GenericScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/Languages.cs",
                "src/DemaConsulting.PrintMark/Highlighting/XmlScanner.cs",
                "src/DemaConsulting.PrintMark/Highlighting/YamlScanner.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Highlighting/CodeHighlighterTests.cs");
            designFiles = ("docs/design/print-mark-library/code-highlighter.md");
            verificationFiles = ("docs/verification/print-mark-library/code-highlighter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/code-highlighter.yaml");
        }
    }
}
