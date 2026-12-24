package PrintMarkLibrary_BoxMath {
    private import SoftwareItemMetadata::*;

    part def BoxMath {
        doc /* The arithmetic of page layers: resolves a box (by edges or by an anchor, against the page or the content frame, with automatic sizes and a least and greatest height) to a rectangle, gives the greatest height of a box that takes the height of its content, and works out how a picture fills its box (cover, contain, or stretch, by a focus). All members are pure functions. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/BoxMath.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/BoxMathTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/box-math.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/box-math.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/box-math.yaml");
        }

        // The box kinds, anchors, and image fits are part of the page template; the lengths and their units are theme
        // values; the rectangles are the areas of the page layout
        dependency BoxMath to PrintMarkLibrary_PageTemplate::PageTemplate;
        dependency BoxMath to PrintMarkLibrary_Theme::Theme;
        dependency BoxMath to PrintMarkLibrary_PageLayout::PageLayout;
    }
}
