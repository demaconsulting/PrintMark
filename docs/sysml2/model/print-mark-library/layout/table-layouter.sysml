package PrintMarkLibrary_TableLayouter {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def CellMeasure {
        doc /* A measured table cell: where it starts, how many columns it spans, and how narrow at each rung of the break ladder and how wide it can be, padding included. */
        attribute column : Integer;
        attribute span : Integer;
        // The narrowest width when every word is whole (rung 1)
        attribute min : Real;
        attribute max : Real;
        // The narrowest width when the pieces between the break hints of the author are the units (rung 2); the width
        // of the rung before when it is not given
        attribute hintMin : Real [0..1];
        // The narrowest width when long tokens break at their natural points (rung 3)
        attribute naturalMin : Real [0..1];
        // The narrowest width when all natural points of short tokens such as REQ-001 and SYS_REQ-001, and hyphens before
        // digits, break too (rung 4)
        attribute hyphenMin : Real [0..1];
        // The narrowest width at one glyph per line (the floor, rung 5)
        attribute glyphMin : Real [0..1];
    }

    attribute def ColumnTiers {
        doc /* The widths of every column at the five rungs of the break ladder plus the widest width; each rung is never wider than the one before. */
        attribute max : Real [0..*];
        attribute whole : Real [0..*];
        attribute hint : Real [0..*];
        attribute natural : Real [0..*];
        attribute hyphen : Real [0..*];
        attribute glyph : Real [0..*];
    }

    attribute def TableFit {
        doc /* The outcome of fitting the columns of a table into its width: the widths, the rung of the break ladder that the table needs (6 when even one character per line does not fit), and the scale that the text must shrink by (1 unless the rung is 6). */
        attribute widths : Real [0..*];
        attribute rung : Integer;
        attribute scale : Real;
    }

    part def TableLayouter {
        doc /* Decides how wide the columns of a table are, as pure arithmetic: the widths of every column at each rung of the break ladder from its cells, and the widths that fit the table, going down the ladder only as far as the table needs and from the relative widths the source gave (dropped for a table when they cannot give every column its whole words and the content needs no break between characters, so that the content decides), so that columns of short tokens keep their whole width, the columns of long tokens give up width first, the widest columns are cut first at the character rung (not in proportion to their widths), and the text is scaled only when even the floors do not fit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/TableLayouter.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterTokenTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableLayouterLadderTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/table-layouter.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/table-layouter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/table-layouter.yaml");
        }

        // The unit is pure arithmetic on numbers handed in by its caller and depends on no other item
    }
}
