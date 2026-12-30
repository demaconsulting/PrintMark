package PrintMarkLibrary_ProjectSubsystem {
    public import PrintMarkLibrary_YamlReader::*;
    public import PrintMarkLibrary_ProjectFile::*;
    public import PrintMarkLibrary_ProjectLoader::*;
    public import PrintMarkLibrary_PandocImport::*;
    public import PrintMarkLibrary_DocumentMetadata::*;
    private import SoftwareItemMetadata::*;

    part def ProjectSubsystem {
        doc /* Describes one document as a project of parts, metadata, theme files, and an output (its name, and, when the caller gives an output folder, the folder that the name is joined to), read from a native project file or a Pandoc defaults file (whose paths may be relative to the defaults file, and whose x-printmark frame can carry the settings of a native project) through the file scope of the caller, with every mistake of the files reported as a diagnostic with a file and a line; the YAML it reads is limited (1,048,576 characters, 32 levels, 50,000 nodes, each inclusive), strict mode turns warnings into errors, attachment names are relative to the project folder, and the resources of the theme overrides are resolved against the project folder. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectSubsystemAppendixTests.cs");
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
