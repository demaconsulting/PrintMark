package PrintMarkLibrary_LineBreaker {
    private import SoftwareItemMetadata::*;

    part def LineBreaker {
        doc /* Breaks styled inline text into lines that fit a width (greedily, at spaces and after hyphens, splitting words that are too long), optionally justifies them, and wraps lines of preformatted text. The input, run style, and line types are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/LineBreaker.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/LineBreakerTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/line-breaker.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/line-breaker.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/line-breaker.yaml");
        }

        // Widths and the white space rule come from the font faces, a run style refers to the structure element of a
        // link, and colors are theme values
        dependency LineBreaker to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency LineBreaker to PrintMarkLibrary_PageLayout::PageLayout;
        dependency LineBreaker to PrintMarkLibrary_Theme::Theme;
    }
}
