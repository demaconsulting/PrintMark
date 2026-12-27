package PrintMarkLibrary_ThemeBinder {
    private import SoftwareItemMetadata::*;

    part def ThemeBinder {
        doc /* Types a merged theme tree into a complete theme: it binds every key that a theme file can use, keeps the built-in value for every key that is missing or wrong, and reports unknown keys, keys of later releases, and wrong values as diagnostics with their place, including a layer that is placed against a layer that is not there, against itself, or in a circle. When it is given a record to fill, it also notes where in the theme files each style asks for a font, weight, or slant (the file, the line of the key, the style, and the key), so that the font library can name the style when a face is missing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Theming/ThemeBinder.cs",
                "src/DemaConsulting.PrintMark/Theming/ThemeBinder.Markdown.cs",
                "src/DemaConsulting.PrintMark/Theming/FaceOrigins.cs",
                "src/DemaConsulting.PrintMark/Theming/ThemeKeys.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderWeightTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderTitleStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderTableAlignTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderHeadingSuffixTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderContinuationBorderTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderEmptyRowsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/MarkdownStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/BreakTokensThemeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeBinderFallbackFontsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/AppendixNumberingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/CrossReferenceStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FootnoteStyleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeKeysTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeKeysBaselineTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeKeysBaseline.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/SignatoryThemeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/SignatoryOptionChecks.cs");
            designFiles = ("docs/design/print-mark-library/theming/theme-binder.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/theme-binder.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/theme-binder.yaml");
        }

        // The node types and the typed binder that checks keys and shapes come from the YAML reader
        dependency ThemeBinder to PrintMarkLibrary_YamlReader::YamlReader;
        // The typed values that the binder produces, and the baseline of values that a tree does not give
        dependency ThemeBinder to PrintMarkLibrary_Theme::Theme;
        dependency ThemeBinder to PrintMarkLibrary_BuiltInTheme::BuiltInTheme;
        // Page templates, slots, rules, and layers are bound into the page template values
        dependency ThemeBinder to PrintMarkLibrary_PageTemplate::PageTemplate;
        // Template inheritance and header and footer rows use the merge of the layering
        dependency ThemeBinder to PrintMarkLibrary_ThemeLayers::ThemeLayers;
        // A font family is accepted when it is one of the bundled families
        dependency ThemeBinder to PrintMarkLibrary_FontLibrary::FontLibrary;
        // Diagnostics, their codes, and the page size are types of the compiler
        dependency ThemeBinder to PrintMarkLibrary_Compiler::Compiler;
    }
}
