package PrintMarkLibrary_ThemingSubsystem {
    public import PrintMarkLibrary_Theme::*;
    public import PrintMarkLibrary_BuiltInTheme::*;
    public import PrintMarkLibrary_ThemeLayers::*;
    public import PrintMarkLibrary_ThemeBinder::*;
    public import PrintMarkLibrary_PageTemplate::*;
    public import PrintMarkLibrary_FieldTemplate::*;
    private import SoftwareItemMetadata::*;

    part def ThemingSubsystem {
        doc /* Describes how a document looks: page masters and the appearance of every kind of content as typed values, described by YAML themes that are layered over a complete built-in default for each supported paper size. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.Markdown.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.Tokens.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.Appendices.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.CrossReferences.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.FallbackFonts.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.Weights.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/ThemeFileTests.cs");
            designFiles = ("docs/design/print-mark-library/theming.md");
            verificationFiles = ("docs/verification/print-mark-library/theming.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming.yaml");
        }

        part theme : Theme;
        part builtInTheme : BuiltInTheme;
        part themeLayers : ThemeLayers;
        part themeBinder : ThemeBinder;
        part pageTemplate : PageTemplate;
        part fieldTemplate : FieldTemplate;
    }
}
