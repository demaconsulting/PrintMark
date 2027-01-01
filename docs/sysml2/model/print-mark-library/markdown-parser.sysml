package PrintMarkLibrary_MarkdownParser {
    private import SoftwareItemMetadata::*;

    part def MarkdownParser {
        doc /* Turns Markdown sources into the document model with Markdig (tables, with column widths from the dashes of the separator row only when they differ, figures, diagrams, code fence options, admonitions, and links between the files of a document included), replacing unsupported constructs by readable text and reporting them as diagnostics (the HTML tag wbr is not unsupported: it becomes the zero-width space, a break hint, without a diagnostic, and the soft hyphen entity becomes U+00AD; both stay literal in a backtick code span; the paired HTML tags sup, sub, del, s, and strike are drawn as superscript, subscript, and strikethrough, like ^x^, ~x~, and ~~x~~, and are reported only when a tag has no partner; a square bracket that starts no link is a literal bracket, also when a link follows, without a diagnostic); in strict mode every link that cannot be resolved is an error. Heading identifiers and anchors come from one algorithm (the GitHub slug of AnchorSlug). It reads the Pandoc constructs that Markdown lacks: the styles of fancy lists (from the PandocPreprocessor), heading attributes, page breaks, line blocks, bracketed spans with attributes, simple, headerless, and multiline tables, and local pictures inside the text of a paragraph (inline images, with the size of the attributes after them; an image that cannot be drawn is its alternative text and an error in strict mode). It keeps the options of a picture (theme, scale, size, background, parameters) that follow an image or a diagram fence for CanvasNet and reports an attribute that nothing reads (PM0044, an error in strict mode). It reads TeX math with the Pandoc rules of tex_math_dollars ($...$ inline, with the rules that keep prices as text, and $$...$$ display, with an optional {#eq:label} that numbers the equation), as inline math and as display equations that split their paragraph into blocks, never inside code, wherever text is read (a heading, a table cell, a caption, a definition term, a link), and as plain text when the metadata switch canvasnet-math is false. It shows the file that a fenced code block names with include="path" (relative to the folder of the Markdown file, read through the include reader and so through the file scope of the caller) as a listing with the options of the fence, never parses it and never follows an include inside it, reports a body of the fence, a file that is missing or refused, a bad or out-of-range lines, and an unknown language as PM0053 (an error in strict mode), reports an included file that is not valid UTF-8 text as PM0055 at the fence (an error in strict mode) and one converted from UTF-16 or UTF-32 as PM0056, and makes the one block of a source that holds the lines of a listing or a picture without reading its text as Markdown. It takes the cancellation token of the compilation and checks it before each source is parsed and converted, so a cancelled parse ends with an OperationCanceledException and no result. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/MarkdownParser.cs",
                "src/DemaConsulting.PrintMark/MarkdownParser.Pandoc.cs",
                "src/DemaConsulting.PrintMark/MarkdownParser.Include.cs",
                "src/DemaConsulting.PrintMark/IncludeReader.cs",
                "src/DemaConsulting.PrintMark/PandocSyntax.cs",
                "src/DemaConsulting.PrintMark/TexMathSyntax.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserHintTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserPandocTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserPandocTableTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserTableTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserFigureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserSyntaxTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserFootnoteTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserCrossReferenceTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserBraceDiagramTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserPictureFragmentTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserPictureAttributesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserMathTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserIncludeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/MarkdownParserDocumentWideLinkTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/AnchorSlugAttributeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/MarkdownParserLinkTests.cs",
                "test/DemaConsulting.PrintMark.Tests/MarkdownParserCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs",
                "test/DemaConsulting.PrintMark.Tests/CodeBlockTests.cs");
            designFiles = ("docs/design/print-mark-library/markdown-parser.md");
            verificationFiles = ("docs/verification/print-mark-library/markdown-parser.md");
            requirementFiles = ("docs/reqstream/print-mark-library/markdown-parser.yaml");
        }

        // The parser builds the document model and its diagnostics, delegates Markdown syntax to Markdig, takes the
        // anchors of headings and the lookup of link targets from the navigation units, and resolves the path of a link
        // with the path rules of the project file
        dependency MarkdownParser to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency MarkdownParser to PrintMarkLibrary_PandocPreprocessor::PandocPreprocessor;
        dependency MarkdownParser to PrintMarkLibrary_AnchorSlug::AnchorSlug;
        dependency MarkdownParser to PrintMarkLibrary_LinkTargets::LinkTargets;
        dependency MarkdownParser to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency MarkdownParser to PrintMarkLibrary_CodeHighlighter::CodeHighlighter;
        dependency MarkdownParser to OtsDependencies::Markdig;
    }
}
