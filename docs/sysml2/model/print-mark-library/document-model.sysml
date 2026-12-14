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

    attribute def CodeSpan :> Inline {
        doc /* A short piece of code inside running text. */
        attribute text : String;
    }

    attribute def Link :> Inline {
        doc /* A hyperlink to an absolute http, https, or mailto address, normalized to ASCII. */
        attribute uri : String;
        attribute content : Inline [0..*];
    }

    attribute def SoftBreak :> Inline {
        doc /* A line break that only wraps the source; it renders as a space. */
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
    }

    attribute def Paragraph :> Block {
        doc /* A paragraph of running text. */
        attribute content : Inline [0..*];
    }

    attribute def ListBlock :> Block {
        doc /* A bulleted or numbered list. */
        attribute ordered : Boolean;
        attribute startNumber : Integer;
        attribute tight : Boolean;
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
    }

    attribute def ThematicBreak :> Block {
        doc /* A horizontal rule separating parts of the document. */
    }

    part def DocumentModel {
        doc /* The format-independent description of a document: blocks and inlines with their source locations. */

        attribute sourceNames : String [0..*];
        attribute blocks : Block [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/DocumentModel.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/DocumentModelTests.cs");
            designFiles = ("docs/design/print-mark-library/document-model.md");
            verificationFiles = ("docs/verification/print-mark-library/document-model.md");
            requirementFiles = ("docs/reqstream/print-mark-library/document-model.yaml");
        }
    }
}
