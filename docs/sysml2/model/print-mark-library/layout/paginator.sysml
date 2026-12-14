package PrintMarkLibrary_Paginator {
    private import SoftwareItemMetadata::*;

    part def Paginator {
        doc /* The entry point of the layout subsystem: splits the rows of a document over pages with keep-with-next and widow and orphan control, places them, adds link rectangles and the running header and footer, and returns the page layout with the diagnostics. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/Paginator.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/PaginatorTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/paginator.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/paginator.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/paginator.yaml");
        }

        // The rows come from the block layouter, the faces of the running text from the font library, the result types
        // from the page layout, the page geometry from the theme, and the document and diagnostics from the model
        dependency Paginator to PrintMarkLibrary_BlockLayouter::BlockLayouter;
        dependency Paginator to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency Paginator to PrintMarkLibrary_PageLayout::PageLayout;
        dependency Paginator to PrintMarkLibrary_Theme::Theme;
        dependency Paginator to PrintMarkLibrary_DocumentModel::DocumentModel;
    }
}
