package PrintMarkLibrary_ImageLibrary {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def Picture {
        doc /* A picture ready to be placed on a page: its natural size (for a picture of pixels that were drawn at the size it is placed at, the natural size, not the size of the pixels), whether it can be drawn again at another resolution (it is not a raster file), the notes of the renderer, its art: the vector drawing when it can be drawn as vectors (the pixel image, which belongs to PdfKit and is not modeled, is then absent) and otherwise the reason why it is drawn as pixels (none for a page, slide, or model, which are pixels by nature), and the problems that are reported as warnings: the files that the picture links and that the resolver refused, and the parameters of its fragment that were ignored (the picture is drawn without them). */
        attribute pixelWidth : Integer;
        attribute pixelHeight : Integer;
        attribute isVector : Boolean;
        attribute notes : String [0..*];
        attribute drawing : PrintMarkLibrary_SvgTranslator::VectorDrawing [0..1];
        attribute fallbackReason : String [0..1];
        attribute problems : PictureProblem [0..*];
    }

    attribute def PictureProblem {
        doc /* Why a picture cannot be used: the diagnostic code that reports it and the reason. */
        attribute code : String;
        attribute reason : String;
    }

    part def ImageLibrary {
        doc /* Finds the pictures of figures and page layers, and every file that a picture names (the image of an SVG, the data file of a chart, the include of a diagram), only through the content resolver of the compilation (a file scope, files held in memory, or a resolver of the caller) with its limits, so that the resolver is the whole file policy and the unit has no file access of its own; accepts every kind of file that CanvasNet draws (told by the extensions that CanvasNet reports: the pages of PDF files, slides, Visio pages, models, and equations besides the rasters, SVG, and diagrams) with the fragment of the address and the attributes after the image that choose the page, slide, or view and the theme, scale, size, background, resolution of a page (dpi, which the unit applies itself), and parameters of the picture (applied by CanvasNet to the kinds that use them; the unit fits the drawing of an SVG file to the size and paints its background, which CanvasNet leaves to the caller, and places a PNG or JPEG file that has only a scale at the scaled size; the options are part of what a picture is remembered under, and an option that the kind does not use is a warning of the picture, PM0044, while a value that cannot be used is a picture that cannot be drawn), gives raster sources to the PDF file as images, gives SVG pictures, equations, and diagrams as vector drawings wherever they can be drawn exactly (an SVG with a view box and an absolute width and height of other proportions has the size that they declare, as in a browser, so that preserveAspectRatio none stretches it, unless a size or scale option decides the size; an element with a filter is drawn as one image of that element alone by CanvasNet, with a transparent background and no file access, inside the drawing, with an information note), of any natural size, however many thousand units wide or tall (a diagram is drawn in memory under every file access, so that confining file access does not change how a diagram is drawn) and as pixels at a resolution that fits the size they are placed at everywhere else, with the reason (the pixels are drawn once, at the placed width and the dots per inch of the figure style, limited by the style, by 8192 pixels on a side and by 16 million pixels in all with a note when the limit lowers the resolution, in a box whose width and height are both given so that a picture of extreme proportions, one unit across and 10000 high for example, is never refused for its shape, and never at the natural size, which a picture that is placed keeps for the layout; only a natural size beyond 8000000 units is refused), remembers the outcome, and reports what cannot be used, and why, instead of failing; a refused link of an SVG (also of a page, slide, or model that a composition links) is a warning and the picture is still drawn. It looks for a picture next to the Markdown file, then in the resource folders, then as written, a miss leading on and any other refusal ending the search. The images of the layers of a theme may be read through a second, layer resolver (the assets of host themes over the content resolver), which the pictures of figures and the files that they name never use. It gives CanvasNet the resolver and never a folder or a file access policy, and gives each compilation of a loaded project a library of its own, so that compilations that run at the same time share no cache. The supporting Picture, PictureProblem, and PictureOptions types and the one call of CanvasNet (PictureRenderer) are part of this unit. The library of a compilation carries the cancellation token of the compilation: it is checked before each picture and each layer image is read or drawn, it is given to CanvasNet in the options of every render so that a long diagram stops inside, a cancellation is never a problem of the picture, and nothing is kept of a cancelled attempt. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/ImageLibrary.cs",
                "src/DemaConsulting.PrintMark/Layout/PictureRenderer.cs",
                "src/DemaConsulting.PrintMark/Layout/PictureOptions.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryFormatTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryPictureOptionsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryPictureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryWidePictureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryElementRasterTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryVectorTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryFileAccessTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryResourceTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryCompilationCopyTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerSvgFeatureTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/image-library.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/image-library.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/image-library.yaml");
        }

        // Paths are resolved with the project path helpers, the figure style gives the resolution, the source of a
        // picture is a document model type, and problems carry the diagnostic codes of the compiler
        dependency ImageLibrary to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency ImageLibrary to PrintMarkLibrary_Theme::Theme;
        dependency ImageLibrary to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency ImageLibrary to PrintMarkLibrary_Compiler::Compiler;

        // An SVG picture, and the SVG that CanvasNet gives for a diagram, becomes a vector drawing with the translator,
        // which shows text with the faces of the font library
        dependency ImageLibrary to PrintMarkLibrary_SvgTranslator::SvgTranslator;
        dependency ImageLibrary to PrintMarkLibrary_FontLibrary::FontLibrary;

        // Every file is read through the content resolver and limits of FileScope (a scope, files held in memory, or a
        // resolver of the caller), PNG and JPEG are embedded with the PDF library, the other rasters and the pixel
        // drawings of SVG and diagrams are decoded and drawn by CanvasNet, which also gives the SVG of a diagram in
        // memory and reads the files that a picture names through the same resolver
        dependency ImageLibrary to SharedPackages::FileScope;
        dependency ImageLibrary to SharedPackages::PdfKit;
        dependency ImageLibrary to SharedPackages::CanvasNetPackage;
    }
}
