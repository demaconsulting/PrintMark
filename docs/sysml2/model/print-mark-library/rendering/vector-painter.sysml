package PrintMarkLibrary_VectorPainter {
    private import SoftwareItemMetadata::*;

    part def VectorPainter {
        doc /* Replays a vector drawing that layout placed in a box of a page onto the content of the PDF page as paths, gradients, embedded images, and real text, never as one image of the whole drawing: clips to the box, backs it with opaque white (not a drawing that is marked transparent, such as an equation), scales and turns the drawing upright with one transform, writes each path with its fill (a color, or a gradient as a shading painted over the path as a clip), stroke, and dash, writes each image into its place, writes each run of text with the embedded font of its face (one font for each distinct face, in stretches where a symbol is drawn by a fallback face, with the character spacing set for the run and the word spacing as adjustments after the spaces), writes a stroke that carries a transform inside a saved state under that transform, brackets opacity in a graphics state of its own, and confines clipped parts by the fill rule of the clip, with the same operations for the same drawing. It decides no tagging; the caller wraps it in the marked content of the figure or in an artifact. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Rendering/VectorPainter.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Rendering/VectorPainterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/VectorPainterShadingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/VectorPainterSpacingTests.cs");
            designFiles = ("docs/design/print-mark-library/rendering/vector-painter.md");
            verificationFiles = ("docs/verification/print-mark-library/rendering/vector-painter.md");
            requirementFiles = ("docs/reqstream/print-mark-library/rendering/vector-painter.yaml");
        }

        // The drawing to replay and the faces of its text come from the translator and the font library, the colors
        // from the theme, and the page content (paths, clips, shadings, images, graphics states, and text with embedded fonts) is
        // written with PdfKit
        dependency VectorPainter to PrintMarkLibrary_SvgTranslator::SvgTranslator;
        dependency VectorPainter to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency VectorPainter to PrintMarkLibrary_Theme::Theme;
        dependency VectorPainter to SharedPackages::PdfKit;
    }
}
