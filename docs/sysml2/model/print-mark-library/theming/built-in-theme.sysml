package PrintMarkLibrary_BuiltInTheme {
    private import SoftwareItemMetadata::*;

    part def BuiltInTheme {
        doc /* Creates the default theme (page geometry, typography, colors, and running header and footer) for each supported paper size, using the bundled fonts. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/BuiltInTheme.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/BuiltInThemeTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/built-in-theme.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/built-in-theme.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/built-in-theme.yaml");
        }

        // The default theme is built from the Theme values and names the bundled Liberation families
        dependency BuiltInTheme to PrintMarkLibrary_Theme::Theme;
        dependency BuiltInTheme to OtsDependencies::LiberationFonts;
    }
}
