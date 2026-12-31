package PrintMarkLibrary_MathRenderer {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def RenderedMath {
        doc /* An equation as the layout places it: its drawing and its measures, or why it cannot be drawn. The drawing is the equation as paths and text of the math font, in units of a fraction of a pixel (absent when the equation cannot be drawn); the width, the height above the baseline of the equation, and the height below it are in points (0 when there is no drawing); the problems are the reasons that an equation was not drawn (empty when it was drawn exactly). */
        attribute drawing : PrintMarkLibrary_SvgTranslator::VectorDrawing [0..1];
        attribute width : Real;
        attribute ascent : Real;
        attribute descent : Real;
        attribute problems : String [0..*];
    }

    part def MathRenderer {
        doc /* Draws TeX math with CanvasNet and gives it to the layout as vector graphics: the equation is laid out and measured at the font size of the text around it (inline or display math, in the color of the text, at a finer resolution than a pixel so that the baseline that CanvasNet reports places it exactly), its SVG is translated into a transparent drawing of paths and text of the bundled math font (never an image, with no background of its own), and the width and the heights above and below the baseline are given in points so that an inline equation can stand on the baseline of a line of text. The result of every equation is remembered by its TeX text, mode, size, and color, so that an equation is drawn once and the same input gives the same drawing. An equation that cannot be drawn (an empty text, a text beyond 20,000 characters, a syntax error, a command, an environment, or a character that CanvasNet or the fonts do not have, an equation beyond the limits that are lower than those of CanvasNet, or a drawing that the translator refuses) has no drawing and names its problems, so that the layout writes the TeX source in its place and reports PM0045; it never fails or hangs, and only the documented exceptions of CanvasNet are caught. It takes the cancellation token of the compilation and gives it to CanvasNet, and a cancellation is never turned into a problem of the equation. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/MathRenderer.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/MathRendererTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/layout/math-renderer.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/math-renderer.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/math-renderer.yaml");
        }

        // The SVG of an equation becomes a vector drawing with the translator, which shows text with the faces of the
        // font library, and the color of the equation is a theme color
        dependency MathRenderer to PrintMarkLibrary_SvgTranslator::SvgTranslator;
        dependency MathRenderer to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency MathRenderer to PrintMarkLibrary_Theme::Theme;

        // The TeX is parsed, laid out, and written as SVG with its baseline by CanvasNet
        dependency MathRenderer to SharedPackages::CanvasNetPackage;
    }
}
