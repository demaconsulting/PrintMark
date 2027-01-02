package PrintMarkLibrary_PrintMarkHelp {
    private import SoftwareItemMetadata::*;

    part def PrintMarkHelp {
        doc /* The help of the library: Markdown help cards embedded in the assembly, exposed as a help source and a validated catalog with a closed vocabulary of tags, that teach how to write projects, Markdown, themes, signatories, revisions, attachments, and PDF/A output and how to read every diagnostic code. The cards never contain command-line text, and the numbers they state are read from the constants of the code. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Help/PrintMarkHelp.cs",
                "src/DemaConsulting.PrintMark/Help/HelpTags.cs",
                "src/DemaConsulting.PrintMark/Help/NamespaceDoc.cs",
                "src/DemaConsulting.PrintMark/Help/Cards/_source.md",
                "src/DemaConsulting.PrintMark/Help/Cards/project.md",
                "src/DemaConsulting.PrintMark/Help/Cards/project/schema.md",
                "src/DemaConsulting.PrintMark/Help/Cards/project/parts.md",
                "src/DemaConsulting.PrintMark/Help/Cards/project/pandoc.md",
                "src/DemaConsulting.PrintMark/Help/Cards/project/api.md",
                "src/DemaConsulting.PrintMark/Help/Cards/project/determinism.md",
                "src/DemaConsulting.PrintMark/Help/Cards/metadata.md",
                "src/DemaConsulting.PrintMark/Help/Cards/metadata/fields.md",
                "src/DemaConsulting.PrintMark/Help/Cards/metadata/constants.md",
        "src/DemaConsulting.PrintMark/Help/Cards/metadata/properties.md",
                "src/DemaConsulting.PrintMark/Help/Cards/markdown.md",
                "src/DemaConsulting.PrintMark/Help/Cards/markdown/tables.md",
                "src/DemaConsulting.PrintMark/Help/Cards/markdown/figures.md",
                "src/DemaConsulting.PrintMark/Help/Cards/markdown/code.md",
                "src/DemaConsulting.PrintMark/Help/Cards/markdown/spans.md",
                "src/DemaConsulting.PrintMark/Help/Cards/markdown/links.md",
                "src/DemaConsulting.PrintMark/Help/Cards/navigation.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/page-templates.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/header-footer.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/layers.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/backgrounds.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/typography.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/weights.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/headings.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/inline.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/blocks.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/code.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/figures.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/tables.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/toc.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/signatories.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/signatories-details.md",
                "src/DemaConsulting.PrintMark/Help/Cards/theme/signatories-empty.md",
                "src/DemaConsulting.PrintMark/Help/Cards/signatures.md",
                "src/DemaConsulting.PrintMark/Help/Cards/revisions.md",
                "src/DemaConsulting.PrintMark/Help/Cards/attachments.md",
                "src/DemaConsulting.PrintMark/Help/Cards/pdfa.md",
                "src/DemaConsulting.PrintMark/Help/Cards/errors.md",
                "src/DemaConsulting.PrintMark/Help/Cards/errors/codes.md",
                "src/DemaConsulting.PrintMark/Help/Cards/errors/strict.md",
                "src/DemaConsulting.PrintMark/Help/Cards/errors/severity.md",
                "src/DemaConsulting.PrintMark/Help/Cards/limits.md",
                "src/DemaConsulting.PrintMark/Help/Cards/files.md");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Help/PrintMarkHelpTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Help/PrintMarkHelpDiagnosticsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Help/PrintMarkHelpExampleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Help/PrintMarkHelpThemeKeyTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Help/PrintMarkHelpThemeFactTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Help/ThemeKeyCoverage.cs",
                "test/DemaConsulting.PrintMark.Tests/Help/NoCommandLineTextRule.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkLibraryHelpTests.cs");
            designFiles = ("docs/design/print-mark-library/print-mark-help.md");
            verificationFiles = ("docs/verification/print-mark-library/print-mark-help.md");
            requirementFiles = ("docs/reqstream/print-mark-library/print-mark-help.yaml");
        }

        // Serves the embedded cards, and checks them and composes them with the cards of a host
        dependency PrintMarkHelp to OtsDependencies::HelpCards;
        // Reads the constants that the cards state as limits
        dependency PrintMarkHelp to PrintMarkLibrary_YamlReader::YamlReader;
        dependency PrintMarkHelp to PrintMarkLibrary_ThemeLayers::ThemeLayers;
        dependency PrintMarkHelp to PrintMarkLibrary_ThemeBinder::ThemeBinder;
        dependency PrintMarkHelp to PrintMarkLibrary_MarkdownParser::MarkdownParser;
        dependency PrintMarkHelp to PrintMarkLibrary_BlockLayouter::BlockLayouter;
        dependency PrintMarkHelp to PrintMarkLibrary_ImageLibrary::ImageLibrary;
        dependency PrintMarkHelp to PrintMarkLibrary_PageNumbering::PageNumbering;
        dependency PrintMarkHelp to PrintMarkLibrary_Paginator::Paginator;
    }
}
