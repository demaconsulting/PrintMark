package PrintMarkTool_CompileCommand {
    private import SoftwareItemMetadata::*;

    part def CompileCommand {
        doc /* Compile command: checks the input files or the project file and the output file, builds the compile options and the project overrides from the context (which carry the read set of the run), runs the PrintMark library (also for themes, strict mode, the severity of single codes, PDF/A, attachments, the use of installed fonts, and the base of Pandoc paths), reports its diagnostics, and writes the PDF file through the context, which refuses an output that is a file that the run read. The theme files, the root project file, the --output file, and the --output-dir folder are host inputs and outputs read and written through the host scope of the context; every other file goes through its content scope. With --output-dir (not together with --output, and not with Markdown files on the command line, which have no project to name the file) the project works out the file name from its output template inside that folder (a project without an output is an error), and the host scope creates the folder (an output folder that is an existing file is an error). A literal --output that contains field syntax such as {docnumber} is written as given and draws the warning PM0054, with the severity of the command-line override for that code. The Markdown files are read by the library, which reports a file that is not valid UTF-8 text as PM0055 (an error with --strict, so the run fails and nothing is written) and a converted UTF-16 or UTF-32 file as the note PM0056. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Cli/CompileCommand.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tool.Tests/Cli/CompileCommandTests.cs",
"test/DemaConsulting.PrintMark.Tool.Tests/Cli/CompileCommandSeverityTests.cs",
"test/DemaConsulting.PrintMark.Tool.Tests/Cli/CompileCommandDeterminismTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/Cli/ProjectCommandTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/Cli/CompileCommandOutputDirectoryTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/Cli/CompileCommandTextEncodingTests.cs");
            designFiles = ("docs/design/print-mark-tool/cli/compile-command.md");
            verificationFiles = ("docs/verification/print-mark-tool/cli/compile-command.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/cli/compile-command.yaml");
        }

        // The compilation and the loading of a project run in the library, the options, the output channels, the file
        // scope, and the decision whether two names reach the same file come from the context, every file is read and
        // written through the file scope, and the usage message names the tool
        dependency CompileCommand to PrintMarkLibrary_Compiler::Compiler;
        dependency CompileCommand to PrintMarkTool_Context::Context;
        dependency CompileCommand to SharedPackages::FileScope;
        dependency CompileCommand to PrintMarkTool_HelpCommand::HelpCommand;
    }
}
