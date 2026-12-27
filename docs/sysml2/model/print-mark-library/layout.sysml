package PrintMarkLibrary_LayoutSubsystem {
    public import PrintMarkLibrary_FontLibrary::*;
    public import PrintMarkLibrary_LineBreaker::*;
    public import PrintMarkLibrary_BlockLayouter::*;
    public import PrintMarkLibrary_TableLayouter::*;
    public import PrintMarkLibrary_ImageLibrary::*;
    public import PrintMarkLibrary_MathRenderer::*;
    public import PrintMarkLibrary_SignatoryModel::*;
    public import PrintMarkLibrary_Paginator::*;
    public import PrintMarkLibrary_PageLayout::*;
    public import PrintMarkLibrary_PageNumbering::*;
    public import PrintMarkLibrary_PageLayerPainter::*;
    public import PrintMarkLibrary_BoxMath::*;
    public import PrintMarkLibrary_SvgTranslator::*;
    private import SoftwareItemMetadata::*;

    part def LayoutSubsystem {
        doc /* Turns the parts of a document and a theme into pages of positioned content: measures text with the fonts of the font packages and the custom fonts, breaks it into lines, arranges every kind of block (text, lists, quotations, code, tables, pictures and figures, equations with their numbers, signatory blocks, tables of contents), draws diagrams, SVG pictures, and TeX math as vector drawings of paths and text where that is exact and as pixels otherwise, splits the result over pages by the page templates of the theme with start rules, blank pages, and numbering runs, adds the running header and footer and the decoration layers, and gives the places that bookmarks and links jump to. Its result, the page layout, is the contract with the renderer. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.Text.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.Markdown.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.Tokens.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.Appendices.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.CrossReferences.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.Signatories.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.FallbackFonts.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemTests.Weights.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutSubsystemContentTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableRowSplitStructureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureVectorRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureWideLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TablePaginationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LayoutTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/layout.md");
            verificationFiles = ("docs/verification/print-mark-library/layout.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout.yaml");
        }

        part fontLibrary : FontLibrary;
        part lineBreaker : LineBreaker;
        part blockLayouter : BlockLayouter;
        part tableLayouter : TableLayouter;
        part imageLibrary : ImageLibrary;
        part mathRenderer : MathRenderer;
        part svgTranslator : SvgTranslator;
        part signatoryModel : SignatoryModel;
        part paginator : Paginator;
        part pageLayout : PageLayout;
        part pageNumbering : PageNumbering;
        part pageLayerPainter : PageLayerPainter;
        part boxMath : BoxMath;
    }
}
