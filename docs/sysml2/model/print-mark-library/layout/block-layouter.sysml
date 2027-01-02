package PrintMarkLibrary_BlockLayouter {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def RowItem {
        doc /* Marker for everything that can be placed inside a FlowRow, positioned relative to the content area and the top of the row. */
    }

    attribute def RowText :> RowItem {
        doc /* One line of text inside a row; decoration text (line numbers, invisible anchors) is drawn but is not part of the structure. */
        attribute x : Real;
        attribute top : Real;
        attribute height : Real;
        attribute baseline : Real;
        attribute line : PrintMarkLibrary_LineBreaker::TextLine;
        attribute node : PrintMarkLibrary_PageLayout::StructureNode;
        attribute decoration : Boolean;
    }

    attribute def RowFill :> RowItem {
        doc /* A filled rectangle spanning the full height of its row (a code panel, a quotation bar, an admonition fill, or a table fill). */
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

    attribute def RowBox :> RowItem {
        doc /* A filled box at a position inside its row (a table line, an admonition border, or a signature line). */
        attribute x : Real;
        attribute top : Real;
        attribute width : Real;
        attribute height : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
    }

    attribute def RowStem :> RowItem {
        doc /* A vertical hairline of a row from the top of the row to a stated depth, which can also cover the space above the row (the drawn connector of a table of contents). */
        attribute x : Real;
        attribute width : Real;
        // Distance of the lower end from the top of the row
        attribute bottom : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute joinsPrevious : Boolean;
    }

    attribute def RowImage :> RowItem {
        doc /* A picture placed in its row, with the figure element it belongs to (none for decoration). Its art is either the pixel image (which belongs to PdfKit and is not modeled) or a vector drawing; the size is the same for both. */
        attribute x : Real;
        attribute top : Real;
        attribute width : Real;
        attribute height : Real;
        attribute node : PrintMarkLibrary_PageLayout::StructureNode [0..1];
        attribute drawing : PrintMarkLibrary_SvgTranslator::VectorDrawing [0..1];
    }

    attribute def RowCellAnchor :> RowItem {
        doc /* A table cell that has to exist in the structure from the first line of its row: an empty cell, or a cell whose text starts lower (a short cell of a middle or bottom aligned row). */
        attribute x : Real;
        attribute width : Real;
        attribute node : PrintMarkLibrary_PageLayout::StructureNode;
    }

    attribute def RowSignatureField :> RowItem {
        doc /* An empty PDF signature field above a signature line, with the name it is written under. */
        attribute x : Real;
        attribute top : Real;
        attribute width : Real;
        attribute height : Real;
        attribute fieldName : String;
        attribute node : PrintMarkLibrary_PageLayout::StructureNode;
    }

    attribute def HeadingMark {
        doc /* A heading as the page furniture sees it: its written level, its text without number, and its section number. */
        attribute level : Integer;
        attribute headingText : String;
        attribute number : String [0..1];
    }

    attribute def NavMark {
        doc /* A destination that starts at a row (a heading or the caption of a table or figure), for links, bookmarks, and lists. */
        attribute kind : String;
        attribute dest : String;
        attribute label : String;
        attribute navText : String;
        attribute depth : Integer;
        // Whether the heading is an appendix or part of one: its label is a letter ("Appendix A", "A.1")
        attribute isAppendix : Boolean;
        // Whether a table of contents lists the heading (false for a heading written with {.unlisted})
        attribute listed : Boolean;
    }

    attribute def HeadingNumber {
        doc /* The number of a heading as the layout wrote it, which the table of contents, the bookmarks, and a registry of cross-reference labels read: the text the heading prints, the plain number without the appendix prefix, and whether it is an appendix. */
        attribute text : String;
        attribute plain : String;
        attribute isAppendix : Boolean;
    }

    attribute def LabelEntry {
        doc /* A target that a numbered cross-reference can name, registered where its number is made (a figure, table, listing, heading, or numbered display equation): the kind, the name without its prefix, the number a reference writes (empty when the target printed none), the destination links go to, the title, whether it is an appendix, its depth, and its place in the source. */
        attribute kind : String;
        attribute name : String;
        attribute number : String;
        attribute destination : String [0..1];
        attribute title : String;
        attribute isAppendix : Boolean;
        attribute depth : Integer;
    }

    attribute def FlowRow {
        doc /* The smallest piece of vertical flow: one line of a block, with the space above it and the rules for where a page may break around it. */
        attribute gapBefore : Real;
        // The space kept above the row when it is the first row of a page (keep-space-at-top); 0 drops the space there
        attribute topSpace : Real;
        attribute height : Real;
        attribute items : RowItem [0..*];
        attribute keepWithNext : Boolean;
        attribute groupLine : Integer;
        attribute groupLineCount : Integer;
        attribute mark : HeadingMark [0..1];
        attribute nav : NavMark [0..1];
        attribute startsPage : Boolean;
        attribute isTableHeader : Boolean;
        attribute artifact : Boolean;
    }

    part def BlockLayouter {
        doc /* Turns the blocks of a document into rows (lines of text, panels, bars, lines, pictures, and rules with spacing and page-break rules) in reading order, positioned horizontally, tied to their structure elements, without knowing where the pages end: text, headings (also unnumbered and unlisted ones), lists (with the markers of every numbering, and task boxes), definition lists, footnotes at the bottom of the page, numbered cross-references, page breaks (the next row starts a page), quotations, code, admonitions, tables, figures (with their picture as pixels or as a vector drawing at the same size, and an informational diagnostic when a picture could not be a vector drawing), pictures inside the text of a paragraph (drawn on the line, in the order of the sentence), the signatory blocks of a part or a cover (with a rest request for the signers that did not fit a box, a continued marker on repeated headings, group headings that a theme or a group can hide so that no heading, repeated heading, or continued marker is drawn for them, and the row fields group, index, and n in the stacked layout, with widths on text fields and gaps (such as {group:60pt} and {gap:60pt}) that lay a row out in columns so that signing lines start at the same place whatever the text, with text that wraps inside its width and is never cut, with a report of a malformed width and of a row field that nothing defines), TeX math (inline equations drawn as vector graphics on the baseline of their line, at the size of the text of their place, in a paragraph, a list item, a heading, a table cell, a caption, a definition term, link text, and the entries of the table of contents and the lists, whose row grows up and down to hold them, with the text of the cells of a table row on one baseline; display equations on a row of their own, centered, with a number at the right edge and a cross-reference label when they have a label; a display equation that cannot be a block is set as inline math; an equation that cannot be drawn is written as its TeX source and reported as PM0045; the plain texts of math, such as the mark of a heading and the title of a label, are its TeX source and are not reported), and the table of contents and lists of figures and tables, whose entries draw the math of their titles. The row types are part of this unit, and so are the label registry, the label and reference types, and the reference formatter (CrossReferences.cs), which only one layouter instance uses and which have no requirements apart from the cross-reference behavior of the layouter (they are not units of their own). The layouter takes the cancellation token of the compilation and checks it at the start of every block, so a part of many blocks stops at the next block with an OperationCanceledException. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Appendices.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Code.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.CrossReferences.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Definitions.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Figures.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Footnotes.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.InlineImages.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.ListMarkers.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Math.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.PageBreaks.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Signatories.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Tables.cs",
                "src/DemaConsulting.PrintMark/Layout/BlockLayouter.Toc.cs",
                "src/DemaConsulting.PrintMark/Layout/CrossReferences.cs",
                "src/DemaConsulting.PrintMark/Layout/FlowRow.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterAppendixTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/CrossReferenceTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterFigureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterDefinitionTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterFootnoteTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterInlineImageTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterMathTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterMathContextTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterPictureOptionsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterPandocTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterSignatoryTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterSignatoryHeadingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterSignatoryWidthTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterSignatoryAlignTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterSignatoryLineBreakTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterEmptyRowsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterTitleStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterTableAlignTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableRowSplitStructureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterHeadingSuffixTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterThemeFallbackTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/BlockLayouterHostFallbackTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterTokenTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterLadderTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PaginatorCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs",
                "test/DemaConsulting.PrintMark.Tests/CodeBlockTests.cs");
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

        // Tables and signer tables get their column widths from the table layouter, figures their pictures (the faces
        // of the font library show the text of a vector picture) from the image library, signatory blocks their
        // numbered signers from the signatory model, and code blocks their tokens from the code highlighter
        dependency BlockLayouter to PrintMarkLibrary_TableLayouter::TableLayouter;
        dependency BlockLayouter to PrintMarkLibrary_ImageLibrary::ImageLibrary;
        dependency BlockLayouter to PrintMarkLibrary_SignatoryModel::SignatoryModel;

        // The vector drawing and the measures of an equation come from the math renderer
        dependency BlockLayouter to PrintMarkLibrary_MathRenderer::MathRenderer;
        dependency BlockLayouter to PrintMarkLibrary_CodeHighlighter::CodeHighlighter;

        // The empty text of a signatory group is a field template, and a generated part is asked for by its part kind
        dependency BlockLayouter to PrintMarkLibrary_FieldTemplate::FieldTemplate;
        dependency BlockLayouter to PrintMarkLibrary_ProjectFile::ProjectFile;
    }
}
