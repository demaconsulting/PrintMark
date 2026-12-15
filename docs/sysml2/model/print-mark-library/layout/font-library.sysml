package PrintMarkLibrary_FontLibrary {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def FontFace {
        doc /* One face of a bundled or custom family: the family name, weight, slant, and whether the pair adjustments of the font (kerning) apply. The embedded font data of the face belongs to PdfKit and is not modeled. */
        attribute family : String;
        attribute bold : Boolean;
        attribute italic : Boolean;
        attribute kerning : Boolean;
    }

    part def FontLibrary {
        doc /* Loads the bundled Liberation fonts and the custom font files of a theme (TrueType or CFF, read through the file scope), gives the face for a family, weight, and slant (the bundled sans-serif face for a family of the theme whose fonts could not be loaded), measures text with it (word by word with kerning when asked), tells which characters it can show, and replaces the characters it cannot show by a look-alike or a question mark. The supporting FontFace type and the custom font set are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/FontLibrary.cs",
                "src/DemaConsulting.PrintMark/Layout/CustomFonts.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/font-library.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/font-library.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/font-library.yaml");
        }

        // The font files are the Liberation Fonts and are loaded, measured, and mapped to glyphs through PdfKit; the
        // family names are the constants of the built-in theme, the custom font files of a theme are read through the
        // file scope, and the font specifications and the diagnostics for unusable fonts come from the theme and the
        // compiler
        dependency FontLibrary to OtsDependencies::LiberationFonts;
        dependency FontLibrary to SharedPackages::PdfKit;
        dependency FontLibrary to SharedPackages::FileScope;
        dependency FontLibrary to PrintMarkLibrary_BuiltInTheme::BuiltInTheme;
        dependency FontLibrary to PrintMarkLibrary_Theme::Theme;
        dependency FontLibrary to PrintMarkLibrary_Compiler::Compiler;
    }
}
