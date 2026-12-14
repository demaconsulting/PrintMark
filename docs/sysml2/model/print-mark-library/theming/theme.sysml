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

    attribute def Rgb {
        doc /* A color of three 8-bit channels. */
        attribute red : Integer;
        attribute green : Integer;
        attribute blue : Integer;
    }

    attribute def Margins {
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
        attribute margins : Margins;
    }

    attribute def TextStyle {
        doc /* How a run of text looks: typeface, size, weight, slant, color, and line spacing. */
        attribute family : String;
        attribute size : Real;
        attribute bold : Boolean;
        attribute italic : Boolean;
        attribute color : Rgb;
        attribute lineHeight : Real;
    }

    attribute def BlockStyle {
        doc /* How a paragraph or heading looks: its text style, the space around it, and its alignment. */
        attribute text : TextStyle;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
        attribute alignment : TextAlignment;
    }

    attribute def CodeStyle {
        doc /* How a code block looks: text style, panel color, padding, and the space around the panel. */
        attribute text : TextStyle;
        attribute background : Rgb;
        attribute padding : Real;
        attribute spaceBefore : Real;
        attribute spaceAfter : Real;
    }

    attribute def InlineCodeStyle {
        doc /* How code inside running text looks; the background is optional. */
        attribute family : String;
        attribute sizeScale : Real;
        attribute background : Rgb [0..1];
    }

    attribute def LinkStyle {
        doc /* How hyperlinks look. */
        attribute color : Rgb;
        attribute underline : Boolean;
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

    part def Theme {
        doc /* The immutable typed values that describe page geometry (size and margins) and the appearance of text, headings, code, links, quotations, lists, rules, and page furniture. */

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

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/Theme.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/ThemeTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/theme.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/theme.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/theme.yaml");
        }
    }
}
