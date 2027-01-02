package PrintMarkLibrary_ProjectLoader {
    private import SoftwareItemMetadata::*;

    part def ProjectLoader {
        doc /* Loads a project in one staged pipeline: detects the kind of project file, reads it through a host scope (the root project file is a host input chosen by whoever runs the build; one scope may serve for both) and everything it names through the content file scope (the project file that the frame of a Pandoc defaults file names, too, with a hint for an input file found beside the defaults file, also when a confined scope refuses the name as outside its roots while the file beside the defaults file is inside them), expands the files in the order written (a file listed twice under any spelling is found by its identity; each file is typed by the as of its entry or by its extension, a code or text file becomes the lines of a listing with the lines, language, line numbers, caption, and label of the entry, a picture file becomes a figure, and a missing or refused file of these types is an error at the file and line of its entry), layers the metadata and the theme (the resources of the overrides are resolved against the project folder; a metadata override with a list index that cannot be applied is ignored and reported as the warning PM0037), works out a safe output path (a field of the output that has no value is an error, with or without strict mode, and no path is resolved; with an output folder from the overrides the expanded name is joined to that folder instead of the project folder, and a project that has no output is then an error with no invented name), reads the attachments (the root project file and the theme files of the host through the host scope) with names that do not depend on the working folder, and applies strict mode, also to a project file that cannot be used, and then the per-code severity overrides (the overrides of the host, which may set any level, and the severity key of the file, which ranks below them and can only raise a code, never lower it below the level that the stage gives it, with or without strict mode; a refused entry is the note PM0057), which beat strict mode in both directions for the codes they name and never lower an error of loading. Every text that it reads (the project file, a defaults file, metadata files, Markdown files, and the code and text files of a part) is decoded by the TextDecoder, and a file that is not clean UTF-8 text is PM0055 (an error in a strict project) at its own line or at the entry of the project file that lists it, and a converted UTF-16 or UTF-32 file is the note PM0056. A load takes a cancellation token that is checked before the first file is read, before each part and each file, and between the stages that read the theme, the fonts, the images, and the attachments, and ends the load with an OperationCanceledException (never a diagnostic) and no project. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Project/ProjectLoader.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectLoaderTests.cs",
"test/DemaConsulting.PrintMark.Tests/Project/ProjectLoaderSeverityTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectLoaderTypedFilesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectLoaderOutputDirectoryTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectLoaderCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/PandocFrameTests.cs");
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

        // Every file is read through the scope of the caller, the identity of a file (so that two spellings of one file are found) and the case rules of the platform come from the file scope package, and attachments use the relationship type of the PDF library
        dependency ProjectLoader to SharedPackages::FileScope;
        dependency ProjectLoader to SharedPackages::PdfKit;
    }
}
