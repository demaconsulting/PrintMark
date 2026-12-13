package PrintMarkLibrary_PdfRenderer {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def RenderSettings {
        doc /* The metadata and options of one rendering: title and language are never empty; the author, subject, and creation date are optional. */
        attribute title : String;
        attribute author : String [0..1];
        attribute 'subject' : String [0..1];
        attribute keywords : String [0..*];
        attribute language : String;
        // The creation date as an ISO 8601 date and time; absent so that the output does not depend on the clock
        attribute creationDate : String [0..1];
        attribute compressStreams : Boolean;
    }

    attribute def RenderedPdf {
        doc /* The product of rendering: the complete PDF file as bytes and the diagnostics found while writing it. */
        attribute bytes : String;
        attribute diagnostics : PrintMarkLibrary_Compiler::Diagnostic [0..*];
    }

    part def PdfRenderer {
        doc /* The entry point of the rendering subsystem: creates the PDF document with its metadata, draws every page of the layout (text, justified text, panels, rules, underlines, link areas) with the embedded fonts, marks header, footer, and decoration as artifacts, and saves the bytes. The supporting RenderSettings and RenderedPdf types are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Rendering/PdfRenderer.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Rendering/PdfRendererTests.cs");
            designFiles = ("docs/design/print-mark-library/rendering/pdf-renderer.md");
            verificationFiles = ("docs/verification/print-mark-library/rendering/pdf-renderer.md");
            requirementFiles = ("docs/reqstream/print-mark-library/rendering/pdf-renderer.yaml");
        }

        // The structure tree comes from the tagger, the boxes and fonts to draw from the page layout, the colors from
        // the theme, and the PDF content from PdfKit
        dependency PdfRenderer to PrintMarkLibrary_StructureTagger::StructureTagger;
        dependency PdfRenderer to PrintMarkLibrary_PageLayout::PageLayout;
        dependency PdfRenderer to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency PdfRenderer to PrintMarkLibrary_Theme::Theme;
        dependency PdfRenderer to SharedPackages::PdfKit;
    }
}
