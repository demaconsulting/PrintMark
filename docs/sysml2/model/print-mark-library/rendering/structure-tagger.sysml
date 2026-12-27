package PrintMarkLibrary_StructureTagger {
    private import SoftwareItemMetadata::*;

    part def StructureTagger {
        doc /* Builds the logical structure of the tagged PDF file: maps the structure elements of layout to standard structure types (headings by outline depth; tables with head, body, rows, and cells; figures; formulas, inside the element of their text (also inside a link), with the TeX text as alternative and replacement text; tables of contents; note boxes), marks header cells and spanning cells and figures with their details, keeps the elements open exactly as long as the drawn content needs them (a table cell that is left stays open until its row is closed, so a row that a page break cuts keeps one cell for each column), counts the columns of the rows it writes so that the tables whose rows differ can be named, and attaches the clickable areas of links (to addresses and to places inside the document) to their elements. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Rendering/StructureTagger.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Rendering/StructureTaggerTests.cs");
            designFiles = ("docs/design/print-mark-library/rendering/structure-tagger.md");
            verificationFiles = ("docs/verification/print-mark-library/rendering/structure-tagger.md");
            requirementFiles = ("docs/reqstream/print-mark-library/rendering/structure-tagger.yaml");
        }

        // The structure nodes come from the page layout; the elements, marked content, and annotations are PdfKit's
        dependency StructureTagger to PrintMarkLibrary_PageLayout::PageLayout;
        dependency StructureTagger to SharedPackages::PdfKit;
    }
}
