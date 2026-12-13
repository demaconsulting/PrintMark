package PrintMarkLibrary_Theme {
    private import SoftwareItemMetadata::*;

    part def Theme {
        doc /* The immutable typed values that describe page geometry (size and margins) and the appearance of text, headings, code, links, quotations, lists, rules, and page furniture. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/Theme.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/ThemeTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/theme.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/theme.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/theme.yaml");
        }
    }
}
