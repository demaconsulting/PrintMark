package PrintMarkLibrary_BlockLayouter {
    private import SoftwareItemMetadata::*;

    part def BlockLayouter {
        doc /* Turns the blocks of a document into rows (lines of text, panels, bars, and rules with spacing and page-break rules) in reading order, positioned horizontally, tied to their structure elements, without knowing where the pages end. The row types are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.cs",
                "src/DemaConsulting.PrintMark/Layout/FlowRow.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/block-layouter.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/block-layouter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/block-layouter.yaml");
        }

        // Lines come from the line breaker, faces from the font library, structure elements from the page layout
        // types, styles from the theme, and the blocks to lay out and the diagnostics from the document model
        dependency BlockLayouter to PrintMarkLibrary_LineBreaker::LineBreaker;
        dependency BlockLayouter to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency BlockLayouter to PrintMarkLibrary_PageLayout::PageLayout;
        dependency BlockLayouter to PrintMarkLibrary_Theme::Theme;
        dependency BlockLayouter to PrintMarkLibrary_DocumentModel::DocumentModel;
    }
}
