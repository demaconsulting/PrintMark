package PrintMarkLibrary_AnchorSlug {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def AnchorTable {
        doc /* The anchors of the headings of one input file: hands out unique anchors in document order and finds a heading from an anchor as a link wrote it. */
        // The text that starts every destination name of the file; identifies the file by its position in the document
        attribute prefix : String;
        // The destination of the first heading of the file; absent when the file has no heading
        attribute firstHeading : String [0..1];
        // The anchors that headings own, each with the destination name of its heading
        attribute anchors : String [0..*];
        // The automatic anchors of headings that have a custom identifier, which still find the heading
        attribute aliases : String [0..*];
    }

    part def AnchorSlug {
        doc /* Makes the anchors that links use to name headings by the rules that GitHub applies, so that links written for a repository viewer work in the PDF file: the slug of a heading text, the custom identifier written after a heading, the Pandoc attribute block after a heading ({#id .class key=value}, {-}), numbered repeats within a file, and the lookup of a heading from an anchor. The per-file anchor table is part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Navigation/AnchorSlug.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Navigation/AnchorSlugTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/AnchorSlugAttributeTests.cs");
            designFiles = ("docs/design/print-mark-library/navigation/anchor-slug.md");
            verificationFiles = ("docs/verification/print-mark-library/navigation/anchor-slug.md");
            requirementFiles = ("docs/reqstream/print-mark-library/navigation/anchor-slug.yaml");
        }

        // The unit uses only the .NET base class library, so it has no dependency on another item of the model
    }
}
