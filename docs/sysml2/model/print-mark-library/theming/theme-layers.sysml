package PrintMarkLibrary_ThemeLayers {
    private import SoftwareItemMetadata::*;

    part def ThemeLayers {
        doc /* Reads theme files and theme text into trees of keys and merges them in layers (built-in theme, theme files and their extends chains, themes that the caller holds as text or as a host file, overrides, command-line options), and finds the font files and images that a theme names (for theme files and for the overrides of a project, by one resolver), so that the merged tree holds paths that can be opened. A theme that the invoker chose (a host theme) is read through a host scope, and the assets of each of its files are read only from the folder of that file by a resolver of its own (ThemeAssets, a part of this unit and not a unit of its own: the requirements of this unit specify it, and the project loader and the compiler only create it and hand it on), laid over the content resolver for the fonts and the layer images only. A theme file and a theme source that a factory read are decoded by the TextDecoder, and a file that is not clean UTF-8 text is reported as PM0055 (a note PM0056 for a converted UTF-16 or UTF-32 file) without making the theme unusable. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/ThemeLayers.cs", "src/DemaConsulting.PrintMark/Theming/ThemeAssets.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/ThemeLayersTests.cs", "test/DemaConsulting.PrintMark.Tests/Theming/ThemeLayersWeightTests.cs", "test/DemaConsulting.PrintMark.Tests/Theming/ThemeAssetsTests.cs");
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
        // Theme files are checked and read through the file scope, the fonts and images that a theme names are
        // looked for through a resolver (a scope, files held in memory, or a resolver of the caller), and the theme
        // files and assets of a host theme are read through a host scope, each asset confined to the folder of its theme
        dependency ThemeLayers to SharedPackages::FileScope;
        // Diagnostics, their codes, and the page size option are types of the compiler
        dependency ThemeLayers to PrintMarkLibrary_Compiler::Compiler;
    }
}
