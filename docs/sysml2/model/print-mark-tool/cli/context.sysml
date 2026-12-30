package PrintMarkTool_Context {
    private import SoftwareItemMetadata::*;

    part def Context {
        doc /* Command-line argument parser and I/O owner for one tool invocation: holds the files to compile (Markdown files or project files), the output file or the output folder, the document, layout, theme, PDF/A, attachment, installed fonts, strict, and Pandoc path base options (unset when not given; the installed fonts switch is off when not given), the two file scopes of the run (the content scope with the link mode and roots of the options, and the trusted host scope for the files that the invoker chose), the output channels, and the exit code. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Cli/Context.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/Cli/ContextTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/context.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/context.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/context.yaml");
        }

        // The context owns the content scope of the run (the link mode and roots of --file-access and --allow-root) and
        // the trusted host scope with the same base folder for the files that the invoker chose (the theme, the root
        // project file, the output, the log file, and the results file), opens the log file through the host scope, and
        // decides with it whether a file is the same file as an input, the output, or the log before the log or a results
        // file replaces it
        dependency Context to SharedPackages::FileScope;

        // The page size and the PDF/A level of the command line are values of the library, so the parsed options are typed
        // with the public types of the compiler
        dependency Context to PrintMarkLibrary_Compiler::Compiler;
    }
}
