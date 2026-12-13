package PrintMarkLibrary_DocumentModel {
    private import SoftwareItemMetadata::*;

    part def DocumentModel {
        doc /* The format-independent description of a document: blocks and inlines with their source locations. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/DocumentModel.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/DocumentModelTests.cs");
            designFiles = ("docs/design/print-mark-library/document-model.md");
            verificationFiles = ("docs/verification/print-mark-library/document-model.md");
            requirementFiles = ("docs/reqstream/print-mark-library/document-model.yaml");
        }
    }
}
