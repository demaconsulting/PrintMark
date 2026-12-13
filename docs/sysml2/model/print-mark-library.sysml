package PrintMarkLibrary {
    public import PrintMarkLibrary_MarkdownParser::*;
    public import PrintMarkLibrary_DocumentModel::*;
    public import PrintMarkLibrary_ThemingSubsystem::*;
    public import PrintMarkLibrary_LayoutSubsystem::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SharedPackages::*;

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
            requirementFiles = ("docs/reqstream/print-mark-library.yaml", "docs/reqstream/print-mark-library/platform-requirements.yaml");
        }

        part markdownParser : MarkdownParser;
        part documentModel : DocumentModel;
        part theming : ThemingSubsystem;
        part layout : LayoutSubsystem;

        // Runtime OTS items and Shared Packages are parts of the system only
        part markdig : Markdig;
        part liberationFonts : LiberationFonts;
        part pdfKit : PdfKit;
    }
}
