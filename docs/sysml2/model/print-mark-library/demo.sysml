package PrintMarkLibrary_Demo {
    private import SoftwareItemMetadata::*;

    part def Demo {
        doc /* Demonstration greeting class showing how a DEMA Consulting .NET library class should be structured, documented, and tested. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Demo.cs", "src/DemaConsulting.PrintMark/NamespaceDoc.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/DemoTests.cs");
            designFiles = ("docs/design/print-mark-library/demo.md");
            verificationFiles = ("docs/verification/print-mark-library/demo.md");
            requirementFiles = ("docs/reqstream/print-mark-library/demo.yaml");
        }
    }
}
