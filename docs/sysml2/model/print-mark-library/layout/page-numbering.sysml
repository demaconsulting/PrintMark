package PrintMarkLibrary_PageNumbering {
    private import SoftwareItemMetadata::*;

    part def PageNumbering {
        doc /* Writes a page number in the style of a page run (decimal digits, lower-case or upper-case Roman numerals, or lower-case or upper-case letters), in the same forms that the PDF page labels use. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/PageNumbering.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/PageNumberingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/PageFlowTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/page-numbering.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/page-numbering.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/page-numbering.yaml");
        }

        // The numbering styles are the page number styles of the page runs of a project
        dependency PageNumbering to PrintMarkLibrary_ProjectFile::ProjectFile;
    }
}
