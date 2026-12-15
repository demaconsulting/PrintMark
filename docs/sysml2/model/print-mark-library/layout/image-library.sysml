package PrintMarkLibrary_ImageLibrary {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def Picture {
        doc /* A picture ready to be placed on a page: its size in pixels, whether it came from a vector source, and the notes of the renderer. */
        attribute pixelWidth : Integer;
        attribute pixelHeight : Integer;
        attribute isVector : Boolean;
        attribute notes : String [0..*];
    }

    attribute def PictureProblem {
        doc /* Why a picture cannot be used: the diagnostic code that reports it and the reason. */
        attribute code : String;
        attribute reason : String;
    }

    part def ImageLibrary {
        doc /* Finds the pictures of figures and page layers through the file scope, decodes or draws raster, vector, and diagram sources into images that the PDF file can embed at a resolution that fits the size they are placed at, remembers the outcome, and reports what cannot be used instead of failing. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/ImageLibrary.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/ImageLibraryPictureTests.cs");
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

        // Files are read through the file scope, PNG and JPEG are embedded with the PDF library, and the other rasters,
        // SVG, and diagrams are decoded and drawn by CanvasNet
        dependency ImageLibrary to SharedPackages::FileScope;
        dependency ImageLibrary to SharedPackages::PdfKit;
        dependency ImageLibrary to SharedPackages::CanvasNetPackage;
    }
}
