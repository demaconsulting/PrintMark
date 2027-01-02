package PrintMarkLibrary_FontLibrary {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def FontFace {
        doc /* One face of a bundled or custom family: the family name, the weight that was asked for (on the CSS scale; the face drawn is the one of the family nearest to it), slant, and whether the pair adjustments of the font (kerning) apply. The face is a primary face: text in it can hold characters that it lacks, which another face of the fallback chain draws. The embedded font data of the face belongs to PdfKit and the Fonts package and is not modeled. */
        attribute family : String;
        attribute weight : Integer;
        attribute italic : Boolean;
        attribute kerning : Boolean;
    }

    attribute def FaceRun {
        doc /* A stretch of a text that is measured and drawn with one face: the primary face where it has the glyphs, or the face of the fallback chain that has the glyph of the characters that the primary face lacks. */
        attribute face : FontFace;
        attribute text : String;
    }

    part def FontLibrary {
        doc /* Finds the faces of the font packages (Liberation, Noto Sans, Noto Sans Math, Noto Sans Symbols and Symbols 2, Noto Emoji, and Montserrat, which a theme can name with no font file) and the custom font files of a theme (TrueType or CFF, read through the content resolver: a file scope, files held in memory, or a resolver of the caller), gives the face for a family, weight, and slant (a family name or a CSS font-family list, with common names such as Arial mapped to a bundled family and never a font of the machine; the bundled sans-serif face for a family of the theme whose fonts could not be loaded), splits a text into the stretches that use the face that has each glyph (the fallback chain of the font packages, with the white space on the primary face), measures text as the sum of its stretches (word by word with kerning when asked), tells which characters a face can show, and replaces the characters that no face can show by a question mark. Only when the caller opts in (the compiler option UseSystemFonts), the fonts installed on the machine are the last resort for a character that nothing else has: the first installed face that may be embedded in a PDF file, that PdfKit can load, and that has the character, in a stable order and by the weight and slant of the text, with each used installed face reported once as information (PM0046); without the opt-in no installed font is ever consulted. A request of a theme style for a weight or slant that a family has no face of is answered with the nearest face and reported once for each family, requested weight, and requested slant as a warning (PM0052) that names the theme file, style, and key that asked when the theme is known (the file and line of the key as the source and line of the diagnostic), never for a character that another family of the fallback chain draws, for a family whose fonts could not be loaded, or for the text of a picture (a CSS font-family list is answered with the nearest face, as CSS Fonts Level 4 defines, and is not reported). The fallback fonts that the theme names (typography.fallback-fonts, families that the theme defines under fonts and that CustomFonts loaded through the resolver of the theme) extend the fallback chain of one library after the bundled fonts and before the installed fonts, so they draw only the characters that no bundled font has, in the order of the list and the same on every machine. The fonts that the host gives as bytes (CompileOptions.FallbackFonts, loaded by CustomFonts without any resolver) come next, after the fonts of the theme and before the installed fonts: each face is relabeled host-fallback plus its declared family so that it never joins the stage of a bundled or theme family, the faces of one declared family make one stage, and no name (a theme, a CSS font-family list) selects one; the chain that results is available to the code that must draw text of pictures the same way (deferred: issue 82). The supporting FontFace type, the FaceRun type, the custom font set, and the installed fonts with the table of scripts that installed fonts commonly cover (used for the message about a missing character) are part of this unit. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Layout/FontLibrary.cs",
                "src/DemaConsulting.PrintMark/Layout/CustomFonts.cs",
                "src/DemaConsulting.PrintMark/Layout/SystemFonts.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryCustomWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryFaceFallbackTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FontLibrarySystemFontTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/FontLibraryThemeFallbackTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Layout/CustomFontsHostFallbackTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/font-library.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/font-library.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/font-library.yaml");
        }

        // The faces, the family resolution, and the glyph fallback come from the Fonts Shared Package, the faces are
        // loaded, measured, and mapped to glyphs through PdfKit; the family names are the constants of the built-in
        // theme, the custom font files of a theme are read through the content resolver, and the font specifications and the
        // diagnostics for unusable fonts come from the theme and the compiler
        dependency FontLibrary to SharedPackages::Fonts;
        dependency FontLibrary to SharedPackages::PdfKit;
        dependency FontLibrary to SharedPackages::FileScope;
        dependency FontLibrary to PrintMarkLibrary_BuiltInTheme::BuiltInTheme;
        dependency FontLibrary to PrintMarkLibrary_Theme::Theme;
        dependency FontLibrary to PrintMarkLibrary_Compiler::Compiler;
    }
}
