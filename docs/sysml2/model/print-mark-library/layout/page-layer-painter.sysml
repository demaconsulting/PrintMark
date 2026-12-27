package PrintMarkLibrary_PageLayerPainter {
    private import SoftwareItemMetadata::*;

    part def PageLayerPainter {
        doc /* Turns the layers of a page template (rectangles, rules, images, text, watermarks, signatory blocks) into decoration placed behind or in front of the content of a page, and the header and footer rows of the template (cells, rules, fields) into placed running text; selects layers by side and condition, plans which signers fit the box of a signatories layer (a box without a height takes the height of the signers it keeps within the content area, or its greatest height) and hands the others on to the paginator, resolves the box and the border that the continuation pages of such a layer carry, places a layer against the actual edge of another layer of its template (below its bottom, above its top), decodes the pictures of image layers like those of figures, reports missing pictures, text that does not fit or has no box, and characters that cannot be shown, shares the width of a row between its cells, leaves the row and the rule out of a page whose first-page row is switched off, and keeps the decoration outside the structure of the document. Its source also holds the field values of a page (the late fields) and the painters of the header and footer rows. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/PageLayerPainter.cs",
                "src/DemaConsulting.PrintMark/Layout/PageLayerPainter.Edges.cs",
                "src/DemaConsulting.PrintMark/Layout/LayerPainters.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/PageLayerPainterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PageLayerTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SignatoriesLayerTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SignatoriesLayerBoxTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorSignatoryContinuationBoxTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorSignatoryEmptyRowsTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/page-layer-painter.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/page-layer-painter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/page-layer-painter.yaml");
        }

        // The layers, slots, and rules are those of the page template; boxes are resolved by the box arithmetic; text is
        // wrapped by the line breaker, measured with the font library, made showable and laid out as signatory rows by
        // the block layouter and the signatory model, filled with fields by the field template and the document
        // metadata, and pictures come from the image library; the result types are those of the page layout and the
        // diagnostics those of the compiler. The signatory rows are placed with the row placement of the paginator,
        // which the paginator itself calls, so that dependency is stated by qualified name only
        dependency PageLayerPainter to PrintMarkLibrary_PageTemplate::PageTemplate;
        dependency PageLayerPainter to PrintMarkLibrary_BoxMath::BoxMath;
        dependency PageLayerPainter to PrintMarkLibrary_LineBreaker::LineBreaker;
        dependency PageLayerPainter to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency PageLayerPainter to PrintMarkLibrary_BlockLayouter::BlockLayouter;
        dependency PageLayerPainter to PrintMarkLibrary_SignatoryModel::SignatoryModel;
        dependency PageLayerPainter to PrintMarkLibrary_FieldTemplate::FieldTemplate;
        dependency PageLayerPainter to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency PageLayerPainter to PrintMarkLibrary_ImageLibrary::ImageLibrary;
        dependency PageLayerPainter to PrintMarkLibrary_PageLayout::PageLayout;
        dependency PageLayerPainter to PrintMarkLibrary_Theme::Theme;
        dependency PageLayerPainter to PrintMarkLibrary_Compiler::Compiler;
        dependency PageLayerPainter to PrintMarkLibrary_Paginator::Paginator;
    }
}
