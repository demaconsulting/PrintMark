package PrintMarkLibrary {
    public import PrintMarkLibrary_Demo::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PrintMarkLibrary is the DemaConsulting.PrintMark .NET library, which compiles Markdown
     * into print-ready, tagged PDF documents.
     */

    part def PrintMarkLibrarySystem {
        doc /* The PrintMark library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryTests.cs");
            designFiles = ("docs/design/print-mark-library.md");
            verificationFiles = ("docs/verification/print-mark-library.md");
            requirementFiles = ("docs/reqstream/print-mark-library.yaml");
        }

        part demo : Demo;
    }
}
