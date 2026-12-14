package PrintMarkLibrary_LayoutSubsystem {
    public import PrintMarkLibrary_FontLibrary::*;
    public import PrintMarkLibrary_LineBreaker::*;
    public import PrintMarkLibrary_BlockLayouter::*;
    public import PrintMarkLibrary_Paginator::*;
    public import PrintMarkLibrary_PageLayout::*;
    private import SoftwareItemMetadata::*;

    part def LayoutSubsystem {
        doc /* Turns a document and a theme into pages of positioned content: measures text with the bundled fonts, breaks it into lines, arranges every kind of block, splits the result over pages, and adds the running header and footer. Its result, the page layout, is the contract with the renderer. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/layout.md");
            verificationFiles = ("docs/verification/print-mark-library/layout.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout.yaml");
        }

        part fontLibrary : FontLibrary;
        part lineBreaker : LineBreaker;
        part blockLayouter : BlockLayouter;
        part paginator : Paginator;
        part pageLayout : PageLayout;
    }
}
