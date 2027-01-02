package PrintMarkLibrary {
    public import PrintMarkLibrary_Compiler::*;
    public import PrintMarkLibrary_MarkdownParser::*;
    public import PrintMarkLibrary_PandocPreprocessor::*;
    public import PrintMarkLibrary_DocumentModel::*;
    public import PrintMarkLibrary_CodeHighlighter::*;
    public import PrintMarkLibrary_PrintMarkHelp::*;
    public import PrintMarkLibrary_ProjectSubsystem::*;
    public import PrintMarkLibrary_NavigationSubsystem::*;
    public import PrintMarkLibrary_ThemingSubsystem::*;
    public import PrintMarkLibrary_LayoutSubsystem::*;
    public import PrintMarkLibrary_RenderingSubsystem::*;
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
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryDeterminismTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryFeatureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryPictureOptionsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryMathTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryWideFigureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryPandocParityTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryTextFidelityTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryFidelityPolishTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryHelpTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryAttachmentsTests.cs",
"test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryCustomPropertiesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryHostFallbackFontsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryMontserratTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryFaceFallbackTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryFontWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PdfReadback.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SignatoryTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SignatureFieldTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibrarySignatoryContinuationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryTableStructureTests.cs");
            designFiles = ("docs/design/print-mark-library.md");
            verificationFiles = ("docs/verification/print-mark-library.md");
            requirementFiles = ("docs/reqstream/print-mark-library.yaml", "docs/reqstream/print-mark-library/platform-requirements.yaml");
        }

        part compiler : Compiler;
        part markdownParser : MarkdownParser;
        part pandocPreprocessor : PandocPreprocessor;
        part documentModel : DocumentModel;
        part codeHighlighter : CodeHighlighter;
        part printMarkHelp : PrintMarkHelp;
        part project : ProjectSubsystem;
        part navigation : NavigationSubsystem;
        part theming : ThemingSubsystem;
        part layout : LayoutSubsystem;
        part renderingSubsystem : RenderingSubsystem;

        // Runtime OTS items and Shared Packages are parts of the system only
        part markdig : Markdig;
        part sharpYaml : SharpYaml;
        part helpCards : HelpCards;
        part pdfKit : PdfKit;
        part fonts : Fonts;
        part fileScope : FileScope;
        part canvasNet : CanvasNetPackage;
    }
}
