package PrintMarkTool {
    public import PrintMarkTool_Program::*;
    public import PrintMarkTool_CliSubsystem::*;
    public import PrintMarkTool_SelfTestSubsystem::*;
    private import SoftwareItemMetadata::*;
    private import OtsDependencies::*;
    private import SharedPackages::*;

    doc
    /*
     * PrintMarkTool is the DemaConsulting.PrintMark.Tool .NET tool (command printmark), which
     * compiles Markdown files into one print-ready, tagged PDF document with the PrintMark library.
     */

    part def PrintMarkToolSystem {
        doc /* The PrintMark tool system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tool.Tests/IntegrationTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/ProjectIntegrationTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/OutputDirectoryIntegrationTests.cs",
"test/DemaConsulting.PrintMark.Tool.Tests/DeterminismIntegrationTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/CustomPropertiesIntegrationTests.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/Runner.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/LinkGate.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/PdfFile.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/StartupHook.cs",
                "test/DemaConsulting.PrintMark.Tool.Tests/AssemblyInfo.cs");
            designFiles = ("docs/design/print-mark-tool.md");
            verificationFiles = ("docs/verification/print-mark-tool.md");
            requirementFiles = ("docs/reqstream/print-mark-tool.yaml", "docs/reqstream/print-mark-tool/platform-requirements.yaml");
        }

        part program : Program;
        part cli : CliSubsystem;
        part selfTest : SelfTestSubsystem;

        // Runtime OTS items are parts of the system only
        part helpCards : HelpCards;
        part testResults : TestResults;

        // The Shared Package through which the tool reads and writes every file
        part fileScope : FileScope;
    }
}
