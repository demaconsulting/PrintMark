package PrintMarkLibrary_SvgTranslator {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def VectorOperation {
        doc /* Marker for everything that a vector drawing is made of, in drawing order: a path, a run of text, an embedded image, or the start or end of a clip. */
    }

    attribute def VectorPath :> VectorOperation {
        doc /* A path with its segments (moves, lines, cubic curves, and closes, in drawing units) and how it is painted: an optional fill with a rule and an opacity (or a gradient instead of the color), and an optional stroke with a width, cap, join, miter limit, dash pattern, and opacity. All transforms are already applied to the coordinates, except for a stroke under a transform that scales unevenly or skews: that stroke is a path of its own whose coordinates, width, and dashes stay in the coordinates of the element and which carries the six numbers of the transform to draw under. */
        attribute verbs : String [1..*];
        attribute coordinates : Real [0..*];
        attribute fill : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute fillAlpha : Real;
        attribute fillGradient : VectorGradient [0..1];
        attribute evenOdd : Boolean;
        attribute stroke : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute strokeAlpha : Real;
        attribute strokeWidth : Real;
        attribute lineCap : String;
        attribute lineJoin : String;
        attribute miterLimit : Real;
        attribute dash : Real [0..*];
        attribute dashPhase : Real;
        attribute transform : Real [0..6];
    }

    attribute def VectorGradientStop {
        doc /* One color stop of a gradient: the offset along it (0 through 1), the color, and the opacity at that offset (the opacity of the stop, of its color, of the fill, and of the shape together). */
        attribute offset : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute opacity : Real;
    }

    attribute def VectorGradient {
        doc /* A gradient that fills a path: axial (two points) or radial (two circles, the first being the focal circle) in a coordinate system of its own, the six numbers of the transform from that system into the drawing, and the stops (at least two, with offsets that never decrease). The colors continue beyond its ends (the spread method pad). */
        attribute kind : String;
        attribute points : Real [4];
        attribute radii : Real [2];
        attribute matrix : Real [6];
        attribute stops : VectorGradientStop [2..*];
    }

    attribute def VectorText :> VectorOperation {
        doc /* One run of real text: the characters, the font face that shows them (a character that the face lacks is shown by a face of the fallback chain), the size, the six numbers of the matrix that places it in the drawing, the color, the opacity, and the spacing added after every character and after every space (letter and word spacing, in the units of the text). */
        attribute text : String;
        attribute face : PrintMarkLibrary_FontLibrary::FontFace;
        attribute size : Real;
        attribute matrix : Real [6];
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute alpha : Real;
        attribute charSpacing : Real;
        attribute wordSpacing : Real;
    }

    attribute def VectorImage :> VectorOperation {
        doc /* An image that the SVG embeds (a PNG or JPEG file in a data address), or the pixels of one element that has a filter, ready for the PDF file, with the six numbers of the transform from its unit square (top-left corner at the origin, y growing downward) into the drawing and its opacity. */
        attribute image : String;
        attribute matrix : Real [6];
        attribute opacity : Real;
    }

    attribute def VectorClipStart :> VectorOperation {
        doc /* The start of a clip: everything up to the matching end is confined to the inside of this path, by the non-zero or the even-odd rule (the box of an arrowhead, the clip path of an element, the viewport of a symbol, the cut of a sliced image). */
        attribute verbs : String [1..*];
        attribute coordinates : Real [0..*];
        attribute evenOdd : Boolean;
    }

    attribute def VectorClipEnd :> VectorOperation {
        doc /* The end of the innermost clip that was started. */
    }

    attribute def VectorDrawing {
        doc /* A picture as paths, text, gradients, embedded images, and clips in a space of its own size (units of 1/96 inch, y growing downward), with no reference to CanvasNet types. Equal pictures give equal drawings. */
        attribute width : Real;
        attribute height : Real;
        attribute ops : VectorOperation [0..*];
    }

    part def SvgTranslator {
        doc /* Turns the text of an SVG picture (an SVG file, or a diagram that CanvasNet wrote as SVG) into a vector drawing of paths, real text, gradients, clips, and embedded images in the fonts of the font library (a family list resolved as the text of the document, with the fallback face for a symbol), exactly as the SVG defines it: shapes, paths of every command, transforms and the view box, colors, opacity, line styles, text with anchor and baseline, markers, letter and word spacing, the font size keywords, preserveAspectRatio (none, and the alignments with meet and slice) and strokes distorted by an uneven scale or a skew, the flat label background filter, a filter on any other element drawn as one image of that element by a rasterizer that the caller supplies (the rest of the picture stays vector), the rules of style sheets (type, class, and id selectors), clip paths, the use element, linear and radial gradients, and PNG and JPEG images in data addresses. When it is given a placement (a size other than the natural size, and a background color) it fits the whole picture into that size, centered with the proportions kept, and draws the background as a filled rectangle before everything else. It gives no drawing and a reason for anything it cannot draw exactly (patterns, masks, images that are not embedded, style sheets with combinators or at-rules, a filter that cannot be drawn for its element, gradients as strokes, characters that no font face has, a background color it does not understand) and for hostile input and over-limit pictures, and never throws for the content of a picture. The supporting vector drawing types and the placement type are part of this unit, and so is the style sheet reader and resolver (SvgTranslator.Styles.cs, a partial file of the same class that nothing else calls, not a unit of its own). */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Values.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Paths.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Text.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Markers.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Filters.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Raster.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Styles.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Paint.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Clip.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Use.cs",
                "src/DemaConsulting.PrintMark/Layout/SvgTranslator.Images.cs",
                "src/DemaConsulting.PrintMark/Layout/VectorDrawing.cs",
                "src/DemaConsulting.PrintMark/Layout/PictureOptions.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorFontWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorPlacementTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorMarkerTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorFilterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorSpacingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorScaleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorFilterRasterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorClipTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorUseTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorPaintTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTranslatorImageTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/SvgTestKit.cs");
            designFiles = ("docs/design/print-mark-library/layout/svg-translator.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/svg-translator.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/svg-translator.yaml");
        }

        // The text of a picture is measured and shown with the faces of the font library, and the colors of a drawing
        // are the color type of the theme
        dependency SvgTranslator to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency SvgTranslator to PrintMarkLibrary_Theme::Theme;

        // The images that an SVG embeds are decoded with the code that decodes the pictures of a figure
        dependency SvgTranslator to PrintMarkLibrary_ImageLibrary::ImageLibrary;
    }
}
