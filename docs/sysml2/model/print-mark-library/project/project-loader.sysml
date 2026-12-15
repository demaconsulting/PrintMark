package PrintMarkLibrary_ProjectLoader {
    private import SoftwareItemMetadata::*;

    part def ProjectLoader {
        doc /* Loads a project: detects the kind of project file, reads it and everything it names through the file scope, expands the files in the order written, layers the metadata and the theme, works out a safe output path, reads the attachments, and applies strict mode. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Project/ProjectLoader.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Project/ProjectLoaderTests.cs");
            designFiles = ("docs/design/print-mark-library/project/project-loader.md");
            verificationFiles = ("docs/verification/print-mark-library/project/project-loader.md");
            requirementFiles = ("docs/reqstream/print-mark-library/project/project-loader.yaml");
        }

        // The loader reads the files of the project with the units of this subsystem and takes the front matter of the sources from the parser
        dependency ProjectLoader to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency ProjectLoader to PrintMarkLibrary_PandocImport::PandocImport;
        dependency ProjectLoader to PrintMarkLibrary_YamlReader::YamlReader;
        dependency ProjectLoader to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency ProjectLoader to PrintMarkLibrary_MarkdownParser::MarkdownParser;

        // The theme is layered and typed here, the output name is expanded with the field templates, and the fonts and pictures of the theme are loaded
        dependency ProjectLoader to PrintMarkLibrary_ThemeLayers::ThemeLayers;
        dependency ProjectLoader to PrintMarkLibrary_ThemeBinder::ThemeBinder;
        dependency ProjectLoader to PrintMarkLibrary_FieldTemplate::FieldTemplate;
        dependency ProjectLoader to PrintMarkLibrary_FontLibrary::FontLibrary;
        dependency ProjectLoader to PrintMarkLibrary_ImageLibrary::ImageLibrary;
        dependency ProjectLoader to PrintMarkLibrary_Compiler::Compiler;

        // Every file is read through the scope of the caller, and attachments use the relationship type of the PDF library
        dependency ProjectLoader to SharedPackages::FileScope;
        dependency ProjectLoader to SharedPackages::PdfKit;
    }
}
