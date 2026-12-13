package PrintMarkLibrary_Compiler {
    private import SoftwareItemMetadata::*;

    part def Compiler {
        doc /* The public entry point of the library: validates sources and options, runs the stages of the pipeline, collects their diagnostics, checks the finished file for accessibility problems, and delivers the PDF file. The public supporting types (MarkdownSource, CompileOptions, CompileResult, Diagnostic, DiagnosticSeverity, PageSize) and the stable diagnostic codes are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/PrintMarkCompiler.cs",
                "src/DemaConsulting.PrintMark/CompileOptions.cs",
                "src/DemaConsulting.PrintMark/CompileResult.cs",
                "src/DemaConsulting.PrintMark/MarkdownSource.cs",
                "src/DemaConsulting.PrintMark/PageSize.cs",
                "src/DemaConsulting.PrintMark/Diagnostic.cs",
                "src/DemaConsulting.PrintMark/DiagnosticSeverity.cs",
                "src/DemaConsulting.PrintMark/DiagnosticCodes.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerTests.cs");
            designFiles = ("docs/design/print-mark-library/compiler.md");
            verificationFiles = ("docs/verification/print-mark-library/compiler.md");
            requirementFiles = ("docs/reqstream/print-mark-library/compiler.yaml");
        }

        // The compiler drives the stages in order: parse, theme, layout, render; the accessibility check of the finished
        // file uses PdfKit directly
        dependency Compiler to PrintMarkLibrary_MarkdownParser::MarkdownParser;
        dependency Compiler to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency Compiler to PrintMarkLibrary_ThemingSubsystem::ThemingSubsystem;
        dependency Compiler to PrintMarkLibrary_LayoutSubsystem::LayoutSubsystem;
        dependency Compiler to PrintMarkLibrary_RenderingSubsystem::RenderingSubsystem;
        dependency Compiler to SharedPackages::PdfKit;
    }
}
