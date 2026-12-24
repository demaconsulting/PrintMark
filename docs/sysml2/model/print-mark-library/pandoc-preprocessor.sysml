package PrintMarkLibrary_PandocPreprocessor {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def PandocListStyle {
        doc /* How the markers of a list that was written the Pandoc way are counted and formatted: the numbering, the delimiter, and the value of the first number. */
        attribute numbering : PrintMarkLibrary_DocumentModel::ListNumbering;
        attribute delimiter : PrintMarkLibrary_DocumentModel::ListDelimiter;
        attribute start : Integer;
    }

    part def PandocPreprocessor {
        doc /* Rewrites the ordered list markers that Pandoc writes with letters, roman numerals, and parentheses ((a), a), iv., #.) into ordinary numbered markers of the same width before Markdig parses the text, so that no line or column moves, and records the style of each list under the line of its first item; a marker that could start a sentence ((a), a), A., i., (1)) is a list only when a second item of the same kind with the next value follows it at the same indent, so that ordinary prose is never turned into a list (the automatic #. is a list on its own). It also finds the Pandoc simple, headerless, and multiline tables, cuts them into cells with their alignment and widths, stands in one placeholder line for each (the lines after it stay empty so that no line moves), and returns the text that looks like a table and fits no form as a problem. Front matter, code, comments, and block quotations are left alone, and a text without Pandoc markers and tables comes back unchanged. */

        // The style of every rewritten list, by the line of its first item
        attribute lists : PandocListStyle [0..*];

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/PandocPreprocessor.cs",
                "src/DemaConsulting.PrintMark/PandocPreprocessor.Tables.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/PandocPreprocessorTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PandocPreprocessorTableTests.cs");
            designFiles = ("docs/design/print-mark-library/pandoc-preprocessor.md");
            verificationFiles = ("docs/verification/print-mark-library/pandoc-preprocessor.md");
            requirementFiles = ("docs/reqstream/print-mark-library/pandoc-preprocessor.yaml");
        }

        // The styles use the numbering and delimiter kinds of the document model
        dependency PandocPreprocessor to PrintMarkLibrary_DocumentModel::DocumentModel;
    }
}
