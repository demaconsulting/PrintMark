package PrintMarkLibrary_BlockLayouter {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def RowItem {
        doc /* Marker for everything that can be placed inside a FlowRow, positioned relative to the content area and the top of the row. */
    }

    attribute def RowText :> RowItem {
        doc /* One line of text inside a row. */
        attribute x : Real;
        attribute top : Real;
        attribute height : Real;
        attribute baseline : Real;
        attribute line : PrintMarkLibrary_LineBreaker::TextLine;
        attribute node : PrintMarkLibrary_PageLayout::StructureNode;
    }

    attribute def RowFill :> RowItem {
        doc /* A filled rectangle spanning the full height of its row (a code panel or a quotation bar). */
        attribute x : Real;
        attribute width : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute joinsPrevious : Boolean;
    }

    attribute def RowRule :> RowItem {
        doc /* A horizontal rule filling its row. */
        attribute x : Real;
        attribute width : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
    }

    attribute def FlowRow {
        doc /* The smallest piece of vertical flow: one line of a block, with the space above it and the rules for where a page may break around it. */
        attribute gapBefore : Real;
        attribute height : Real;
        attribute items : RowItem [0..*];
        attribute keepWithNext : Boolean;
        attribute groupLine : Integer;
        attribute groupLineCount : Integer;
    }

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
