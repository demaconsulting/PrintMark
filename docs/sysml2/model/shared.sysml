package SharedPackages {
    private import SoftwareItemMetadata::*;

    doc /* Shared Packages: software packages produced by other repositories of the same program and consumed by PrintMarkLibrary as dependencies. */

    part def PdfKit {
        doc /* Shared Package: DemaConsulting.PdfKit.Core, which writes the PDF output and loads, measures, and embeds the fonts. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/pdf-kit.md");
            verificationFiles = ("docs/verification/shared/pdf-kit.md");
            requirementFiles = ("docs/reqstream/shared/pdf-kit.yaml");
        }
    }
}
