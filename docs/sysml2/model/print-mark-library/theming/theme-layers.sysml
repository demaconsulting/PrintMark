package PrintMarkLibrary_ThemeLayers {
    private import SoftwareItemMetadata::*;

    part def ThemeLayers {
        doc /* Reads theme files and theme text into trees of keys and merges them in layers (built-in theme, theme files and their extends chains, overrides, command-line options), and finds the font files and images that a theme names (for theme files and for the overrides of a project, by one resolver), so that the merged tree holds paths that can be opened. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/ThemeLayers.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/ThemeLayersTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/theme-layers.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/theme-layers.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/theme-layers.yaml");
        }

        // Theme text is read into node trees by the YAML reader
        dependency ThemeLayers to PrintMarkLibrary_YamlReader::YamlReader;
        // Paths of fonts, images, and extended themes are resolved with the path helpers of the project file
        dependency ThemeLayers to PrintMarkLibrary_ProjectFile::ProjectFile;
        // The built-in theme text is the lowest layer, and its name is the target of extends
        dependency ThemeLayers to PrintMarkLibrary_BuiltInTheme::BuiltInTheme;
        // Theme files are checked and read through the file scope, and the fonts and images that a theme names are
        // looked for through a resolver (a scope, files held in memory, or a resolver of the caller)
        dependency ThemeLayers to SharedPackages::FileScope;
        // Diagnostics, their codes, and the page size option are types of the compiler
        dependency ThemeLayers to PrintMarkLibrary_Compiler::Compiler;
    }
}
