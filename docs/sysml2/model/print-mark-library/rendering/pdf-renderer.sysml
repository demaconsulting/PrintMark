package PrintMarkLibrary_PdfRenderer {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def RenderSettings {
        doc /* The metadata and options of one rendering: title and language are never empty; the author, subject, and creation date are optional; the PDF/A level and the attachments are optional. */
        attribute title : String;
        attribute author : String [0..1];
        attribute 'subject' : String [0..1];
        attribute keywords : String [0..*];
        attribute language : String;
        // The creation date as an ISO 8601 date and time; absent so that the output does not depend on the clock
        attribute creationDate : String [0..1];
        // The modification date; absent means the creation date (and none when there is no creation date)
        attribute modificationDate : String [0..1];
        // The permanent part of the file identifier as 32 hexadecimal digits; absent leaves it to the PDF library
        attribute documentId : String [0..1];
        attribute compressStreams : Boolean;
        // The PDF/A-3 conformance level (a, b, or u); absent for no PDF/A identification. A level together with empty
        // signature fields is an error diagnostic and gives a file without the identification
        attribute pdfALevel : String [0..1];
        // The files to embed, as names; the content is not modeled
        attribute attachments : String [0..*];
        // The creation and modification date recorded for the embedded files; absent for none
        attribute attachmentDate : String [0..1];
        // The custom properties to write, as the namespace, the prefix, the facts (names and values), and the copies for the
        // information dictionary (names); written with the rest of the metadata, so before the signature fields and the PDF/A
        // identification, in the order given (ordinal order of the name)
        attribute customPropertyNamespace : String [0..1];
        attribute customPropertyPrefix : String [0..1];
        attribute customProperty_name : String [0..*];
        attribute customProperty_value : String [0..*];
        attribute customPropertyInfoName : String [0..*];
    }

    attribute def RenderedPdf {
        doc /* The product of rendering: the complete PDF file as bytes, the diagnostics found while writing it, and the tables whose rows span different numbers of columns in the file (with the source file and line of each, in file order). */
        attribute bytes : String;
        attribute diagnostics : PrintMarkLibrary_Compiler::Diagnostic [0..*];
        attribute inconsistentTables : String [0..*];
    }

    part def PdfRenderer {
        doc /* The entry point of the rendering subsystem: creates the PDF document with its metadata (the custom properties, each fact to the XMP packet and the copies that were asked for to the information dictionary, written before the signature fields and the PDF/A identification, with a refusal of the PDF library reported as PM0059 and never thrown; and the PDF/A-3 identification when asked; the rule AllowsCustomInfo says that the information dictionary may hold custom entries unless the level is PDF/A-4 in any of its forms), draws every page of the layout (text, justified and kerned text, panels, rules, underlines, link areas (also over an equation in link text, each described by its text, with a broken word given whole and without the hyphen of a soft hyphen), layer decoration, pictures as images or as vector drawings (a formula as a span with the TeX as replacement text), signature fields) with the embedded fonts, writes bookmarks, named destinations, page labels, and attachments, marks header, footer, and decoration as artifacts, and saves the bytes. The supporting RenderSettings and RenderedPdf types are part of this unit. It takes the cancellation token and the progress sink of the compilation: each page is reported before it is drawn, and the token is checked before each page and before the file is saved, so a cancelled rendering ends with an OperationCanceledException and no bytes. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Rendering/PdfRenderer.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfRendererTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfRendererTokenTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfRendererKerningTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfAAttachmentTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfRendererCustomPropertiesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FigureVectorRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/TableRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/NavigationRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfRendererCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs");
            designFiles = ("docs/design/print-mark-library/rendering/pdf-renderer.md");
            verificationFiles = ("docs/verification/print-mark-library/rendering/pdf-renderer.md");
            requirementFiles = ("docs/reqstream/print-mark-library/rendering/pdf-renderer.yaml");
        }

        // The structure tree comes from the tagger, the boxes and fonts to draw from the page layout and the font
        // library, the vector drawings of figures are replayed by the vector painter inside the figure's marked
        // content, the colors from the theme, the numbering styles of the page labels and the files to embed from the
        // project file, the diagnostics from the compiler, and the PDF content (including bookmarks, destinations, page
        // labels, attachments, PDF/A, and signature fields) from PdfKit
        dependency PdfRenderer to PrintMarkLibrary_StructureTagger::StructureTagger;
        dependency PdfRenderer to PrintMarkLibrary_VectorPainter::VectorPainter;
        dependency PdfRenderer to PrintMarkLibrary_PageLayout::PageLayout;
        dependency PdfRenderer to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency PdfRenderer to PrintMarkLibrary_Theme::Theme;
        dependency PdfRenderer to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency PdfRenderer to PrintMarkLibrary_Compiler::Compiler;
        dependency PdfRenderer to SharedPackages::PdfKit;
    }
}
