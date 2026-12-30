package PrintMarkLibrary_DocumentModel {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    // The kinds of text inside a block; every inline can be flattened to plain text
    attribute def Inline {
        doc /* An inline element: a piece of text or formatting inside a heading, paragraph, or similar block. */
        attribute plainText : String;
    }

    attribute def TextRun :> Inline {
        doc /* Plain text, with escapes and entities already resolved. */
        attribute text : String;
    }

    attribute def Emphasis :> Inline {
        doc /* Emphasized (italic) content. */
        attribute content : Inline [0..*];
    }

    attribute def Strong :> Inline {
        doc /* Strongly emphasized (bold) content. */
        attribute content : Inline [0..*];
    }

    attribute def Strikethrough :> Inline {
        doc /* Content marked as deleted (struck through). */
        attribute content : Inline [0..*];
    }

    attribute def Span :> Inline {
        doc /* Content marked with a named character style, written as bracketed text followed by a class in braces. */
        attribute className : String;
        attribute content : Inline [0..*];
    }

    attribute def InlineImage :> Inline {
        doc /* A local picture inside running text, drawn on the line; its plain text is the alternative text (empty for a decorative picture). */
        attribute picture : PictureRef;
        attribute alt : String;
    }

    attribute def InlineMath :> Inline {
        doc /* TeX math inside running text, as the Pandoc rules of tex_math_dollars read it: the TeX text between the dollar signs, whether it was written with two dollar signs on each side (display), and the math as typed, which is its plain text (the text of the places that only hold plain text, and of math that cannot be drawn); a display equation may carry a label and has the line where it starts. The inline content can be asked whether it holds math at any depth. */
        attribute tex : String;
        attribute display : Boolean;
        attribute source : String;
        attribute label : String [0..1];
        attribute line : Integer;
    }

    attribute def CodeSpan :> Inline {
        doc /* A short piece of code inside running text. */
        attribute text : String;
    }

    attribute def Link :> Inline {
        doc /* A hyperlink to an absolute http, https, or mailto address, normalized to ASCII, or to the destination of a heading of the document (then the address is empty). */
        attribute uri : String;
        attribute destination : String [0..1];
        attribute content : Inline [0..*];
    }

    attribute def SoftBreak :> Inline {
        doc /* A line break that only wraps the source; it renders as a space. */
    }

    attribute def CrossReference :> Inline {
        doc /* A numbered cross-reference such as @fig:boot or [@fig:a; @fig:b]: the references in the order written and the text as typed; the layout writes the prefix and the number. Each reference has the kind of the label (figure, table, section, equation, listing), its name, and the flags of the written form (capitalized prefix, suppressed prefix, a prefix of its own, the page). */
        attribute kinds : String [1..*];
        attribute names : String [1..*];
        attribute text : String;
    }

    attribute def HardBreak :> Inline {
        doc /* A line break the author asked for; it ends the line. */
    }

    // The kinds of block; every block remembers the source and line it came from
    attribute def Block {
        doc /* A block-level element of a document. The attribute bag is a dictionary, modeled as parallel key and value lists. */
        attribute sourceName : String;
        attribute line : Integer;
        attribute attributes_key : String [0..*];
        attribute attributes_value : String [0..*];
    }

    attribute def Heading :> Block {
        doc /* A heading of level 1 (most important) to 6, with a document-unique non-empty identifier. */
        attribute level : Integer;
        attribute content : Inline [0..*];
        attribute id : String;
        // The anchor that links use to name the heading, and the name of its destination in the document
        attribute anchor : String [0..1];
        attribute destination : String [0..1];
        // The classes of the attribute block after the heading ({.appendix}, without the dot); "appendix" on a level-1 heading starts the lettered appendices
        attribute classes : String [0..*];
        // Whether the heading takes a section number and whether the contents list it ({-}, {.unnumbered}, {.unlisted})
        attribute numbered : Boolean;
        attribute listed : Boolean;
    }

    attribute def Paragraph :> Block {
        doc /* A paragraph of running text. */
        attribute content : Inline [0..*];
    }

    enum def ListNumbering {
        doc /* The kind of the numbers of a numbered list: decimal, letters, or roman numerals, in lower or upper case. */
        enum Decimal;
        enum LowerAlpha;
        enum UpperAlpha;
        enum LowerRoman;
        enum UpperRoman;
    }

    enum def ListDelimiter {
        doc /* What surrounds the number of an item: a period, a closing parenthesis, or parentheses. */
        enum Period;
        enum OneParen;
        enum TwoParens;
    }

    attribute def ListBlock :> Block {
        doc /* A bulleted or numbered list; a numbered list has the numbering and delimiter that its first marker wrote (the Pandoc way). */
        attribute ordered : Boolean;
        attribute startNumber : Integer;
        attribute tight : Boolean;
        attribute numbering : ListNumbering;
        attribute delimiter : ListDelimiter;
        attribute items : ListItem [0..*];
    }

    attribute def ListItem :> Block {
        doc /* One item of a list, holding blocks of its own. */
        attribute blocks : Block [0..*];
    }

    attribute def BlockQuote :> Block {
        doc /* A quotation set apart from the surrounding text; may contain any blocks. */
        attribute blocks : Block [0..*];
    }

    attribute def CodeBlock :> Block {
        doc /* A block of preformatted code; the language is the first word of the info string, when there is one. */
        attribute text : String;
        attribute language : String [0..1];
        attribute options : CodeOptions [0..1];
    }

    attribute def LineRange {
        doc /* A range of line numbers of a code block, counted from 1; both ends are included. */
        attribute firstLine : Integer;
        attribute lastLine : Integer;
    }

    attribute def CodeOptions {
        doc /* What the attributes of a code fence ask for: a font size, line numbers, highlighted lines (a private read-only copy of the list that was given), wrapping, and a caption. */
        attribute fontSize : Real [0..1];
        attribute lineNumbers : Boolean;
        attribute firstLine : Integer;
        attribute highlight : LineRange [0..*];
        attribute wrap : Boolean [0..1];
        attribute caption : String [0..1];
    }

    attribute def Admonition :> Block {
        doc /* A box that sets a note, warning, or similar apart from the text; its blocks are a private read-only copy of the list that was given. */
        attribute kind : String;
        attribute title : String [0..1];
        attribute blocks : Block [0..*];
    }

    attribute def ThematicBreak :> Block {
        doc /* A horizontal rule separating parts of the document. */
    }

    attribute def PageBreak :> Block {
        doc /* A page break written in the text (\newpage, <pagebreak/>): the next block starts on a new page. */
    }

    enum def ColumnAlign {
        doc /* How the text of a table column is aligned, as the table source states it. */
        enum Unstated;
        enum Left;
        enum Center;
        enum Right;
    }

    attribute def TableColumnInfo {
        doc /* What the source says about one column of a table: its alignment and its width as a fraction of the table when stated. */
        attribute align : ColumnAlign;
        attribute relativeWidth : Real [0..1];
    }

    attribute def TableCellData {
        doc /* One cell of a table row: inline content and the number of columns it spans. */
        attribute content : Inline [0..*];
        attribute columnSpan : Integer;
    }

    attribute def TableRowData {
        doc /* One row of a table. */
        attribute cells : TableCellData [0..*];
    }

    attribute def TableBlock :> Block {
        doc /* A table with columns, header rows, body rows, and an optional caption. */
        attribute columns : TableColumnInfo [0..*];
        attribute header : TableRowData [0..*];
        attribute body : TableRowData [0..*];
        attribute caption : Inline [0..*];
    }

    attribute def MathBlock :> Block {
        doc /* A display equation on a row of its own, centered, with an equation number when it has a label ({#eq:name}): the TeX text between the double dollar signs and the math as typed, which stands where the math cannot be drawn. */
        attribute tex : String;
        attribute source : String;
        attribute label : String [0..1];
    }

    attribute def PictureRef {
        doc /* Where the picture of a figure comes from (a file path or a diagram written inline) and how large it was asked to be. */
        attribute path : String [0..1];
        attribute text : String [0..1];
        attribute extension : String;
        attribute title : String [0..1];
        attribute width : String [0..1];
        attribute height : String [0..1];
    }

    attribute def FigureBlock :> Block {
        doc /* A picture on a line of its own with alternative text and an optional caption; for a diagram, the code block that is shown when it cannot be drawn. */
        attribute picture : PictureRef;
        attribute alt : String;
        attribute caption : Inline [0..*];
        attribute fallback : CodeBlock [0..1];
    }

    part def DocumentModel {
        doc /* The format-independent description of a document: blocks (including tables, figures, display equations, code options, and admonitions) and inlines (including inline math) with their source locations and the destinations of headings, and the reading of the line ranges of a listing (10-40,55) and the choice of those lines from a file. */

        attribute sourceNames : String [0..*];
        attribute blocks : Block [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/DocumentModel.cs",
                "src/DemaConsulting.PrintMark/LineSpec.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/DocumentModelTests.cs",
                "test/DemaConsulting.PrintMark.Tests/LineSpecTests.cs");
            designFiles = ("docs/design/print-mark-library/document-model.md");
            verificationFiles = ("docs/verification/print-mark-library/document-model.md");
            requirementFiles = ("docs/reqstream/print-mark-library/document-model.yaml");
        }

        // The requested size of a picture is a length of the theme
        dependency DocumentModel to PrintMarkLibrary_Theme::Theme;
    }
}
