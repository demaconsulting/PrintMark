package PrintMarkLibrary_ProjectSubsystem {
    public import PrintMarkLibrary_YamlReader::*;
    public import PrintMarkLibrary_ProjectFile::*;
    public import PrintMarkLibrary_ProjectLoader::*;
    public import PrintMarkLibrary_PandocImport::*;
    public import PrintMarkLibrary_DocumentMetadata::*;
    private import SoftwareItemMetadata::*;

    part def ProjectSubsystem {
        doc /* Describes one document as a project of parts, metadata, theme files, and an output, read from a native project file or a Pandoc defaults file through the file scope of the caller, with every mistake of the files reported as a diagnostic with a file and a line. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Project/ProjectSubsystemTests.cs");
            designFiles = ("docs/design/print-mark-library/project.md");
            verificationFiles = ("docs/verification/print-mark-library/project.md");
            requirementFiles = ("docs/reqstream/print-mark-library/project.yaml");
        }

        part yamlReader : YamlReader;
        part projectFile : ProjectFile;
        part projectLoader : ProjectLoader;
        part pandocImport : PandocImport;
        part documentMetadata : DocumentMetadata;
    }
}
