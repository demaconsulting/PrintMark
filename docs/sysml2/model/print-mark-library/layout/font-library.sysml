package PrintMarkLibrary_FontLibrary {
    private import SoftwareItemMetadata::*;

    part def FontLibrary {
        doc /* Loads the bundled Liberation fonts, gives the face for a family, weight, and slant, measures text with it, tells which characters it can show, and replaces the characters it cannot show by a question mark. The supporting FontFace type is part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/FontLibrary.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/font-library.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/font-library.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/font-library.yaml");
        }

        // The font files are the Liberation Fonts and are loaded, measured, and mapped to glyphs through PdfKit;
        // the family names are the constants of the built-in theme
        dependency FontLibrary to OtsDependencies::LiberationFonts;
        dependency FontLibrary to SharedPackages::PdfKit;
        dependency FontLibrary to PrintMarkLibrary_BuiltInTheme::BuiltInTheme;
    }
}
