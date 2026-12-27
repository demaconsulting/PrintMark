package PrintMarkLibrary_RenderingSubsystem {
    public import PrintMarkLibrary_PdfRenderer::*;
    public import PrintMarkLibrary_StructureTagger::*;
    public import PrintMarkLibrary_VectorPainter::*;
    private import SoftwareItemMetadata::*;

    part def RenderingSubsystem {
        doc /* Turns the pages of positioned content that layout produced into a tagged PDF file: draws the pages (each with its own size) and the text (also kerned), draws the vector drawings of diagrams and SVG pictures as paths and real text, records the structure of the document as tags (including tables, figures, and tables of contents), makes links clickable, writes bookmarks, named destinations, and page labels, marks page decoration as artifacts, embeds the fonts, attachments, and signature fields, identifies the file as PDF/A-3 when asked, writes the metadata, and gives reproducible output. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingSubsystemTests.Markdown.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingSubsystemTests.Tokens.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingSubsystemTests.TableRows.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureVectorRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/rendering.md");
            verificationFiles = ("docs/verification/print-mark-library/rendering.md");
            requirementFiles = ("docs/reqstream/print-mark-library/rendering.yaml");
        }

        part pdfRenderer : PdfRenderer;
        part structureTagger : StructureTagger;
        part vectorPainter : VectorPainter;
    }
}
