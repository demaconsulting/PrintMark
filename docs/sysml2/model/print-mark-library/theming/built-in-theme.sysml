package PrintMarkLibrary_BuiltInTheme {
    private import SoftwareItemMetadata::*;

    part def BuiltInTheme {
        doc /* Creates the default theme (page geometry, typography, colors, and running header and footer) for each supported paper size, using the fonts of the font packages, and holds the same default as the theme file named default that every theme is layered over. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Theming/BuiltInTheme.cs",
                "src/DemaConsulting.PrintMark/Theming/BuiltInThemeYaml.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Theming/BuiltInThemeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/MarkdownStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FootnoteStyleTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/built-in-theme.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/built-in-theme.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/built-in-theme.yaml");
        }

        // The default theme is built from the Theme values and names the Liberation families of the Fonts Shared Package
        dependency BuiltInTheme to PrintMarkLibrary_Theme::Theme;
        dependency BuiltInTheme to SharedPackages::Fonts;
        // The paper size that selects the page of the default theme is an option of the compiler
        dependency BuiltInTheme to PrintMarkLibrary_Compiler::Compiler;
    }
}
