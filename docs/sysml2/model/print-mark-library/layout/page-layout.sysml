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
        enum Link;
    }

    enum def ItemRole {
        doc /* What a piece of placed text is for: document content, or running header or footer decoration. */
        enum Content;
        enum Header;
        enum Footer;
    }

    attribute def Box {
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
        // The target address of a link; absent for other kinds
        attribute uri : String [0..1];
        // The depth of a heading in the outline; 0 for every other kind
        attribute outlineLevel : Integer;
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
        attribute bounds : Box;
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

    attribute def Page {
        doc /* One page of a laid-out document: its one-based number and the items to draw. */
        attribute number : Integer;
        attribute items : PlacedItem [0..*];
    }

    part def PageLayout {
        doc /* The positioned-box description of a laid-out document: pages of items (text lines, rules, panels, link rectangles) in points from the top-left corner, with the structure elements that tell the renderer what each box means. The contract between layout and rendering. */

        attribute setup : PrintMarkLibrary_Theme::PageSetup;
        attribute pages : Page [1..*];
        attribute diagnostics : PrintMarkLibrary_Compiler::Diagnostic [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/PageLayout.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/PageLayoutTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/page-layout.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/page-layout.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/page-layout.yaml");
        }

        // A run refers to its font face, colors and the page setup are theme values, and the layout carries the
        // diagnostics of the document model
        dependency PageLayout to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency PageLayout to PrintMarkLibrary_Theme::Theme;
        dependency PageLayout to PrintMarkLibrary_DocumentModel::DocumentModel;
    }
}
