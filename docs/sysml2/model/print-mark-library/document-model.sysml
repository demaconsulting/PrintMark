package PrintMarkLibrary_DocumentModel {
    private import SoftwareItemMetadata::*;

    part def DocumentModel {
        doc /* The format-independent description of a document (blocks and inlines with source locations) and the diagnostic types that every stage reports. The public Diagnostic and DiagnosticSeverity types are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/DocumentModel.cs",
                "src/DemaConsulting.PrintMark/Diagnostic.cs",
                "src/DemaConsulting.PrintMark/DiagnosticSeverity.cs",
                "src/DemaConsulting.PrintMark/DiagnosticCodes.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/DocumentModelTests.cs");
            designFiles = ("docs/design/print-mark-library/document-model.md");
            verificationFiles = ("docs/verification/print-mark-library/document-model.md");
            requirementFiles = ("docs/reqstream/print-mark-library/document-model.yaml");
        }
    }
}
