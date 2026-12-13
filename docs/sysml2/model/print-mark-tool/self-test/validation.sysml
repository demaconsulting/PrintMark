package PrintMarkTool_Validation {
    private import SoftwareItemMetadata::*;

    part def Validation {
        doc /* Orchestrates the self-validation test suite and reports pass/fail results. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark.Tool/SelfTest/Validation.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tool.Tests/SelfTest/ValidationTests.cs");
            designFiles = ("docs/design/print-mark-tool/self-test/validation.md");
            verificationFiles = ("docs/verification/print-mark-tool/self-test/validation.md");
            requirementFiles = ("docs/reqstream/print-mark-tool/self-test/validation.yaml");
        }

        // The checks run the version and help paths of the program and the compile command in a context of their own,
        // and the results file is created with the safe path helpers
        dependency Validation to PrintMarkTool_Context::Context;
        dependency Validation to PrintMarkTool_Program::Program;
        dependency Validation to PrintMarkTool_CompileCommand::CompileCommand;
        dependency Validation to PrintMarkTool_PathHelpers::PathHelpers;

        // Writes the self-validation results as TRX or JUnit XML files
        dependency Validation to OtsDependencies::TestResults;
    }
}
