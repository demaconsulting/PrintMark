package PrintMarkLibrary_PageTemplate {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def PageSide {
        doc /* Which side of an open book a page is on. */
        enum Recto;
        enum Verso;
    }

    enum def PageRole {
        doc /* The role of a page within its part. */
        enum First;
        enum Body;
        enum Blank;
    }

    enum def LayerPosition {
        doc /* Whether a layer is painted under or over the content of the page. */
        enum Under;
        enum Over;
    }

    enum def RuleLineStyle {
        doc /* The look of a rule: one line or two parallel lines. */
        enum Single;
        enum Double;
    }

    enum def ContentVerticalAlignment {
        doc /* Where flowing content sits in the frame when it does not fill it. */
        enum Top;
        enum Middle;
        enum Bottom;
    }

    enum def BoxReference {
        doc /* The rectangle that a box is positioned in. */
        enum Page;
        enum Content;
    }

    enum def Anchor {
        doc /* A point of a rectangle that an anchored box is attached to. */
        enum TopLeft;
        enum Top;
        enum TopRight;
        enum Left;
        enum Center;
        enum Right;
        enum BottomLeft;
        enum Bottom;
        enum BottomRight;
    }

    enum def ImageFit {
        doc /* How an image fills its box: scaled to cover it, scaled to lie inside it, or stretched to it. */
        enum Cover;
        enum Contain;
        enum Stretch;
    }

    attribute def PageGeometry {
        doc /* The size of a page in points. */
        attribute width : Real;
        attribute height : Real;
    }

    attribute def PageFrame {
        doc /* Where flowing content goes, in points from the top left corner of the page. */
        attribute x : Real;
        attribute y : Real;
        attribute width : Real;
        attribute height : Real;
    }

    attribute def Margins {
        doc /* The margins of a page master; each is a length in points, millimeters, inches, or a percentage of the page. With mirroring, the left margin is the inside and the right the outside. */
        attribute top : Real;
        attribute right : Real;
        attribute bottom : Real;
        attribute left : Real;
        // Extra space on the inside edge for binding
        attribute gutter : Real;
        attribute mirror : Boolean;
    }

    attribute def ContentSpec {
        doc /* How flowing content is placed in the frame; a page master may have no flowing content, as a cover has. */
        attribute verticalAlignment : ContentVerticalAlignment;
        attribute hasNoContent : Boolean;
    }

    attribute def RuleSpec {
        doc /* A rule between header or footer and content, or a line of a layer. */
        attribute style : RuleLineStyle;
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute thickness : Real;
        attribute gap : Real;
        // The space in points between the rule of a header or footer and the body; absent means 3 points
        attribute contentGap : Real [0..1];
    }

    attribute def CellBox {
        doc /* The badge behind the text of a header or footer cell. */
        attribute background : PrintMarkLibrary_Theme::Rgb [0..1];
        // The space between the text and the edge of the box: top, right, bottom, left
        attribute padding : Real [4];
        attribute minWidth : Real;
        attribute width : Real [0..1];
        attribute height : Real [0..1];
        attribute radius : Real;
    }

    attribute def SlotCell {
        doc /* One cell of a header or footer row: lines of field text, an optional style name, an optional badge, and an optional rule. */
        attribute lines : String [0..*];
        attribute style : String [0..1];
        attribute box : CellBox [0..1];
        attribute rule : RuleSpec [0..1];
    }

    attribute def SlotRow {
        doc /* A row of up to three cells. */
        attribute left : SlotCell [0..1];
        attribute center : SlotCell [0..1];
        attribute right : SlotCell [0..1];
    }

    attribute def SlotSet {
        doc /* The header or footer of a page master: rows for odd, even, and first pages, a style, and a rule on the content side. */
        attribute style : String [0..1];
        attribute rule : RuleSpec [0..1];
        attribute odd : SlotRow [0..1];
        attribute even : SlotRow [0..1];
        attribute firstPage : SlotRow [0..1];
        // True when the first page of a part has no row at all
        attribute suppressFirst : Boolean;
    }

    abstract attribute def Box {
        doc /* A box on a page; the cases are given by edges or by an anchor. It may bound its height by a least and a greatest height. */
        attribute relativeTo : BoxReference;
        attribute minHeight : Real [0..1];
        attribute maxHeight : Real [0..1];
    }

    attribute def LayerEdge {
        doc /* An edge of a box that is placed against the actual edge of another layer of the same template, by its id, at a gap that is not negative. */
        attribute layer : String;
        attribute gap : Real;
    }

    attribute def EdgeBox :> Box {
        doc /* A box given by its edges: any two per axis of left, right, width and top, bottom, height. */
        attribute left : Real [0..1];
        attribute right : Real [0..1];
        attribute top : Real [0..1];
        attribute bottom : Real [0..1];
        attribute width : Real [0..1];
        attribute height : Real [0..1];
        // A top placed below another layer, a bottom placed above one (in place of a distance), and whether a box with a
        // top and a bottom takes the height of its content at its bottom edge (height: auto)
        attribute topEdge : LayerEdge [0..1];
        attribute bottomEdge : LayerEdge [0..1];
        attribute fitHeight : Boolean;
    }

    attribute def AnchorBox :> Box {
        doc /* A box given by an anchor point of its reference and offsets that move inward from it. */
        attribute anchor : Anchor;
        attribute x : Real;
        attribute y : Real;
        attribute width : Real [0..1];
        attribute height : Real [0..1];
    }

    abstract attribute def Layer {
        doc /* Something painted at a place on the page. The cases are added to, never changed. */
        attribute id : String [0..1];
        attribute placement : LayerPosition;
        // Restricts the layer to recto or verso pages; absent for both
        attribute side : PageSide [0..1];
        // A field that must be non-empty for the layer to be drawn
        attribute condition : String [0..1];
        attribute opacity : Real;
        attribute box : Box;
    }

    attribute def RectLayer :> Layer {
        doc /* A filled and/or outlined rectangle, also used for backgrounds. */
        attribute fill : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute stroke : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute strokeWidth : Real;
        attribute radius : Real;
    }

    attribute def LineLayer :> Layer {
        doc /* A line through the middle of its box, horizontal when the box is wider than high. */
        attribute rule : RuleSpec;
    }

    attribute def ImageLayer :> Layer {
        doc /* A PNG or JPEG image, such as a logo or a background picture. */
        attribute source : String;
        attribute fit : ImageFit;
        // Which part of an overflowing image stays visible: 0 is the left or top edge, 1 the right or bottom edge
        attribute focusX : Real;
        attribute focusY : Real;
        attribute rotate : Real;
    }

    attribute def TextEntry {
        doc /* One paragraph of a text layer: field text in an optional style. */
        attribute style : String [0..1];
        attribute text : String;
        attribute align : PrintMarkLibrary_Theme::TextAlignment [0..1];
    }

    attribute def TextLayer :> Layer {
        doc /* Styled text in a box, wrapped to its width and clipped to it; a watermark is a rotated text layer that is an artifact of the page. */
        attribute entries : TextEntry [0..*];
        attribute align : PrintMarkLibrary_Theme::TextAlignment;
        attribute verticalAlignment : ContentVerticalAlignment;
        attribute gap : Real;
        attribute background : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute padding : Real [4];
        attribute rotate : Real;
        attribute artifact : Boolean;
        attribute radius : Real;
    }

    attribute def RowLayer :> Layer {
        doc /* The lowered form of one header or footer: a row of text cells. */
        attribute row : SlotRow;
        attribute style : String;
        attribute isFooter : Boolean;
    }

    attribute def RuleLayer :> Layer {
        doc /* The lowered form of the rule between the header or footer and the content. */
        attribute rule : RuleSpec;
        attribute isFooter : Boolean;
    }

    attribute def SignatoriesLayer :> Layer {
        doc /* The signatory blocks of the document as a layer, for example the approvals block of a cover; the signers that do not fit the box continue on pages that follow the page of the layer, which use the continuation template and title and carry the rows in the box of the layer (its padding, its border or its own continuation border), with the title inside the box or above it. */
        attribute groups : String [0..*];
        attribute columns : String [0..*];
        attribute title : String [0..1];
        attribute titleStyle : String [0..1];
        attribute anchors : Boolean [0..1];
        attribute padding : Real [4];
        attribute borderColor : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute borderWidth : Real;
        // The layout and the row templates of this layer; absent means those of the theme
        attribute layout : PrintMarkLibrary_Theme::SignatoryLayout [0..1];
        attribute rows : String [0..8];
        // The row templates of the stacked layout of this layer for a group without signers; absent means those of the theme
        attribute emptyRows : String [0..8];
        // The page template and the title of the continuation pages of this layer; absent means those of the theme
        attribute continuationTemplate : String [0..1];
        attribute continuationTitle : String [0..1];
        // The border of the rows of a continuation page (absent means the border of the layer, no color means none) and where the repeated title stands
        attribute continuationBorderColor : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute continuationBorderWidth : Real [0..1];
        attribute continuationTitleAbove : Boolean;
    }

    attribute def Typography {
        doc /* The typographic switches of a theme. */
        attribute kerning : Boolean;
        attribute justify : Boolean;
        // The fewest lines of a paragraph that may move to the top of the next page, and that may stay at the bottom
        attribute widows : Integer;
        attribute orphans : Integer;
        // The names of the theme fonts (families of the fonts section) that draw the characters that no bundled font has, in order
        attribute fallbackFonts : String [0..*];
    }

    attribute def HeadingNumbering {
        doc /* How headings are numbered when numbering is on: a format such as {1}.{2}.{3} and the deepest numbered depth. */
        attribute enabled : Boolean;
        attribute format : String;
        attribute depth : Integer;
        // The distance from the start of the number to the start of the title for each outline depth (the last serves the deeper ones); absent means one space
        attribute gap : Real [0..6];
    }

    attribute def FontSpec {
        doc /* The font files of a custom family, as scope paths: the four basic faces and a file for every other weight and slant (the other faces carry the weight and slant of their key). */
        attribute family : String;
        attribute regular : String;
        attribute bold : String [0..1];
        attribute italic : String [0..1];
        attribute boldItalic : String [0..1];
        attribute otherFaces : FontFileSpec [0..*];
    }

    attribute def FontFileSpec {
        doc /* One font file of a custom family beyond its four basic faces, with the weight and slant of its slot. */
        attribute path : String;
        attribute weight : Integer;
        attribute italic : Boolean;
    }

    attribute def ThemeDefaults {
        doc /* The page masters that parts use when they name none, and the master of inserted blank pages. */
        attribute contentTemplate : String;
        attribute coverTemplate : String;
        attribute tocTemplate : String;
        attribute backCoverTemplate : String;
        attribute blankTemplate : String [0..1];
    }

    part def PageTemplate {
        doc /* A named page master: page size, margins, header and footer rows for odd, even, and first pages, and the layers painted on its pages; with the rules that give the content frame of a page, choose the row of a page, and format heading numbers. */

        attribute name : String;
        attribute geometry : PageGeometry;
        attribute margins : Margins;
        attribute content : ContentSpec;
        attribute header : SlotSet [0..1];
        attribute footer : SlotSet [0..1];
        attribute style : String;
        attribute headerDistance : Real;
        attribute footerDistance : Real;
        // In painting order, the background first
        attribute layers : Layer [0..*];
        // The theme with the styles of the template applied, when the template has any
        attribute scopedTheme : PrintMarkLibrary_Theme::Theme [0..1];

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/PageTemplate.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/PageTemplateTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/page-template.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/page-template.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/page-template.yaml");
        }

        // Colors, text alignment, insets, lengths, and the theme that a master can scope come from the Theme unit
        dependency PageTemplate to PrintMarkLibrary_Theme::Theme;
    }
}
