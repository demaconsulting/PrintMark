package PrintMarkLibrary_ThemingSubsystem {
    public import PrintMarkLibrary_Theme::*;
    public import PrintMarkLibrary_BuiltInTheme::*;
    private import SoftwareItemMetadata::*;

    part def ThemingSubsystem {
        doc /* Describes how a document looks: page geometry and the appearance of every kind of content as typed values, with a complete built-in default for each supported paper size. The public PageSize enumeration belongs to this subsystem. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Theming/ThemingSubsystemTests.cs");
            designFiles = ("docs/design/print-mark-library/theming.md");
            verificationFiles = ("docs/verification/print-mark-library/theming.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming.yaml");
        }

        part theme : Theme;
        part builtInTheme : BuiltInTheme;
    }
}
