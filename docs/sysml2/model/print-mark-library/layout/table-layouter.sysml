package PrintMarkLibrary_TableLayouter {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def CellMeasure {
        doc /* A measured table cell: where it starts, how many columns it spans, and how narrow and how wide it can be, padding included. */
        attribute column : Integer;
        attribute span : Integer;
        attribute min : Real;
        attribute max : Real;
        // The narrowest width when every token breaks at its natural points; the narrowest width when it is not given
        attribute hardMin : Real [0..1];
        // The narrowest width when only the tokens longer than 20 characters break at their natural points and short
        // tokens such as REQ-001 stay whole; the narrowest width when it is not given
        attribute softMin : Real [0..1];
    }

    part def TableLayouter {
        doc /* Decides how wide the columns of a table are, as pure arithmetic: the narrowest, widest, soft, and hard width of every column from its cells, and the widths that fit the table from those or from the relative widths the source gave, so that columns of short tokens keep their whole width and the columns of long tokens give up width first. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/TableLayouter.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterTokenTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/table-layouter.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/table-layouter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/table-layouter.yaml");
        }

        // The unit is pure arithmetic on numbers handed in by its caller and depends on no other item
    }
}
