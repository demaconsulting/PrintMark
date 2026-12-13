package PrintMarkLibrary_PageLayout {
    private import SoftwareItemMetadata::*;

    part def PageLayout {
        doc /* The positioned-box description of a laid-out document: pages of items (text lines, rules, panels, link rectangles) in points from the top-left corner, with the structure elements that tell the renderer what each box means. The contract between layout and rendering. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/PageLayout.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/PageLayoutTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/page-layout.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/page-layout.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/page-layout.yaml");
        }

        // A run refers to its font face, colors and the page setup are theme values, and the layout carries the
        // diagnostics of the document model
        dependency PageLayout to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency PageLayout to PrintMarkLibrary_Theme::Theme;
        dependency PageLayout to PrintMarkLibrary_DocumentModel::DocumentModel;
    }
}
