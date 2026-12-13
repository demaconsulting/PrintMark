package PrintMarkLibrary_MarkdownParser {
    private import SoftwareItemMetadata::*;

    part def MarkdownParser {
        doc /* Turns Markdown sources into the document model with Markdig, replacing unsupported constructs by readable text and reporting them as diagnostics. The public MarkdownSource input type is part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/MarkdownParser.cs", "src/DemaConsulting.PrintMark/MarkdownSource.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/MarkdownParserTests.cs");
            designFiles = ("docs/design/print-mark-library/markdown-parser.md");
            verificationFiles = ("docs/verification/print-mark-library/markdown-parser.md");
            requirementFiles = ("docs/reqstream/print-mark-library/markdown-parser.yaml");
        }

        // The parser builds the document model and its diagnostics, and delegates Markdown syntax to Markdig
        dependency MarkdownParser to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency MarkdownParser to OtsDependencies::Markdig;
    }
}
