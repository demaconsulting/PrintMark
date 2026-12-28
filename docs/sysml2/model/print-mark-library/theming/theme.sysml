package PrintMarkLibrary_Theme {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def TextAlignment {
        doc /* The placement of the lines of a block or of running header and footer text. */
        enum Left;
        enum Center;
        enum Right;
        enum Justify;
    }

    enum def LengthUnit {
        doc /* The unit of a length as written in a theme. */
        enum Point;
        enum Millimeter;
        enum Centimeter;
        enum Inch;
        enum Percent;
        enum Em;
    }

    enum def AppendixNumberStyle {
        doc /* The style of the first level of the number of an appendix: capital letters (A, B, ..., Z, AA), small letters, or numbers. */
        enum UpperAlpha;
        enum LowerAlpha;
        enum Decimal;
    }

    attribute def AppendixNumbering {
        doc /* How appendices are numbered when heading numbering is on (heading-numbers.appendix): the text before the letter of a level-1 appendix heading ("Appendix A") and the style of the letters; the sub-levels follow the format of the heading numbers with the letter in place of the first counter. */
        attribute prefix : String;
        attribute style : AppendixNumberStyle;
    }

    enum def TableBorders {
        doc /* Which lines a table draws. */
        enum Horizontal;
        enum Grid;
        enum Box;
        enum None;
    }

    enum def CaptionPosition {
        doc /* Whether the caption of a table or figure is above or below it. */
        enum Above;
        enum Below;
    }

    enum def TextTransform {
        doc /* How the letters of a text are changed before it is measured and drawn. */
        enum None;
        enum Uppercase;
        enum Lowercase;
    }

    enum def TocConnectorStyle {
        doc /* How a table of contents connector is made: a glyph of the font or hairlines that the layout draws. */
        enum Glyph;
        enum Line;
    }

    attribute def Rgb {
        doc /* A color of three 8-bit channels. */
        attribute red : Integer;
        attribute green : Integer;
        attribute blue : Integer;
    }

    attribute def Length {
        doc /* A number with the unit it was written in; a percentage or an em is resolved where the length is used. */
        attribute amount : Real;
        attribute lengthUnit : LengthUnit;
    }

    attribute def Insets {
        doc /* The space around the content area of a page, in points. */
        attribute top : Real;
        attribute right : Real;
        attribute bottom : Real;
        attribute left : Real;
    }

    attribute def PageSetup {
        doc /* The size of a page and the margins that bound its content area, in points. */
        attribute width : Real;
        attribute height : Real;
        attribute margins : Insets;
    }

    attribute def TextStyle {
        doc /* How a run of text looks: typeface, size, weight, slant, color, and line spacing. */
        attribute family : String;
        attribute size : Real;
        attribute weight : Integer;
        attribute italic : Boolean;
        attribute color : Rgb;
        attribute lineHeight : Real;
        attribute transform : TextTransform;
        // The extra space in points after every character of the text; negative is tighter
        attribute letterSpacing : Real;
        // Whether every lower case letter is drawn as a capital of smallCapsSize times the size (font-variant: small-caps)
        attribute smallCaps : Boolean;
        // The size of the capitals that stand for lower case letters, as a multiple of the size of the text; 0.8 by default
        attribute smallCapsSize : Real;
    }

    attribute def BlockStyle {
        doc /* How a paragraph or heading looks: its text style, the space around it, its alignment, and where it may start. */
        attribute text : TextStyle;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
        attribute alignment : TextAlignment;
        attribute startsPage : Boolean;
        attribute keepWithNext : Boolean [0..1];
        attribute startSide : PrintMarkLibrary_PageTemplate::PageSide [0..1];
        // Whether the space before a block is kept when its first line is the first line of a page; false by default
        attribute keepSpaceAtTop : Boolean;
    }

    attribute def TokenColors {
        doc /* The colors of the kinds of token in highlighted code; a missing color means the code text color. */
        attribute keywordColor : Rgb [0..1];
        attribute typeColor : Rgb [0..1];
        attribute stringColor : Rgb [0..1];
        attribute commentColor : Rgb [0..1];
        attribute numberColor : Rgb [0..1];
        attribute preprocessorColor : Rgb [0..1];
        attribute propertyColor : Rgb [0..1];
        attribute tagColor : Rgb [0..1];
        attribute variableColor : Rgb [0..1];
        attribute punctuationColor : Rgb [0..1];
    }

    attribute def CodeStyle {
        doc /* How a code block looks: text style, panel color, padding, spacing, token colors, highlight, line numbers, and caption. */
        attribute text : TextStyle;
        attribute background : Rgb;
        attribute padding : Real;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
        attribute tokens : TokenColors [0..1];
        attribute highlightFill : Rgb [0..1];
        attribute lineNumberColor : Rgb [0..1];
        attribute numberCaptions : Boolean;
        attribute label : String;
    }

    attribute def AdmonitionStyle {
        doc /* How a note, warning, or similar box looks: fill, border, bar, and title. */
        attribute fill : Rgb;
        attribute border : Rgb;
        attribute bar : Rgb;
        attribute title : String;
        attribute titleColor : Rgb;
    }

    attribute def InlineCodeStyle {
        doc /* How code inside running text looks; the background is optional. */
        attribute family : String;
        attribute sizeScale : Real;
        attribute background : Rgb [0..1];
        // The absolute size in points, independent of the surrounding text; absent means the scale applies
        attribute size : Real [0..1];
        attribute color : Rgb [0..1];
    }

    attribute def SizeSpec {
        doc /* A length that is absolute (points) or a multiple of a reference that layout knows only when the text is laid out. */
        attribute value : Real;
        attribute relative : Boolean;
    }

    attribute def SpanStyle {
        doc /* A character style: what a span changes of the text it covers; every value is optional and inherited from the text around it when it is not stated. */
        attribute family : String [0..1];
        attribute size : SizeSpec [0..1];
        attribute weight : Integer [0..1];
        attribute italic : Boolean [0..1];
        attribute color : Rgb [0..1];
        attribute background : Rgb [0..1];
        attribute transform : TextTransform [0..1];
        attribute letterSpacing : SizeSpec [0..1];
        // True or false to force small capitals; absent keeps them. The size is a multiple of the size of the span
        attribute smallCaps : Boolean [0..1];
        attribute smallCapsSize : Real [0..1];
    }

    attribute def LinkStyle {
        doc /* How hyperlinks look. */
        attribute color : Rgb;
        attribute underline : Boolean;
    }

    attribute def CrossReferenceStyle {
        doc /* How numbered cross-references are written (the cross-references section of a theme): the singular and plural words of the six kinds of label (figure, table, section, equation, listing, appendix), whether the numbers are links, whether three or more consecutive numbers collapse to a range, the delimiter between references and between the ends of a range, the template of the page form with {reference} and {page}, and the color and underline of a reference (unset: those of links). */
        attribute singularWords : String [6];
        attribute pluralWords : String [6];
        attribute link : Boolean;
        attribute ranges : Boolean;
        attribute delimiter : String;
        attribute rangeDelimiter : String;
        attribute page : String;
        attribute color : Rgb [0..1];
        attribute underline : Boolean [0..1];
    }

    attribute def QuoteStyle {
        doc /* How block quotations look. */
        attribute textColor : Rgb;
        attribute barColor : Rgb;
        attribute barWidth : Real;
        attribute indent : Real;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
    }

    attribute def ListStyle {
        doc /* How bulleted and numbered lists look; the bullets are listed by nesting level and are never empty. */
        attribute indent : Real;
        attribute bullets : String [1..*];
        attribute tightItemSpacing : Real;
        attribute looseItemSpacing : Real;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
        // The line height of the paragraphs of list items; absent means the line height of the body
        attribute lineHeight : Real [0..1];
    }

    attribute def RuleStyle {
        doc /* How a horizontal rule looks. */
        attribute color : Rgb;
        attribute thickness : Real;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
    }

    attribute def RunningText {
        doc /* A line of text repeated on every page; the template may contain the fields {title}, {page}, and {pages}. */
        attribute template : String;
        attribute alignment : TextAlignment;
    }

    attribute def PageFurniture {
        doc /* The running header and footer and where they sit; header and footer are optional. */
        attribute header : RunningText [0..1];
        attribute footer : RunningText [0..1];
        attribute text : TextStyle;
        attribute headerDistance : Real;
        attribute footerDistance : Real;
    }

    attribute def TableStyle {
        doc /* How a table looks: cell text, header, stripes, lines, padding, width, spacing, repeated header, and caption. */
        attribute text : TextStyle;
        attribute headerFill : Rgb [0..1];
        attribute headerColor : Rgb;
        attribute headerBold : Boolean;
        attribute headerSize : Real [0..1];
        attribute stripeFill : Rgb [0..1];
        attribute borderColor : Rgb;
        attribute borderWidth : Real;
        attribute outerBorderWidth : Real;
        attribute headerRuleWidth : Real;
        attribute headerRuleColor : Rgb;
        attribute borders : TableBorders;
        attribute paddingVertical : Real;
        attribute paddingHorizontal : Real;
        attribute fullWidth : Boolean;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
        attribute repeatHeader : Boolean;
        attribute captionPosition : CaptionPosition;
        attribute numberCaptions : Boolean;
        attribute label : String;
    }

    attribute def CaptionStyle {
        doc /* How the caption of a table or figure looks. */
        attribute block : BlockStyle;
        attribute labelBold : Boolean;
        attribute alignmentGiven : Boolean;
    }

    attribute def FigureStyle {
        doc /* How a figure is placed: alignment, the tallest picture, caption, spacing, and the resolution of drawn pictures. */
        attribute alignment : TextAlignment;
        attribute maxHeight : Length;
        attribute captionPosition : CaptionPosition;
        attribute numberCaptions : Boolean;
        attribute label : String;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
        attribute dpi : Real;
        attribute maxPixelWidth : Integer;
    }

    attribute def BookmarkStyle {
        doc /* How the outline of the PDF file is made from the headings. */
        attribute enabled : Boolean;
        attribute depth : Integer;
        attribute openDepth : Integer;
    }

    attribute def TocConnector {
        doc /* A glyph or a drawn hairline that a table of contents puts before the number of its entries on chosen levels. */
        attribute glyph : String;
        attribute color : Rgb [0..1];
        attribute levels : Integer [1..6];
        attribute style : TocConnectorStyle;
        // The thickness of a drawn hairline in points; 0.5 by default
        attribute width : Real;
        // The width reserved before the number for a drawn corner in points; absent means one em of the entry
        attribute length : Real [0..1];
    }

    attribute def TocStyle {
        doc /* How the generated table of contents looks besides its text styles. */
        attribute depth : Integer;
        attribute leader : String;
        attribute indent : Real;
        attribute pageGap : Real;
        attribute title : String [0..1];
        attribute tocConnector : TocConnector [0..1];
        // The width of the column of the numbers for each level (the last serves the deeper levels); absent means the widest number and 0.6 em
        attribute numberGap : Real [0..6];
        // The distance from the start of one leader character to the start of the next in points; absent means the character plus one space
        attribute leaderSpacing : Real [0..1];
    }

    attribute def NavigationStyle {
        doc /* How the document helps a reader move around: the outline and the table of contents. */
        attribute bookmarks : BookmarkStyle;
        attribute toc : TocStyle;
    }

    attribute def SignatoryGroup {
        doc /* One group of signers with its heading and the text for an empty group. */
        attribute id : String;
        attribute key : String;
        attribute heading : String;
        attribute emptyText : String;
        attribute showEmpty : Boolean;
        // Whether the heading is printed above the group; absent follows groupHeadings of the signatory style
        attribute showHeading : Boolean [0..1];
    }

    attribute def SignatoryColumn {
        doc /* One column of the signer table: a line to write on or the entry of the signer that it shows. */
        attribute field : String;
        attribute header : String;
        attribute weight : Real;
        attribute alignment : TextAlignment;
    }

    attribute def AnchorStyle {
        doc /* The invisible text that an e-signature service finds to place a signature field. */
        attribute enabled : Boolean;
        attribute signature : String;
        attribute date : String [0..1];
        attribute color : Rgb;
        attribute size : Real;
        attribute offsetX : Real;
        attribute offsetY : Real;
    }

    attribute def SignatoryLine {
        doc /* The line that a signature or a date is written on. */
        attribute color : Rgb;
        attribute width : Real;
        attribute inset : Real;
        attribute bottomGap : Real;
        // Stacked layout: a drawn rule or underscore characters, the length of a line token that gives none, and the drop of a rule below the baseline
        attribute style : SignatoryLineStyle;
        attribute length : Real;
        attribute drop : Real;
    }

    enum def SignatoryLineStyle {
        doc /* How a signature or date line of the stacked layout is drawn. */
        enum Rule;
        enum Underscore;
    }

    attribute def SignatoryRowWidth {
        doc /* The width of a text field or a gap of a stacked row (such as 60pt or 12ch): a length in points, or a number of characters of the width of "0" in the font of the row. */
        attribute points : Real [0..1];
        attribute characters : Integer [0..1];
    }

    enum def SignatoryLayout {
        doc /* How the signers are arranged: as a table, or as stacked blocks of rows. */
        enum Table;
        enum Stacked;
    }

    attribute def SignatoryEmptyText {
        doc /* Where and how the empty text of a group is placed: alignment, inset, and the columns that bound the area (table layout). */
        attribute alignment : TextAlignment [0..1];
        attribute insetLeft : Real;
        attribute insetRight : Real;
        attribute columns : String [0..2];
    }

    attribute def SignatureFieldStyle {
        doc /* The empty PDF signature fields that can be written on the signature lines. */
        attribute enabled : Boolean;
        attribute name : String;
        attribute height : Real;
    }

    attribute def SignatoryStyle {
        doc /* How the signatory blocks look and what they contain: groups, columns, lines, anchors, and fields; and for the stacked layout the row templates, the row style, the gap between signers, and the placement of the empty text. */
        attribute title : String;
        attribute groups : SignatoryGroup [1..*];
        attribute columns : SignatoryColumn [1..*];
        attribute columnHeaders : Boolean;
        attribute rowHeight : Real;
        attribute groupHeadingStyle : String;
        // Whether the group headings are printed (and repeated, with the continued marker, on a following page); a group can choose for itself
        attribute groupHeadings : Boolean;
        attribute emptyStyle : String;
        attribute line : SignatoryLine;
        attribute repeatHeadings : Boolean;
        attribute anchors : AnchorStyle;
        attribute fields : SignatureFieldStyle;
        attribute layout : SignatoryLayout;
        attribute rows : String [1..8];
        // The row templates of the stacked layout for a group without signers (with the field {empty}); absent means the empty text is one paragraph
        attribute emptyRows : String [0..8];
        attribute rowStyle : String;
        attribute signerGap : Real;
        // The space in points between two row templates of one signer in the stacked layout; 0 by default
        attribute rowGap : Real;
        attribute emptyText : SignatoryEmptyText;
        // The text that ends a heading that continues on a later page (empty turns it off), and the page template of the
        // continuation pages of a layer (absent means the content template)
        attribute continuedMarker : String;
        attribute continuationTemplate : String [0..1];
    }

    attribute def RevisionColumn {
        doc /* One column of the revision table. */
        attribute field : String;
        attribute header : String;
        attribute weight : Real;
        attribute alignment : TextAlignment;
    }

    attribute def RevisionStyle {
        doc /* How the revision history looks and what it contains. */
        attribute title : String;
        attribute key : String;
        attribute columns : RevisionColumn [1..*];
        attribute emptyText : String;
        attribute newestFirst : Boolean;
    }

    part def Theme {
        doc /* The immutable typed values that describe page geometry (size and margins) and the appearance of text, headings, code and its highlighting, links, quotations, lists, rules, tables, figures, admonitions, navigation, signatory blocks, revision history, and page furniture. */

        attribute page : PageSetup;
        attribute body : BlockStyle;
        // Exactly six styles, for heading levels 1 through 6 in that order
        attribute headings : BlockStyle [6];
        attribute code : CodeStyle;
        attribute inlineCode : InlineCodeStyle;
        attribute link : LinkStyle;
        attribute quote : QuoteStyle;
        attribute list : ListStyle;
        attribute rule : RuleStyle;
        attribute furniture : PageFurniture;
        attribute numberHeadings : Boolean;
        // Not set when the theme says nothing: the style then follows the body text
        attribute table : TableStyle [0..1];
        attribute caption : CaptionStyle [0..1];
        attribute figure : FigureStyle;
        attribute navigation : NavigationStyle;
        attribute signatories : SignatoryStyle;
        attribute revisions : RevisionStyle;
        // Typographic switches, the heading number format, the custom font families by name, the masters that parts use
        // when they name none, and the page templates by name; these types belong to the PageTemplate unit
        attribute typography : PrintMarkLibrary_PageTemplate::Typography;
        attribute headingNumbers : PrintMarkLibrary_PageTemplate::HeadingNumbering;
        attribute fonts : PrintMarkLibrary_PageTemplate::FontSpec [0..*];
        attribute defaults : PrintMarkLibrary_PageTemplate::ThemeDefaults;
        attribute templates : PrintMarkLibrary_PageTemplate::PageTemplate [0..*];
        // Styles by name that are not one of the built-in kinds, admonition styles by name, and the character styles by class
        attribute customStyles : BlockStyle [0..*];
        attribute admonitions : AdmonitionStyle [0..*];
        attribute spans : SpanStyle [0..*];
        // The file and line of each theme text that has a field, by the text as written (not part of the equality of themes)
        attribute templateOrigins : String [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Theming/Theme.cs",
                "src/DemaConsulting.PrintMark/Theming/FontWeight.cs",
                "src/DemaConsulting.PrintMark/Theming/Length.cs",
                "src/DemaConsulting.PrintMark/Theming/TableStyle.cs",
                "src/DemaConsulting.PrintMark/Theming/FigureStyle.cs",
                "src/DemaConsulting.PrintMark/Theming/NavigationStyle.cs",
                "src/DemaConsulting.PrintMark/Theming/SignatoryStyle.cs",
                "src/DemaConsulting.PrintMark/Theming/MarkdownStyle.cs",
                "src/DemaConsulting.PrintMark/Theming/AppendixNumbering.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FieldTemplateLocationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FontWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/AppendixNumberingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/CrossReferenceStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/MarkdownStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FootnoteStyleTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/theme.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/theme.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/theme.yaml");
        }

        // A theme carries the page templates, defaults, typography, and fonts, and block styles name a page side
        dependency Theme to PrintMarkLibrary_PageTemplate::PageTemplate;
        // The colors of code tokens are chosen by the kind of token that the highlighter finds
        dependency Theme to PrintMarkLibrary_CodeHighlighter::CodeHighlighter;
    }
}
