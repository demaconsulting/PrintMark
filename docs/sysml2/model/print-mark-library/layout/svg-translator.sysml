package PrintMarkLibrary_SvgTranslator {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def VectorOperation {
        doc /* Marker for everything that a vector drawing is made of, in drawing order: a path, a run of text, or the start or end of a clip. */
    }

    attribute def VectorPath :> VectorOperation {
        doc /* A path with its segments (moves, lines, cubic curves, and closes, in drawing units) and how it is painted: an optional fill with a rule and an opacity, and an optional stroke with a width, cap, join, miter limit, dash pattern, and opacity. All transforms are already applied to the coordinates. */
        attribute verbs : String [1..*];
        attribute coordinates : Real [0..*];
        attribute fill : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute fillAlpha : Real;
        attribute evenOdd : Boolean;
        attribute stroke : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute strokeAlpha : Real;
        attribute strokeWidth : Real;
        attribute lineCap : String;
        attribute lineJoin : String;
        attribute miterLimit : Real;
        attribute dash : Real [0..*];
        attribute dashPhase : Real;
    }

    attribute def VectorText :> VectorOperation {
        doc /* One run of real text: the characters, the font face that shows them (a character that the face lacks is shown by a face of the fallback chain), the size, the six numbers of the matrix that places it in the drawing, the color, and the opacity. */
        attribute text : String;
        attribute face : PrintMarkLibrary_FontLibrary::FontFace;
        attribute size : Real;
        attribute matrix : Real [6];
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute alpha : Real;
    }

    attribute def VectorClipStart :> VectorOperation {
        doc /* The start of a clip: everything up to the matching end is confined to this path (the box of an arrowhead). */
        attribute verbs : String [1..*];
        attribute coordinates : Real [0..*];
    }

    attribute def VectorClipEnd :> VectorOperation {
        doc /* The end of the innermost clip that was started. */
    }

    attribute def VectorDrawing {
        doc /* A picture as paths and text in a space of its own size (units of 1/96 inch, y growing downward), with no reference to PDF or CanvasNet types. Equal pictures give equal drawings. */
        attribute width : Real;
        attribute height : Real;
        attribute ops : VectorOperation [0..*];
    }

    part def SvgTranslator {
        doc /* Turns the text of an SVG picture (an SVG file, or a diagram that CanvasNet wrote as SVG) into a vector drawing of paths and real text in the fonts of the font library (a family list resolved as the text of the document, with the fallback face for a symbol), exactly as the SVG defines it: shapes, paths of every command, transforms and the view box, colors, opacity, line styles, text with anchor and baseline, markers, and the flat label background filter. When it is given a placement (a size other than the natural size, and a background color) it fits the whole picture into that size, centered with the proportions kept, and draws the background as a filled rectangle before everything else. It gives no drawing and a reason for anything it cannot draw exactly (gradients, patterns, masks, clip paths, images, style sheets, other filters, characters that no font face has, a background color it does not understand) and for hostile input and over-limit pictures, and never throws for the content of a picture. The supporting vector drawing types and the placement type are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Values.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Paths.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Text.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Markers.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Filters.cs",
                "src/DemaConsulting.PrintMark/Layout/VectorDrawing.cs",
                "src/DemaConsulting.PrintMark/Layout/PictureOptions.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorPlacementTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorMarkerTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorFilterTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/svg-translator.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/svg-translator.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/svg-translator.yaml");
        }

        // The text of a picture is measured and shown with the faces of the font library, and the colors of a drawing
        // are the color type of the theme
        dependency SvgTranslator to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency SvgTranslator to PrintMarkLibrary_Theme::Theme;
    }
}
