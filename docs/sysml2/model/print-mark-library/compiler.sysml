package PrintMarkLibrary_Compiler {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def PageSize {
        doc /* The paper sizes the library lays a document out on. */
        enum Letter;
        enum A4;
    }

    enum def DiagnosticSeverity {
        doc /* How serious a diagnostic is, from least to most serious. */
        enum Info;
        enum Warning;
        enum Error;
    }

    attribute def MarkdownSource {
        doc /* A named piece of Markdown text that forms all or part of one document; the name is not empty and unique within one compilation. */
        attribute name : String;
        attribute text : String;
    }

    attribute def CompileOptions {
        doc /* The choices a caller makes when compiling; every one is optional and has a default (language en-US, Letter, no justification, no heading numbers, compressed streams). */
        attribute title : String [0..1];
        attribute author : String [0..1];
        attribute 'subject' : String [0..1];
        attribute keywords : String [0..*];
        attribute language : String;
        attribute pageSize : PageSize;
        attribute justify : Boolean;
        attribute numberHeadings : Boolean;
        // The creation date as an ISO 8601 date and time; absent by default so that the output is reproducible
        attribute creationDate : String [0..1];
        attribute compressStreams : Boolean;
    }

    attribute def Diagnostic {
        doc /* One problem or note reported while compiling, with a stable code of the form PM and four digits; the source and line are optional. */
        attribute severity : DiagnosticSeverity;
        attribute code : String;
        attribute 'message' : String;
        attribute source : String [0..1];
        attribute line : Integer [0..1];
    }

    attribute def CompileResult {
        doc /* What a compilation reports besides the PDF file: the diagnostics in the order of the stages and the number of pages (at least 1). */
        attribute diagnostics : Diagnostic [0..*];
        attribute pageCount : Integer;
        // True when no diagnostic has the severity Error
        attribute success : Boolean;
    }

    part def Compiler {
        doc /* The public entry point of the library: validates sources and options, runs the stages of the pipeline, collects their diagnostics, checks the finished file for accessibility problems, and delivers the PDF file. The public supporting types (MarkdownSource, CompileOptions, CompileResult, Diagnostic, DiagnosticSeverity, PageSize) and the stable diagnostic codes are part of this unit. */

        attribute options : CompileOptions;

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
        // file uses PdfKit directly, and the files that it reads and writes go through the FileScope scope of the caller
        dependency Compiler to PrintMarkLibrary_MarkdownParser::MarkdownParser;
        dependency Compiler to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency Compiler to PrintMarkLibrary_ThemingSubsystem::ThemingSubsystem;
        dependency Compiler to PrintMarkLibrary_LayoutSubsystem::LayoutSubsystem;
        dependency Compiler to PrintMarkLibrary_RenderingSubsystem::RenderingSubsystem;
        dependency Compiler to SharedPackages::PdfKit;
        dependency Compiler to SharedPackages::FileScope;
    }
}
