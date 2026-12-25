package PrintMarkLibrary_LineBreaker {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def RunStyle {
        doc /* How a run of text looks; neighbors with equal styles are merged into one segment. */
        attribute face : PrintMarkLibrary_FontLibrary::FontFace;
        attribute size : Real;
        attribute color : PrintMarkLibrary_Theme::Rgb;
        attribute underline : Boolean;
        attribute strikethrough : Boolean;
        attribute background : PrintMarkLibrary_Theme::Rgb [0..1];
        attribute link : PrintMarkLibrary_PageLayout::StructureNode [0..1];
        // Whether the lower case letters are drawn as capitals at a smaller size, and that size as a multiple of the size
        // of the text (0.8 by default, from 0.5 to 1 when a theme states it)
        attribute smallCaps : Boolean;
        attribute smallCapsSize : Real;
        // Whether a word wider than a line may break down the break ladder: at its natural points (after _ . / \ - : and
        // at camelCase boundaries, never between a hyphen and a digit), then, for a token of 20 characters or fewer, at
        // all its natural points, then anywhere when nothing else fits; on for table cells and inline code by default. A
        // token of 20 characters or fewer (REQ-001, SYS_REQ-001) is not broken at any separator at once under either
        // value; a longer token still wraps at its hyphens when the flag is off (the standard UAX #14 wrap, not before a
        // digit) and stays whole until it is wider than a line when it is on
        attribute breakTokens : Boolean;
    }

    attribute def WidthLadder {
        doc /* The widths that one text can take, in points: the widest width and five narrower widths, one for each rung of the break ladder (every word whole with the author hints ignored, the pieces between author hints with the hyphen of a soft hyphen counted, natural points of long tokens, all natural points of short tokens and the hyphens before digits, and the floor of one glyph per line); each is never above the one before. */
        attribute max : Real;
        attribute whole : Real;
        attribute hint : Real;
        attribute natural : Real;
        attribute hyphen : Real;
        attribute glyph : Real;
    }

    attribute def InlineItem {
        doc /* An element of the flat input of the line breaker: text in a style (a TextItem), a forced line break (a ForcedBreak), or a picture inside the text (an InlineImageItem). */
    }

    attribute def TextItem :> InlineItem {
        doc /* Text in one style, as it appears in the document, including any white space; a line feed in it is a forced line break. */
        attribute text : String;
        attribute style : RunStyle;
    }

    attribute def ForcedBreak :> InlineItem {
        doc /* A line break that the author asked for; it always ends the current line. */
    }

    attribute def InlineImageItem :> InlineItem {
        doc /* A picture or equation inside the text: a word of the width of the picture that is never split, with the picture to draw; it stands on the baseline of the line, with its height above the baseline, and an equation also hangs under the baseline by its descent (0 for an image); in a table it counts for half of its width in the narrowest width that does not break a word. */
        attribute width : Real;
        attribute height : Real;
        attribute descent : Real;
        attribute style : RunStyle;
    }

    attribute def LineSegment {
        doc /* A stretch of text of one style on a line, with its natural width in points; an inline picture or equation is a segment of its own that holds the picture. */
        attribute text : String;
        attribute style : RunStyle;
        attribute width : Real;
        attribute picture : InlineImageItem [0..1];
    }

    attribute def TokenFragment {
        doc /* Says that a segment is a piece of a long word that a line broke inside: the whole word, and whether the segment starts and ends it, so that the renderer keeps the word whole for text extraction. */
        attribute whole : String;
        attribute isFirst : Boolean;
        attribute isLast : Boolean;
    }

    attribute def TextLine {
        doc /* One line of text produced by the line breaker; a blank line has no segments. */
        attribute segments : LineSegment [0..*];
        attribute width : Real;
        // Points that justification adds to every space character; 0 when not justified
        attribute extraSpace : Real;
    }

    part def LineBreaker {
        doc /* Breaks styled inline text into lines that fit a width (greedily, at spaces, after the hyphens of long tokens that are not before a digit and after dashes, and at the break hints of the author, keeping short tokens such as IDs whole while they fit and splitting words that are too long down a strict ladder of author hints, natural points, all natural points of short tokens, and characters, each part only as far as it needs), optionally justifies them, measures the widest width that text can take and the five widths of the break ladder down to the floor of one glyph per line, and wraps lines of preformatted and highlighted text; a picture or an equation inside a line is a word that is never split and that stands on the baseline, with the height above it and the depth below it. The break hints are the zero-width space (which the HTML tag wbr becomes), an invisible break opportunity, and the soft hyphen, an optional hyphen that is drawn, in the font of its run, only at the end of a line that breaks there; a token that a hint broke keeps its whole text for text extraction without the hint characters or the drawn hyphen. The input, run style, and line types are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/LineBreaker.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/LineBreakerTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LineBreakerTokenTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LineBreakerLadderTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/LineBreakerHintTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/line-breaker.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/line-breaker.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/line-breaker.yaml");
        }

        // Widths and the white space rule come from the font faces, a run style refers to the structure element of a
        // link, and colors are theme values
        dependency LineBreaker to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency LineBreaker to PrintMarkLibrary_PageLayout::PageLayout;
        dependency LineBreaker to PrintMarkLibrary_Theme::Theme;
    }
}
