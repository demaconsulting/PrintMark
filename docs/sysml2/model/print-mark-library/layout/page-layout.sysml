package PrintMarkLibrary_PageLayout {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def StructureKind {
        doc /* The role that a piece of content plays in the structure of the document, which the renderer turns into a tag. */
        enum Heading;
        enum Paragraph;
        enum List;
        enum ListItem;
        enum Label;
        enum ListBody;
        enum BlockQuote;
        enum CodeBlock;
        enum Division;
        enum Link;
        enum Table;
        enum TableHead;
        enum TableBody;
        enum TableRow;
        enum TableHeaderCell;
        enum TableCell;
        enum Caption;
        enum Figure;
        enum Formula;
        enum Toc;
        enum TocItem;
    }

    enum def ItemRole {
        doc /* What a piece of placed text is for: document content, running header or footer decoration, or the text of a decorative layer. */
        enum Content;
        enum Header;
        enum Footer;
        enum Decoration;
    }

    attribute def Area {
        doc /* A rectangle on a page, in points, measured from the top-left corner of the page. */
        attribute x : Real;
        attribute y : Real;
        attribute width : Real;
        attribute height : Real;
    }

    attribute def StructureNode {
        doc /* One element of the document structure that placed content belongs to, linked to its parent; identified by reference. */
        attribute kind : StructureKind;
        attribute parent : StructureNode [0..1];
        // The heading level as written (1 through 6); 0 for every other kind
        attribute headingLevel : Integer;
        // The target address of a link; absent for other kinds and for a link inside the document
        attribute uri : String [0..1];
        // The name of the destination inside the document that a link goes to; absent for other kinds
        attribute dest : String [0..1];
        // The depth of a heading in the outline; 0 for every other kind
        attribute outlineLevel : Integer;
        // The number of columns that a table cell spans; 1 for every other kind
        attribute columnSpan : Integer;
        // The alternative text of a figure; absent for every other kind
        attribute alt : String [0..1];
        // Where a table was written in the source: the file and the line, so that a finding about the table can name them; absent for every other kind
        attribute sourceName : String [0..1];
        attribute line : Integer;
    }

    attribute def PlacedRun {
        doc /* A stretch of text of one style placed on a line. */
        attribute text : String;
        attribute face : PrintMarkLibrary_FontLibrary::FontFace;
        attribute size : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute x : Real;
        attribute width : Real;
        attribute underline : Boolean;
        attribute strikethrough : Boolean;
        attribute background : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute link : StructureNode [0..1];
    }

    attribute def PlacedItem {
        doc /* Something drawn on a page at a known position, listed in drawing order. */
        attribute bounds : Area;
    }

    attribute def PlacedText :> PlacedItem {
        doc /* One line of text placed on a page; justification is recorded as the extra space added to every space. */
        attribute baseline : Real;
        attribute runs : PlacedRun [0..*];
        attribute extraSpace : Real;
        attribute role : ItemRole;
        attribute node : StructureNode [0..1];
    }

    attribute def PlacedRule :> PlacedItem {
        doc /* A horizontal rule: a thin filled rectangle that carries no content. */
        attribute color : PrintMarkLibrary_Theme::Rgb;
    }

    attribute def PlacedFill :> PlacedItem {
        doc /* A filled rectangle behind or beside content (a code panel or a quotation bar); decoration only. */
        attribute color : PrintMarkLibrary_Theme::Rgb;
    }

    attribute def PlacedLink :> PlacedItem {
        doc /* The clickable rectangle of a hyperlink on one line. */
        attribute node : StructureNode;
    }

    attribute def PlacedDecoration :> PlacedItem {
        doc /* Decoration that a page layer paints, behind or in front of the content, drawn as an artifact: its box clips what it draws. */
        attribute over : Boolean;
        attribute opacity : Real;
        // Counterclockwise rotation about the center of the box, in degrees
        attribute rotate : Real;
    }

    attribute def PlacedShape :> PlacedDecoration {
        doc /* A filled and/or outlined, optionally rounded, rectangle. */
        attribute fill : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute stroke : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute strokeWidth : Real;
        attribute radius : Real;
    }

    attribute def PlacedPicture :> PlacedDecoration {
        doc /* A picture drawn into a rectangle that may be larger than the box that clips it. The image itself belongs to PdfKit and is not modeled. */
        attribute draw : Area;
    }

    attribute def PlacedTextBlock :> PlacedDecoration {
        doc /* The lines of a text layer, clipped to a box; a watermark is marked as such. */
        attribute lines : PlacedText [0..*];
        attribute watermark : Boolean;
    }

    attribute def PlacedDestination :> PlacedItem {
        doc /* The place a link inside the document can jump to: the top of a heading, a table, or a figure; it draws nothing. */
        attribute name : String;
    }

    attribute def PlacedCellAnchor :> PlacedItem {
        doc /* An empty table cell: it draws nothing but belongs to the structure. */
        attribute node : StructureNode;
    }

    attribute def PlacedImage :> PlacedItem {
        doc /* The picture of a figure or an equation; decorative when it has no figure element, and an equation in link text knows its link. The picture is either a pixel image, which belongs to PdfKit and is not modeled, or a vector drawing. */
        attribute node : StructureNode [0..1];
        attribute drawing : PrintMarkLibrary_SvgTranslator::VectorDrawing [0..1];
    }

    attribute def PlacedSignatureField :> PlacedItem {
        doc /* An empty PDF signature field that belongs to a table cell of the structure. */
        attribute name : String;
        attribute node : StructureNode;
    }

    attribute def OutlineEntry {
        doc /* One bookmark of the document: the section number and heading text, its depth, the destination of the heading, and whether it is shown open. */
        attribute title : String;
        attribute depth : Integer;
        attribute dest : String;
        attribute isOpen : Boolean;
    }

    attribute def PageLabelRange {
        doc /* A range of pages of the PDF page labels, from its first page to the start of the next range. */
        attribute startPageIndex : Integer;
        // The numbering style of the page run (see the ProjectFile unit); absent for pages that have no number
        attribute style : String [0..1];
        attribute prefix : String [0..1];
        attribute firstNumber : Integer;
    }

    attribute def PageIdentity {
        doc /* Who a page is: its place in the file, its side of an open book, its part and role, and how it is numbered. */
        attribute physicalIndex : Integer;
        // Recto or verso (see the PageTemplate unit)
        attribute side : String;
        attribute partId : String;
        attribute partIndex : Integer;
        // First, body, or blank (see the PageTemplate unit)
        attribute role : String;
        attribute run : String;
        attribute number : Integer;
        attribute label : String;
    }

    attribute def Page {
        doc /* One page of a laid-out document: its one-based number, the items to draw, and optionally its identity and its own size. */
        attribute number : Integer;
        attribute items : PlacedItem [0..*];
        attribute identity : PageIdentity [0..1];
        attribute ownWidth : Real [0..1];
        attribute ownHeight : Real [0..1];
    }

    part def PageLayout {
        doc /* The positioned-box description of a laid-out document: pages of items (text lines, rules, panels, link rectangles, decoration, destinations, pictures, signature fields) in points from the top-left corner, with the structure elements that tell the renderer what each box means, the page labels, and the bookmarks. The contract between layout and rendering. */

        attribute setup : PrintMarkLibrary_Theme::PageSetup;
        attribute pages : Page [1..*];
        attribute diagnostics : PrintMarkLibrary_Compiler::Diagnostic [0..*];
        attribute labels : PageLabelRange [0..*];
        attribute outline : OutlineEntry [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/PageLayout.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/PageLayoutTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/page-layout.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/page-layout.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/page-layout.yaml");
        }

        // A run refers to its font face, colors and the page setup are theme values, the numbering styles of the page
        // labels and the side and role of a page come from the project file and the page template, a picture is a
        // PdfKit image, and the layout carries the diagnostics of the document model
        dependency PageLayout to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency PageLayout to PrintMarkLibrary_Theme::Theme;
        dependency PageLayout to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency PageLayout to PrintMarkLibrary_PageTemplate::PageTemplate;
        dependency PageLayout to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency PageLayout to SharedPackages::PdfKit;
    }
}
