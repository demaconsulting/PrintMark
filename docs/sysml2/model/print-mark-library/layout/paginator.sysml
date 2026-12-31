package PrintMarkLibrary_Paginator {
    private import SoftwareItemMetadata::*;

    part def Paginator {
        doc /* The entry point of the layout subsystem: lays out the parts of a document with the page template of each part, splits the rows over pages with keep-with-next and widow and orphan control, starts parts on the pages their start rules ask for (with blank pages), inserts the continuation pages that carry the signers that do not fit the box of a signatories layer (each of them starts with the continued title of the layer, and carries the rows in the box of the layer: at its width less its padding, at its left edge plus the padding, inside the border of the layer or its continuation border, with the title inside the box or above it as the layer says), numbers the pages in runs and gives the page labels, places the rows and the link rectangles, adds the header, footer, and layers of the template, gives the destinations and bookmarks (a heading marked as unlisted is left out of the contents only), settles the page numbers of generated parts, and returns the page layout with the diagnostics (a diagnostic is dropped only when it is the same as an earlier one in severity, code, message, source, and line, so that the problem of the running furniture that is found on every page is reported once and the same problem at several places of the content is reported for each place). It takes the cancellation token and the progress sink of the compilation: the token is checked before each run of the layout, each part, and each page, the start of each part and each page is reported, and a cancelled layout ends with an OperationCanceledException and no layout. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/Paginator.cs",
                "src/DemaConsulting.PrintMark/Layout/Paginator.Notes.cs",
                "src/DemaConsulting.PrintMark/Layout/Paginator.Continuation.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorFlowTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorFootnoteTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorCrossReferenceTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorDiagnosticsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorSignatoryTitleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorSignatoryContinuationBoxTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorSignatoryTitleGapTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorSignatoryEmptyRowsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FieldTemplateLocationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterMathContextTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/layout/paginator.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/paginator.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/paginator.yaml");
        }

        // The rows come from the block layouter (also for generated parts and signatory parts), the faces of the
        // running text from the font library, the result types from the page layout, the numbers of the pages from the
        // page numbering, the decoration of the page from the page layer painter, the geometry and slots from the page
        // template and the theme, the parts and runs from the project file, the field values from the document metadata,
        // the pictures of layers from the image library, the signers from the signatory model, and the document and
        // diagnostics from the model
        dependency Paginator to PrintMarkLibrary_BlockLayouter::BlockLayouter;
        dependency Paginator to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency Paginator to PrintMarkLibrary_PageLayout::PageLayout;
        dependency Paginator to PrintMarkLibrary_PageNumbering::PageNumbering;
        dependency Paginator to PrintMarkLibrary_PageLayerPainter::PageLayerPainter;
        dependency Paginator to PrintMarkLibrary_PageTemplate::PageTemplate;
        dependency Paginator to PrintMarkLibrary_Theme::Theme;
        dependency Paginator to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency Paginator to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency Paginator to PrintMarkLibrary_ImageLibrary::ImageLibrary;
        dependency Paginator to PrintMarkLibrary_SignatoryModel::SignatoryModel;
        dependency Paginator to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency Paginator to PrintMarkLibrary_Compiler::Compiler;
    }
}
