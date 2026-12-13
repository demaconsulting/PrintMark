package SharedPackages {
    private import SoftwareItemMetadata::*;

    doc /* Shared Packages: software packages produced by other repositories of the same program and consumed by PrintMarkLibrary and PrintMarkTool as dependencies. */

    part def PdfKit {
        doc /* Shared Package: DemaConsulting.PdfKit.Core, which writes the PDF output and loads, measures, and embeds the fonts. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/pdf-kit.md");
            verificationFiles = ("docs/verification/shared/pdf-kit.md");
            requirementFiles = ("docs/reqstream/shared/pdf-kit.yaml");
        }
    }

    part def FileScope {
        doc /* Shared Package: DemaConsulting.FileScope, the file and path access of the library and the tool: a caller-chosen scope with a base folder, a link mode (follow, within, or block), and roots; whole-file reads, atomic output writes, a crash-safe log stream, existence checks, real-path reporting and file identity, and scratch workspaces with link creation for the tests and the self-validation. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/file-scope.md");
            verificationFiles = ("docs/verification/shared/file-scope.md");
            requirementFiles = ("docs/reqstream/shared/file-scope.yaml");
        }
    }
}
