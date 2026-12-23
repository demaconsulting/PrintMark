package PrintMarkLibrary_ImageLibrary {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def Picture {
        doc /* A picture ready to be placed on a page: its size in pixels, whether it came from a vector source, the notes of the renderer, and its art: the vector drawing when it can be drawn as vectors (the pixel image, which belongs to PdfKit and is not modeled, is then absent) and otherwise the reason why it is drawn as pixels. */
        attribute pixelWidth : Integer;
        attribute pixelHeight : Integer;
        attribute isVector : Boolean;
        attribute notes : String [0..*];
        attribute drawing : PrintMarkLibrary_SvgTranslator::VectorDrawing [0..1];
        attribute fallbackReason : String [0..1];
    }

    attribute def PictureProblem {
        doc /* Why a picture cannot be used: the diagnostic code that reports it and the reason. */
        attribute code : String;
        attribute reason : String;
    }

    part def ImageLibrary {
        doc /* Finds the pictures of figures and page layers through the file scope, gives raster sources to the PDF file as images, gives SVG pictures and diagrams as vector drawings wherever they can be drawn exactly (a diagram through a private temporary folder of the tool that is open under every file scope, so that confining file access does not change how a diagram is drawn) and as pixels at a resolution that fits the size they are placed at everywhere else, with the reason, remembers the outcome, and reports what cannot be used instead of failing. It lets CanvasNet load no file that a picture names (every render runs with a policy that denies every file, and the export of a diagram is confined to its private folder), and gives each compilation of a loaded project a library of its own, so that compilations that run at the same time share no cache. The supporting Picture and PictureProblem types and the export of a diagram to SVG are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/ImageLibrary.cs",
                "src/DemaConsulting.PrintMark/Layout/CanvasNetSvgExport.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryPictureTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryVectorTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryFileAccessTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryCompilationCopyTests.cs");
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

        // An SVG picture, and the SVG that CanvasNet wrote for a diagram, becomes a vector drawing with the translator,
        // which shows text with the faces of the font library
        dependency ImageLibrary to PrintMarkLibrary_SvgTranslator::SvgTranslator;
        dependency ImageLibrary to PrintMarkLibrary_FontLibrary::FontLibrary;

        // Files are read through the file scope, PNG and JPEG are embedded with the PDF library, the other rasters and
        // the pixel drawings of SVG and diagrams are decoded and drawn by CanvasNet, which also writes the SVG of a
        // diagram in a private temporary folder
        dependency ImageLibrary to SharedPackages::FileScope;
        dependency ImageLibrary to SharedPackages::PdfKit;
        dependency ImageLibrary to SharedPackages::CanvasNetPackage;
    }
}
