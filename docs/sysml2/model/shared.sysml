package SharedPackages {
    private import SoftwareItemMetadata::*;

    doc /* Shared Packages: software packages produced by other repositories of the same program and consumed by PrintMarkLibrary and PrintMarkTool as dependencies. */

    part def PdfKit {
        doc /* Shared Package: DemaConsulting.PdfKit.Core and DemaConsulting.PdfKit.Signing, which write the PDF output (text with kerning, fonts including CFF subsets, PNG and pixel images, vector paths and text content with clips, dashes, and opacity, tagged structure, outlines, named destinations, page labels, embedded files, custom document properties in XMP and the information dictionary, PDF/A-3, and empty signature fields). */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/pdf-kit.md");
            verificationFiles = ("docs/verification/shared/pdf-kit.md");
            requirementFiles = ("docs/reqstream/shared/pdf-kit.yaml");
        }
    }

    part def Fonts {
        doc /* Shared Package: DemaConsulting.Fonts and its six data packages (DemaConsulting.Fonts.Liberation, .NotoSans, .NotoMath, .NotoSymbols, .NotoEmoji, and .Montserrat), which carry the Liberation Sans, Serif, and Mono fonts, the Noto Sans fonts in four styles, the Noto Sans Math, Noto Sans Symbols and Symbols 2, and monochrome Noto Emoji fonts, and the Montserrat fonts in six faces, with their license texts and provenance, resolve font family names (also the common names such as Arial) to faces without the fonts of the machine, split text into runs that each use the face that has the glyphs, and, only when asked, make faces from font files and list the fonts installed on the machine with their embedding flag and coverage. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/fonts.md");
            verificationFiles = ("docs/verification/shared/fonts.md");
            requirementFiles = ("docs/reqstream/shared/fonts.yaml");
        }
    }

    part def CanvasNetPackage {
        doc /* Shared Package: DemaConsulting.CanvasNet.Viewer, which draws SVG pictures, Mermaid, PlantUML, and Vega-Lite diagrams, the pages of PDF files, slides, Visio pages, and OpenSCAD models, and decodes raster pictures, into pixels (with the page, slide, or view chosen by the fragment of the link), gives diagrams and SVG pictures as SVG text (paths and text elements) in memory from a stream and a location, reading every file that a picture names (the image of an SVG, the data of a chart, the include of a diagram) through the resolver that it is given, and lays out TeX math and gives it as SVG text with the baseline, the height above it, and the depth below it, and names the commands it does not support (the MathMl package that the viewer brings). */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/canvas-net.md");
            verificationFiles = ("docs/verification/shared/canvas-net.md");
            requirementFiles = ("docs/reqstream/shared/canvas-net.yaml");
        }
    }

    part def FileScope {
        doc /* Shared Package: DemaConsulting.FileScope, the file and path access of the library and the tool: a caller-chosen scope with a base folder, a link mode (follow, within, or block), and roots that are folders or single files (nested roots are placed by file identity); name validation; whole-file reads (also non-throwing), glob matching, link-aware atomic output writes, a crash-safe log stream, existence checks, real-path reporting and file identity, a resolver of resources (a scope is one) with files held in memory, overlays that put memory over a scope, and limits on the size and number of resources, the command-line helper for the file access options (FileAccessCommandLine), and scratch workspaces with link creation for the tests and the self-validation. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/file-scope.md");
            verificationFiles = ("docs/verification/shared/file-scope.md");
            requirementFiles = ("docs/reqstream/shared/file-scope.yaml");
        }
    }
}
