package PrintMarkTool_Program {
    private import SoftwareItemMetadata::*;

    part def Program {
        doc /* Entry point and execution orchestrator: answers the help command, parses the command line, and dispatches to version, help, self-validation, or compilation (of Markdown files or of a project file) in priority order. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/Program.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/ProgramTests.cs", "test/DemaConsulting.PrintMark.Tool.Tests/ProgramSeverityTests.cs", "test/DemaConsulting.PrintMark.Tool.Tests/ProgramDeterminismTests.cs");
            designFiles = ("docs/design/print-mark-tool/program.md");
            verificationFiles = ("docs/verification/print-mark-tool/program.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/program.yaml");
        }

        // The help command is answered first, the context parses the command line, and the other commands run from
        // the dispatch
        dependency Program to PrintMarkTool_HelpCommand::HelpCommand;
        dependency Program to PrintMarkTool_Context::Context;
        dependency Program to PrintMarkTool_CompileCommand::CompileCommand;
        dependency Program to PrintMarkTool_Validation::Validation;

        // The usage text takes the help lines of the two file access options from FileScope
        dependency Program to SharedPackages::FileScope;
    }
}
