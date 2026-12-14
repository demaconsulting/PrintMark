package PrintMarkLibrary_RenderingSubsystem {
    public import PrintMarkLibrary_PdfRenderer::*;
    public import PrintMarkLibrary_StructureTagger::*;
    private import SoftwareItemMetadata::*;

    part def RenderingSubsystem {
        doc /* Turns the pages of positioned content that layout produced into a tagged PDF file: draws the pages, records the structure of the document as tags, makes links clickable, marks page decoration as artifacts, embeds the fonts, writes the metadata, and gives reproducible output. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/RenderingTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/rendering.md");
            verificationFiles = ("docs/verification/print-mark-library/rendering.md");
            requirementFiles = ("docs/reqstream/print-mark-library/rendering.yaml");
        }

        part pdfRenderer : PdfRenderer;
        part structureTagger : StructureTagger;
    }
}
