package PrintMarkTool_Context {
    private import SoftwareItemMetadata::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner for one tool invocation: holds the files to compile (Markdown files or project files), the output file or the output folder, the document, layout, theme, PDF/A, attachment, installed fonts, strict, severity override (diagnostic codes with a level, each code checked against the catalog), creation date, modification date, document identifier (32 hexadecimal digits), and Pandoc path base options (unset when not given; the installed fonts switch is off when not given), the two file scopes of the run (the content scope, created by FileScope's command-line helper with the link mode and roots of the options, and the trusted host scope for the files that the invoker chose), the set of the files that the run reads (by file identity, which the library also fills), the output channels, and the exit code. The PDF file, the log, and the results file are staged in a temporary file beside the target and replace it only when the run ends and the target is not a file that the run read; the log is opened without replacing anything and refused when it names a file of the command line; a log that is refused at the end of the run after the PDF file was written is reported as a log problem only (the PDF file succeeded, and the entries are on the console). */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark.Tool/Cli/Context.cs",
                "src/DemaConsulting.PrintMark.Tool/Cli/StagedOutput.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tool.Tests/Cli/ContextTests.cs",
"test/DemaConsulting.PrintMark.Tool.Tests/Cli/ContextSeverityTests.cs",
"test/DemaConsulting.PrintMark.Tool.Tests/Cli/ContextDeterminismTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/Cli/StagedOutputTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/context.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/context.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/context.yaml");
        }

        // The context owns the content scope of the run (created by the FileAccessCommandLine of FileScope from
        // --file-access and --allow-root: the roots are folders or single files, and by default the working directory and
        // the folder of each project file and Markdown input) and
        // the trusted host scope with the same base folder for the files that the invoker chose (the theme, the root
        // project file, the output, the log file, and the results file), stages every output in a temporary file beside
        // its target through the host scope, and decides with the identity of the files whether the target is a file that
        // the run read before the output replaces it
        dependency Context to SharedPackages::FileScope;

        // The page size and the PDF/A level of the command line are values of the library, so the parsed options are typed
        // with the public types of the compiler, and the set of the files that the run reads is the public read log
        dependency Context to PrintMarkLibrary_Compiler::Compiler;
    }
}
